using System.Text.RegularExpressions;

namespace Pacioli.Validation;

/*
 * Gives a name for the guideline ID (BT-24) of an invoice, for example "Factur-X BASIC"
 * for "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic". Most users do not
 * know the URNs, but they know the names of the profiles.
 *
 * The method reads the parts of the ID and does not use a fixed list, because the
 * documents also contain IDs with small differences (for example ":" in place of "#").
 * An ID that the method does not know comes back without a change.
 */
public static class ProfileNames
{
    private static readonly Regex XRechnungVersion = new(@"xrechnung_(\d+(?:\.\d+)*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /* The profile is the last part of the ID, after the last ":" or "#". */
    private static readonly Dictionary<string, string> Levels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["minimum"] = "MINIMUM",
        ["basicwl"] = "BASIC WL",
        ["basic"] = "BASIC",
        ["comfort"] = "COMFORT",
        ["en16931"] = "EN 16931",
        ["extended"] = "EXTENDED",
        ["extended-ctc-fr"] = "EXTENDED-CTC-FR"
    };

    private const string En16931 = "urn:cen.eu:en16931:2017";

    public static string DisplayName(string guidelineId)
    {
        string id = guidelineId.Trim();

        Match xRechnung = XRechnungVersion.Match(id);
        if (xRechnung.Success)
        {
            bool extension = id.Contains(":extension:", StringComparison.OrdinalIgnoreCase);
            return $"XRechnung {xRechnung.Groups[1].Value}" + (extension ? " Extension" : string.Empty);
        }

        if (id.Contains("peppol.eu:2017:poacc:billing:3.0", StringComparison.OrdinalIgnoreCase))
        {
            return "Peppol BIS Billing 3.0";
        }

        string? family = Family(id);

        if (family == null)
        {
            /* The ID of the profile EN 16931 of ZUGFeRD 2 and Factur-X, also of a plain EN 16931 invoice. */
            return string.Equals(id, En16931, StringComparison.OrdinalIgnoreCase) ? "EN 16931" : id;
        }

        string last = id[(id.LastIndexOfAny(new[] { ':', '#' }) + 1)..];

        return Levels.TryGetValue(last, out string? level) ? $"{family} {level}" : family;
    }

    private static string? Family(string id)
    {
        if (id.Contains("urn:ferd:", StringComparison.OrdinalIgnoreCase))
        {
            return "ZUGFeRD 1.0";
        }

        if (id.Contains("zugferd.de:2p0", StringComparison.OrdinalIgnoreCase))
        {
            return "ZUGFeRD 2.0";
        }

        if (id.Contains("order-x.eu", StringComparison.OrdinalIgnoreCase))
        {
            return "Order-X";
        }

        /* The French profile EXTENDED-CTC-FR is a profile of Factur-X. */
        if (id.Contains("factur-x.eu", StringComparison.OrdinalIgnoreCase)
            || id.Contains("cpro.gouv.fr", StringComparison.OrdinalIgnoreCase))
        {
            return "Factur-X";
        }

        return null;
    }
}
