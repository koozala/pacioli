using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Pacioli.Validation.Tests;

/*
 * Writes a golden file from the reports of Mustang. The test runs only on request; see
 * README.md. It reads three environment variables:
 *
 *   PACIOLI_GOLDEN_SAMPLES   the folder with the samples
 *   PACIOLI_GOLDEN_REPORTS   the folder with the reports of Tools/MustangBatch.java
 *   PACIOLI_GOLDEN_OUTPUT    the golden file to write, for example Golden/mustang.tsv
 */
[TestFixture]
[Explicit("Makes a golden file from the reports of Mustang. See README.md.")]
public class GoldenFileWriter
{
    private static readonly Regex RuleId = new(@"\[ID ([^\]]+)\] from", RegexOptions.Compiled);

    [Test]
    public void WriteGoldenFile()
    {
        string samples = Variable("PACIOLI_GOLDEN_SAMPLES");
        string reports = Variable("PACIOLI_GOLDEN_REPORTS");
        string output = Variable("PACIOLI_GOLDEN_OUTPUT");
        string mustangVersion = Environment.GetEnvironmentVariable("PACIOLI_GOLDEN_MUSTANG") ?? "unknown version";

        var lines = new List<string>
        {
            $"# Generated from the reports of Mustang {mustangVersion}. Columns: file, XML status, XML findings, PDF findings, file findings. A finding is severity|section|rule ID."
        };

        foreach (string sample in Directory.EnumerateFiles(samples, "*", SearchOption.AllDirectories)
                     .Where(path => path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                    || path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(samples, sample).Replace('\\', '/');
            string report = Path.Combine(reports, relative + ".report.xml");

            if (!File.Exists(report))
            {
                continue;
            }

            XElement root = XDocument.Parse(File.ReadAllText(report)).Root!;

            lines.Add(string.Join("\t",
                relative,
                (string)root.Element("summary")!.Attribute("status")!,
                Findings(root.Element("xml")),
                Findings(root.Element("pdf")),
                Findings(root)));
        }

        File.WriteAllLines(output, lines);
        TestContext.Out.WriteLine($"{lines.Count - 1} samples -> {output}");
    }

    private static string Findings(XElement? part)
    {
        IEnumerable<string> keys = (part?.Element("messages")?.Elements() ?? Enumerable.Empty<XElement>())
            .Select(message =>
            {
                Match id = RuleId.Match(message.Value);
                return $"{message.Name.LocalName}|{(string?)message.Attribute("type")}|{(id.Success ? id.Groups[1].Value : string.Empty)}";
            });

        return string.Join(";", new SortedSet<string>(keys, StringComparer.Ordinal));
    }

    private static string Variable(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException($"Set the environment variable {name}. See README.md.");
}
