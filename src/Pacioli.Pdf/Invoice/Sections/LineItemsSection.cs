using En16931.Model;
using En16931.Model.Extended;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using Pacioli.Language.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeLists = En16931.Codes.CodeLists;

namespace Pacioli.Pdf.Invoice.Sections
{
    /*
     * The table of the positions (BG-25).
     *
     * The table has eight columns: the position number, the description, the tax, the
     * quantity, the net unit price, the gross unit price, the price basis, and the total
     * of the position. The column with the description holds all other data of the
     * position.
     */
    internal sealed class LineItemsSection : IInvoiceSection
    {
        public string Name => "Line items";

        public void Write(Document doc, InvoiceContext context)
        {
            /*
             * The description gets the most room; the numbers need little. The description
             * must hold a long number without a break, for example a metering point ID of
             * 33 digits.
             */
            Table tab = new Table(UnitValue.CreatePercentArray(new float[] { 7, 38, 8, 9, 9, 9, 8, 12 }))
                .SetWidth(context.FullWidth);
            tab.AddHeaderCell(new ItemCell($"{Resources.pos}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.description}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.tax}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.amount}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.netUnitPrice}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.grossUnitPrice}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.basis}"));
            tab.AddHeaderCell(new ItemCell($"{Resources.sum}"));

            int lineCount = 0;
            foreach (InvoiceLine line in context.Core.Lines)
            {
                TaxDetail? lineTax = line.Extensions?.Tax.FirstOrDefault();

                lineCount++;
                tab.AddCell(new ItemCell($"{line.Id ?? $"({lineCount})"}"));
                tab.AddCell(BuildDescription(line, context));
                /* Since ZUGFeRD 2.6 a line of EXTENDED (for example a group) can be without tax. */
                string rate = line.Vat.Rate.HasValue ? $"{line.Vat.Rate.Value:0.00}%" : string.Empty;
                tab.AddCell(new ItemCell(
                    $"{rate} {lineTax?.TypeCode.ToTaxTypeName()} {line.Vat.CategoryCode.ToTaxCategoryName()}"));
                tab.AddCell(new ItemCellRight(
                    $"{CoreText.FormatQuantity(line.InvoicedQuantity)} {line.InvoicedQuantity?.UnitCode.ToUnit()}"));
                tab.AddCell(new ItemCellRight($"{Fmt.ToString(line.Price.NetPrice, "#,0.00")}"));
                tab.AddCell(new ItemCellRight($"{Fmt.ToString(line.Price.GrossPrice, "#,0.00")}"));
                tab.AddCell(new ItemCellRight(BuildPriceBasis(line.Price)));
                tab.AddCell(new ItemCellRight($"{Fmt.ToString(line.NetAmount, "#,0.00")}"));
            }

            doc.Add(new Paragraph($"{Resources.currencyNote} {context.Core.CurrencyCode}")
    .SetFont(context.Bold));
            doc.Add(tab);
        }

        /*
         * Builds the text of the price basis column.
         *
         * The basis quantity tells for how many units the price applies, for example
         * "100 Anz." for a price for 100 pieces. The net price and the gross price can
         * have a different basis. If the two are equal, the column shows one line.
         */
        private static string BuildPriceBasis(PriceDetails price)
        {
            string net = CoreText.FormatQuantityWithUnit(price.Extensions?.NetBaseQuantity);
            string gross = CoreText.FormatQuantityWithUnit(price.Extensions?.GrossBaseQuantity);

            if (net.Length == 0)
            {
                return gross;
            }

            if (gross.Length == 0 || string.Equals(net, gross, System.StringComparison.Ordinal))
            {
                return net;
            }

            return $"{net}\n{gross}";
        }

        /*
         * The description of one position: the name of the article, its description, and
         * the details. Each detail is one line. The order of the details:
         *
         *   1. the numbers of the article (seller, buyer, standard, classification, serial),
         *   2. the data of the article (origin, attributes, articles of a set),
         *   3. the dates (delivery, billing period),
         *   4. the references (order, contract, delivery note, quotation, documents,
         *      preceding invoices) and the account,
         *   5. the delivery address,
         *   6. the notes,
         *   7. the allowances, charges, taxes and prices.
         *
         * The unit and a tax that the other columns show already are not repeated.
         */
        private static DescriptionCell BuildDescription(InvoiceLine line, InvoiceContext context)
        {
            LineItem item = line.Item;
            InvoiceLineExtensions? extensions = line.Extensions;
            LineItemExtensions? itemExtensions = item.Extensions;

            StringBuilder s1 = new StringBuilder();

            void Add(string? text)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    s1.AppendLine(text.Trim());
                }
            }

            /* 1. The numbers of the article. */
            if (!string.IsNullOrWhiteSpace(item.SellerIdentifier))
            {
                Add($"{Resources.sellerAssignedId}: {item.SellerIdentifier}");
            }

            if (!string.IsNullOrWhiteSpace(item.BuyerIdentifier))
            {
                Add($"{Resources.buyerAssignedId}: {item.BuyerIdentifier}");
            }

            if (item.StandardIdentifier != null)
            {
                Add($"{ShortSchemeName(item.StandardIdentifier.SchemeId)}: {item.StandardIdentifier.Value}");
            }

            /* The classification of the article, for example a tariff number. */
            for (int index = 0; index < item.ClassificationIdentifiers.Count; index++)
            {
                string? className = itemExtensions != null && index < itemExtensions.ClassificationNames.Count
                    ? itemExtensions.ClassificationNames[index]
                    : null;

                Identifier classification = item.ClassificationIdentifiers[index];

                /* A customs tariff number (scheme "HS", UNTDID 7143) has the class name as its
                 * label, for example "Zolltarifnummer" or the name of the goods.
                 * Without a class name, the label is the fixed text "Zolltarifnr.". */
                Add(string.Equals(classification.SchemeId, "HS", StringComparison.OrdinalIgnoreCase)
                    ? $"{(string.IsNullOrWhiteSpace(className) ? Resources.customsTariffNumber : className)}: {classification.Value}"
                    : string.IsNullOrWhiteSpace(className)
                        ? classification.Value
                        : $"{className}: {classification.Value}");
            }

            /* The serial number of the article. */
            foreach (ProductInstance instance in itemExtensions?.Instances ?? [])
            {
                string text = CoreText.FormatGroup(instance.SerialId, instance.BatchId);
                if (text.Length > 0)
                {
                    Add($"{Resources.Seriennummer}: {text}");
                }
            }

            /* 2. The data of the article. */
            if (item.CountryOfOrigin != null)
            {
                Add($"{Resources.countryOfOrigin}: {item.CountryOfOrigin}");
            }

            foreach (ItemAttribute attribute in item.Attributes)
            {
                Add($"{attribute.Name}: {attribute.Value}");
            }

            /* The articles in a set, for example the parts of a bundle. */
            foreach (IncludedProduct included in itemExtensions?.IncludedProducts ?? [])
            {
                string text = CoreText.FormatGroup(
                    included.Name,
                    included.Description,
                    included.SellerIdentifier,
                    included.BuyerIdentifier,
                    included.IndustryIdentifier,
                    string.Join(" ", included.GlobalIdentifiers.Select(id => id.Value)),
                    CoreText.FormatQuantityWithUnit(included.UnitQuantity));

                if (text.Length > 0)
                {
                    Add($"{Resources.EnthaltenesProdukt}: {text}");
                }
            }

            /* 3. The dates. */
            if (extensions?.ActualDeliveryDate != null)
            {
                Add($"{Resources.deliveryDate}: {extensions.ActualDeliveryDate.Value.ToString("d")}");
            }

            if (line.Period?.StartDate != null && line.Period?.EndDate != null)
            {
                Add($"{Resources.billingPeriod}: " +
                    $"{line.Period.StartDate.Value.ToString("d")} - {line.Period.EndDate.Value.ToString("d")}");
            }

            /* 4. The references and the account. */
            CoreText.AppendReference(s1, Resources.refOrderDocument, extensions?.PurchaseOrder);
            CoreText.AppendReference(s1, Resources.refContractdocument, extensions?.Contract);
            CoreText.AppendReference(s1, Resources.refDeliveryNote, extensions?.DeliveryNote);
            CoreText.AppendReference(s1, Resources.Angebot, extensions?.Quotation);

            foreach (SupportingDocument document in extensions?.Documents ?? [])
            {
                CoreText.AppendReference(s1, Resources.ZusaetzlichesDokument, AsReference(document));
            }

            foreach (PrecedingInvoiceReference reference in extensions?.PrecedingInvoices ?? [])
            {
                CoreText.AppendReference(s1, Resources.Rechnungsreferenz, CoreText.AsReferencedDocument(reference));
            }

            if (line.BuyerAccountingReference != null || extensions?.AccountingAccountTypeCode != null)
            {
                Add($"{Resources.account}: " +
                    CoreText.FormatGroup(line.BuyerAccountingReference, extensions?.AccountingAccountTypeCode));
            }

            /* 5. The delivery address, in one line. */
            if (extensions?.ShipTo != null)
            {
                Add($"{Resources.shipTo}: {OneLine(CoreText.FormatParty(extensions.ShipTo))}");
            }

            /* 6. The notes. */
            foreach (InvoiceNote note in NotesOf(line))
            {
                Add(CoreText.FormatGroup(
                    CodeText.Describe(CodeLists.NoteSubject, note.SubjectCode),
                    CodeText.Describe(CodeLists.NoteSubject, note.Extensions?.ContentCode),
                    note.Text));
            }

            /* 7. The allowances, charges, taxes and prices. */
            foreach (AllowanceCharge charge in line.Allowances.Concat(line.Charges))
            {
                CoreText.AppendAllowanceCharge(s1, charge);
            }

            foreach (TaxDetail tax in extensions?.Tax ?? [])
            {
                if (!IsShownInTaxColumn(tax, line))
                {
                    s1.Append(CoreText.FormatTax(tax));
                }
            }

            foreach (AllowanceCharge charge in line.Price.Extensions?.GrossPriceAllowances ?? [])
            {
                CoreText.AppendAllowanceCharge(s1, charge);
            }

            AppendPriceExtensions(s1, line.Price.Extensions);

            return new DescriptionCell(context.Bold, item.Name, item.Description, s1.ToString().TrimEnd());
        }

        /*
         * True if the tax of the position has no data apart from the rate, the type and the
         * category, and these agree with the tax column. Then a detail line only repeats it.
         */
        private static bool IsShownInTaxColumn(TaxDetail tax, InvoiceLine line) =>
            tax.CalculatedAmount == null
            && tax.BasisAmount == null
            && tax.LineTotalBasisAmount == null
            && tax.AllowanceChargeBasisAmount == null
            && string.IsNullOrWhiteSpace(tax.ExemptionReason)
            && string.IsNullOrWhiteSpace(tax.ExemptionReasonCode)
            && tax.TaxPointDate == null
            && tax.GrandTotalAmount == null
            && tax.RatePercent == line.Vat.Rate
            && string.Equals(tax.CategoryCode, line.Vat.CategoryCode, StringComparison.OrdinalIgnoreCase)
            && ReferenceEquals(tax, line.Extensions?.Tax.FirstOrDefault());

        /*
         * The short name of an identifier scheme: "GTIN" for "GTIN - Global Trade Item
         * Number" or "GTIN (Global Trade Item Number)". A name without such a part stays
         * as it is.
         */
        private static string ShortSchemeName(string? schemeId)
        {
            string name = CodeText.Name(CodeLists.IdentifierScheme, schemeId);
            int dash = name.IndexOf(" - ", StringComparison.Ordinal);
            int bracket = name.IndexOf(" (", StringComparison.Ordinal);
            int cut = new[] { dash, bracket }.Where(index => index > 0).DefaultIfEmpty(-1).Min();
            return cut > 0 ? name[..cut] : name;
        }

        /* The lines of a text, joined with commas. */
        private static string OneLine(string text) =>
            string.Join(", ", text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

        /*
         * The prices of ZUGFeRD 2.6 (Factur-X 1.10.0) that the price columns do not show:
         * the applied prices including VAT (BT-X-621, BT-X-619), the effective net price
         * (BT-X-623), and the prices with a price type, for example the old and the new
         * price of a price change (BT-X-617, BT-X-618).
         */
        private static void AppendPriceExtensions(StringBuilder sb, PriceExtensions? price)
        {
            if (price == null)
            {
                return;
            }

            if (price.GrossPriceIncludingVat != null)
            {
                sb.AppendLine($"{Resources.Bruttopreis} {Resources.inklUSt}: {price.GrossPriceIncludingVat.Value.ToString("#,0.00")}");
            }

            if (price.NetPriceIncludingVat != null)
            {
                sb.AppendLine($"{Resources.Nettopreis} {Resources.inklUSt}: {price.NetPriceIncludingVat.Value.ToString("#,0.00")}");
            }

            if (price.EffectiveNetPrice != null || price.EffectiveNetBaseQuantity != null)
            {
                sb.AppendLine(CoreText.FormatGroup(
                    $"{Resources.EffektiverNettopreis}:",
                    price.EffectiveNetPrice?.ToString("#,0.00"),
                    PerQuantity(price.EffectiveNetBaseQuantity)));
            }

            foreach (TypedPrice typed in price.TypedPrices)
            {
                sb.AppendLine(CoreText.FormatGroup(
                    $"{TypedPriceCaption(typed)}:",
                    typed.Amount?.ToString("#,0.00"),
                    PerQuantity(typed.BaseQuantity)));
            }
        }

        /* "/ 100 Anz." for a base quantity, or an empty text. */
        private static string PerQuantity(Quantity? quantity)
        {
            string text = CoreText.FormatQuantityWithUnit(quantity);
            return text.Length == 0 ? string.Empty : $"/ {text}";
        }

        /*
         * The caption of a price with a price type (UNTDID 5387). The specification names
         * AAL for the old price and AAK for the new price. Another code stands in brackets.
         */
        private static string TypedPriceCaption(TypedPrice price) =>
            (price.TypeCode?.Trim().ToUpperInvariant(), price.IsGross) switch
            {
                ("AAL", true) => Resources.AlterBruttopreis,
                ("AAL", false) => Resources.AlterNettopreis,
                ("AAK", true) => Resources.NeuerBruttopreis,
                ("AAK", false) => Resources.NeuerNettopreis,
                (_, true) => $"{Resources.Bruttopreis} ({CodeText.Name(CodeLists.PriceType, price.TypeCode)})",
                (_, false) => $"{Resources.Nettopreis} ({CodeText.Name(CodeLists.PriceType, price.TypeCode)})"
            };

        /*
         * The notes of a position. The extension holds each one; if it holds none, the
         * core gives the one note of EN 16931 (BT-127).
         */
        private static IEnumerable<InvoiceNote> NotesOf(InvoiceLine line)
        {
            if (line.Extensions is { Notes.Count: > 0 })
            {
                return line.Extensions.Notes;
            }

            return line.Note == null ? [] : [new InvoiceNote { Text = line.Note }];
        }

        /* A supporting document as a reference, for the one line form. */
        private static ReferencedDocument AsReference(SupportingDocument document) => new()
        {
            Reference = document.Reference,
            Name = document.Description,
            Uri = document.ExternalLocation,
            IssueDate = document.Extensions?.IssueDate,
            LineId = document.Extensions?.LineId,
            ReferenceTypeCode = document.Extensions?.ReferenceTypeCode
        };
    }
}
