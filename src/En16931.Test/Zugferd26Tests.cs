using En16931.Model;
using En16931.Model.Extended;

namespace En16931.Test;

/*
 * The elements that ZUGFeRD 2.6 (Factur-X 1.10.0) adds to the EXTENDED profile, and the
 * parts that it makes optional.
 *
 * - Up to three gross and three net prices of a position. The applied price has no price
 *   type; the old (AAL) and the new price (AAK) have one (BT-X-617, BT-X-618).
 * - The effective net price (BT-X-623, BT-X-624).
 * - Amounts including VAT (GrandTotalAmount in each tax): BT-X-619 to BT-X-630.
 * - More than one preceding invoice of a position (BG-X-48), with its type (BT-X-332).
 * - ApplicableHeaderTradeDelivery and SpecifiedLineTradeSettlement are optional.
 *
 * The example X22 (central settlement) of ZUGFeRD 2.6 is the first one that gives the
 * reference of the invoice issuer (BT-X-204), the payer and the role of a party. These
 * elements were already in ZUGFeRD 2.5.
 */
[TestFixture]
public class Zugferd26Tests
{
    private const string Document = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rsm:CrossIndustryInvoice
            xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100"
            xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100"
            xmlns:qdt="urn:un:unece:uncefact:data:standard:QualifiedDataType:100"
            xmlns:udt="urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100">
          <rsm:ExchangedDocument>
            <ram:ID>R-26</ram:ID>
            <ram:TypeCode>380</ram:TypeCode>
          </rsm:ExchangedDocument>
          <rsm:SupplyChainTradeTransaction>
            <ram:IncludedSupplyChainTradeLineItem>
              <ram:AssociatedDocumentLineDocument><ram:LineID>1</ram:LineID></ram:AssociatedDocumentLineDocument>
              <ram:SpecifiedTradeProduct><ram:Name>Heizöl</ram:Name></ram:SpecifiedTradeProduct>
              <ram:SpecifiedLineTradeAgreement>
                <ram:GrossPriceProductTradePrice>
                  <ram:TypeCode>AAL</ram:TypeCode>
                  <ram:ChargeAmount>1.10</ram:ChargeAmount>
                </ram:GrossPriceProductTradePrice>
                <ram:GrossPriceProductTradePrice>
                  <ram:ChargeAmount>1.20</ram:ChargeAmount>
                  <ram:IncludedTradeTax>
                    <ram:TypeCode>VAT</ram:TypeCode>
                    <ram:GrandTotalAmount>1.43</ram:GrandTotalAmount>
                  </ram:IncludedTradeTax>
                </ram:GrossPriceProductTradePrice>
                <ram:NetPriceProductTradePrice>
                  <ram:TypeCode>AAL</ram:TypeCode>
                  <ram:ChargeAmount>1.00</ram:ChargeAmount>
                  <ram:BasisQuantity unitCode="LTR">1</ram:BasisQuantity>
                </ram:NetPriceProductTradePrice>
                <ram:NetPriceProductTradePrice>
                  <ram:TypeCode>AAK</ram:TypeCode>
                  <ram:ChargeAmount>1.10</ram:ChargeAmount>
                </ram:NetPriceProductTradePrice>
                <ram:NetPriceProductTradePrice>
                  <ram:ChargeAmount>0.10</ram:ChargeAmount>
                  <ram:BasisQuantity unitCode="LTR">1</ram:BasisQuantity>
                  <ram:IncludedTradeTax>
                    <ram:TypeCode>VAT</ram:TypeCode>
                    <ram:GrandTotalAmount>0.12</ram:GrandTotalAmount>
                  </ram:IncludedTradeTax>
                </ram:NetPriceProductTradePrice>
                <ram:EffectiveNetProductTradePrice>
                  <ram:ChargeAmount>0.09</ram:ChargeAmount>
                  <ram:BasisQuantity unitCode="LTR">1</ram:BasisQuantity>
                </ram:EffectiveNetProductTradePrice>
              </ram:SpecifiedLineTradeAgreement>
              <ram:SpecifiedLineTradeDelivery>
                <ram:BilledQuantity unitCode="LTR">1000</ram:BilledQuantity>
              </ram:SpecifiedLineTradeDelivery>
              <ram:SpecifiedLineTradeSettlement>
                <ram:ApplicableTradeTax>
                  <ram:TypeCode>VAT</ram:TypeCode>
                  <ram:CategoryCode>S</ram:CategoryCode>
                  <ram:RateApplicablePercent>19</ram:RateApplicablePercent>
                </ram:ApplicableTradeTax>
                <ram:SpecifiedTradeAllowanceCharge>
                  <ram:ChargeIndicator><udt:Indicator>false</udt:Indicator></ram:ChargeIndicator>
                  <ram:ActualAmount>10.00</ram:ActualAmount>
                  <ram:CategoryTradeTax>
                    <ram:TypeCode>VAT</ram:TypeCode>
                    <ram:CategoryCode>S</ram:CategoryCode>
                    <ram:RateApplicablePercent>19</ram:RateApplicablePercent>
                    <ram:GrandTotalAmount>11.90</ram:GrandTotalAmount>
                  </ram:CategoryTradeTax>
                </ram:SpecifiedTradeAllowanceCharge>
                <ram:InvoiceReferencedDocument>
                  <ram:IssuerAssignedID>AB-1</ram:IssuerAssignedID>
                  <ram:TypeCode>386</ram:TypeCode>
                  <ram:FormattedIssueDateTime><qdt:DateTimeString format="102">20261101</qdt:DateTimeString></ram:FormattedIssueDateTime>
                </ram:InvoiceReferencedDocument>
                <ram:InvoiceReferencedDocument>
                  <ram:IssuerAssignedID>AB-2</ram:IssuerAssignedID>
                </ram:InvoiceReferencedDocument>
                <ram:SpecifiedTradeSettlementLineMonetarySummation>
                  <ram:LineTotalAmount>90.00</ram:LineTotalAmount>
                </ram:SpecifiedTradeSettlementLineMonetarySummation>
              </ram:SpecifiedLineTradeSettlement>
            </ram:IncludedSupplyChainTradeLineItem>
            <ram:IncludedSupplyChainTradeLineItem>
              <ram:AssociatedDocumentLineDocument>
                <ram:LineID>2</ram:LineID>
                <ram:LineStatusReasonCode>GROUP</ram:LineStatusReasonCode>
              </ram:AssociatedDocumentLineDocument>
              <ram:SpecifiedTradeProduct><ram:Name>Gruppe ohne Abrechnung</ram:Name></ram:SpecifiedTradeProduct>
            </ram:IncludedSupplyChainTradeLineItem>
            <ram:ApplicableHeaderTradeAgreement>
              <ram:SellerTradeParty><ram:Name>Verkäufer</ram:Name></ram:SellerTradeParty>
              <ram:BuyerTradeParty><ram:Name>Käufer</ram:Name></ram:BuyerTradeParty>
            </ram:ApplicableHeaderTradeAgreement>
            <ram:ApplicableHeaderTradeSettlement>
              <ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>
              <ram:InvoiceIssuerReference>ZR-NR. 0123456</ram:InvoiceIssuerReference>
              <ram:InvoiceeTradeParty>
                <ram:Name>Zentralregulierer GmbH</ram:Name>
                <ram:RoleCode>BU</ram:RoleCode>
              </ram:InvoiceeTradeParty>
              <ram:PayerTradeParty>
                <ram:ID>987654321</ram:ID>
                <ram:Name>Zentralregulierer GmbH</ram:Name>
                <ram:RoleCode>PR</ram:RoleCode>
              </ram:PayerTradeParty>
              <ram:ApplicableTradeTax>
                <ram:CalculatedAmount>17.10</ram:CalculatedAmount>
                <ram:TypeCode>VAT</ram:TypeCode>
                <ram:BasisAmount>90.00</ram:BasisAmount>
                <ram:CategoryCode>S</ram:CategoryCode>
                <ram:RateApplicablePercent>19</ram:RateApplicablePercent>
                <ram:GrandTotalAmount>107.10</ram:GrandTotalAmount>
              </ram:ApplicableTradeTax>
              <ram:SpecifiedTradeAllowanceCharge>
                <ram:ChargeIndicator><udt:Indicator>true</udt:Indicator></ram:ChargeIndicator>
                <ram:ActualAmount>5.00</ram:ActualAmount>
                <ram:Reason>Fracht</ram:Reason>
                <ram:CategoryTradeTax>
                  <ram:TypeCode>VAT</ram:TypeCode>
                  <ram:CategoryCode>S</ram:CategoryCode>
                  <ram:RateApplicablePercent>19</ram:RateApplicablePercent>
                  <ram:GrandTotalAmount>5.95</ram:GrandTotalAmount>
                </ram:CategoryTradeTax>
              </ram:SpecifiedTradeAllowanceCharge>
              <ram:SpecifiedTradeSettlementHeaderMonetarySummation>
                <ram:LineTotalAmount>90.00</ram:LineTotalAmount>
                <ram:GrandTotalAmount>107.10</ram:GrandTotalAmount>
                <ram:DuePayableAmount>107.10</ram:DuePayableAmount>
              </ram:SpecifiedTradeSettlementHeaderMonetarySummation>
            </ram:ApplicableHeaderTradeSettlement>
          </rsm:SupplyChainTradeTransaction>
        </rsm:CrossIndustryInvoice>
        """;

    private static Invoice Invoice => InvoiceReader.ReadXml(Document);

    private static InvoiceLine FirstLine => Invoice.Lines[0];

    [Test]
    public void ThePriceWithoutPriceTypeIsTheAppliedPrice()
    {
        PriceDetails price = FirstLine.Price;

        Assert.Multiple(() =>
        {
            Assert.That(price.GrossPrice, Is.EqualTo(1.20m));
            Assert.That(price.NetPrice, Is.EqualTo(0.10m));
            Assert.That(price.BaseQuantity?.Value, Is.EqualTo(1m));
        });
    }

    [Test]
    public void ThePricesWithPriceTypeAreKeptInTheirOrder()
    {
        List<TypedPrice> prices = FirstLine.Price.Extensions!.TypedPrices;

        Assert.That(prices.Select(price => (price.IsGross, price.TypeCode, price.Amount)), Is.EqualTo(new[]
        {
            (true, "AAL", (decimal?)1.10m),
            (false, "AAL", (decimal?)1.00m),
            (false, "AAK", (decimal?)1.10m)
        }));
        Assert.That(prices[1].BaseQuantity?.UnitCode, Is.EqualTo("LTR"));
    }

    [Test]
    public void ReadsTheEffectivePriceAndThePricesIncludingVat()
    {
        PriceExtensions price = FirstLine.Price.Extensions!;

        Assert.Multiple(() =>
        {
            Assert.That(price.EffectiveNetPrice, Is.EqualTo(0.09m));
            Assert.That(price.EffectiveNetBaseQuantity?.Value, Is.EqualTo(1m));
            Assert.That(price.GrossPriceIncludingVat, Is.EqualTo(1.43m));
            Assert.That(price.NetPriceIncludingVat, Is.EqualTo(0.12m));
        });
    }

    [Test]
    public void ReadsTheAmountsIncludingVatOfAllowancesChargesAndTaxes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FirstLine.Allowances.Single().Extensions?.AmountIncludingVat, Is.EqualTo(11.90m));
            Assert.That(Invoice.Charges.Single().Extensions?.AmountIncludingVat, Is.EqualTo(5.95m));
            Assert.That(Invoice.VatBreakdown.Single().Detail?.GrandTotalAmount?.Value, Is.EqualTo(107.10m));
        });
    }

    [Test]
    public void ReadsEachPrecedingInvoiceOfThePosition()
    {
        List<PrecedingInvoiceReference> references = FirstLine.Extensions!.PrecedingInvoices;

        Assert.That(references.Select(reference => reference.InvoiceNumber), Is.EqualTo(new[] { "AB-1", "AB-2" }));
        Assert.That(references[0].Extensions?.TypeCode, Is.EqualTo("386"));
        Assert.That(references[0].IssueDate, Is.EqualTo(new DateOnly(2026, 11, 1)));
        Assert.That(references[1].Extensions, Is.Null);
    }

    [Test]
    public void ReadsThePayerTheRoleOfAPartyAndTheReferenceOfTheIssuer()
    {
        InvoiceExtensions extensions = Invoice.Extensions!;

        Assert.Multiple(() =>
        {
            Assert.That(extensions.InvoiceIssuerReference, Is.EqualTo("ZR-NR. 0123456"));
            Assert.That(extensions.Invoicee?.Extensions?.RoleCode, Is.EqualTo("BU"));
            Assert.That(extensions.Payer?.Name, Is.EqualTo("Zentralregulierer GmbH"));
            Assert.That(extensions.Payer?.Identifiers.Single().Value, Is.EqualTo("987654321"));
            Assert.That(extensions.Payer?.Extensions?.RoleCode, Is.EqualTo("PR"));
        });
    }

    [Test]
    public void AnInvoiceWithoutDeliveryAndALineWithoutSettlementCanBeRead()
    {
        InvoiceLine second = Invoice.Lines[1];

        Assert.Multiple(() =>
        {
            Assert.That(Invoice.Lines, Has.Count.EqualTo(2));
            Assert.That(second.NetAmount, Is.Null);
            Assert.That(second.Vat.CategoryCode, Is.Null);
            Assert.That(second.Item.Name, Is.EqualTo("Gruppe ohne Abrechnung"));
        });
    }
}
