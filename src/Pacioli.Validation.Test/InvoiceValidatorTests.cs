using System.Text;
using System.Xml.Linq;
using Pacioli.Validation.Report;
using Pacioli.Validation.Xml;

namespace Pacioli.Validation.Tests;

/* Tests of single rules of the validation. MustangComparisonTests compares all findings. */
[TestFixture]
public class InvoiceValidatorTests
{
    private static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", "Mustang", name);

    [TestCase("urn:cen.eu:en16931:2017", "urn:cen.eu:en16931:2017", true)]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "urn:cen.eu:en16931:2017", true)]
    [TestCase("urn:cen.eu:en16931:2017extra", "urn:cen.eu:en16931:2017", false)]
    [TestCase(null, "urn:cen.eu:en16931:2017", false)]
    public void AProfileMatchesItselfAndAnExtensionAfterTheHashSign(string? profile, string permitted, bool expected)
    {
        Assert.That(XmlInvoiceValidator.MatchesUri(profile, permitted), Is.EqualTo(expected));
    }

    [Test]
    public void AnXRechnungInCiiGetsTheCenRulesAndTheXRechnungRules()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("validXRV30.xml"));

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Xml!.Profile, Does.EndWith("xrechnung_3.0"));
        Assert.That(result.Xml.AppliedStylesheets, Is.EqualTo(new[]
        {
            "en16931schematron/EN16931-CII-validation.xslt",
            "XR_30/XRechnung-CII-validation.xsl"
        }));
    }

    [Test]
    public void AnEn16931InvoiceGetsTheXRechnungRulesAsNotices()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("validV2.xml"));

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Xml!.AppliedStylesheets, Is.EqualTo(new[]
        {
            "ZF_260/FACTUR-X_EN16931.xslt",
            "en16931schematron/EN16931-CII-validation.xslt",
            "XR_30/XRechnung-CII-validation.xsl"
        }));

        var xRechnungFindings = result.Xml.Findings.Where(f => f.Section == SectionCodes.XRechnungSchematron).ToList();
        Assert.That(xRechnungFindings, Is.Not.Empty);
        Assert.That(xRechnungFindings.Select(f => f.Severity), Is.All.EqualTo(Severity.Notice));
    }

    [Test]
    public void DisableNoticesLeavesOutTheXRechnungRulesOfAnEn16931Invoice()
    {
        ValidationResult result = new InvoiceValidator(new InvoiceValidatorOptions { DisableNotices = true })
            .Validate(Sample("validV2.xml"));

        Assert.That(result.Xml!.AppliedStylesheets, Does.Not.Contain("XR_30/XRechnung-CII-validation.xsl"));
        Assert.That(result.Xml.Findings.Where(f => f.Severity == Severity.Notice), Is.Empty);
    }

    /*
     * ZUGFeRD 2.6 reports each element that the profile does not use, with the flag
     * "warning". The invoice is valid all the same; Pacioli gives notices.
     */
    [Test]
    public void AnElementThatTheProfileDoesNotUseGivesANotice()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("validV2.xml"));

        var unused = result.Xml!.Findings.Where(f => f.RuleId?.StartsWith("FX-SCH-R-", StringComparison.Ordinal) == true).ToList();
        Assert.That(unused, Is.Not.Empty);
        Assert.That(unused.Select(f => f.Severity), Is.All.EqualTo(Severity.Notice));
        Assert.That(unused.Select(f => Rules.RuleCatalog.Default.Find(f)?.German), Is.All.Not.Null);
    }

    [Test]
    public void DisableNoticesLeavesOutTheElementsThatTheProfileDoesNotUse()
    {
        ValidationResult result = new InvoiceValidator(new InvoiceValidatorOptions { DisableNotices = true })
            .Validate(Sample("validV2.xml"));

        Assert.That(result.Xml!.Findings.Where(f => f.RuleId?.StartsWith("FX-SCH-R-", StringComparison.Ordinal) == true), Is.Empty);
    }

    [Test]
    public void AUblInvoiceGetsTheUblXsdAndTheCenRules()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("xrechnung-ubl.xml"));

        Assert.That(result.Xml!.Format, Is.EqualTo("UBL"));
        Assert.That(result.Xml.AppliedStylesheets, Is.EqualTo(new[] { "en16931schematron/EN16931-UBL-validation.xslt" }));
    }

    [Test]
    public void AZugferd1InvoiceGetsTheZugferd1Rules()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("validV1.xml"));

        Assert.That(result.Xml!.Generation, Is.EqualTo("1"));
        Assert.That(result.Xml.AppliedStylesheets, Is.EqualTo(new[] { "ZUGFeRD_1p0.xslt" }));
        Assert.That(result.IsXmlValid, Is.True);
    }

    [Test]
    public void AWrongTotalGivesAWarningButTheInvoiceStaysValid()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("invalidArithmetics.xml"));

        Assert.That(result.IsXmlValid, Is.True);
        Assert.That(result.Xml!.Findings.Any(f => f.Section == SectionCodes.Arithmetic
                                                  && f.Severity == Severity.Warning
                                                  && f.Message.StartsWith("Arithmetical issue")), Is.True);
    }

    [Test]
    public void FailOnWarningsMakesAnInvoiceWithAWarningInvalid()
    {
        ValidationResult result = new InvoiceValidator(new InvoiceValidatorOptions { FailOnWarnings = true })
            .Validate(Sample("invalidArithmetics.xml"));

        Assert.That(result.IsXmlValid, Is.False);
    }

    [Test]
    public void DisableArithmeticCheckLeavesOutTheWarning()
    {
        ValidationResult result = new InvoiceValidator(new InvoiceValidatorOptions { DisableArithmeticCheck = true })
            .Validate(Sample("invalidArithmetics.xml"));

        Assert.That(result.Xml!.Findings.Where(f => f.Section == SectionCodes.Arithmetic), Is.Empty);
    }

    [Test]
    public void AGroupLineWithAWrongTotalGivesAWarning()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("invalidSubInvoiceLineHierarchy.xml"));

        Assert.That(result.Xml!.Findings.Any(f => f.Message.StartsWith("Sub invoice line hierarchy mismatch")), Is.True);
    }

    [Test]
    public void AByteOrderMarkDoesNotChangeTheResult()
    {
        byte[] content = File.ReadAllBytes(Sample("validXRV30.xml"));
        byte[] withMark = Encoding.UTF8.GetPreamble().Concat(content).ToArray();

        ValidationResult plain = new InvoiceValidator().Validate(content, "plain.xml");
        ValidationResult marked = new InvoiceValidator().Validate(withMark, "marked.xml");

        Assert.That(GoldenFile.Keys(marked.AllFindings), Is.EquivalentTo(GoldenFile.Keys(plain.AllFindings)));
        Assert.That(marked.IsValid, Is.EqualTo(plain.IsValid));
    }

    [Test]
    public void AFileThatDoesNotExistGivesAFatalError()
    {
        ValidationResult result = new InvoiceValidator().Validate(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml"));

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FileFindings.Single().Section, Is.EqualTo(SectionCodes.FileNotFound));
    }

    [Test]
    public void AVerySmallFileGivesAFatalError()
    {
        ValidationResult result = new InvoiceValidator().Validate(Encoding.UTF8.GetBytes("<a/>"), "small.xml");

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FileFindings.Single().Section, Is.EqualTo(SectionCodes.FileSize));
    }

    [Test]
    public void AFileThatIsNeitherPdfNorXmlGivesAnException()
    {
        byte[] content = Encoding.UTF8.GetBytes(new string('x', 100));

        ValidationResult result = new InvoiceValidator().Validate(content, "text.txt");

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FileFindings.Single().Section, Is.EqualTo(SectionCodes.NeitherPdfNorXml));
    }

    [Test]
    public void AnUnknownRootElementGivesAFatalError()
    {
        byte[] content = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><Something xmlns=\"urn:example\"><a>1</a></Something>");

        ValidationResult result = new InvoiceValidator().Validate(content, "something.xml");

        Assert.That(result.IsXmlValid, Is.False);
        Assert.That(result.Xml!.Findings.Single().Section, Is.EqualTo(SectionCodes.UnsupportedRootElement));
    }

    [Test]
    public void AnXRechnungPdfGivesThePdfAIdentificationAndTheAttachment()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("validXRechnung.pdf"));

        Assert.That(result.IsPdf, Is.True);
        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Pdf!.PdfAClaim, Does.StartWith("3"));
        Assert.That(result.Pdf.InvoiceAttachmentName, Is.Not.Null);
    }

    [Test]
    public void TheReportHasTheFormOfTheMustangReport()
    {
        ValidationResult result = new InvoiceValidator().Validate(Sample("invalidXRV30.xml"));

        XElement report = XDocument.Parse(XmlReportWriter.Write(result)).Root!;

        Assert.That(report.Name.LocalName, Is.EqualTo("validation"));
        Assert.That(report.Element("xml")!.Element("summary")!.Attribute("status")!.Value, Is.EqualTo("invalid"));
        Assert.That(report.Element("summary")!.Attribute("status")!.Value, Is.EqualTo("invalid"));

        XElement error = report.Element("xml")!.Element("messages")!.Elements("error").First(e => e.Value.Contains("[ID BR-CO-16]"));
        Assert.That(error.Attribute("type")!.Value, Is.EqualTo("24"));
        Assert.That(error.Value, Does.EndWith("from /xslt/en16931schematron/EN16931-CII-validation.xslt)"));
    }

    [Test]
    public void ParallelValidationsGiveTheSameResultsAsOneAfterTheOther()
    {
        string[] files = { "validXRV30.xml", "invalidXRV30.xml", "validV2.xml", "xrechnung-ubl.xml", "validV1.xml", "invalidV2.xml" };

        var sequential = files.Select(file => GoldenFile.Keys(new InvoiceValidator().Validate(Sample(file)).AllFindings)).ToList();

        var parallel = new SortedSet<string>[files.Length];
        Parallel.For(0, files.Length * 3, index =>
        {
            int file = index % files.Length;
            parallel[file] = GoldenFile.Keys(new InvoiceValidator().Validate(Sample(files[file])).AllFindings);
        });

        for (int i = 0; i < files.Length; i++)
        {
            Assert.That(parallel[i], Is.EquivalentTo(sequential[i]), files[i]);
        }
    }
}
