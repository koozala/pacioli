using System.Reflection;
using System.Runtime.InteropServices;

namespace Pacioli.WindowsApp.Util
{
    /*
     * Paints the headers of the groups of a list view in a light color, for the dark
     * appearance.
     *
     * The list view of Windows paints the headers in dark blue, also in the dark mode, and
     * no visual style changes that. The user cannot read dark blue on the dark background.
     * Thus this class takes the custom draw notification of each header, paints the text
     * and the line itself, and tells the list view to skip its own paint.
     *
     * The notification names the group by its number. Windows Forms keeps that number in
     * the internal property ListViewGroup.ID. If a later version of Windows Forms does not
     * have the property, the class does nothing, and the list view paints as before.
     */
    internal sealed class DarkGroupHeaders : NativeWindow
    {
        private const int WmReflectNotify = 0x2000 + 0x004E;
        private const int NmCustomDraw = -12;
        private const int CddsPrepaint = 0x00000001;
        private const int LvcdiGroup = 1;
        private const int CdrfSkipDefault = 0x00000004;

        private static readonly PropertyInfo? GroupId =
            typeof(ListViewGroup).GetProperty("ID", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly ListView list;

        private DarkGroupHeaders(ListView list)
        {
            this.list = list;
        }

        public static void Attach(ListView list)
        {
            if (GroupId == null)
            {
                return;
            }

            var painter = new DarkGroupHeaders(list);

            if (list.IsHandleCreated)
            {
                painter.AssignHandle(list.Handle);
            }

            list.HandleCreated += (sender, e) => painter.AssignHandle(list.Handle);
            list.HandleDestroyed += (sender, e) => painter.ReleaseHandle();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmReflectNotify && m.LParam != IntPtr.Zero)
            {
                var header = Marshal.PtrToStructure<NMHDR>(m.LParam);
                if (header.code == NmCustomDraw)
                {
                    var draw = Marshal.PtrToStructure<NMLVCUSTOMDRAW>(m.LParam);
                    if (draw.nmcd.dwDrawStage == CddsPrepaint && draw.dwItemType == LvcdiGroup && PaintHeader(draw))
                    {
                        m.Result = CdrfSkipDefault;
                        return;
                    }
                }
            }

            base.WndProc(ref m);
        }

        /* Paints the text and the line of one header. Gives false if the group is not known. */
        private bool PaintHeader(NMLVCUSTOMDRAW draw)
        {
            ListViewGroup? group = FindGroup((int)draw.nmcd.dwItemSpec);
            if (group == null)
            {
                return false;
            }

            Rectangle text = draw.rcText.ToRectangle();
            Rectangle row = Rectangle.FromLTRB(draw.nmcd.rc.left, text.Top, draw.nmcd.rc.right, text.Bottom);
            if (row.Width <= 0 || row.Height <= 0)
            {
                return false;
            }

            using Graphics g = Graphics.FromHdc(draw.nmcd.hdc);
            using (var back = new SolidBrush(list.BackColor))
            {
                g.FillRectangle(back, row);
            }

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            Size size = TextRenderer.MeasureText(g, group.Header, list.Font, text.Size, flags);
            TextRenderer.DrawText(g, group.Header, list.Font, text, Theme.Colors.Link, flags);

            /* The line after the text, as the list view paints it. */
            int gap = list.Font.Height / 2;
            int lineLeft = text.Left + size.Width + gap;
            int lineRight = row.Right - gap;
            if (lineRight > lineLeft)
            {
                int y = text.Top + (text.Height / 2);
                using var pen = new Pen(Theme.Colors.Border);
                g.DrawLine(pen, lineLeft, y, lineRight, y);
            }

            return true;
        }

        private ListViewGroup? FindGroup(int id)
        {
            foreach (ListViewGroup group in list.Groups)
            {
                if (GroupId!.GetValue(group) is int value && value == id)
                {
                    return group;
                }
            }

            return null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;

            public Rectangle ToRectangle() => Rectangle.FromLTRB(left, top, right, bottom);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NMHDR
        {
            public IntPtr hwndFrom;
            public UIntPtr idFrom;
            public int code;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NMCUSTOMDRAW
        {
            public NMHDR hdr;
            public int dwDrawStage;
            public IntPtr hdc;
            public RECT rc;
            public UIntPtr dwItemSpec;
            public uint uItemState;
            public IntPtr lItemlParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NMLVCUSTOMDRAW
        {
            public NMCUSTOMDRAW nmcd;
            public int clrText;
            public int clrTextBk;
            public int iSubItem;
            public int dwItemType;
            public int clrFace;
            public int iIconEffect;
            public int iIconPhase;
            public int iPartId;
            public int iStateId;
            public RECT rcText;
            public uint uAlign;
        }
    }
}
