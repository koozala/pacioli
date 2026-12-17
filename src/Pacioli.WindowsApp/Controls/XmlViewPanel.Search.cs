using Pacioli.Language.Resources;
using Pacioli.Validation;
using Pacioli.WindowsApp.Util;
using System.Drawing;
using System.Windows.Forms;
using System.Xml;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * The search in the XML view.
     *
     * The XML view is a tree view, thus the search looks at the text of each node: the
     * name of the element, its content, and its attributes. A match becomes the selected
     * node, and the tree scrolls to it. The search bar is in the free bottom row of the
     * panel. The panel makes the bar only when the user opens it the first time, thus a
     * document without a search needs no more controls.
     *
     * The file also finds the node of a validation finding (FindLocation), because that
     * selects a node in the same way.
     *
     * This part of the class is in its own file, because the search has no connection to
     * the load of the XML.
     */
    public partial class XmlViewPanel
    {
        /* The row of tableLayoutPanel1 that holds the search bar. The designer keeps it empty. */
        private const int SearchRow = 2;

        /* The background of the search box when nothing matches. */
        private static Color NoMatchColor => Theme.Colors.NoMatch;

        private TableLayoutPanel? searchBar;
        private TextBox? searchBox;
        private Label? searchStatus;
        private readonly ToolTip searchTips = new ToolTip();

        /* The style of the search row before the bar opened, to restore it on close. */
        private RowStyle? searchRowStyle;

        /* True while the search bar is visible. */
        public bool IsSearchVisible => searchBar?.Visible == true;

        /*
         * Shows the search bar and puts the focus into its text box. If the bar is open
         * already, the text gets selected, thus the user can type a new text at once.
         */
        public void ShowSearch()
        {
            if (searchBar == null)
            {
                CreateSearchBar();
            }

            if (!searchBar!.Visible)
            {
                searchRowStyle = new RowStyle(tableLayoutPanel1.RowStyles[SearchRow].SizeType, tableLayoutPanel1.RowStyles[SearchRow].Height);
                tableLayoutPanel1.RowStyles[SearchRow] = new RowStyle(SizeType.AutoSize);
                searchBar.Visible = true;
            }

            searchBox!.Focus();
            searchBox.SelectAll();
        }

        /* Hides the search bar. The focus goes to the tree, thus the user can go on there. */
        public void HideSearch()
        {
            if (searchBar == null || !searchBar.Visible)
            {
                return;
            }

            searchBar.Visible = false;
            if (searchRowStyle != null)
            {
                tableLayoutPanel1.RowStyles[SearchRow] = searchRowStyle;
            }
            F_XmlTreeView.Focus();
        }

        private void CreateSearchBar()
        {
            /*
             * A tree view hides the selected node when it does not have the focus. The
             * focus stays in the search box during the search, thus the tree must show
             * the selection also without the focus.
             */
            F_XmlTreeView.HideSelection = false;
            F_XmlTreeView.KeyDown += XmlTreeView_SearchKeyDown;

            searchBox = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = Resources.xmlSearchPlaceholder,
                Margin = new Padding(3)
            };
            searchBox.TextChanged += (sender, e) => FindMatch(true, true);
            searchBox.KeyDown += SearchBox_KeyDown;

            searchStatus = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(6, 3, 6, 3)
            };

            Button previousButton = CreateSearchButton("▲", Resources.xmlSearchPrevious);
            previousButton.Click += (sender, e) => FindMatch(false, false);

            Button nextButton = CreateSearchButton("▼", Resources.xmlSearchNext);
            nextButton.Click += (sender, e) => FindMatch(true, false);

            Button closeButton = CreateSearchButton("×", Resources.xmlSearchClose);
            closeButton.Click += (sender, e) => HideSearch();

            searchBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 5,
                RowCount = 1,
                Margin = new Padding(0),
                Visible = false
            };
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            searchBar.Controls.Add(searchBox, 0, 0);
            searchBar.Controls.Add(searchStatus, 1, 0);
            searchBar.Controls.Add(previousButton, 2, 0);
            searchBar.Controls.Add(nextButton, 3, 0);
            searchBar.Controls.Add(closeButton, 4, 0);

            tableLayoutPanel1.Controls.Add(searchBar, 0, SearchRow);
        }

        private Button CreateSearchButton(string text, string toolTip)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(1, 3, 1, 3),
                UseVisualStyleBackColor = true
            };
            searchTips.SetToolTip(button, toolTip);
            return button;
        }

        /*
         * Enter finds the next match, Shift+Enter the previous match, and Esc closes the
         * bar. The key does not go on to the text box, because a text box with one line
         * makes a sound for Enter.
         */
        private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                FindMatch(!e.Shift, false);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                HideSearch();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        /* Esc in the tree also closes the bar, because the user can click into the tree during the search. */
        private void XmlTreeView_SearchKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && IsSearchVisible)
            {
                HideSearch();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        /*
         * Selects the next or the previous node that contains the search text. The search
         * starts at the selected node and continues at the other end of the tree.
         *
         * The method makes the list of the matches each time again. The tree of an invoice
         * has some hundred nodes, thus this is fast. And a list that the panel keeps can
         * be wrong after the panel shows a new tree.
         *
         * includeCurrent is true while the user types: the selected node stays selected
         * if it still contains the longer text.
         */
        private void FindMatch(bool forward, bool includeCurrent)
        {
            if (searchBox == null || searchStatus == null)
            {
                return;
            }

            string text = searchBox.Text;
            if (text.Length == 0)
            {
                searchStatus.Text = string.Empty;
                searchBox.BackColor = SystemColors.Window;
                return;
            }

            var nodes = new List<TreeNode>();
            CollectNodes(F_XmlTreeView.Nodes, nodes);

            int current = F_XmlTreeView.SelectedNode != null ? nodes.IndexOf(F_XmlTreeView.SelectedNode) : -1;

            var matches = new List<int>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Text.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                {
                    matches.Add(i);
                }
            }

            if (matches.Count == 0)
            {
                searchStatus.Text = Resources.xmlSearchNoMatch;
                searchBox.BackColor = NoMatchColor;
                return;
            }

            int found;
            if (forward)
            {
                int start = includeCurrent ? current : current + 1;
                found = matches.FindIndex(i => i >= start);
                if (found < 0)
                {
                    found = 0;
                }
            }
            else
            {
                found = matches.FindLastIndex(i => i < current);
                if (found < 0)
                {
                    found = matches.Count - 1;
                }
            }

            TreeNode node = nodes[matches[found]];
            F_XmlTreeView.SelectedNode = node;
            node.EnsureVisible();

            searchStatus.Text = string.Format(Resources.xmlSearchMatch, found + 1, matches.Count);
            searchBox.BackColor = SystemColors.Window;
        }

        /* Puts all nodes into the list in the sequence of the screen, from top to bottom. */
        private static void CollectNodes(TreeNodeCollection collection, List<TreeNode> nodes)
        {
            foreach (TreeNode node in collection)
            {
                nodes.Add(node);
                CollectNodes(node.Nodes, nodes);
            }
        }

        /*
         * The root node of the tree. It keeps the parsed document, because the location
         * of a finding is an XPath, and the tree nodes do not know their namespaces.
         */
        private sealed class DocumentTreeNode : TreeNode
        {
            public DocumentTreeNode(string text, XmlDocument document) : base(text)
            {
                Document = document;
            }

            public XmlDocument Document { get; }
        }

        /*
         * Gives the tree node for the location of a finding (an XPath), or null if the
         * location is empty or the node is not in the tree.
         *
         * The tree has the same structure as the document: each XML node of an element
         * is one child of its tree node, in the same sequence. Only an element with text
         * content is one node without children (see ConstructNode). Thus the path of
         * child numbers from the root element leads to the tree node. A node inside such
         * a leaf, for example its text or an attribute, gives the leaf.
         */
        public TreeNode? FindLocation(string? location)
        {
            if (F_XmlTreeView.Nodes.Count == 0 || F_XmlTreeView.Nodes[0] is not DocumentTreeNode root)
            {
                return null;
            }

            XmlNode? node = FindingLocation.Resolve(root.Document, location);
            if (node is XmlAttribute attribute)
            {
                node = attribute.OwnerElement;
            }

            XmlElement? rootElement = root.Document.DocumentElement;
            var path = new Stack<int>();
            while (node != null && node != rootElement)
            {
                XmlNode? parent = node.ParentNode;
                if (parent == null || parent is XmlDocument)
                {
                    /* The node is not below the root element, for example a comment before it. */
                    return null;
                }

                path.Push(ChildIndex(parent, node));
                node = parent;
            }

            if (node == null)
            {
                return null;
            }

            TreeNode treeNode = root;
            foreach (int index in path)
            {
                if (index >= treeNode.Nodes.Count)
                {
                    break;
                }
                treeNode = treeNode.Nodes[index];
            }
            return treeNode;
        }

        /*
         * Selects a node of FindLocation and scrolls it into view. The focus does not
         * change, thus the user can go on in the list of the findings.
         */
        public void SelectNode(TreeNode node)
        {
            F_XmlTreeView.HideSelection = false;
            F_XmlTreeView.SelectedNode = node;
            node.EnsureVisible();
        }

        private static int ChildIndex(XmlNode parent, XmlNode child)
        {
            int index = 0;
            foreach (XmlNode node in parent.ChildNodes)
            {
                if (node == child)
                {
                    return index;
                }
                index++;
            }
            return -1;
        }
    }
}
