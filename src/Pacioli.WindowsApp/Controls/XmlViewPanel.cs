using System;
using Pacioli.WindowsApp.Util;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace Pacioli.WindowsApp.Controls
{
    public partial class XmlViewPanel : UserControl
    {
        private static Color ElementNameColor => Theme.Colors.XmlElementName;
        private static Color AttributeNameColor => Theme.Colors.XmlAttributeName;
        private static Color AttributeValueColor => Theme.Colors.XmlAttributeValue;
        private static Color TextContentColor => Theme.Colors.XmlText;
        private static Color PunctuationColor => Theme.Colors.XmlText;
        private const float ContentFontSizeIncrease = 2f;
        private const string LineBreakMark = " ↵ ";
        private static readonly string[] LineBreaks = { "\r\n", "\r", "\n" };

        /* The font of the names and the attributes, and the larger bold font of a content. */
        private readonly Font _nameFont;
        private readonly Font _contentFont;

        private sealed record XmlTextSegment(string Text, Color Color, bool Bold);

        public XmlViewPanel()
        {
            InitializeComponent();
            _nameFont = new Font(F_XmlTreeView.Font, F_XmlTreeView.Font.Style);
            _contentFont = new Font(_nameFont.FontFamily, _nameFont.Size + ContentFontSizeIncrease, FontStyle.Bold);

            /*
             * The tree view measures the width of each node from its Text in the font of
             * the tree view, also if the node has a NodeFont. That width sets the range of
             * the horizontal scroll bar. DrawNode shows a content in the larger bold font,
             * thus with the smaller font as font of the tree view, the measured width was
             * too small: the end of a long value was cut off, and the scroll bar did not
             * come, or it stopped too early. With the larger font as font of the tree view,
             * the measured width is at least the width on the screen. DrawNode uses the
             * smaller font for the names itself.
             */
            F_XmlTreeView.Font = _contentFont;
            F_XmlTreeView.ItemHeight = Math.Max(_nameFont.Height, _contentFont.Height) + 4;
        }

        public void LoadXml(Stream xmlStream)
        {
            ShowTree(BuildTree(xmlStream));
        }

        /*
         * Reads the XML and makes the nodes of the tree, or null for a document without
         * a root element.
         *
         * The method touches no control, thus it can run on a background thread. A large
         * invoice then does not stop the window. A node that is not in a tree view has no
         * window handle, thus it does not belong to the UI thread yet.
         */
        public static TreeNode? BuildTree(Stream xmlStream)
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(xmlStream);

            var root = doc.DocumentElement;
            if (root == null)
            {
                return null;
            }

            /* The root node keeps the document for the locations of the findings (see XmlViewPanel.Search.cs). */
            var rootNode = new DocumentTreeNode(root.Name, doc)
            {
                Tag = new List<XmlTextSegment> { new(root.Name, ElementNameColor, false) }
            };
            foreach (XmlNode childNode in root.ChildNodes)
            {
                rootNode.Nodes.Add(ConstructNode(childNode));
            }
            return rootNode;
        }

        /* Puts the nodes of BuildTree into the tree view. Only on the UI thread. */
        public void ShowTree(TreeNode? rootNode)
        {
            F_XmlTreeView.BeginUpdate();
            F_XmlTreeView.Nodes.Clear();
            if (rootNode != null)
            {
                F_XmlTreeView.Nodes.Add(rootNode);
                rootNode.ExpandAll();
            }
            F_XmlTreeView.EndUpdate();
        }

        private static TreeNode ConstructNode(XmlNode xmlNode)
        {
            var segments = new List<XmlTextSegment> { new(xmlNode.Name, ElementNameColor, false) };

            List<XmlTextSegment>? contentSegments = GetTextContentSegments(xmlNode);

            if (contentSegments != null)
            {
                segments.AddRange(contentSegments);
                var textNode = new TreeNode(BuildPlainText(segments)) { Tag = segments };
                return textNode;
            }

            var tn = new TreeNode(xmlNode.Name) { Tag = segments };
            foreach (XmlNode node in xmlNode.ChildNodes)
            {
                TreeNode n = ConstructNode(node);
                tn.Nodes.Add(n);
            }
            return tn;
        }

        private static string BuildPlainText(IEnumerable<XmlTextSegment> segments)
        {
            var sb = new StringBuilder();
            foreach (var segment in segments)
            {
                sb.Append(segment.Text);
            }
            return sb.ToString();
        }

        private void F_XmlTreeView_DrawNode(object? sender, DrawTreeNodeEventArgs e)
        {
            if (e.Node?.Tag is not List<XmlTextSegment> segments)
            {
                e.DrawDefault = true;
                return;
            }

            bool isSelected = (e.State & TreeNodeStates.Selected) != 0;

            /*
             * The bounds of a node are a little wider than its text, because the tree view
             * measures the full text in the larger font (see the constructor). Thus the
             * selection covers only the drawn text, and the rest of the bounds gets the
             * background of the tree view.
             */
            var parts = new List<(XmlTextSegment Segment, Font Font, int Width)>();
            int textWidth = 0;
            foreach (var segment in segments)
            {
                if (string.IsNullOrEmpty(segment.Text))
                {
                    continue;
                }

                Font font = segment.Bold ? _contentFont : _nameFont;
                int width = TextRenderer.MeasureText(e.Graphics, segment.Text, font, new Size(int.MaxValue, e.Bounds.Height), TextFormatFlags.NoPadding).Width;
                parts.Add((segment, font, width));
                textWidth += width;
            }

            using (var backBrush = new SolidBrush(F_XmlTreeView.BackColor))
            {
                e.Graphics.FillRectangle(backBrush, e.Bounds);
            }

            var textBounds = new Rectangle(e.Bounds.Left, e.Bounds.Top, Math.Max(1, textWidth), e.Bounds.Height);
            if (isSelected)
            {
                e.Graphics.FillRectangle(SystemBrushes.Highlight, textBounds);
            }

            int x = e.Bounds.Left;
            foreach (var (segment, font, width) in parts)
            {
                Color color = isSelected ? SystemColors.HighlightText : segment.Color;
                int y = e.Bounds.Top + (e.Bounds.Height - font.Height) / 2;
                TextRenderer.DrawText(e.Graphics, segment.Text, font, new Point(x, y), color, TextFormatFlags.NoPadding);
                x += width;
            }

            if (isSelected && e.Node.TreeView is { Focused: true })
            {
                using var pen = new Pen(SystemColors.ControlText) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
                e.Graphics.DrawRectangle(pen, textBounds.Left, textBounds.Top, textBounds.Width - 1, textBounds.Height - 1);
            }
        }

        private void LoadXmlNode(XmlNode xmlNode, TreeNode treeNode)
        {
            foreach (XmlNode childNode in xmlNode.ChildNodes)
            {
                StringBuilder nodeText = new StringBuilder(childNode.Name);

                string? textContent = GetTextContent(childNode);

                if (textContent != null)
                {
                    nodeText.Append($": {textContent}");
                }

                if (!string.IsNullOrWhiteSpace(childNode.InnerText) && childNode.ChildNodes.Count == 0)
                {
                    nodeText.Append($": {childNode.InnerText}");
                }

                if (childNode.Attributes != null)
                {
                    foreach (XmlAttribute attr in childNode.Attributes)
                    {
                        nodeText.Append($" @{attr.Name}={attr.Value}");
                    }
                }

                var childTreeNode = new TreeNode(nodeText.ToString());
                treeNode.Nodes.Add(childTreeNode);

                //if (textContent == null)
                {
                    LoadXmlNode(childNode, childTreeNode);
                }
            }
        }

        private static List<XmlTextSegment>? GetTextContentSegments(XmlNode xmlNode)
        {
            List<XmlTextSegment>? segments = null;

            foreach (XmlNode childNode in xmlNode.ChildNodes)
            {
                if (!string.IsNullOrWhiteSpace(childNode.InnerText) && childNode.ChildNodes.Count == 0)
                {
                    segments ??= new List<XmlTextSegment>();
                    AddTextContent(segments, childNode.InnerText);

                    if (xmlNode.Attributes != null)
                    {
                        foreach (XmlAttribute attr in xmlNode.Attributes)
                        {
                            segments.Add(new XmlTextSegment(" @", PunctuationColor, false));
                            segments.Add(new XmlTextSegment(attr.Name, AttributeNameColor, false));
                            segments.Add(new XmlTextSegment("=", PunctuationColor, false));
                            segments.Add(new XmlTextSegment(attr.Value, AttributeValueColor, false));
                        }
                    }
                }
            }

            return segments;
        }

        /*
         * A node of the tree view has the height of one line. A text with line breaks was
         * drawn on more lines, and the nodes below covered these lines. Thus the text
         * stays on one line, and a grey mark shows each line break.
         */
        private static void AddTextContent(List<XmlTextSegment> segments, string text)
        {
            string[] lines = text.Split(LineBreaks, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    segments.Add(new XmlTextSegment(LineBreakMark, ElementNameColor, false));
                }
                string line = lines[i].Replace('\t', ' ');
                segments.Add(new XmlTextSegment(i == 0 ? $" {line}" : line, TextContentColor, true));
            }
        }

        private string? GetTextContent(XmlNode xmlNode)
        {
            bool isText = false;
            StringBuilder content = new StringBuilder();
            foreach (XmlNode childNode in xmlNode.ChildNodes)
            {
                if (!string.IsNullOrWhiteSpace(childNode.InnerText) && childNode.ChildNodes.Count == 0)
                {
                    content.Append($" {childNode.InnerText}");
                    isText = true;
                }
            }
            return isText ? content.ToString() : null;
        }

    }
}
