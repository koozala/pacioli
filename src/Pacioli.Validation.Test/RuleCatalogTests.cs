using System.Text;
using Pacioli.Validation.Rules;

namespace Pacioli.Validation.Tests;

/* Tests of the rule catalog (Rules/RuleCatalog.json). */
[TestFixture]
public class RuleCatalogTests
{
    private static RuleCatalog Catalog => RuleCatalog.Default;

    [Test]
    public void TheCatalogLoadsAndHasRules()
    {
        Assert.That(Catalog.Rules, Is.Not.Empty);
        Assert.That(Catalog.Families, Is.Not.Empty);
        Assert.That(Catalog.Patterns, Is.Not.Empty);
    }

    [Test]
    public void TheRuleIdsAreUnique()
    {
        var doubles = Catalog.Rules
            .GroupBy(rule => rule.RuleId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        Assert.That(doubles, Is.Empty);
    }

    [Test]
    public void EachRuleHasAGermanTextAndNoEmptyText()
    {
        Assert.Multiple(() =>
        {
            foreach (RuleInfo rule in Catalog.Rules)
            {
                Assert.That(rule.German, Is.Not.Null.And.Not.Empty.And.Not.WhiteSpace, rule.RuleId);
                Assert.That(rule.English, Is.Null.Or.Not.WhiteSpace, rule.RuleId);
            }
        });
    }

    [Test]
    public void EachLinkIsAnAbsoluteHttpsUrl()
    {
        var links = Catalog.Rules.Select(rule => rule.Link)
            .Concat(Catalog.Families.Select(family => family.Link))
            .Where(link => link != null);

        Assert.Multiple(() =>
        {
            foreach (string? link in links)
            {
                Assert.That(Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps, Is.True, link);
            }
        });
    }

    [Test]
    public void BrDe15ResolvesWithTextPartAndLink()
    {
        RuleInfo? rule = Catalog.Find("BR-DE-15", "[BR-DE-15] Das Element \"Buyer reference\" (BT-10) muss übermittelt werden.");

        Assert.That(rule, Is.Not.Null);
        Assert.That(rule!.German, Does.Contain("Leitweg-ID"));
        Assert.That(rule.English, Is.Not.Null.And.Not.Empty);
        Assert.That(rule.Area, Is.EqualTo(InvoiceArea.Buyer));
        Assert.That(rule.Link, Does.StartWith("https://xeinkauf.de/"));
        Assert.That(rule.Explanation(english: false), Is.EqualTo(rule.German));
        Assert.That(rule.Explanation(english: true), Is.EqualTo(rule.English));
    }

    [Test]
    public void TheSearchIgnoresTheCaseOfTheRuleId()
    {
        Assert.That(Catalog.Find("br-de-15", null)?.German, Is.Not.Null);
    }

    [Test]
    public void AnEn16931RuleWithoutEnglishTextGivesNoEnglishExplanation()
    {
        RuleInfo? rule = Catalog.Find("BR-CO-10", "[BR-CO-10]-Sum of Invoice line net amount (BT-106) = Σ Invoice line net amount (BT-131).");

        Assert.That(rule?.German, Is.Not.Null);
        Assert.That(rule!.Explanation(english: true), Is.Null);
        Assert.That(rule.Link, Is.EqualTo("https://github.com/ConnectingEurope/eInvoicing-EN16931"));
    }

    [Test]
    public void APeppolRuleLinksToItsOwnPage()
    {
        RuleInfo? rule = Catalog.Find("PEPPOL-EN16931-R043-2", "[PEPPOL-EN16931-R043]-Allowance/charge ChargeIndicator value MUST equal 'true' or 'false'");

        Assert.That(rule?.Link, Is.EqualTo("https://docs.peppol.eu/poacc/billing/3.0/rules/ubl-peppol/PEPPOL-EN16931-R043/"));
    }

    [TestCase("CII-SR-123", "[CII-SR-123] - BasisAmount should not be present", "„BasisAmount“")]
    [TestCase("CII-DT-031", "[CII-DT-031] - currencyID should not be present", "„currencyID“")]
    [TestCase("UBL-DT-08", "[UBL-DT-08]-Scheme name attribute should not be present", "„Scheme name attribute“")]
    [TestCase("CII-SR-003", "[CII-SR-003] - BusinessProcessSpecifiedDocumentContextParameter should exist maximum once", "mehrfach")]
    [TestCase("CII-SR-009", "[CII-SR-009] - GuidelineSpecifiedDocumentContextParameter must exist exactly once", "genau einmal")]
    [TestCase("UBL-CR-001", "[UBL-CR-001]-A UBL invoice should not include extensions", "„extensions“")]
    public void ASyntaxRuleGetsTheTextOfItsPattern(string ruleId, string message, string expected)
    {
        Assert.That(Catalog.Find(ruleId, message)?.German, Does.Contain(expected));
    }

    [TestCase("UBL-CR-002", "[UBL-CR-002]-A UBL invoice should not include the UBLVersionID or it should be 2.1")]
    [TestCase("CII-SR-470", "[CII-SR-470] - Either the IBAN or a Proprietary ID (BT-84) shall be used.")]
    public void ASyntaxRuleWithAnotherFormOfMessageGetsNoText(string ruleId, string message)
    {
        RuleInfo? rule = Catalog.Find(ruleId, message);

        /* The family is known, thus the link is there, but the catalog does not guess a text. */
        Assert.That(rule?.German, Is.Null);
        Assert.That(rule?.Link, Is.Not.Null);
    }

    [Test]
    public void AnUnknownRuleGivesNothing()
    {
        Assert.That(Catalog.Find("FX-SCH-A-000571", "Value of '@schemeID' is not allowed."), Is.Null);
        Assert.That(Catalog.Find(string.Empty, "A message"), Is.Null);
    }

    [TestCase("[BR-DE-15] Das Element fehlt.", "Das Element fehlt.")]
    [TestCase("[BR-01]-An Invoice shall have ...", "An Invoice shall have ...")]
    [TestCase("[CII-SR-001] - SpecifiedTransactionID should not be present", "SpecifiedTransactionID should not be present")]
    [TestCase("No rule ID here", "No rule ID here")]
    public void MessageWithoutRuleIdRemovesThePrefix(string message, string expected)
    {
        Assert.That(RuleCatalog.MessageWithoutRuleId(message), Is.EqualTo(expected));
    }

    [Test]
    public void AnUnknownPartIsAnErrorOfTheData()
    {
        const string json = """{ "rules": [ { "id": "X-1", "de": "Text", "part": "Nowhere" } ] }""";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        Assert.That(() => RuleCatalog.Load(stream), Throws.InstanceOf<InvalidDataException>());
    }
}
