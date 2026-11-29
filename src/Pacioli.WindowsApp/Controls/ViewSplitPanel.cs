using Pacioli.Config.Persistence;
using Pacioli.Language.Resources;
using System.Drawing;
using System.Windows.Forms;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * The area of the views of a document, with a splitter between each two visible views.
     *
     * The panel has one host panel per view (see DocumentView), from left to right. The
     * caller puts the view into its host. A view that is not visible takes no space and
     * has no splitter. The visible views divide the width in the ratio of their shares
     * (ViewWidthLayout.Widths), with a minimum width per view.
     *
     * The panel does its own layout, and not nested SplitContainers: a SplitContainer
     * keeps pixels and not shares, and a hidden view in the middle of nested containers
     * needs much code. The views never change their parent here, which is important for
     * the browser (WebView2) in the PDF views.
     *
     * The user drags a splitter with the mouse. During the drag, only this panel changes.
     * At the end of the drag, SharesCommitted gives the new shares one time; the caller
     * keeps them and gives them to all panels. The context menu of a splitter has
     * "Standardbreiten" (ResetRequested).
     *
     * A drop of files on a host or a splitter goes to the events DragEnter and DragDrop
     * of this panel, thus the caller handles the drop for the full area.
     */
    internal sealed class ViewSplitPanel : Panel
    {
        /* The width of a splitter at 100 % scaling. The views had 6 pixels between them before. */
        private const int LogicalSplitterWidth = 6;

        /* The smallest width of a view at 100 % scaling. */
        private const int LogicalMinimumWidth = 150;

        private readonly Panel[] hosts = new Panel[ViewWidths.ViewCount];
        private readonly bool[] shown = new bool[ViewWidths.ViewCount];

        /* One splitter less than views. The splitter k is at the right of the visible view k. */
        private readonly Panel[] splitters = new Panel[ViewWidths.ViewCount - 1];

        private readonly ContextMenuStrip splitterMenu = new ContextMenuStrip();

        private double[] shares = ViewWidths.DefaultShares.ToArray();

        /* The result of the last layout: the visible views and their widths in pixels. */
        private DocumentView[] visibleViews = Array.Empty<DocumentView>();
        private int[] widths = Array.Empty<int>();

        /* The state of a drag. dragSplitter is -1 if no drag occurs. */
        private int dragSplitter = -1;
        private int dragGrip;
        private int dragLeftEdge;
        private int dragLeftWidth;
        private int dragRightWidth;
        private double[]? dragShares;

        /* Occurs at the end of a drag that changed the shares. */
        public event EventHandler<IReadOnlyList<double>>? SharesCommitted;

        /* Occurs when the user selects "Standardbreiten" in the context menu of a splitter. */
        public event EventHandler? ResetRequested;

        /*
         * False until the constructor has made all hosts and splitters. Each Controls.Add
         * in the constructor can start a layout, and the layout needs all splitters. Before,
         * that layout gave a NullReferenceException at the open of each document.
         */
        private readonly bool ready;

        public ViewSplitPanel()
        {
            SuspendLayout();
            AllowDrop = true;

            var resetItem = new ToolStripMenuItem(Resources.Standardbreiten);
            resetItem.Click += (sender, e) => ResetRequested?.Invoke(this, EventArgs.Empty);
            splitterMenu.Items.Add(resetItem);

            for (int i = 0; i < hosts.Length; i++)
            {
                hosts[i] = new Panel { Visible = false, Margin = Padding.Empty };
                ForwardFileDrop(hosts[i]);
                Controls.Add(hosts[i]);
            }

            for (int i = 0; i < splitters.Length; i++)
            {
                var splitter = new Panel
                {
                    Visible = false,
                    Margin = Padding.Empty,
                    Cursor = Cursors.VSplit,
                    ContextMenuStrip = splitterMenu,
                    Tag = i
                };
                splitter.MouseDown += Splitter_MouseDown;
                splitter.MouseMove += Splitter_MouseMove;
                splitter.MouseUp += Splitter_MouseUp;
                splitter.MouseCaptureChanged += Splitter_MouseCaptureChanged;
                splitter.Paint += Splitter_Paint;
                ForwardFileDrop(splitter);

                splitters[i] = splitter;
                Controls.Add(splitter);
            }

            shown[(int)DocumentView.Rendered] = true;

            ready = true;
            ResumeLayout(true);
        }

        /* The panel that holds the view. */
        public Panel Host(DocumentView view)
        {
            return hosts[(int)view];
        }

        /* The shares of all views, in the order of DocumentView. */
        public IReadOnlyList<double> Shares => shares;

        /* Shows or hides a view. The other views keep their shares. */
        public void SetShown(DocumentView view, bool value)
        {
            if (shown[(int)view] == value)
            {
                return;
            }

            shown[(int)view] = value;
            PerformLayout();
        }

        /*
         * Takes the shares of all views, for example after a drag in an other tab. A drag
         * in this panel stops: the new shares apply.
         */
        public void SetShares(IReadOnlyList<double> value)
        {
            if (value.Count != ViewWidths.ViewCount)
            {
                return;
            }

            dragSplitter = -1;
            dragShares = null;
            shares = value.ToArray();
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            ArrangeViews();
        }

        /*
         * Puts the visible views and the splitters side by side. During a drag the shares
         * of the drag apply, else the shares of the panel.
         */
        private void ArrangeViews()
        {
            if (!ready || IsDisposed || Disposing)
            {
                return;
            }

            Rectangle area = DisplayRectangle;
            int splitterWidth = LogicalToDeviceUnits(LogicalSplitterWidth);
            int minimum = LogicalToDeviceUnits(LogicalMinimumWidth);
            double[] current = dragShares ?? shares;

            visibleViews = Enum.GetValues<DocumentView>().Where(view => shown[(int)view]).ToArray();
            int available = Math.Max(0, area.Width - splitterWidth * Math.Max(0, visibleViews.Length - 1));
            widths = ViewWidthLayout.Widths(visibleViews.Select(view => current[(int)view]).ToArray(), available, minimum);

            int x = area.Left;
            for (int k = 0; k < visibleViews.Length; k++)
            {
                hosts[(int)visibleViews[k]].SetBounds(x, area.Top, widths[k], area.Height);
                x += widths[k];

                if (k < visibleViews.Length - 1)
                {
                    splitters[k].SetBounds(x, area.Top, splitterWidth, area.Height);
                    x += splitterWidth;
                }
            }

            for (int k = 0; k < splitters.Length; k++)
            {
                splitters[k].Visible = k < visibleViews.Length - 1;
            }

            for (int i = 0; i < hosts.Length; i++)
            {
                hosts[i].Visible = shown[i];
            }
        }

        private void Splitter_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || sender is not Panel splitter)
            {
                return;
            }

            int k = (int)splitter.Tag!;
            if (k + 1 >= visibleViews.Length)
            {
                return;
            }

            dragSplitter = k;
            dragGrip = e.X;
            dragLeftEdge = hosts[(int)visibleViews[k]].Left;
            dragLeftWidth = widths[k];
            dragRightWidth = widths[k + 1];
            dragShares = shares.ToArray();
        }

        /*
         * The views follow the mouse during the drag. The new shares come each time from
         * the shares and the widths at the start of the drag, thus no error of rounding
         * adds up.
         */
        private void Splitter_MouseMove(object? sender, MouseEventArgs e)
        {
            if (dragSplitter < 0 || sender is not Panel splitter || (e.Button & MouseButtons.Left) == 0)
            {
                return;
            }

            int splitterLeft = splitter.Left + e.X - dragGrip;
            double[] moved = ViewWidthLayout.MoveBorder(shares,
                (int)visibleViews[dragSplitter], (int)visibleViews[dragSplitter + 1],
                dragLeftWidth, dragRightWidth, splitterLeft - dragLeftEdge,
                LogicalToDeviceUnits(LogicalMinimumWidth));

            if (!moved.SequenceEqual(dragShares!))
            {
                dragShares = moved;
                PerformLayout();
            }
        }

        private void Splitter_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                EndDrag();
            }
        }

        /* Another window can take the mouse during a drag, for example with Alt+Tab. */
        private void Splitter_MouseCaptureChanged(object? sender, EventArgs e)
        {
            EndDrag();
        }

        /*
         * Ends the drag. The shares go to the caller only here, thus the database gets one
         * write per drag and not one per move of the mouse.
         */
        private void EndDrag()
        {
            if (dragSplitter < 0)
            {
                return;
            }

            double[] result = dragShares ?? shares;
            dragSplitter = -1;
            dragShares = null;

            if (!result.SequenceEqual(shares))
            {
                shares = result;
                PerformLayout();
                SharesCommitted?.Invoke(this, shares);
            }
        }

        /* Three small dots in the middle of the splitter show that the user can drag it. */
        private void Splitter_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel splitter)
            {
                return;
            }

            int size = Math.Max(2, LogicalToDeviceUnits(2));
            int gap = LogicalToDeviceUnits(4);
            int x = (splitter.Width - size) / 2;
            int y = splitter.Height / 2 - size / 2 - gap - size;

            for (int i = 0; i < 3; i++)
            {
                e.Graphics.FillRectangle(SystemBrushes.ControlDark, x, y + i * (size + gap), size, size);
            }
        }

        private void ForwardFileDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += (sender, e) => OnDragEnter(e);
            control.DragDrop += (sender, e) => OnDragDrop(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                splitterMenu.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
