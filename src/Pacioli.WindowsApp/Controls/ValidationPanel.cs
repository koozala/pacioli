using Pacioli.Language.Resources;
using Pacioli.Validation;
using Pacioli.Validation.Rules;
using Pacioli.WindowsApp.Util;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * Shows the result of the validation of one document: a summary at the top and the
     * list of the findings below it.
     *
     * The panel does not validate. RecordPanel starts the validation in the background
     * and gives the result to the panel. The button "Validate now" asks RecordPanel for a
     * validation, for example if the user switched off the automatic validation.
     *
     * The notices are hidden at the start. A BASIC or EN 16931 invoice gets each finding
     * of the XRechnung rules as a notice, thus the list would be long without a value
     * for most users.
     *
     * Most users are accountants and not XML experts. Thus each finding shows a plain
     * explanation from the rule catalog (Pacioli.Validation.Rules) if the catalog has
     * one, and the list groups the findings by the part of the invoice. The search box
     * filters the list only; the summary and the state of the tab always count all
     * findings of the result.
     *
     * Below the list, a box shows the full text of the selected finding. A splitter is
     * between the list and the box, thus the user can make the box higher.
     */
    public sealed class ValidationPanel : UserControl
    {
        public static readonly Color ValidColor = Color.FromArgb(46, 125, 50);
        public static readonly Color WarningColor = Color.FromArgb(230, 126, 0);
        public static readonly Color InvalidColor = Color.FromArgb(198, 40, 40);
        public static Color NeutralColor => Theme.Colors.NeutralButton;

        private readonly Label titleLabel = new();
        private readonly Label summaryLabel = new();
        private readonly Button startButton = new();
        private readonly Button copyReportButton = new();
        private readonly CheckBox showNoticesBox = new();
        private readonly CheckBox groupByAreaBox = new();
        private readonly TextBox searchBox = new();
        private readonly Label filterLabel = new();
        private readonly ListView findingsList = new();
        private readonly ContextMenuStrip listMenu = new();
        private readonly TextBox detailBox = new();
        private readonly LinkLabel detailLink = new();

        /*
         * The list is above the detail. The user drags the splitter between them to give
         * the detail more height. The detail keeps its height if the panel changes its size.
         */
        private readonly SplitContainer listAndDetail = new();
        private bool splitterSet;

        /* The heights in logical units; SetSplitter scales them with the DPI. */
        private const int DetailHeight = 130;
        private const int MinListHeight = 80;
        private const int MinDetailHeight = 50;

        private ValidationResult? result;

        /* The findings of the result with explanation and part, made once per result. */
        private List<FindingEntry> entries = new();

        /* The user asks for a validation. */
        public event EventHandler? StartRequested;

        /*
         * The user asks for the node of a finding in the XML view (double-click or Enter
         * on a finding). The argument is the XPath of ValidationFinding.Location; it can be
         * empty. The parent shows the node, because the XML view is not in this panel.
         */
        public event EventHandler<string>? LocationRequested;

        public ValidationPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            titleLabel.Dock = DockStyle.Fill;
            titleLabel.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            titleLabel.Text = Resources.validationTitle;
            titleLabel.TextAlign = ContentAlignment.MiddleCenter;

            summaryLabel.Dock = DockStyle.Fill;
            summaryLabel.AutoSize = true;
            summaryLabel.Padding = new Padding(8);
            summaryLabel.Margin = new Padding(3);
            summaryLabel.ForeColor = Color.White;
            summaryLabel.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            RoundedCorners.Apply(summaryLabel);

            var tools = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            startButton.AutoSize = true;
            startButton.Text = Resources.validationStart;
            startButton.Click += (sender, e) => StartRequested?.Invoke(this, EventArgs.Empty);

            copyReportButton.AutoSize = true;
            copyReportButton.Text = Resources.validationCopyReport;
            copyReportButton.Click += (sender, e) => CopyReport();

            showNoticesBox.AutoSize = true;
            showNoticesBox.Text = Resources.validationShowNotices;
            showNoticesBox.Margin = new Padding(12, 8, 3, 3);
            showNoticesBox.CheckedChanged += (sender, e) => FillList();

            groupByAreaBox.AutoSize = true;
            groupByAreaBox.Text = Resources.validationGroupByArea;
            groupByAreaBox.Margin = new Padding(12, 8, 3, 3);
            groupByAreaBox.Checked = true;
            groupByAreaBox.CheckedChanged += (sender, e) => FillList();

            tools.Controls.Add(startButton);
            tools.Controls.Add(copyReportButton);
            tools.Controls.Add(showNoticesBox);
            tools.Controls.Add(groupByAreaBox);

            /* The search filters while the user types. Esc clears it. */
            var search = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1
            };
            search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            search.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            searchBox.Dock = DockStyle.Fill;
            searchBox.PlaceholderText = Resources.validationSearchPlaceholder;
            searchBox.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            searchBox.TextChanged += (sender, e) => FillList();
            searchBox.KeyDown += SearchBox_KeyDown;

            filterLabel.AutoSize = true;
            filterLabel.Anchor = AnchorStyles.Left;
            filterLabel.Margin = new Padding(6, 3, 3, 3);
            filterLabel.Font = new Font("Segoe UI", 10F, FontStyle.Regular);

            search.Controls.Add(searchBox, 0, 0);
            search.Controls.Add(filterLabel, 1, 0);

            findingsList.Dock = DockStyle.Fill;
            findingsList.View = View.Details;
            findingsList.FullRowSelect = true;
            findingsList.GridLines = true;
            findingsList.ShowItemToolTips = true;
            findingsList.HideSelection = false;
            findingsList.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            findingsList.Columns.Add(Resources.validationColSeverity);
            findingsList.Columns.Add(Resources.validationColRule);
            findingsList.Columns.Add(Resources.validationExplanation);
            findingsList.Columns.Add(Resources.validationColMessage);
            findingsList.Columns.Add(Resources.validationArea);
            findingsList.Columns.Add(Resources.validationColPart);
            findingsList.KeyDown += FindingsList_KeyDown;
            findingsList.ItemActivate += FindingsList_ItemActivate;
            findingsList.SelectedIndexChanged += (sender, e) => ShowDetail(SelectedEntry());
            findingsList.ClientSizeChanged += (sender, e) => FitColumns();

            var copySelectionItem = listMenu.Items.Add(Resources.validationCopy, null, (sender, e) => CopySelection());
            var copyReportItem = listMenu.Items.Add(Resources.validationCopyReport, null, (sender, e) => CopyReport());
            var openRuleTextItem = listMenu.Items.Add(Resources.validationOpenRuleText, null, (sender, e) => OpenLink(SelectedEntry()?.Link));
            listMenu.Opening += (sender, e) =>
            {
                copySelectionItem.Enabled = findingsList.SelectedItems.Count > 0;
                copyReportItem.Enabled = result != null;
                openRuleTextItem.Enabled = SelectedEntry()?.Link != null;
            };
            findingsList.ContextMenuStrip = listMenu;

            /* The full text of the selected finding, and the link to the rule text. */
            var detail = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            detail.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            detailBox.Dock = DockStyle.Fill;
            detailBox.Multiline = true;
            detailBox.ReadOnly = true;
            detailBox.WordWrap = true;
            detailBox.ScrollBars = ScrollBars.Vertical;
            detailBox.BackColor = SystemColors.Window;
            detailBox.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            detailLink.AutoSize = true;
            detailLink.Margin = new Padding(3, 3, 3, 6);
            detailLink.Visible = false;
            detailLink.LinkClicked += (sender, e) => OpenLink(detailLink.Tag as string);

            detail.Controls.Add(detailBox, 0, 0);
            detail.Controls.Add(detailLink, 0, 1);

            layout.Controls.Add(titleLabel, 0, 0);
            layout.Controls.Add(summaryLabel, 0, 1);
            layout.Controls.Add(tools, 0, 2);
            layout.Controls.Add(search, 0, 3);
            listAndDetail.Dock = DockStyle.Fill;
            listAndDetail.Orientation = Orientation.Horizontal;
            listAndDetail.FixedPanel = FixedPanel.Panel2;
            listAndDetail.SplitterWidth = 6;
            listAndDetail.TabStop = false;
            listAndDetail.Margin = new Padding(3);
            listAndDetail.Panel1.Controls.Add(findingsList);
            listAndDetail.Panel2.Controls.Add(detail);
            listAndDetail.SizeChanged += (sender, e) => SetSplitter();

            layout.Controls.Add(listAndDetail, 0, 4);

            Controls.Add(layout);

            SetNotRun();
        }

        public void SetNotRun()
        {
            result = null;
            ShowSummary(Resources.validationNotRun, NeutralColor);
            startButton.Enabled = true;
            copyReportButton.Enabled = false;
            ClearList();
        }

        public void SetRunning()
        {
            result = null;
            ShowSummary(Resources.validationRunning, NeutralColor);
            startButton.Enabled = false;
            copyReportButton.Enabled = false;
            ClearList();
        }

        public void SetFailed(Exception error)
        {
            result = null;
            ShowSummary(string.Format(Resources.validationFailed, error.Message), InvalidColor);
            startButton.Enabled = true;
            copyReportButton.Enabled = false;
            ClearList();
        }

        public void SetResult(ValidationResult validationResult)
        {
            result = validationResult;
            startButton.Enabled = true;
            copyReportButton.Enabled = true;

            var text = new StringBuilder();
            text.AppendLine(StateText(validationResult));
            text.AppendLine(string.Format(Resources.validationCounts,
                validationResult.ErrorCount, validationResult.WarningCount, validationResult.NoticeCount));

            if (validationResult.Xml?.Profile != null)
            {
                text.AppendLine(string.Format(Resources.validationProfile, ProfileNames.DisplayName(validationResult.Xml.Profile)));
            }

            if (validationResult.IsPdf)
            {
                text.AppendLine(string.Format(Resources.validationPdfA,
                    validationResult.Pdf?.PdfAClaim ?? Resources.validationPdfANone));
            }

            ShowSummary(text.ToString().TrimEnd(), StateColor(validationResult));
            entries = FindingEntry.Create(validationResult);
            FillList();
        }

        /* The short text of the state, for example "Invalid, 3 errors". */
        public static string StateText(ValidationResult validationResult)
        {
            if (!validationResult.IsValid)
            {
                return string.Format(Resources.validationInvalid, validationResult.ErrorCount);
            }

            return validationResult.WarningCount > 0
                ? string.Format(Resources.validationValidWithWarnings, validationResult.WarningCount)
                : Resources.validationValid;
        }

        public static Color StateColor(ValidationResult validationResult)
        {
            if (!validationResult.IsValid)
            {
                return InvalidColor;
            }

            return validationResult.WarningCount > 0 ? WarningColor : ValidColor;
        }

        /*
         * The widths of the columns. The list view does not scale its columns with the
         * resolution of the screen, thus the widths are in logical units. The explanation
         * and the message share the rest of the width; the explanation gets more, because
         * it is the text for the user.
         */
        private void FitColumns()
        {
            int severity = LogicalToDeviceUnits(100);
            int rule = LogicalToDeviceUnits(150);
            int area = LogicalToDeviceUnits(130);
            int part = LogicalToDeviceUnits(45);
            int rest = Math.Max(LogicalToDeviceUnits(300), findingsList.ClientSize.Width - severity - rule - area - part);
            int explanation = rest * 55 / 100;

            findingsList.Columns[0].Width = severity;
            findingsList.Columns[1].Width = rule;
            findingsList.Columns[2].Width = explanation;
            findingsList.Columns[3].Width = rest - explanation;
            findingsList.Columns[4].Width = area;
            findingsList.Columns[5].Width = part;
        }

        /*
         * Sets the start height of the detail and the minimum heights of the two parts, one
         * time when the split container has a sufficient height. The SplitContainer throws
         * an InvalidOperationException if the minimum heights do not fit into its height,
         * thus the values cannot go into the constructor.
         */
        private void SetSplitter()
        {
            if (splitterSet)
            {
                return;
            }

            int minList = LogicalToDeviceUnits(MinListHeight);
            int minDetail = LogicalToDeviceUnits(MinDetailHeight);
            int available = listAndDetail.Height - listAndDetail.SplitterWidth;

            if (available < minList + minDetail)
            {
                return;
            }

            splitterSet = true;
            int detailHeight = Math.Min(LogicalToDeviceUnits(DetailHeight), available - minList);
            listAndDetail.SplitterDistance = available - detailHeight;
            listAndDetail.Panel1MinSize = minList;
            listAndDetail.Panel2MinSize = minDetail;
        }

        private void ShowSummary(string text, Color color)
        {
            summaryLabel.Text = text;
            summaryLabel.BackColor = color;
        }

        private void ClearList()
        {
            entries = new List<FindingEntry>();
            findingsList.Items.Clear();
            findingsList.Groups.Clear();
            filterLabel.Text = string.Empty;
            ShowDetail(null);
        }

        /*
         * Fills the list from the entries. The list keeps the order of the entries (the
         * most serious first), also inside a group. Each item has the finding as Tag,
         * because FindingsList_ItemActivate and CopySelection read the finding from it.
         */
        private void FillList()
        {
            string filter = searchBox.Text.Trim();

            var shown = entries
                .Where(entry => entry.Finding.Severity != Severity.Notice || showNoticesBox.Checked)
                .ToList();
            int total = shown.Count;
            shown = shown.Where(entry => entry.Matches(filter)).ToList();

            findingsList.BeginUpdate();
            findingsList.Items.Clear();
            findingsList.Groups.Clear();
            findingsList.ShowGroups = groupByAreaBox.Checked;

            var groups = new Dictionary<InvoiceArea, ListViewGroup>();
            if (groupByAreaBox.Checked)
            {
                /* The groups in the order of InvoiceArea; a group without findings does not show. */
                foreach (var area in shown.Select(entry => entry.Area).Distinct().OrderBy(area => area))
                {
                    int count = shown.Count(entry => entry.Area == area);
                    var group = new ListViewGroup($"{FindingEntry.AreaName(area)} ({count})", HorizontalAlignment.Left);
                    groups.Add(area, group);
                    findingsList.Groups.Add(group);
                }
            }

            foreach (FindingEntry entry in shown)
            {
                ValidationFinding finding = entry.Finding;
                var item = new ListViewItem(SeverityText(finding.Severity))
                {
                    ForeColor = SeverityColor(finding.Severity),
                    ToolTipText = ToolTip(entry),
                    Tag = finding
                };
                item.SubItems.Add(finding.RuleId);
                item.SubItems.Add(entry.Explanation ?? string.Empty);
                item.SubItems.Add(finding.Message);
                item.SubItems.Add(entry.AreaText);
                item.SubItems.Add(entry.Part);

                if (groups.TryGetValue(entry.Area, out ListViewGroup? group))
                {
                    item.Group = group;
                }

                findingsList.Items.Add(item);
            }

            if (result != null && findingsList.Items.Count == 0)
            {
                string text = total > 0 ? Resources.validationNoMatches : Resources.validationNoFindings;
                findingsList.Items.Add(new ListViewItem(string.Empty) { SubItems = { string.Empty, text } });
            }

            findingsList.EndUpdate();

            filterLabel.Text = filter.Length > 0 ? string.Format(Resources.validationFilterCount, shown.Count, total) : string.Empty;
            ShowDetail(SelectedEntry());
        }

        /* The entry of the selected finding, or null. */
        private FindingEntry? SelectedEntry()
        {
            if (findingsList.SelectedItems.Count == 0 || findingsList.SelectedItems[0].Tag is not ValidationFinding finding)
            {
                return null;
            }

            return entries.FirstOrDefault(entry => ReferenceEquals(entry.Finding, finding));
        }

        /* Shows the full text of the entry below the list. */
        private void ShowDetail(FindingEntry? entry)
        {
            if (entry == null)
            {
                detailBox.Text = string.Empty;
                detailLink.Visible = false;
                detailLink.Tag = null;
                return;
            }

            ValidationFinding finding = entry.Finding;
            var text = new StringBuilder();

            if (entry.Explanation != null)
            {
                text.Append(Resources.validationExplanation).Append(": ").AppendLine(entry.Explanation).AppendLine();
            }

            text.Append(Resources.validationColMessage).Append(": ").AppendLine(finding.Message);
            text.Append(Resources.validationArea).Append(": ").AppendLine(entry.AreaText);

            if (!string.IsNullOrEmpty(finding.Location))
            {
                text.Append(Resources.validationReportLocation).Append(": ").AppendLine(finding.Location);
            }

            if (!string.IsNullOrEmpty(finding.Source))
            {
                text.Append(Resources.validationReportSource).Append(": ").AppendLine(finding.Source);
            }

            detailBox.Text = text.ToString().TrimEnd();

            detailLink.Tag = entry.Link;
            detailLink.Visible = entry.Link != null;
            detailLink.Text = $"{Resources.validationRuleText}: {entry.LinkName ?? entry.Link}";
        }

        /*
         * Opens the official rule text in the default browser. The links come from the
         * rule catalog only, and the method opens only https links.
         */
        private void OpenLink(string? link)
        {
            if (link == null || !Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this, string.Format(Resources.validationOpenLinkFailed, error.Message), Resources.validationTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /* The findings, the most serious first; inside a severity, the order of the check. */
        internal static IEnumerable<(ValidationFinding Finding, string Part)> Findings(ValidationResult validationResult)
        {
            var all = validationResult.FileFindings.Select(f => (f, string.Empty))
                .Concat((validationResult.Pdf?.Findings ?? Array.Empty<ValidationFinding>()).Select(f => (f, Resources.validationPartPdf)))
                .Concat((validationResult.Xml?.Findings ?? Array.Empty<ValidationFinding>()).Select(f => (f, Resources.validationPartXml)));

            return all.OrderByDescending(entry => entry.Item1.Severity);
        }

        /* The explanation first, because it is the text for the user; then the official data. */
        private static string ToolTip(FindingEntry entry)
        {
            ValidationFinding finding = entry.Finding;
            var text = new StringBuilder();

            if (entry.Explanation != null)
            {
                text.AppendLine(entry.Explanation).AppendLine();
            }

            text.Append(finding.Message);

            if (!string.IsNullOrEmpty(finding.Location))
            {
                text.AppendLine().Append(finding.Location);
            }

            if (!string.IsNullOrEmpty(finding.Source))
            {
                text.AppendLine().Append(finding.Source);
            }

            return text.ToString();
        }

        internal static string SeverityText(Severity severity) => severity switch
        {
            Severity.Notice => Resources.validationSeverityNotice,
            Severity.Warning => Resources.validationSeverityWarning,
            Severity.Error => Resources.validationSeverityError,
            Severity.Fatal => Resources.validationSeverityFatal,
            _ => Resources.validationSeverityException
        };

        private static Color SeverityColor(Severity severity) => severity switch
        {
            Severity.Notice => Theme.Colors.SubtleText,
            Severity.Warning => WarningColor,
            _ => InvalidColor
        };

        private void FindingsList_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                /* Without a selection, Ctrl+C copies the full report. */
                if (findingsList.SelectedItems.Count > 0)
                {
                    CopySelection();
                }
                else
                {
                    CopyReport();
                }

                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && searchBox.TextLength > 0)
            {
                /* Esc clears the search also when the list has the focus. */
                searchBox.Clear();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                searchBox.Clear();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down && findingsList.Items.Count > 0)
            {
                /* Arrow down goes from the search box into the list. */
                findingsList.Focus();
                if (findingsList.SelectedItems.Count == 0)
                {
                    findingsList.Items[0].Selected = true;
                    findingsList.Items[0].Focused = true;
                }
                e.Handled = true;
            }
        }

        /*
         * A double-click or Enter activates the items. The finding with the focus goes to
         * LocationRequested. The line "no findings" has no finding, thus nothing occurs.
         */
        private void FindingsList_ItemActivate(object? sender, EventArgs e)
        {
            ListViewItem? item = findingsList.FocusedItem ?? (findingsList.SelectedItems.Count > 0 ? findingsList.SelectedItems[0] : null);
            if (item?.Tag is ValidationFinding finding)
            {
                LocationRequested?.Invoke(this, finding.Location ?? string.Empty);
            }
        }

        /*
         * Copies the full result as a structured text report, for example to paste it into
         * a text editor or an e-mail. The report contains the notices only if the list
         * shows them.
         */
        private void CopyReport()
        {
            if (result != null)
            {
                Clipboard.SetText(ValidationTextReport.Create(result, showNoticesBox.Checked));
            }
        }

        /*
         * Copies the selected findings as text, one line per finding: severity, rule,
         * explanation (empty if none), message, location.
         */
        private void CopySelection()
        {
            var text = new StringBuilder();

            foreach (ListViewItem item in findingsList.SelectedItems)
            {
                if (item.Tag is ValidationFinding finding)
                {
                    string explanation = entries.FirstOrDefault(entry => ReferenceEquals(entry.Finding, finding))?.Explanation ?? string.Empty;

                    text.Append(SeverityText(finding.Severity)).Append('\t')
                        .Append(finding.RuleId).Append('\t')
                        .Append(explanation).Append('\t')
                        .Append(finding.Message);

                    if (!string.IsNullOrEmpty(finding.Location))
                    {
                        text.Append('\t').Append(finding.Location);
                    }

                    text.AppendLine();
                }
            }

            if (text.Length > 0)
            {
                Clipboard.SetText(text.ToString());
            }
        }
    }
}
