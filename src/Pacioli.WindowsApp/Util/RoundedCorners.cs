using System.Drawing.Drawing2D;

namespace Pacioli.WindowsApp.Util
{
    /*
     * Gives a box (a panel, a label or a button) slightly rounded corners, thus the
     * layout looks softer. Windows Forms has no rounded corners, thus the box paints them.
     *
     * The box paints the area outside the rounded corners with the color of its parent,
     * with smooth edges. This is correct for a box that sits directly on its parent. A
     * box that floats above other controls uses "clip": the box then removes its corners
     * with a region. The edges of a region are not smooth, but the controls below the box
     * stay visible.
     *
     * The border of a panel or a label is not rounded, thus the box removes it and
     * paints a rounded border itself. A button becomes flat, without a border.
     */
    internal static class RoundedCorners
    {
        /* The radius of the corners in logical units (96 dpi). */
        public const int Radius = 6;

        /* The space between the edge and the contents of a box with a border, in logical units. */
        public const int Inset = 3;

        public static void Apply(Control box, bool border = false, bool clip = false)
        {
            switch (box)
            {
                case Panel panel:
                    panel.BorderStyle = BorderStyle.None;
                    break;
                case Label label:
                    label.BorderStyle = BorderStyle.None;
                    break;
                case ButtonBase button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 0;
                    break;
            }

            box.Paint += (sender, e) => PaintCorners(box, e.Graphics, border, clip);
            box.Resize += (sender, e) =>
            {
                if (clip)
                {
                    SetRegion(box);
                }

                box.Invalidate();
            };

            if (clip)
            {
                SetRegion(box);
            }
        }

        private static float DeviceRadius(Control box, Rectangle bounds)
        {
            return Math.Min(box.LogicalToDeviceUnits(Radius), Math.Min(bounds.Width, bounds.Height) / 2f);
        }

        private static void PaintCorners(Control box, Graphics graphics, bool border, bool clip)
        {
            Rectangle bounds = box.ClientRectangle;
            if (bounds.Width < 2 || bounds.Height < 2)
            {
                return;
            }

            float radius = DeviceRadius(box, bounds);
            GraphicsState state = graphics.Save();

            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;

                if (!clip)
                {
                    /* The two figures of the path enclose the four corners only. */
                    using var inner = RoundedRectangle(bounds, radius);
                    using var corners = new GraphicsPath(FillMode.Alternate);
                    corners.AddRectangle(bounds);
                    corners.AddPath(inner, false);

                    using var parentBrush = new SolidBrush(box.Parent?.BackColor ?? SystemColors.Control);
                    graphics.FillPath(parentBrush, corners);
                }

                if (border)
                {
                    float width = Math.Max(1, box.LogicalToDeviceUnits(1));
                    var line = new RectangleF(
                        bounds.X + width / 2,
                        bounds.Y + width / 2,
                        bounds.Width - width,
                        bounds.Height - width);

                    using var outline = RoundedRectangle(line, Math.Max(0, radius - width / 2));
                    using var pen = new Pen(SystemColors.ControlDark, width);
                    graphics.DrawPath(pen, outline);
                }
            }
            finally
            {
                graphics.Restore(state);
            }
        }

        private static void SetRegion(Control box)
        {
            Rectangle bounds = box.ClientRectangle;
            if (bounds.Width < 2 || bounds.Height < 2)
            {
                return;
            }

            using var path = RoundedRectangle(bounds, DeviceRadius(box, bounds));
            Region? old = box.Region;
            box.Region = new Region(path);
            old?.Dispose();
        }

        private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();

            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            float diameter = radius * 2;
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
