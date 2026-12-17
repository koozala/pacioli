using Pacioli.WindowsApp.Util;
using System.Drawing;
using System.Windows.Forms;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * Draws a small cross in a box at the right side of each tab header, and tells the
     * parent which document the user wants to close.
     *
     * A tab control of Windows Forms draws its headers itself and gives no place for a
     * button of its own. Thus the control changes to OwnerDrawFixed, and this class draws
     * the name of the file and the icon, and looks at the place of each click.
     *
     * The sizes come from the font of the control. Thus the icon keeps its relation to the
     * text on a screen of high resolution, and it needs no value in pixels.
     *
     * The text of a tab can start with a sign and a space, for example the state of the
     * validation. If the parent gave a colour for that sign (SetSignColour), the sign
     * shows in that colour. The sign stays in the text, because the tab control
     * calculates the width of the tab from the text.
     */
    internal sealed class TabCloseIcon
    {
        private readonly TabControl tabs;

        /* The tab under the mouse. The icon of that tab gets a stronger colour. */
        private int hotIndex = -1;

        /* The colours of the signs at the start of the text. */
        private readonly Dictionary<string, Color> signColours = new();

        private const TextFormatFlags TextFlags =
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        public TabCloseIcon(TabControl tabs)
        {
            this.tabs = tabs;

            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.SizeMode = TabSizeMode.Normal;

            /*
             * The padding gives the room for the icon. A tab control makes each tab as
             * wide as the text plus the padding at the left and at the right. The value
             * covers the icon and the two spaces at its sides, thus the name of the file
             * keeps its full length.
             */
            tabs.Padding = new Point(IconSide + (Gap * 2), tabs.Padding.Y);

            tabs.DrawItem += OnDrawItem;
            tabs.MouseDown += OnMouseDown;

            if (Theme.IsColored)
            {
                _ = new FramePainter(tabs);
            }

            tabs.MouseMove += OnMouseMove;
            tabs.MouseLeave += OnMouseLeave;
        }

        /* Tells that the user asks to close the page. */
        public event EventHandler<TabPage>? CloseRequested;

        /* A text that starts with the sign and a space shows the sign in the colour. */
        public void SetSignColour(string sign, Color colour)
        {
            signColours[sign] = colour;
            tabs.Invalidate();
        }

        private int IconSide => (int)Math.Round(tabs.Font.Height * 0.85);

        private int Gap => Math.Max(2, IconSide / 4);

        private Rectangle IconBounds(Rectangle tab)
        {
            int side = IconSide;

            return new Rectangle(
                tab.Right - side - Gap,
                tab.Top + ((tab.Height - side) / 2),
                side,
                side);
        }

        private void OnDrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= tabs.TabPages.Count)
            {
                return;
            }

            TabPage page = tabs.TabPages[e.Index];
            Rectangle tab = tabs.GetTabRect(e.Index);
            bool selected = e.Index == tabs.SelectedIndex;

            using (SolidBrush back = new SolidBrush(selected ? Theme.Colors.Content : Theme.Colors.Tab))
            {
                e.Graphics.FillRectangle(back, tab);
            }

            Rectangle icon = IconBounds(tab);

            /*
             * The text starts at half of the padding. The other half stays free, thus the
             * name of the file has room even if the measure of the tab control and the
             * measure of the drawing are not exactly the same.
             */
            Rectangle text = Rectangle.FromLTRB(
                tab.Left + (tabs.Padding.X / 2),
                tab.Top,
                icon.Left - Gap,
                tab.Bottom);

            DrawText(e.Graphics, page.Text, text);

            DrawCrossInBox(e.Graphics, icon, e.Index == hotIndex);
        }

        /*
         * Draws the text of the tab. A sign with a colour comes first, the rest of the text
         * after it in the usual colour.
         */
        private void DrawText(Graphics g, string value, Rectangle bounds)
        {
            int space = value.IndexOf(' ');

            if (space <= 0 || !signColours.TryGetValue(value[..space], out Color colour))
            {
                TextRenderer.DrawText(g, value, tabs.Font, bounds, Theme.Colors.Text,
                    TextFlags | TextFormatFlags.EndEllipsis);
                return;
            }

            string sign = value[..space];
            string rest = value[(space + 1)..];

            /*
             * The width of the sign and the space is the difference of two measures. A
             * measure without padding gives no width for a space at the end of a text.
             */
            var unlimited = new Size(int.MaxValue, int.MaxValue);
            int signWidth = TextRenderer.MeasureText(g, sign + " x", tabs.Font, unlimited, TextFlags).Width
                - TextRenderer.MeasureText(g, "x", tabs.Font, unlimited, TextFlags).Width;

            var signBounds = new Rectangle(bounds.Left, bounds.Top, Math.Min(signWidth, bounds.Width), bounds.Height);
            TextRenderer.DrawText(g, sign, tabs.Font, signBounds, colour, TextFlags);

            var restBounds = Rectangle.FromLTRB(signBounds.Right, bounds.Top, bounds.Right, bounds.Bottom);
            TextRenderer.DrawText(g, rest, tabs.Font, restBounds, Theme.Colors.Text,
                TextFlags | TextFormatFlags.EndEllipsis);
        }

        /*
         * Draws the box and the cross. The cross keeps away from the box, thus the two
         * forms stay apart at a small size.
         */
        private static void DrawCrossInBox(Graphics g, Rectangle icon, bool hot)
        {
            Color colour = hot ? Theme.Colors.Text : Theme.Colors.Border;

            if (hot)
            {
                using SolidBrush back = new SolidBrush(Theme.Colors.TabIconHover);
                g.FillRectangle(back, icon);
            }

            using Pen pen = new Pen(colour);

            g.DrawRectangle(pen, icon.X, icon.Y, icon.Width - 1, icon.Height - 1);

            int inset = Math.Max(3, icon.Width / 4);

            int left = icon.Left + inset;
            int right = icon.Right - 1 - inset;
            int top = icon.Top + inset;
            int bottom = icon.Bottom - 1 - inset;

            g.DrawLine(pen, left, top, right, bottom);
            g.DrawLine(pen, right, top, left, bottom);
        }

        private void OnMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            int index = IndexOfIconAt(e.Location);
            if (index < 0)
            {
                return;
            }

            hotIndex = -1;
            CloseRequested?.Invoke(this, tabs.TabPages[index]);
        }

        private void OnMouseMove(object? sender, MouseEventArgs e)
        {
            int index = IndexOfIconAt(e.Location);

            if (index != hotIndex)
            {
                hotIndex = index;
                tabs.Invalidate();
            }
        }

        private void OnMouseLeave(object? sender, EventArgs e)
        {
            if (hotIndex >= 0)
            {
                hotIndex = -1;
                tabs.Invalidate();
            }
        }

        /* Gives the tab whose icon holds the point, or -1 if no icon holds it. */
        private int IndexOfIconAt(Point point)
        {
            for (int index = 0; index < tabs.TabPages.Count; index++)
            {
                if (IconBounds(tabs.GetTabRect(index)).Contains(point))
                {
                    return index;
                }
            }

            return -1;
        }

        /*
         * Paints the free part of the header row and the frame around the page with the
         * color of the window.
         *
         * The tab control draws these parts itself, in the light colors of the visual
         * style, also in the dark mode. OwnerDrawFixed gives only the tabs to the program.
         * Thus this class paints over the light parts after each paint of the control.
         * The page and the tabs keep their own paint.
         */
        private sealed class FramePainter : NativeWindow
        {
            private const int WmPaint = 0x000F;

            /* The width of the frame of the visual style around a tab, in pixels. */
            private const int EdgeWidth = 2;

            private readonly TabControl tabs;

            public FramePainter(TabControl tabs)
            {
                this.tabs = tabs;

                if (tabs.IsHandleCreated)
                {
                    AssignHandle(tabs.Handle);
                }

                tabs.HandleCreated += (sender, e) => AssignHandle(tabs.Handle);
                tabs.HandleDestroyed += (sender, e) => ReleaseHandle();
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if (m.Msg == WmPaint)
                {
                    PaintFrame();
                }
            }

            private void PaintFrame()
            {
                using Region free = new Region(tabs.ClientRectangle);
                free.Exclude(tabs.DisplayRectangle);

                /*
                 * The edge of each tab is free too, because the visual style draws a
                 * light frame there. The tab keeps the inner part that OnDrawItem paints.
                 */
                for (int i = 0; i < tabs.TabCount; i++)
                {
                    free.Exclude(Rectangle.Inflate(tabs.GetTabRect(i), -EdgeWidth, -EdgeWidth));
                }

                using Graphics g = Graphics.FromHwnd(tabs.Handle);
                using SolidBrush back = new SolidBrush(Theme.Colors.Surface);
                g.FillRegion(back, free);
            }
        }
    }
}
