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

    /*
     * The CEN rules 1.3.17 and the rules of ZUGFeRD 2.6 use the IDs BR-IG and BR-IP for
     * opposite categories. The text of the catalog follows the category in the message.
     */
    [TestCase("BR-IG-01", "[BR-IG-01]-An Invoice that contains an Invoice line (BG-25), a Document level allowance (BG-20) or a Document level charge (BG-21) where the VAT category code (BT-151, BT-95 or BT-102) is \"IGIC\" shall contain in the VAT breakdown (BG-23) at least one VAT category code (BT-118) equal with \"IGIC\".", "IGIC, L")]
    [TestCase("BR-IP-01", "[BR-IP-01]-An Invoice that contains an Invoice line (BG-25), a Document level allowance (BG-20) or a Document level charge (BG-21) where the VAT category code (BT-151, BT-95 or BT-102) is \"IGIC\" shall contain in the VAT breakdown (BG-23) at least one VAT category code (BT-118) equal with \"IGIC\".", "IGIC, L")]
    [TestCase("BR-IG-08", "[BR-IG-08]-For each different value of VAT category rate (BT-119) where the VAT category code (BT-118) is \"IPSI\", the VAT category taxable amount (BT-116) in a VAT breakdown (BG-23) shall equal the sum of Invoice line net amounts.", "IPSI, M")]
    public void ACanaryIslandsOrCeutaRuleGetsTheTextOfTheCategoryInTheMessage(string ruleId, string message, string expected)
    {
        RuleInfo? rule = Catalog.Find(ruleId, message);

        Assert.That(rule?.German, Does.Contain(expected));
        Assert.That(rule?.Area, Is.EqualTo(InvoiceArea.Tax));
    }

    [TestCase("[BR-IP-05]-In an Invoice line (BG-25) where the Invoiced item VAT category code (BT-151) is \"IGIC\" the invoiced item VAT rate (BT-152) shall be greater than 0 (zero).", "größer als null")]
    [TestCase("[BR-IG-05]-In an Invoice line (BG-25) where the Invoiced item VAT category code (BT-151) is \"IGIC\" the invoiced item VAT rate (BT-152) shall be 0 (zero) or greater than zero.", "nicht negativ")]
    public void TheRateOfACanaryIslandsLineFollowsTheMessage(string message, string expected)
    {
        Assert.That(Catalog.Find(message.Substring(1, 8), message)?.German, Does.Contain(expected));
    }

    [TestCase("FX-SCH-R-001520", "Element 'ram:BasisAmount' is marked as not used in the given context.", "„ram:BasisAmount“")]
    [TestCase("FX-SCH-R-001607", "Element variant 'ram:ID[@schemeID]' is marked as not used in the given context.", "„ram:ID[@schemeID]“")]
    [TestCase("FX-SCH-R-001608", "Attribute @schemeID' marked as not used in the given context.", "„schemeID“")]
    public void AnElementThatTheProfileDoesNotUseGetsAnExplanation(string ruleId, string message, string expected)
    {
        RuleInfo? rule = Catalog.Find(ruleId, message);

        Assert.That(rule?.German, Does.Contain(expected).And.Contain("bleibt die Rechnung gültig"));
        Assert.That(rule?.Link, Does.StartWith("https://www.ferd-net.de/"));
    }

    [TestCase("BR-FXEXT-13")]
    [TestCase("BR-FXEXT-14")]
    [TestCase("BR-FXEXT-27")]
    [TestCase("BR-FXEXT-CO-32")]
    [TestCase("BR-FXEXT-IG-01")]
    [TestCase("BR-FXEXT-IP-01")]
    public void ANewRuleOfZugferd26HasAText(string ruleId)
    {
        Assert.That(Catalog.Find(ruleId, null)?.German, Is.Not.Null.And.Not.Empty);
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
