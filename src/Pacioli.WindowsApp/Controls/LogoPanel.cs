using Pacioli.Language.Resources;
using Pacioli.WindowsApp.Util;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * Shows the logo of the application in the middle of an empty screen, and above it a
     * text that tells the user what to do.
     *
     * The user sees this panel before the first document is open. The panel keeps the
     * relation of the two sides of the logo, and it makes the logo again at each new size,
     * thus the lines stay sharp. The text and the logo make one group, and that group sits
     * in the middle of the panel.
     *
     * Below the logo, the panel shows the files that the user opened last, if there are
     * any. Each entry has the name of the file and, in small grey text, its folder. A
     * click on an entry raises FileRequested. The panel paints the entries itself and
     * finds the entry below the mouse, because a child control would take the drag and
     * drop away from the panel.
     *
     * Below the text, the button "Open file…" raises OpenRequested. The button is a real
     * control, because the user must reach it with the keyboard. The button gives its drag
     * and drop to the panel, thus a file dropped on the button opens too.
     */
    internal sealed class LogoPanel : Panel
    {
        /* The name that the project gives to the SVG in the assembly. */
        public const string LogoResourceName = "Pacioli.WindowsApp.Assets.Logo.svg";

        /* The logo covers this part of the smaller side of the panel. */
        private const float Part = 0.45f;

        /* A logo below the first value stays away, a logo above the second one stops to grow. */
        private const int SmallestSide = 64;
        private const int LargestSide = 640;

        /* The text is larger than the text of the other controls, thus the user sees it. */
        private const float TextSize = 1.5f;

        /* The text keeps this part of the width free at each side. */
        private const float TextMargin = 0.1f;

        private const TextFormatFlags TextLayout =
            TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;

        /* The sizes of the texts of the list, relative to the font of the panel. */
        private const float HeadingSize = 1.0f;
        private const float NameSize = 1.15f;
        private const float FolderSize = 0.9f;

        /* The list is not wider than this number of lines of the font of the panel. */
        private const int ListWidthInLines = 36;

        /*
         * One line, no access keys (a file name can hold an ampersand), and dots where the
         * text is too long. A folder loses its middle part, a name its end.
         */
        private const TextFormatFlags NameLayout =
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        private const TextFormatFlags FolderLayout =
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.PathEllipsis;

        private readonly SvgImage? logo;

        /* Shows the full path of the entry below the mouse. */
        private readonly ToolTip toolTip = new ToolTip();

        private readonly Button openButton = new Button();

        /* The text of the button is a little larger than the text of the other controls. */
        private const float ButtonTextSize = 1.15f;

        private Font? buttonFont;

        private Font? textFont;
        private Font? headingFont;
        private Font? nameFont;
        private Font? hoverNameFont;
        private Font? folderFont;

        private string[] recentFiles = Array.Empty<string>();

        /* The place of each entry of the last paint, for the mouse. Same order as recentFiles. */
        private readonly List<Rectangle> entryBounds = new List<Rectangle>();

        /* The entry below the mouse, or -1. */
        private int hoverIndex = -1;

        /* Occurs when the user clicks an entry of the list. The argument is the full path. */
        public event EventHandler<string>? FileRequested;

        /* Occurs when the user clicks the button "Open file…". */
        public event EventHandler? OpenRequested;

        public LogoPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Colors.Content;

            logo = SvgImage.FromResource(LogoResourceName);

            openButton.Text = Resources.StartOpenFile;
            openButton.AutoSize = true;
            openButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            openButton.UseVisualStyleBackColor = true;
            openButton.Font = ButtonFont;
            openButton.Padding = new Padding(Font.Height / 2, Font.Height / 4, Font.Height / 2, Font.Height / 4);
            openButton.Click += (sender, e) => OpenRequested?.Invoke(this, EventArgs.Empty);

            openButton.AllowDrop = true;
            openButton.DragEnter += (sender, e) => OnDragEnter(e);
            openButton.DragOver += (sender, e) => OnDragOver(e);
            openButton.DragDrop += (sender, e) => OnDragDrop(e);

            Controls.Add(openButton);
        }

        private string Hint => Resources.DateiHierAblegen;

        private Font TextFont => textFont ??= new Font(Font.FontFamily, Font.Size * TextSize, FontStyle.Regular);

        private Font HeadingFont => headingFont ??= new Font(Font.FontFamily, Font.Size * HeadingSize, FontStyle.Bold);

        private Font NameFont => nameFont ??= new Font(Font.FontFamily, Font.Size * NameSize, FontStyle.Regular);

        private Font HoverNameFont => hoverNameFont ??= new Font(Font.FontFamily, Font.Size * NameSize, FontStyle.Underline);

        private Font FolderFont => folderFont ??= new Font(Font.FontFamily, Font.Size * FolderSize, FontStyle.Regular);

        private Font ButtonFont => buttonFont ??= new Font(Font.FontFamily, Font.Size * ButtonTextSize, FontStyle.Regular);

        /*
         * The files that the panel shows below the logo, the newest first. An empty list
         * shows nothing.
         */
        public void SetRecentFiles(IReadOnlyList<string> files)
        {
            recentFiles = files.ToArray();
            entryBounds.Clear();
            SetHover(-1);
            PerformLayout();
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);

            DisposeFonts();

            /* The button has a font of its own, thus the panel gives it the new size. */
            Font? oldButtonFont = buttonFont;
            buttonFont = null;
            openButton.Font = ButtonFont;
            openButton.Padding = new Padding(Font.Height / 2, Font.Height / 4, Font.Height / 2, Font.Height / 4);
            oldButtonFont?.Dispose();

            PerformLayout();
            Invalidate();
        }

        private void DisposeFonts()
        {
            textFont?.Dispose();
            textFont = null;
            headingFont?.Dispose();
            headingFont = null;
            nameFont?.Dispose();
            nameFont = null;
            hoverNameFont?.Dispose();
            hoverNameFont = null;
            folderFont?.Dispose();
            folderFont = null;
        }

        /*
         * The places of the parts of the screen, from the top: the text, the button, the
         * logo, and the list. OnLayout and OnPaint use the same calculation, thus the button
         * and the painted parts stay together.
         */
        private readonly record struct ScreenLayout(
            Rectangle Text,
            Rectangle Button,
            Size Logo,
            int LogoTop,
            int ListTop,
            int EntryCount,
            int TextWidth);

        private ScreenLayout CalculateLayout()
        {
            /*
             * The text keeps its place even if the logo is absent, because the text tells
             * the user what to do and the logo does not.
             */
            int textWidth = Math.Max(1, Width - (int)(Width * TextMargin * 2.0f));
            Size textSize = TextRenderer.MeasureText(Hint, TextFont, new Size(textWidth, int.MaxValue), TextLayout);

            /* The button is below the text, with the space of a half line between them. */
            Size buttonSize = openButton.PreferredSize;
            int buttonGap = textSize.Height / 2;
            int buttonBlock = buttonGap + buttonSize.Height;

            /*
             * The list comes before the logo, because the logo takes the height that the
             * list leaves free. A small panel shows less entries, and the logo goes away
             * before the entries do. The space above the list has the height of one line.
             */
            int listGap = textSize.Height;
            int entryCount = FittingEntries(Height - textSize.Height - buttonBlock - listGap);
            int listBlock = entryCount > 0 ? listGap + ListHeight(entryCount) : 0;

            Size logoSize = LogoSize(Height - buttonBlock - listBlock);

            /* The space between the button and the logo has the height of one line. */
            int gap = logoSize.IsEmpty ? 0 : textSize.Height;
            int top = Math.Max(0, (Height - textSize.Height - buttonBlock - gap - logoSize.Height - listBlock) / 2);

            var text = new Rectangle((Width - textSize.Width) / 2, top, textSize.Width, textSize.Height);
            var button = new Rectangle((Width - buttonSize.Width) / 2, text.Bottom + buttonGap, buttonSize.Width, buttonSize.Height);
            int logoTop = button.Bottom + gap;

            return new ScreenLayout(text, button, logoSize, logoTop, logoTop + logoSize.Height + listGap, entryCount, textWidth);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            openButton.Bounds = CalculateLayout().Button;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            ScreenLayout layout = CalculateLayout();

            TextRenderer.DrawText(e.Graphics, Hint, TextFont, layout.Text, Theme.Colors.SubtleText, TextLayout);

            Bitmap? picture = layout.Logo.IsEmpty ? null : logo?.Render(layout.Logo.Width, layout.Logo.Height);
            if (picture != null)
            {
                e.Graphics.DrawImage(
                    picture,
                    (Width - layout.Logo.Width) / 2,
                    layout.LogoTop,
                    layout.Logo.Width,
                    layout.Logo.Height);
            }

            entryBounds.Clear();
            if (layout.EntryCount > 0)
            {
                PaintList(e.Graphics, layout.ListTop, layout.EntryCount, layout.TextWidth);
            }
        }

        /*
         * Paints the heading and the entries of the list, and keeps the place of each
         * entry for the mouse.
         *
         * The entries are left-aligned in a column, and the column sits in the middle of
         * the panel. A column is easier to read than lines that each sit in the middle.
         */
        private void PaintList(Graphics graphics, int top, int count, int maxWidth)
        {
            int columnWidth = ColumnWidth(count, Math.Min(maxWidth, Font.Height * ListWidthInLines));
            int left = (Width - columnWidth) / 2;
            int padding = EntryPadding;

            TextRenderer.DrawText(
                graphics,
                Resources.RecentFilesHeading,
                HeadingFont,
                new Rectangle(left, top, columnWidth, HeadingFont.Height),
                Theme.Colors.SubtleText,
                NameLayout);

            int y = top + HeadingFont.Height + EntrySpacing;

            for (int i = 0; i < count; i++)
            {
                string path = recentFiles[i];
                bool hover = i == hoverIndex;

                /* The area of the mouse is a little larger than the text, thus the user hits it easily. */
                var bounds = new Rectangle(left - padding, y - padding / 2, columnWidth + 2 * padding, EntryHeight + padding);
                entryBounds.Add(bounds);

                if (hover)
                {
                    using var brush = new SolidBrush(Theme.Colors.Hover);
                    graphics.FillRectangle(brush, bounds);
                }

                TextRenderer.DrawText(
                    graphics,
                    NameOf(path),
                    hover ? HoverNameFont : NameFont,
                    new Rectangle(left, y, columnWidth, NameFont.Height),
                    Theme.Colors.Link,
                    NameLayout);

                TextRenderer.DrawText(
                    graphics,
                    FolderOf(path),
                    FolderFont,
                    new Rectangle(left, y + NameFont.Height, columnWidth, FolderFont.Height),
                    Theme.Colors.SubtleText,
                    FolderLayout);

                y += EntryHeight + EntrySpacing;
            }
        }

        /* The height of one entry: the name and, below it, the folder. */
        private int EntryHeight => NameFont.Height + FolderFont.Height;

        /* The space between two entries, and between the heading and the first entry. */
        private int EntrySpacing => Font.Height / 2;

        private int EntryPadding => Font.Height / 4;

        /* The height of the heading and the given number of entries. */
        private int ListHeight(int count)
        {
            return HeadingFont.Height + count * (EntrySpacing + EntryHeight);
        }

        /* The largest number of entries that fits in the given height. */
        private int FittingEntries(int height)
        {
            int count = recentFiles.Length;
            while (count > 0 && ListHeight(count) > height)
            {
                count--;
            }
            return count;
        }

        /* The width of the longest text of the list, but not more than the given width. */
        private int ColumnWidth(int count, int maxWidth)
        {
            var unlimited = new Size(int.MaxValue, int.MaxValue);
            int width = TextRenderer.MeasureText(Resources.RecentFilesHeading, HeadingFont, unlimited, NameLayout).Width;

            for (int i = 0; i < count; i++)
            {
                width = Math.Max(width, TextRenderer.MeasureText(NameOf(recentFiles[i]), HoverNameFont, unlimited, NameLayout).Width);
                width = Math.Max(width, TextRenderer.MeasureText(FolderOf(recentFiles[i]), FolderFont, unlimited, FolderLayout).Width);
            }

            return Math.Max(1, Math.Min(width, maxWidth));
        }

        private static string NameOf(string path)
        {
            string name = Path.GetFileName(path);
            return string.IsNullOrEmpty(name) ? path : name;
        }

        private static string FolderOf(string path)
        {
            return Path.GetDirectoryName(path) ?? string.Empty;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHover(HitTest(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHover(-1);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            int index = HitTest(e.Location);
            if (index >= 0 && index < recentFiles.Length)
            {
                FileRequested?.Invoke(this, recentFiles[index]);
            }
        }

        private int HitTest(Point location)
        {
            return entryBounds.FindIndex(bounds => bounds.Contains(location));
        }

        /* Marks the entry below the mouse, and shows its full path as tool tip. */
        private void SetHover(int index)
        {
            if (index == hoverIndex)
            {
                return;
            }

            hoverIndex = index;
            bool onEntry = index >= 0 && index < recentFiles.Length;

            Cursor = onEntry ? Cursors.Hand : Cursors.Default;
            toolTip.SetToolTip(this, onEntry ? recentFiles[index] : null);

            Invalidate();
        }

        /*
         * Gives the size of the logo for the width of the panel and the given height.
         *
         * The logo fits in a square box of a part of the smaller side. In the box, the
         * logo keeps the relation of its own two sides.
         */
        private Size LogoSize(int height)
        {
            if (logo == null)
            {
                return Size.Empty;
            }

            int side = (int)(Math.Min(Width, height) * Part);

            if (side < SmallestSide)
            {
                return Size.Empty;
            }

            side = Math.Min(side, LargestSide);

            float relation = logo.Width / logo.Height;

            return relation >= 1.0f
                ? new Size(side, Math.Max(1, (int)(side / relation)))
                : new Size(Math.Max(1, (int)(side * relation)), side);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                logo?.Dispose();
                toolTip.Dispose();
                DisposeFonts();
                openButton.Dispose();
                buttonFont?.Dispose();
                buttonFont = null;
            }

            base.Dispose(disposing);
        }
    }
}
