using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;
using Pacioli.Language.Resources;
using System;

namespace Pacioli.Pdf.Invoice.Sections
{
    /*
     * The head of the page: the name of the source file, the title of the document,
     * the date, the invoice number, and the order number.
     */
    internal sealed class HeaderSection : IInvoiceSection
    {
        public string Name => "Header";

        public void Write(Document doc, InvoiceContext context)
        {
            var invoice = context.Core;

            Paragraph infoText1 = new Paragraph().SetTextAlignment(TextAlignment.CENTER).SetFontSize(10);
            infoText1.SetBorder(new SolidBorder(0.5f));
            infoText1.Add(string.Format(Resources.infoText1, context.SourceFile));
            doc.Add(infoText1);

            // Überschrift

            /*
             * The heading is the type of the document in the language of Pacioli. The title
             * of the document (for example "KOSTENRECHNUNG") comes in the language of the
             * issuer; it stands below the heading as a smaller line. A title that only
             * repeats the type (for example "RECHNUNG") is left out, thus the word stands
             * only once, in the selected language. Without a known type, the title is the
             * heading.
             */
            string typeName = TypeCodeMapping.Map(invoice.InvoiceTypeCode);
            string? title = invoice.Extensions?.Title?.Trim();
            bool showTitle = !string.IsNullOrEmpty(title) && !DocumentTitle.RepeatsTheType(title, invoice.InvoiceTypeCode);

            string heading = typeName.Length > 0 ? typeName : (showTitle ? title! : string.Empty);
            doc.Add(new Paragraph(heading)
                .SetTextAlignment(TextAlignment.CENTER).SetFontSize(14).SetFont(context.Bold).SetMarginTop(10.0f));

            if (showTitle && typeName.Length > 0)
            {
                doc.Add(new Paragraph(title)
                    .SetTextAlignment(TextAlignment.CENTER).SetFontSize(10).SetMarginTop(0));
            }

            // Datum usw.

            DateOnly? invoiceDate = invoice.IssueDate;
            if (invoiceDate != null)
            {
                string f1 = invoiceDate.Value.ToString("d");
                Paragraph dateLine = new Paragraph($"{Resources.docDate}: {f1}")
                    .SetTextAlignment(TextAlignment.RIGHT).SetFontSize(12);
                doc.Add(dateLine);
            }

            if (!string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
            {
                Paragraph invoiceNoLine = new Paragraph($"{Resources.invoiceNo}: {invoice.InvoiceNumber}")
                    .SetTextAlignment(TextAlignment.RIGHT).SetFontSize(12);
                doc.Add(invoiceNoLine);
            }

            if (!string.IsNullOrWhiteSpace(invoice.PurchaseOrderReference))
            {
                doc.Add(new Paragraph($"{Resources.orderNo}: {invoice.PurchaseOrderReference}")
                    .SetTextAlignment(TextAlignment.RIGHT).SetFontSize(12));
            }
        }
    }
}
