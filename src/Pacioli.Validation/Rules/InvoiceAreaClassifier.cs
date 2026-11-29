using System.Text;
using System.Text.RegularExpressions;

namespace Pacioli.Validation.Rules;

/*
 * Gives the part of the invoice (InvoiceArea) that a finding is about. The class has
 * no connection to the user interface.
 *
 * Order of the sources, the first known part wins:
 *   1. The rule catalog: the entry of the rule, or the family of the rule (for
 *      example, all rules of the VAT categories go to Tax).
 *   2. The first BT-n or BG-n in the official message that has a part.
 *   3. The element names in the location (XPath) of the finding, from the root down.
 *   4. The first BT-n or BG-n in the explanation of the catalog.
 *   5. The numeric code of the finding (the arithmetic check goes to Totals).
 *   6. Other.
 *
 * The message comes before the location, because the message names the business
 * term of the rule. The location is often only the parent element, for example the
 * root element for "BT-10 is missing".
 */
public static class InvoiceAreaClassifier
{
    private static readonly Regex BusinessReference = new(@"\bB([TG])-(\d{1,3})(?![\d])", RegexOptions.CultureInvariant);

    /*
     * Element names that give a part at each depth of the path. The first matching
     * step from the root down wins, thus a node in an invoice line goes to Lines also
     * if its own name is in another part.
     */
    private static readonly Dictionary<string, InvoiceArea> ElementAreas = new(StringComparer.Ordinal)
    {
        /* CII */
        ["IncludedSupplyChainTradeLineItem"] = InvoiceArea.Lines,
        ["SellerTradeParty"] = InvoiceArea.Seller,
        ["SellerTaxRepresentativeTradeParty"] = InvoiceArea.Seller,
        ["BuyerTradeParty"] = InvoiceArea.Buyer,
        ["BuyerReference"] = InvoiceArea.Buyer,
        ["ApplicableHeaderTradeDelivery"] = InvoiceArea.Delivery,
        ["BillingSpecifiedPeriod"] = InvoiceArea.Delivery,
        ["SpecifiedTradeSettlementPaymentMeans"] = InvoiceArea.Payment,
        ["SpecifiedTradePaymentTerms"] = InvoiceArea.Payment,
        ["PayeeTradeParty"] = InvoiceArea.Payment,
        ["PaymentReference"] = InvoiceArea.Payment,
        ["CreditorReferenceID"] = InvoiceArea.Payment,
        ["SpecifiedTradeAllowanceCharge"] = InvoiceArea.AllowancesCharges,
        ["SpecifiedTradeSettlementHeaderMonetarySummation"] = InvoiceArea.Totals,
        ["ApplicableTradeTax"] = InvoiceArea.Tax,
        ["AdditionalReferencedDocument"] = InvoiceArea.Attachments,
        ["ExchangedDocument"] = InvoiceArea.General,
        ["ExchangedDocumentContext"] = InvoiceArea.General,
        ["InvoiceCurrencyCode"] = InvoiceArea.General,
        ["TaxCurrencyCode"] = InvoiceArea.General,
        ["InvoiceReferencedDocument"] = InvoiceArea.General,
        ["ContractReferencedDocument"] = InvoiceArea.General,
        ["BuyerOrderReferencedDocument"] = InvoiceArea.General,
        ["SellerOrderReferencedDocument"] = InvoiceArea.General,
        ["SpecifiedProcuringProject"] = InvoiceArea.General,

        /* UBL */
        ["InvoiceLine"] = InvoiceArea.Lines,
        ["CreditNoteLine"] = InvoiceArea.Lines,
        ["AccountingSupplierParty"] = InvoiceArea.Seller,
        ["TaxRepresentativeParty"] = InvoiceArea.Seller,
        ["AccountingCustomerParty"] = InvoiceArea.Buyer,
        ["Delivery"] = InvoiceArea.Delivery,
        ["InvoicePeriod"] = InvoiceArea.Delivery,
        ["PaymentMeans"] = InvoiceArea.Payment,
        ["PaymentTerms"] = InvoiceArea.Payment,
        ["PayeeParty"] = InvoiceArea.Payment,
        ["DueDate"] = InvoiceArea.Payment,
        ["AllowanceCharge"] = InvoiceArea.AllowancesCharges,
        ["LegalMonetaryTotal"] = InvoiceArea.Totals,
        ["TaxTotal"] = InvoiceArea.Tax,
        ["TaxPointDate"] = InvoiceArea.Tax,
        ["AdditionalDocumentReference"] = InvoiceArea.Attachments,
        ["DocumentCurrencyCode"] = InvoiceArea.General,
        ["OrderReference"] = InvoiceArea.General,
        ["ContractDocumentReference"] = InvoiceArea.General,
        ["BillingReference"] = InvoiceArea.General,
        ["ProjectReference"] = InvoiceArea.General
    };

    /*
     * Element names that give General only as a direct child of the root element. In
     * other places the same names have other meanings, for example "ID" of a party.
     */
    private static readonly HashSet<string> RootChildGeneral = new(StringComparer.Ordinal)
    {
        "ID", "IssueDate", "InvoiceTypeCode", "CreditNoteTypeCode", "Note", "CustomizationID",
        "ProfileID", "UBLVersionID", "AccountingCost", "DespatchDocumentReference",
        "ReceiptDocumentReference", "OriginatorDocumentReference"
    };

    public static InvoiceArea Classify(ValidationFinding finding) => Classify(finding, RuleCatalog.Default);

    public static InvoiceArea Classify(ValidationFinding finding, RuleCatalog catalog)
    {
        RuleInfo? rule = catalog.Find(finding);

        return rule?.Area
            ?? FromReferences(finding.Message)
            ?? FromLocation(finding.Location)
            ?? FromReferences(rule?.German)
            ?? FromSection(finding.Section)
            ?? InvoiceArea.Other;
    }

    /*
     * The part from the numeric code of a finding without a rule ID. The arithmetic
     * check compares the totals of the document with the sum of the lines.
     */
    private static InvoiceArea? FromSection(int section) =>
        section == SectionCodes.Arithmetic ? InvoiceArea.Totals : null;

    /* The part of the first BT-n or BG-n in the text that has a part. */
    public static InvoiceArea? FromReferences(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        foreach (Match match in BusinessReference.Matches(text))
        {
            int number = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            InvoiceArea? area = match.Groups[1].Value == "T" ? FromBusinessTerm(number) : FromBusinessGroup(number);
            if (area != null)
            {
                return area;
            }
        }

        return null;
    }

    /* The part of a business term BT-n of EN 16931. */
    public static InvoiceArea? FromBusinessTerm(int number) => number switch
    {
        >= 1 and <= 6 => InvoiceArea.General,
        7 or 8 => InvoiceArea.Tax,
        9 => InvoiceArea.Payment,
        10 => InvoiceArea.Buyer,
        >= 11 and <= 19 => InvoiceArea.General,
        20 => InvoiceArea.Payment,
        >= 21 and <= 26 => InvoiceArea.General,
        >= 27 and <= 43 => InvoiceArea.Seller,
        >= 44 and <= 58 => InvoiceArea.Buyer,
        >= 59 and <= 61 => InvoiceArea.Payment,
        >= 62 and <= 69 => InvoiceArea.Seller,
        >= 70 and <= 80 => InvoiceArea.Delivery,
        >= 81 and <= 91 => InvoiceArea.Payment,
        >= 92 and <= 105 => InvoiceArea.AllowancesCharges,
        >= 106 and <= 115 => InvoiceArea.Totals,
        >= 116 and <= 121 => InvoiceArea.Tax,
        >= 122 and <= 125 => InvoiceArea.Attachments,
        >= 126 and <= 161 => InvoiceArea.Lines,
        162 or 164 => InvoiceArea.Seller,
        163 => InvoiceArea.Buyer,
        165 => InvoiceArea.Delivery,
        _ => null
    };

    /* The part of a business group BG-n of EN 16931. */
    public static InvoiceArea? FromBusinessGroup(int number) => number switch
    {
        >= 1 and <= 3 => InvoiceArea.General,
        >= 4 and <= 6 => InvoiceArea.Seller,
        >= 7 and <= 9 => InvoiceArea.Buyer,
        10 => InvoiceArea.Payment,
        11 or 12 => InvoiceArea.Seller,
        >= 13 and <= 15 => InvoiceArea.Delivery,
        >= 16 and <= 19 => InvoiceArea.Payment,
        20 or 21 => InvoiceArea.AllowancesCharges,
        22 => InvoiceArea.Totals,
        23 => InvoiceArea.Tax,
        24 => InvoiceArea.Attachments,
        >= 25 and <= 32 => InvoiceArea.Lines,
        _ => null
    };

    /* The part from the element names of an XPath, from the root down. */
    public static InvoiceArea? FromLocation(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        List<string> names = ElementNames(location);

        /* names[0] is the root element. */
        for (int i = 1; i < names.Count; i++)
        {
            if (ElementAreas.TryGetValue(names[i], out InvoiceArea area))
            {
                return area;
            }

            if (i == 1 && RootChildGeneral.Contains(names[i]))
            {
                return InvoiceArea.General;
            }
        }

        return null;
    }

    /*
     * The local names of the steps of an XPath. The SVRL writes the steps as
     * "*:Name[namespace-uri()='...'][1]", "Q{ns}Name[1]", "prefix:Name[1]" or
     * "*[local-name()='Name' and namespace-uri()='...']". A namespace URI can contain
     * "/", thus the method does not split inside brackets, braces and strings.
     */
    internal static List<string> ElementNames(string location)
    {
        var names = new List<string>();
        var step = new StringBuilder();
        int brackets = 0;
        int braces = 0;
        char quote = '\0';

        void AddStep()
        {
            string? name = StepName(step.ToString());
            if (name != null)
            {
                names.Add(name);
            }
            step.Clear();
        }

        foreach (char c in location.Trim())
        {
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '\'' or '"')
            {
                quote = c;
            }
            else if (c == '[')
            {
                brackets++;
            }
            else if (c == ']')
            {
                brackets--;
            }
            else if (c == '{')
            {
                braces++;
            }
            else if (c == '}')
            {
                braces--;
            }
            else if (c == '/' && brackets == 0 && braces == 0)
            {
                AddStep();
                continue;
            }

            step.Append(c);
        }

        AddStep();
        return names;
    }

    private static readonly Regex LocalNamePredicate = new(@"local-name\(\)\s*=\s*['""]([^'""]+)['""]", RegexOptions.CultureInvariant);

    /* The local name of one step, or null for an empty step, an attribute or a kind test. */
    private static string? StepName(string step)
    {
        string text = step.Trim();
        if (text.Length == 0 || text.StartsWith('@') || text.EndsWith("()", StringComparison.Ordinal))
        {
            return null;
        }

        if (text.StartsWith("Q{", StringComparison.Ordinal))
        {
            int end = text.IndexOf('}');
            text = end < 0 ? text : text[(end + 1)..];
        }

        int bracket = text.IndexOf('[');
        string name = bracket < 0 ? text : text[..bracket];
        int colon = name.LastIndexOf(':');
        if (colon >= 0)
        {
            name = name[(colon + 1)..];
        }

        if (name == "*" && bracket >= 0)
        {
            Match local = LocalNamePredicate.Match(text, bracket);
            return local.Success ? local.Groups[1].Value : null;
        }

        return name.Length == 0 || name == "*" ? null : name;
    }
}
