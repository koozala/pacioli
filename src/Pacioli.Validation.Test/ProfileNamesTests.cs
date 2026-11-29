namespace Pacioli.Validation.Tests;

/* The names of the profiles. The IDs come from the sample files of the tests. */
[TestFixture]
public class ProfileNamesTests
{
    [TestCase("urn:factur-x.eu:1p0:minimum", "Factur-X MINIMUM")]
    [TestCase("urn:factur-x.eu:1p0:basicwl", "Factur-X BASIC WL")]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "Factur-X BASIC")]
    [TestCase("urn:cen.eu:en16931:2017#compliant:factur-x.eu:1p0:en16931", "Factur-X EN 16931")]
    [TestCase("urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "Factur-X EXTENDED")]
    [TestCase("urn:cen.eu:en16931:2017:compliant:factur-x.eu:1p0:extended", "Factur-X EXTENDED")]
    [TestCase("urn:cen.eu:en16931:2017#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr", "Factur-X EXTENDED-CTC-FR")]
    [TestCase("urn:zugferd.de:2p0:minimum", "ZUGFeRD 2.0 MINIMUM")]
    [TestCase("urn:zugferd.de:2p0:basicwl", "ZUGFeRD 2.0 BASIC WL")]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic", "ZUGFeRD 2.0 BASIC")]
    [TestCase("urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended", "ZUGFeRD 2.0 EXTENDED")]
    [TestCase("urn:ferd:CrossIndustryDocument:invoice:1p0:comfort", "ZUGFeRD 1.0 COMFORT")]
    [TestCase("urn:ferd:CrossIndustryDocument:invoice:1p0:extended", "ZUGFeRD 1.0 EXTENDED")]
    [TestCase("urn:ferd:CrossIndustryDocument:invoice:1p0", "ZUGFeRD 1.0")]
    [TestCase("urn:order-x.eu:1p0:comfort", "Order-X COMFORT")]
    [TestCase("urn:cen.eu:en16931:2017", "EN 16931")]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", "XRechnung 3.0")]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3", "XRechnung 2.3")]
    [TestCase("urn:cen.eu:en16931:2017#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0", "XRechnung 3.0 Extension")]
    [TestCase("urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0", "Peppol BIS Billing 3.0")]
    [TestCase("  urn:factur-x.eu:1p0:minimum  ", "Factur-X MINIMUM")]
    public void TheIdGivesTheName(string id, string expected)
    {
        Assert.That(ProfileNames.DisplayName(id), Is.EqualTo(expected));
    }

    [TestCase("urn:example:unknown:profile")]
    [TestCase("")]
    public void AnUnknownIdComesBackWithoutAChange(string id)
    {
        Assert.That(ProfileNames.DisplayName(id), Is.EqualTo(id));
    }
}
