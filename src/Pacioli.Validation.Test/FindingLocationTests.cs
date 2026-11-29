using System.Xml;

namespace Pacioli.Validation.Tests;

/*
 * Tests of FindingLocation. The locations come from the reports of the validator for
 * the samples (pacioli-cmd -report). The stylesheets write three forms: "*:name" with
 * namespace-uri(), "Q{namespace}name", and "prefix:name".
 */
[TestFixture]
public class FindingLocationTests
{
    private const string Cii = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private const string UblInvoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    private static XmlDocument Load(string sample)
    {
        var document = new XmlDocument();
        document.Load(Path.Combine(AppContext.BaseDirectory, "Samples", "Mustang", sample));
        return document;
    }

    /* The text of the child element with this local name, to identify the node. */
    private static string? ChildText(XmlNode? node, string localName)
    {
        return node?.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.LocalName == localName)?.InnerText;
    }

    [Test]
    public void APathWithStarPrefixAndNamespaceUriFindsTheNthElement()
    {
        /* BR-FXEXT-08 in invalidSubInvoiceLineHierarchy.xml. */
        string location = $"/*:CrossIndustryInvoice[namespace-uri()='{Cii}'][1]"
            + $"/*:SupplyChainTradeTransaction[namespace-uri()='{Cii}'][1]"
            + $"/*:IncludedSupplyChainTradeLineItem[namespace-uri()='{Ram}'][2]";

        XmlNode? node = FindingLocation.Resolve(Load("invalidSubInvoiceLineHierarchy.xml"), location);

        Assert.That(node, Is.InstanceOf<XmlElement>());
        Assert.That(node!.LocalName, Is.EqualTo("IncludedSupplyChainTradeLineItem"));
        Assert.That(ChildText(node, "AssociatedDocumentLineDocument")?.Trim(), Does.StartWith("0102"));
    }

    [Test]
    public void APathToALeafElementFindsTheLeaf()
    {
        /* A finding of XMLinvalidV2PDF.pdf; the same path exists in 01.01a-INVOICE_uncefact.xml. */
        string location = $"/*:CrossIndustryInvoice[namespace-uri()='{Cii}'][1]"
            + $"/*:ExchangedDocumentContext[namespace-uri()='{Cii}'][1]"
            + $"/*:GuidelineSpecifiedDocumentContextParameter[namespace-uri()='{Ram}'][1]"
            + $"/*:ID[namespace-uri()='{Ram}'][1]";

        XmlNode? node = FindingLocation.Resolve(Load("01.01a-INVOICE_uncefact.xml"), location);

        Assert.That(node?.InnerText, Does.StartWith("urn:cen.eu:en16931:2017"));
    }

    [Test]
    public void APathWithQNamesFindsTheElement()
    {
        /* The XRechnung stylesheets of KoSIT write Q{namespace}name. */
        string location = $"/Q{{{Cii}}}CrossIndustryInvoice[1]/Q{{{Cii}}}SupplyChainTradeTransaction[1]"
            + $"/Q{{{Ram}}}ApplicableHeaderTradeAgreement[1]/Q{{{Ram}}}BuyerTradeParty[1]";

        XmlNode? node = FindingLocation.Resolve(Load("01.01a-INVOICE_uncefact.xml"), location);

        Assert.That(node?.LocalName, Is.EqualTo("BuyerTradeParty"));
        Assert.That(ChildText(node, "Name"), Is.EqualTo("[Buyer name]"));
    }

    [Test]
    public void APathWithPrefixesFindsTheElement()
    {
        XmlNode? node = FindingLocation.Resolve(
            Load("01.01a-INVOICE_uncefact.xml"),
            "/rsm:CrossIndustryInvoice[1]/rsm:SupplyChainTradeTransaction[1]/ram:ApplicableHeaderTradeAgreement[1]/ram:BuyerTradeParty[1]/ram:Name[1]");

        Assert.That(node?.InnerText, Is.EqualTo("[Buyer name]"));
    }

    [Test]
    public void AUblPathFindsTheElement()
    {
        /* A finding of a UBL invoice of the corpus; the same path exists in 01.01a-INVOICE_ubl.xml. */
        string location = $"/*:Invoice[namespace-uri()='{UblInvoice}'][1]"
            + $"/*:AccountingCustomerParty[namespace-uri()='{Cac}'][1]"
            + $"/*:Party[namespace-uri()='{Cac}'][1]"
            + $"/*:PostalAddress[namespace-uri()='{Cac}'][1]";

        XmlNode? node = FindingLocation.Resolve(Load("01.01a-INVOICE_ubl.xml"), location);

        Assert.That(ChildText(node, "StreetName"), Is.EqualTo("[Buyer address line 1]"));
    }

    [Test]
    public void ThePathOfTheRootGivesTheRootElement()
    {
        XmlDocument document = Load("01.01a-INVOICE_uncefact.xml");

        Assert.That(FindingLocation.Resolve(document, "/"), Is.SameAs(document.DocumentElement));
        Assert.That(FindingLocation.Resolve(document, $"/Q{{{Cii}}}CrossIndustryInvoice[1]"), Is.SameAs(document.DocumentElement));
    }

    [Test]
    public void AnAttributeStepGivesTheAttribute()
    {
        var document = new XmlDocument();
        document.LoadXml($"<Invoice xmlns='{UblInvoice}' xmlns:cbc='{Cbc}'><cbc:PayableAmount currencyID='EUR'>10</cbc:PayableAmount></Invoice>");

        XmlNode? node = FindingLocation.Resolve(document, $"/*:Invoice[namespace-uri()='{UblInvoice}'][1]/*:PayableAmount[namespace-uri()='{Cbc}'][1]/@currencyID");

        Assert.That(node, Is.InstanceOf<XmlAttribute>());
        Assert.That(node!.Value, Is.EqualTo("EUR"));
    }

    [Test]
    public void LocalNameAndNamespaceUriPredicatesFindTheElement()
    {
        /* The form of the older XSLT 1.0 Schematron skeleton. */
        string location = $"/*[local-name()='CrossIndustryInvoice' and namespace-uri()='{Cii}']"
            + $"/*[local-name()='SupplyChainTradeTransaction' and namespace-uri()='{Cii}']";

        XmlNode? node = FindingLocation.Resolve(Load("01.01a-INVOICE_uncefact.xml"), location);

        Assert.That(node?.LocalName, Is.EqualTo("SupplyChainTradeTransaction"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("relative/path")]
    [TestCase("//ram:BuyerTradeParty")]
    [TestCase("/rsm:CrossIndustryInvoice[1]/rsm:SupplyChainTradeTransaction[7]")]
    [TestCase("/rsm:CrossIndustryInvoice[1]/rsm:Missing[1]")]
    [TestCase("/*:CrossIndustryInvoice[namespace-uri()='urn:wrong'][1]")]
    [TestCase("/rsm:CrossIndustryInvoice[1")]
    [TestCase("/Q{urn:no-end")]
    public void AnEmptyOrUnknownLocationGivesNull(string? location)
    {
        Assert.That(FindingLocation.Resolve(Load("01.01a-INVOICE_uncefact.xml"), location), Is.Null);
    }
}
