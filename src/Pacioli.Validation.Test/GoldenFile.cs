using System.Text.Json;

namespace Pacioli.Validation.Tests;

/*
 * One line of a golden file: the result that Mustang gives for one sample.
 *
 * A finding is "severity|section|rule ID", for example "error|27|BR-DE-15". The
 * comparison uses sets: the order and the count of equal findings do not matter, and
 * the texts do not matter. Mustang stops the XSD check at the first error, Pacioli
 * reports up to 20 errors; both give the same entry "error|18|".
 */
public sealed record GoldenEntry(
    string RelativePath,
    string XmlStatus,
    SortedSet<string> XmlFindings,
    SortedSet<string> PdfFindings,
    SortedSet<string> FileFindings)
{
    public override string ToString() => RelativePath;
}

public static class GoldenFile
{
    public static string Directory => Path.Combine(AppContext.BaseDirectory, "Golden");

    public static IReadOnlyList<GoldenEntry> Read(string name)
    {
        var entries = new List<GoldenEntry>();

        foreach (string line in File.ReadAllLines(Path.Combine(Directory, name)))
        {
            if (line.StartsWith('#') || line.Length == 0)
            {
                continue;
            }

            string[] columns = line.Split('\t');

            entries.Add(new GoldenEntry(
                columns[0],
                columns[1],
                Set(columns.ElementAtOrDefault(2)),
                Set(columns.ElementAtOrDefault(3)),
                Set(columns.ElementAtOrDefault(4))));
        }

        return entries;
    }

    private static SortedSet<string> Set(string? column) =>
        new(string.IsNullOrEmpty(column) ? Array.Empty<string>() : column.Split(';'), StringComparer.Ordinal);

    /* The key of a finding of Pacioli, in the form of the golden file. */
    public static string Key(ValidationFinding finding)
    {
        /* Mustang writes a fatal error as "error". */
        string severity = finding.Severity switch
        {
            Severity.Exception => "exception",
            Severity.Warning => "warning",
            Severity.Notice => "notice",
            _ => "error"
        };

        string section = finding.Section == -1 ? string.Empty : finding.Section.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return $"{severity}|{section}|{finding.RuleId}";
    }

    public static SortedSet<string> Keys(IEnumerable<ValidationFinding> findings) =>
        new(findings.Select(Key), StringComparer.Ordinal);
}

/* The corpora outside the repository. See testsettings.json. */
public static class CorpusSettings
{
    public sealed record Corpus(string Golden, string Directory);

    public static IReadOnlyList<Corpus> Read()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "testsettings.json");

        if (!File.Exists(path))
        {
            return Array.Empty<Corpus>();
        }

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

        if (!document.RootElement.TryGetProperty("corpora", out JsonElement corpora))
        {
            return Array.Empty<Corpus>();
        }

        return corpora.EnumerateArray()
            .Select(entry => new Corpus(entry.GetProperty("golden").GetString()!, entry.GetProperty("directory").GetString()!))
            .ToList();
    }
}
