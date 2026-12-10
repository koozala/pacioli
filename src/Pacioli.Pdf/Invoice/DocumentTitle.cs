using Pacioli.Language.Resources;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace Pacioli.Pdf.Invoice
{
    /*
     * The title of a document (ExchangedDocument/Name, for example "RECHNUNG") and the
     * type of the document (for example 380, "Invoice"). The heading of the PDF is the
     * type in the language of Pacioli. A title that only repeats the type is left out,
     * thus the word stands only once, in the selected language.
     *
     * Case, spaces and signs do not count: "RECHNUNGS-KORREKTUR" is "Rechnungskorrektur".
     */
    public static class DocumentTitle
    {
        /* The titles that only say "invoice". */
        private static readonly HashSet<string> GenericTitles =
            new(StringComparer.Ordinal) { "RECHNUNG", "INVOICE", "FACTURE" };

        private static readonly string[] Languages = { "de", "en" };

        /* True if the title is a generic word for "invoice", or the German or English name of the type. */
        public static bool RepeatsTheType(string title, string? typeCode)
        {
            string normalized = Normalize(title);
            if (GenericTitles.Contains(normalized))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(typeCode))
            {
                return false;
            }

            string key = TypeCodeMapping.ResourcePrefix + typeCode.Trim();
            return Languages
                .Select(language => Resources.ResourceManager.GetString(key, CultureInfo.GetCultureInfo(language)))
                .Any(name => name != null && Normalize(name) == normalized);
        }

        /*
         * True if the title is a generic word for "invoice", or the German or English name
         * of any type. For a check that does not know the type code, for example a test.
         */
        public static bool RepeatsAnyType(string title)
        {
            string normalized = Normalize(title);
            return GenericTitles.Contains(normalized) || AllTypeNames.Value.Contains(normalized);
        }

        private static readonly Lazy<HashSet<string>> AllTypeNames = new(() =>
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (string language in Languages)
            {
                ResourceSet? set = Resources.ResourceManager.GetResourceSet(
                    CultureInfo.GetCultureInfo(language), createIfNotExists: true, tryParents: true);
                foreach (DictionaryEntry entry in set?.Cast<DictionaryEntry>() ?? Enumerable.Empty<DictionaryEntry>())
                {
                    if (entry.Key is string key && key.StartsWith(TypeCodeMapping.ResourcePrefix, StringComparison.Ordinal)
                        && key.Length > TypeCodeMapping.ResourcePrefix.Length
                        && char.IsDigit(key[TypeCodeMapping.ResourcePrefix.Length])
                        && entry.Value is string name)
                    {
                        names.Add(Normalize(name));
                    }
                }
            }

            return names;
        });

        private static string Normalize(string text) =>
            new string(text.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
    }
}
