using Pacioli.Language.Resources;
using Pacioli.Validation;
using Pacioli.Validation.Rules;
using System.Globalization;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * One finding as the validation panel and the text report show it: the finding, the
     * part of the file (PDF or XML), the part of the invoice, and the explanation and the
     * link from the rule catalog.
     *
     * Explanation is in the language of the user interface. It is null if the catalog
     * has no text for the rule in that language; then only the official message shows.
     */
    internal sealed record FindingEntry(
        ValidationFinding Finding,
        string Part,
        InvoiceArea Area,
        string? Explanation,
        string? Link,
        string? LinkName)
    {
        public string AreaText => AreaName(Area);

        /*
         * The entries of a result, the most serious first; inside a severity, the order of
         * the check.
         */
        public static List<FindingEntry> Create(ValidationResult result)
        {
            RuleCatalog catalog = RuleCatalog.Default;
            bool english = IsEnglishUserInterface;

            return ValidationPanel.Findings(result)
                .Select(entry =>
                {
                    RuleInfo? rule = catalog.Find(entry.Finding);
                    return new FindingEntry(
                        entry.Finding,
                        entry.Part,
                        InvoiceAreaClassifier.Classify(entry.Finding, catalog),
                        rule?.Explanation(english),
                        rule?.Link,
                        rule?.FamilyName);
                })
                .ToList();
        }

        /*
         * True if the user interface is English. The default resources are German, and a
         * language without own resources (for example French) shows the German texts,
         * thus only English gets the English explanations.
         */
        public static bool IsEnglishUserInterface =>
            (Resources.Culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName == "en";

        /* True if the rule ID, the message, the explanation or the part contains the text. */
        public bool Matches(string text) =>
            text.Length == 0
            || Finding.RuleId.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            || Finding.Message.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            || (Explanation?.Contains(text, StringComparison.CurrentCultureIgnoreCase) ?? false)
            || AreaText.Contains(text, StringComparison.CurrentCultureIgnoreCase);

        public static string AreaName(InvoiceArea area) => area switch
        {
            InvoiceArea.General => Resources.validationAreaGeneral,
            InvoiceArea.Seller => Resources.validationAreaSeller,
            InvoiceArea.Buyer => Resources.validationAreaBuyer,
            InvoiceArea.Delivery => Resources.validationAreaDelivery,
            InvoiceArea.Payment => Resources.validationAreaPayment,
            InvoiceArea.AllowancesCharges => Resources.validationAreaAllowancesCharges,
            InvoiceArea.Totals => Resources.validationAreaTotals,
            InvoiceArea.Tax => Resources.validationAreaTax,
            InvoiceArea.Lines => Resources.validationAreaLines,
            InvoiceArea.Attachments => Resources.validationAreaAttachments,
            _ => Resources.validationAreaOther
        };
    }
}
