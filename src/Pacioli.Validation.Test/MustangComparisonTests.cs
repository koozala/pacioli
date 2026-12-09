namespace Pacioli.Validation.Tests;

/*
 * Compares the findings of Pacioli with the golden files for each sample.
 *
 * The golden files held the result of Mustang. Since ZUGFeRD 2.6 (December 2026) they
 * hold the examined result of Pacioli, because Mustang does not have the rules of
 * ZUGFeRD 2.6 yet (see README.md). The lines of the known differences still hold the
 * result of Mustang. For each sample, the status of the XML part and the sets of
 * findings of the XML part, the PDF part, and the file must be equal. A known
 * difference has a reason in KnownDifferences.
 */
[TestFixture]
public class MustangComparisonTests
{
    /*
     * The differences that are known and accepted. The key is the path of the sample
     * in the golden file. The value names the parts that the test does not compare.
     */
    private static readonly Dictionary<string, (Parts Skipped, string Reason)> KnownDifferences = new(StringComparer.OrdinalIgnoreCase)
    {
        ["corruptedV2PDF.pdf"] = (Parts.Pdf,
            "veraPDF cannot read the cross-reference table and reports 'Not a PDF/A-3'. iText repairs the table and reads the PDF/A identification 3U."),

        ["ZUGFeRDv2/fail/Mustangproject/wrongFilename.pdf"] = (Parts.All,
            "The invoice has a wrong attachment name. Mustang stops ('XML could not be extracted'). Pacioli gives an error for the name and validates the XML (see PdfInvoiceValidator.FindInvoice).")
    };

    [Flags]
    public enum Parts
    {
        None = 0,
        Xml = 1,
        Pdf = 2,
        File = 4,
        All = Xml | Pdf | File
    }

    private static IEnumerable<TestCaseData> MustangSamples() =>
        GoldenFile.Read("mustang.tsv").Select(entry => new TestCaseData(entry).SetName($"Mustang_{entry.RelativePath}"));

    [TestCaseSource(nameof(MustangSamples))]
    public void TheMustangSampleGivesTheFindingsOfMustang(GoldenEntry entry)
    {
        Compare(entry, Path.Combine(AppContext.BaseDirectory, "Samples", "Mustang"));
    }

    private static IEnumerable<TestCaseData> CorpusSamples()
    {
        foreach (CorpusSettings.Corpus corpus in CorpusSettings.Read())
        {
            foreach (GoldenEntry entry in GoldenFile.Read(corpus.Golden))
            {
                yield return new TestCaseData(entry, corpus.Directory)
                    .SetName($"{Path.GetFileNameWithoutExtension(corpus.Golden)}_{entry.RelativePath}")
                    .SetCategory("Corpus");
            }
        }
    }

    /* The samples outside the repository. The test is skipped if the folder is not there. */
    [TestCaseSource(nameof(CorpusSamples))]
    public void TheCorpusSampleGivesTheFindingsOfMustang(GoldenEntry entry, string directory)
    {
        if (!Directory.Exists(directory))
        {
            Assert.Ignore($"The corpus folder {directory} is not on this computer.");
        }

        Compare(entry, directory);
    }

    private static void Compare(GoldenEntry entry, string directory)
    {
        string path = Path.Combine(directory, entry.RelativePath.Replace('/', Path.DirectorySeparatorChar));

        ValidationResult result = new InvoiceValidator().Validate(path);

        KnownDifferences.TryGetValue(entry.RelativePath, out var known);

        if (known.Skipped == Parts.All)
        {
            Assert.That(result.IsValid, Is.False, "The file is invalid in both programs.");
            Assert.Warn($"Known difference: {known.Reason}");
            return;
        }

        Assert.Multiple(() =>
        {
            if (!known.Skipped.HasFlag(Parts.Xml))
            {
                Assert.That(result.IsXmlValid ? "valid" : "invalid", Is.EqualTo(entry.XmlStatus), "Status of the XML part");
                Assert.That(GoldenFile.Keys(result.Xml?.Findings ?? Array.Empty<ValidationFinding>()),
                    Is.EquivalentTo(entry.XmlFindings), "Findings of the XML part");
            }

            if (!known.Skipped.HasFlag(Parts.Pdf))
            {
                Assert.That(GoldenFile.Keys(result.Pdf?.Findings ?? Array.Empty<ValidationFinding>()),
                    Is.EquivalentTo(entry.PdfFindings), "Findings of the PDF part");
            }

            if (!known.Skipped.HasFlag(Parts.File))
            {
                Assert.That(GoldenFile.Keys(result.FileFindings), Is.EquivalentTo(entry.FileFindings), "Findings of the file");
            }
        });
    }
}
