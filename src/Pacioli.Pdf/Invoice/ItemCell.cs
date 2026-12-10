using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Layout.Element;

namespace Pacioli.Pdf.Invoice
{
    internal class ItemCell : Cell
    {
        const float pad = 5.0f;

        public ItemCell(string text) : base(1, 1)
        {
            this.Add(new Paragraph(text));
            this.SetFontSize(10);
            this.SetPaddings(pad, pad, pad, pad);
        }

        public ItemCell(string text, int rowspan, int colspan) : base(rowspan, colspan) 
        {
            this.Add(new Paragraph(text));
            this.SetFontSize(10);
            this.SetPaddings(pad, pad, pad, pad);
        }
    }

    /*
     * The description of a position: the name of the article in bold, its description
     * in normal text, and the other data of the position in a smaller, dark gray text.
     * Thus the eye finds the article first, and the details stay readable.
     */
    internal sealed class DescriptionCell : Cell
    {
        const float pad = 5.0f;

        private static readonly Color DetailColor = new DeviceGray(0.3f);

        public DescriptionCell(PdfFont bold, string? name, string? description, string details) : base(1, 1)
        {
            this.SetFontSize(10);
            this.SetPaddings(pad, pad, pad, pad);

            /* A position stays on one page, if it is not longer than a page. */
            this.SetKeepTogether(true);

            if (!string.IsNullOrWhiteSpace(name))
            {
                this.Add(new Paragraph(name).SetFont(bold).SetMargin(0).SetMultipliedLeading(1.2f));
            }

            if (!string.IsNullOrWhiteSpace(description))
            {
                this.Add(new Paragraph(description).SetMargin(0).SetMarginTop(1).SetMultipliedLeading(1.2f));
            }

            if (details.Length > 0)
            {
                this.Add(new Paragraph(details)
                    .SetFontSize(8.5f)
                    .SetFontColor(DetailColor)
                    .SetMargin(0)
                    .SetMarginTop(4)
                    .SetMultipliedLeading(1.25f));
            }
        }
    }

    internal class ItemCellRight : Cell
    {
        const float pad = 5.0f;

        public ItemCellRight(string text) : base(1, 1)
        {
            this.Add(new Paragraph(text));
            this.SetFontSize(10);
            this.SetPaddings(pad, pad, pad, pad);
            this.SetTextAlignment(iText.Layout.Properties.TextAlignment.RIGHT);
        }
    }
}
