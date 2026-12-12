using Pacioli.Language.Resources;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Pacioli.WindowsApp.Util
{
    /* The result of a scan with Microsoft Defender. */
    internal enum ScanOutcome
    {
        /* Defender examined the file and found no threat. */
        Clean,

        /* Defender found a threat in the file. */
        ThreatFound,

        /* The file is not there after the scan. Defender usually removed it. */
        Removed,

        /* Defender did not examine the file, for example because it is not installed. */
        Failed
    }

    internal sealed record ScanResult(ScanOutcome Outcome, string Detail)
    {
        public static ScanResult Clean() => new(ScanOutcome.Clean, string.Empty);
        public static ScanResult Failed(string reason) => new(ScanOutcome.Failed, reason);
    }

    /*
     * Examines a file with the command line tool of Microsoft Defender (MpCmdRun.exe),
     * before the application opens the file.
     *
     * The tool gives the exit code 0 if it finds no threat. It gives the exit code 2 if
     * it finds a threat, but also if the scan fails (for example "CmdTool: Failed with
     * hr = 0x80508023" for a file that is not there). Thus the class also reads the
     * output of the tool. The tool writes its output in English on all systems.
     *
     * The scan uses -DisableRemediation: Defender reports a threat, but does not remove
     * the file. The user then decides. The real-time protection of Defender can still
     * remove the file when the application writes it; then the result is Removed.
     */
    internal static class DefenderScanner
    {
        /* The longest time for one scan. A scan of one file usually takes less than a second. */
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        private const int ExitNoThreat = 0;
        private const int ExitThreatOrError = 2;

        private static readonly Regex FailurePattern =
            new(@"Failed with hr = (0x[0-9A-Fa-f]+)", RegexOptions.CultureInvariant);

        private static readonly Regex ThreatPattern =
            new(@"^\s*Threat\s*:\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        public static async Task<ScanResult> ScanAsync(string path)
        {
            if (!File.Exists(path))
            {
                return new ScanResult(ScanOutcome.Removed, string.Empty);
            }

            string? tool = FindTool();
            if (tool == null)
            {
                return ScanResult.Failed(Resources.DefenderNichtGefunden);
            }

            ScanResult result;
            try
            {
                result = await RunToolAsync(tool, path);
            }
            catch (Exception ex)
            {
                /* For example: the system does not permit the start of the tool. */
                result = ScanResult.Failed(ex.Message);
            }

            /*
             * Defender can remove the file during the scan, although the scan does not
             * ask for it, for example through the real-time protection.
             */
            if (!File.Exists(path))
            {
                return new ScanResult(ScanOutcome.Removed, result.Detail);
            }

            return result;
        }

        private static async Task<ScanResult> RunToolAsync(string tool, string path)
        {
            var info = new ProcessStartInfo(tool)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            info.ArgumentList.Add("-Scan");
            info.ArgumentList.Add("-ScanType");
            info.ArgumentList.Add("3");
            info.ArgumentList.Add("-File");
            info.ArgumentList.Add(path);
            info.ArgumentList.Add("-DisableRemediation");

            using var process = Process.Start(info)
                ?? throw new InvalidOperationException(Resources.DefenderNichtGefunden);

            /* The tool stops if nobody reads its output, thus both streams are read now. */
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();

            using var timeout = new CancellationTokenSource(Timeout);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    /* The tool stopped in the meantime. */
                }

                return ScanResult.Failed(string.Format(Resources.DefenderZeitueberschreitung, (int)Timeout.TotalSeconds));
            }

            string text = await output + Environment.NewLine + await error;
            return Interpret(process.ExitCode, text);
        }

        /* Converts the exit code and the output of the tool into a result. */
        internal static ScanResult Interpret(int exitCode, string output)
        {
            if (exitCode == ExitNoThreat)
            {
                return ScanResult.Clean();
            }

            Match failure = FailurePattern.Match(output);
            if (failure.Success)
            {
                return ScanResult.Failed(string.Format(Resources.DefenderFehlercode, failure.Groups[1].Value));
            }

            if (exitCode == ExitThreatOrError)
            {
                /*
                 * The output names each threat, for example
                 * "Threat                  : Virus:DOS/EICAR_Test_File".
                 * If the output names no threat, the exit code still tells of a threat.
                 */
                string names = string.Join(", ", ThreatPattern.Matches(output)
                    .Select(match => match.Groups[1].Value)
                    .Distinct());
                return new ScanResult(ScanOutcome.ThreatFound, names);
            }

            return ScanResult.Failed(string.Format(Resources.DefenderFehlercode, exitCode));
        }

        /*
         * Finds MpCmdRun.exe.
         *
         * The newest version of the tool is in the platform folder of Defender, in a
         * subfolder for each version. The folder of the program also holds a version of
         * the tool. That version can be older, thus it comes last.
         */
        private static string? FindTool()
        {
            const string ToolName = "MpCmdRun.exe";

            try
            {
                string platform = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Microsoft", "Windows Defender", "Platform");

                if (Directory.Exists(platform))
                {
                    string? newest = Directory.GetDirectories(platform)
                        .Select(folder => (Folder: folder, Version: ParseVersion(Path.GetFileName(folder))))
                        .Where(entry => entry.Version != null && File.Exists(Path.Combine(entry.Folder, ToolName)))
                        .OrderByDescending(entry => entry.Version)
                        .Select(entry => Path.Combine(entry.Folder, ToolName))
                        .FirstOrDefault();

                    if (newest != null)
                    {
                        return newest;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                /* The method takes the folder of the program below. */
            }

            string programFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Windows Defender", ToolName);

            return File.Exists(programFolder) ? programFolder : null;
        }

        /* The name of a platform folder is a version, for example "4.18.26100.4-0". */
        private static Version? ParseVersion(string folderName)
        {
            int dash = folderName.IndexOf('-');
            string value = dash >= 0 ? folderName.Substring(0, dash) : folderName;

            return Version.TryParse(value, out Version? version) ? version : null;
        }
    }
}
