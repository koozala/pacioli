using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Pacioli.Validation.Tests;

/*
 * Writes a golden file: from the reports of Mustang (WriteGoldenFile) or from the results
 * of Pacioli (WriteGoldenFileFromPacioli). The tests run only on request; see README.md.
 * WriteGoldenFile reads three environment variables:
 *
 *   PACIOLI_GOLDEN_SAMPLES   the folder with the samples
 *   PACIOLI_GOLDEN_REPORTS   the folder with the reports of Tools/MustangBatch.java
 *   PACIOLI_GOLDEN_OUTPUT    the golden file to write, for example Golden/mustang.tsv
 */
[TestFixture]
[Explicit("Makes a golden file from the reports of Mustang or from the results of Pacioli. See README.md.")]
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

    /*
     * Writes a golden file from the results of Pacioli itself. Use it when Mustang does
     * not have the rules of Pacioli yet, for example ZUGFeRD 2.6 in December 2026. Compare
     * the new file with the old one and examine each change before the commit.
     *
     *   PACIOLI_GOLDEN_SAMPLES   the folder with the samples
     *   PACIOLI_GOLDEN_OUTPUT    the golden file to write
     *   PACIOLI_GOLDEN_LIST      optional: a golden file whose samples to take. Without
     *                            it, the test takes each .xml and .pdf file of the folder.
     *                            This includes the attachments of the FeRD examples: they
     *                            are no invoices, thus they must be invalid.
     *   PACIOLI_GOLDEN_NOTE      optional: a text for the first line of the file
     */
    [Test]
    public void WriteGoldenFileFromPacioli()
    {
        string samples = Variable("PACIOLI_GOLDEN_SAMPLES");
        string output = Variable("PACIOLI_GOLDEN_OUTPUT");
        string? list = Environment.GetEnvironmentVariable("PACIOLI_GOLDEN_LIST");
        string note = Environment.GetEnvironmentVariable("PACIOLI_GOLDEN_NOTE") ?? "Generated from the results of Pacioli.";

        IEnumerable<string> relativePaths = string.IsNullOrEmpty(list)
            ? Directory.EnumerateFiles(samples, "*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                               || path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                .Select(path => Path.GetRelativePath(samples, path).Replace('\\', '/'))
            : File.ReadAllLines(list)
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(line => line.Split('\t')[0]);

        var lines = new List<string>
        {
            $"# {note} Columns: file, XML status, XML findings, PDF findings, file findings. A finding is severity|section|rule ID."
        };

        var validator = new InvoiceValidator();

        foreach (string relative in relativePaths.OrderBy(path => path, StringComparer.Ordinal))
        {
            ValidationResult result = validator.Validate(Path.Combine(samples, relative.Replace('/', Path.DirectorySeparatorChar)));

            lines.Add(string.Join("\t",
                relative,
                result.IsXmlValid ? "valid" : "invalid",
                string.Join(";", GoldenFile.Keys(result.Xml?.Findings ?? Array.Empty<ValidationFinding>())),
                string.Join(";", GoldenFile.Keys(result.Pdf?.Findings ?? Array.Empty<ValidationFinding>())),
                string.Join(";", GoldenFile.Keys(result.FileFindings))));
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
