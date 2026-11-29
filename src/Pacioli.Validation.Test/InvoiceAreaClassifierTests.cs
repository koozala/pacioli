using Pacioli.Validation.Rules;

namespace Pacioli.Validation.Tests;

/* Tests of the grouping of the findings by the part of the invoice. */
[TestFixture]
public class InvoiceAreaClassifierTests
{
    private const string CiiRoot = "/*:CrossIndustryInvoice[namespace-uri()='urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100'][1]";
    private const string Ram = "[namespace-uri()='urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100'][1]";

    private static ValidationFinding Finding(string ruleId, string message, string? location = null) =>
        new(Severity.Error, message) { RuleId = ruleId, Location = location };

    [TestCase("BR-DE-15", "[BR-DE-15] Das Element \"Buyer reference\" (BT-10) muss übermittelt werden.", InvoiceArea.Buyer)]
    [TestCase("BR-DE-2", "[BR-DE-2] Die Gruppe \"SELLER CONTACT\" (BG-6) muss übermittelt werden.", InvoiceArea.Seller)]
    [TestCase("BR-CO-10", "[BR-CO-10]-Sum of Invoice line net amount (BT-106) = Σ Invoice line net amount (BT-131).", InvoiceArea.Totals)]
    [TestCase("BR-S-02", "[BR-S-02]-An Invoice that contains an Invoice line (BG-25) ... Seller VAT Identifier (BT-31) ...", InvoiceArea.Tax)]
    [TestCase("BR-AE-10", "[BR-AE-10]-A VAT Breakdown (BG-23) ...", InvoiceArea.Tax)]
    [TestCase("BR-CO-25", "[BR-CO-25]-In case the Amount due for payment (BT-115) is positive, either the Payment due date (BT-9) or the Payment terms (BT-20) shall be present.", InvoiceArea.Payment)]
    public void TheCatalogOrTheMessageGivesThePart(string ruleId, string message, InvoiceArea expected)
    {
        Assert.That(InvoiceAreaClassifier.Classify(Finding(ruleId, message)), Is.EqualTo(expected));
    }

    [TestCase("X-1", "The value of BT-84 is wrong.", InvoiceArea.Payment)]
    [TestCase("X-1", "Group BG-20 has an error.", InvoiceArea.AllowancesCharges)]
    [TestCase("X-1", "Wrong attachment (BT-125-1).", InvoiceArea.Attachments)]
    [TestCase("X-1", "BT-DEX-002 and then BT-38.", InvoiceArea.Seller)]
    [TestCase("X-1", "Line BT-126 and total BT-106.", InvoiceArea.Lines)]
    public void TheFirstKnownReferenceInTheMessageWins(string ruleId, string message, InvoiceArea expected)
    {
        Assert.That(InvoiceAreaClassifier.Classify(Finding(ruleId, message), RuleCatalog.Default), Is.EqualTo(expected));
    }

    [Test]
    public void AnUnknownBusinessTermGivesNoPart()
    {
        Assert.That(InvoiceAreaClassifier.FromReferences("BT-999 and BG-99"), Is.Null);
        Assert.That(InvoiceAreaClassifier.FromBusinessTerm(0), Is.Null);
        Assert.That(InvoiceAreaClassifier.FromBusinessGroup(33), Is.Null);
    }

    [Test]
    public void TheLocationGivesThePartIfTheMessageHasNoReference()
    {
        string location = CiiRoot + "/*:SupplyChainTradeTransaction" + Ram + "/*:ApplicableHeaderTradeAgreement" + Ram + "/*:SellerTradeParty" + Ram;

        Assert.That(InvoiceAreaClassifier.Classify(Finding("CII-SR-999", "Something is wrong", location)), Is.EqualTo(InvoiceArea.Seller));
    }

    [Test]
    public void ANodeInAnInvoiceLineGoesToLines()
    {
        string location = CiiRoot + "/*:SupplyChainTradeTransaction" + Ram + "/*:IncludedSupplyChainTradeLineItem" + Ram
            + "/*:SpecifiedLineTradeSettlement" + Ram + "/*:ApplicableTradeTax" + Ram;

        Assert.That(InvoiceAreaClassifier.FromLocation(location), Is.EqualTo(InvoiceArea.Lines));
    }

    [TestCase("/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]/Q{urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2}PaymentMeans[1]", InvoiceArea.Payment)]
    [TestCase("/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]/Q{urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2}ID[1]", InvoiceArea.General)]
    [TestCase("/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]/Q{urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2}AccountingSupplierParty[1]/Q{urn:x}Party[1]/Q{urn:y}ID[1]", InvoiceArea.Seller)]
    [TestCase("/*[local-name()='Invoice' and namespace-uri()='urn:x']/*[local-name()='TaxTotal' and namespace-uri()='urn:y']", InvoiceArea.Tax)]
    [TestCase("/rsm:CrossIndustryInvoice[1]/rsm:SupplyChainTradeTransaction[1]/ram:ApplicableHeaderTradeSettlement[1]/ram:SpecifiedTradeSettlementHeaderMonetarySummation[1]/ram:DuePayableAmount[1]/@currencyID", InvoiceArea.Totals)]
    [TestCase("/rsm:CrossIndustryInvoice[1]/rsm:SupplyChainTradeTransaction[1]/ram:ApplicableHeaderTradeAgreement[1]/ram:AdditionalReferencedDocument[1]", InvoiceArea.Attachments)]
    [TestCase("/rsm:CrossIndustryInvoice[1]/rsm:ExchangedDocument[1]/ram:IssueDateTime[1]", InvoiceArea.General)]
    public void TheLocationFormsOfTheSvrlAreRead(string location, InvoiceArea expected)
    {
        Assert.That(InvoiceAreaClassifier.FromLocation(location), Is.EqualTo(expected));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("/rsm:CrossIndustryInvoice[1]")]
    [TestCase("/Q{urn:x}Invoice[1]/Q{urn:y}Signature[1]")]
    public void ALocationWithoutAKnownElementGivesNoPart(string? location)
    {
        Assert.That(InvoiceAreaClassifier.FromLocation(location), Is.Null);
    }

    [Test]
    public void ANamespaceWithASlashDoesNotSplitTheStep()
    {
        var names = InvoiceAreaClassifier.ElementNames("/Q{http://example.org/a/b}Invoice[1]/*:LegalMonetaryTotal[namespace-uri()='http://example.org/c'][1]");

        Assert.That(names, Is.EqualTo(new[] { "Invoice", "LegalMonetaryTotal" }));
    }

    [Test]
    public void AFindingWithoutAnyHintGoesToOther()
    {
        Assert.That(InvoiceAreaClassifier.Classify(Finding(string.Empty, "The file is not a PDF file.")), Is.EqualTo(InvoiceArea.Other));
    }

    [Test]
    public void TheArithmeticCheckGoesToTotals()
    {
        var finding = new ValidationFinding(Severity.Warning, "Arithmetical issue: Payable total in XML is 336.91, but calculated total is 336.90")
        {
            Section = SectionCodes.Arithmetic
        };

        Assert.That(InvoiceAreaClassifier.Classify(finding), Is.EqualTo(InvoiceArea.Totals));
    }

    [Test]
    public void TheExplanationOfTheCatalogIsALateSource()
    {
        /* PEPPOL-EN16931-R110 has no BT in the message; the explanation names BT-134 (Lines). */
        var finding = Finding("PEPPOL-EN16931-R110", "[PEPPOL-EN16931-R110]-Start date of line period MUST be within invoice period.");

        Assert.That(InvoiceAreaClassifier.Classify(finding), Is.EqualTo(InvoiceArea.Lines));
    }

    [Test]
    public void EachRuleOfTheCatalogGetsAPart()
    {
        /* Only a test of robustness: the classification must not throw for an entry. */
        Assert.Multiple(() =>
        {
            foreach (RuleInfo rule in RuleCatalog.Default.Rules)
            {
                Assert.That(() => InvoiceAreaClassifier.Classify(Finding(rule.RuleId, rule.German ?? string.Empty)), Throws.Nothing, rule.RuleId);
            }
        });
    }
}
