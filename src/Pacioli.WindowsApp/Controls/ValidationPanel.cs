using Pacioli.Language.Resources;
using Pacioli.Validation;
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
     */
    public sealed class ValidationPanel : UserControl
    {
        public static readonly Color ValidColor = Color.FromArgb(46, 125, 50);
        public static readonly Color WarningColor = Color.FromArgb(230, 126, 0);
        public static readonly Color InvalidColor = Color.FromArgb(198, 40, 40);
        public static readonly Color NeutralColor = Color.SlateGray;

        private readonly Label titleLabel = new();
        private readonly Label summaryLabel = new();
        private readonly Button startButton = new();
        private readonly CheckBox showNoticesBox = new();
        private readonly ListView findingsList = new();
        private readonly ContextMenuStrip listMenu = new();

        private ValidationResult? result;

        /* The user asks for a validation. */
        public event EventHandler? StartRequested;

        public ValidationPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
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

            showNoticesBox.AutoSize = true;
            showNoticesBox.Text = Resources.validationShowNotices;
            showNoticesBox.Margin = new Padding(12, 8, 3, 3);
            showNoticesBox.CheckedChanged += (sender, e) => FillList();

            tools.Controls.Add(startButton);
            tools.Controls.Add(showNoticesBox);

            findingsList.Dock = DockStyle.Fill;
            findingsList.View = View.Details;
            findingsList.FullRowSelect = true;
            findingsList.GridLines = true;
            findingsList.ShowItemToolTips = true;
            findingsList.HideSelection = false;
            findingsList.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            findingsList.Columns.Add(Resources.validationColSeverity);
            findingsList.Columns.Add(Resources.validationColRule);
            findingsList.Columns.Add(Resources.validationColMessage);
            findingsList.Columns.Add(Resources.validationColPart);
            findingsList.KeyDown += FindingsList_KeyDown;
            findingsList.ClientSizeChanged += (sender, e) => FitColumns();

            listMenu.Items.Add(Resources.validationCopy, null, (sender, e) => CopySelection());
            findingsList.ContextMenuStrip = listMenu;

            layout.Controls.Add(titleLabel, 0, 0);
            layout.Controls.Add(summaryLabel, 0, 1);
            layout.Controls.Add(tools, 0, 2);
            layout.Controls.Add(findingsList, 0, 3);

            Controls.Add(layout);

            SetNotRun();
        }

        public void SetNotRun()
        {
            result = null;
            ShowSummary(Resources.validationNotRun, NeutralColor);
            startButton.Enabled = true;
            findingsList.Items.Clear();
        }

        public void SetRunning()
        {
            result = null;
            ShowSummary(Resources.validationRunning, NeutralColor);
            startButton.Enabled = false;
            findingsList.Items.Clear();
        }

        public void SetFailed(Exception error)
        {
            result = null;
            ShowSummary(string.Format(Resources.validationFailed, error.Message), InvalidColor);
            startButton.Enabled = true;
            findingsList.Items.Clear();
        }

        public void SetResult(ValidationResult validationResult)
        {
            result = validationResult;
            startButton.Enabled = true;

            var text = new StringBuilder();
            text.AppendLine(StateText(validationResult));
            text.AppendLine(string.Format(Resources.validationCounts,
                validationResult.ErrorCount, validationResult.WarningCount, validationResult.NoticeCount));

            if (validationResult.Xml?.Profile != null)
            {
                text.AppendLine(string.Format(Resources.validationProfile, validationResult.Xml.Profile));
            }

            if (validationResult.IsPdf)
            {
                text.AppendLine(string.Format(Resources.validationPdfA,
                    validationResult.Pdf?.PdfAClaim ?? Resources.validationPdfANone));
            }

            ShowSummary(text.ToString().TrimEnd(), StateColor(validationResult));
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
         * resolution of the screen, thus the widths are in logical units. The message
         * gets the rest of the width.
         */
        private void FitColumns()
        {
            int severity = LogicalToDeviceUnits(110);
            int rule = LogicalToDeviceUnits(170);
            int part = LogicalToDeviceUnits(50);
            int message = Math.Max(LogicalToDeviceUnits(200), findingsList.ClientSize.Width - severity - rule - part);

            findingsList.Columns[0].Width = severity;
            findingsList.Columns[1].Width = rule;
            findingsList.Columns[2].Width = message;
            findingsList.Columns[3].Width = part;
        }

        private void ShowSummary(string text, Color color)
        {
            summaryLabel.Text = text;
            summaryLabel.BackColor = color;
        }

        private void FillList()
        {
            findingsList.BeginUpdate();
            findingsList.Items.Clear();

            if (result != null)
            {
                foreach (var (finding, part) in Findings(result))
                {
                    if (finding.Severity == Severity.Notice && !showNoticesBox.Checked)
                    {
                        continue;
                    }

                    var item = new ListViewItem(SeverityText(finding.Severity))
                    {
                        ForeColor = SeverityColor(finding.Severity),
                        ToolTipText = ToolTip(finding),
                        Tag = finding
                    };
                    item.SubItems.Add(finding.RuleId);
                    item.SubItems.Add(finding.Message);
                    item.SubItems.Add(part);
                    findingsList.Items.Add(item);
                }

                if (findingsList.Items.Count == 0)
                {
                    findingsList.Items.Add(new ListViewItem(string.Empty) { SubItems = { string.Empty, Resources.validationNoFindings } });
                }
            }

            findingsList.EndUpdate();
        }

        /* The findings, the most serious first; inside a severity, the order of the check. */
        private static IEnumerable<(ValidationFinding Finding, string Part)> Findings(ValidationResult validationResult)
        {
            var all = validationResult.FileFindings.Select(f => (f, string.Empty))
                .Concat((validationResult.Pdf?.Findings ?? Array.Empty<ValidationFinding>()).Select(f => (f, Resources.validationPartPdf)))
                .Concat((validationResult.Xml?.Findings ?? Array.Empty<ValidationFinding>()).Select(f => (f, Resources.validationPartXml)));

            return all.OrderByDescending(entry => entry.Item1.Severity);
        }

        private static string ToolTip(ValidationFinding finding)
        {
            var text = new StringBuilder(finding.Message);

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

        private static string SeverityText(Severity severity) => severity switch
        {
            Severity.Notice => Resources.validationSeverityNotice,
            Severity.Warning => Resources.validationSeverityWarning,
            Severity.Error => Resources.validationSeverityError,
            Severity.Fatal => Resources.validationSeverityFatal,
            _ => Resources.validationSeverityException
        };

        private static Color SeverityColor(Severity severity) => severity switch
        {
            Severity.Notice => Color.DimGray,
            Severity.Warning => WarningColor,
            _ => InvalidColor
        };

        private void FindingsList_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                CopySelection();
                e.Handled = true;
            }
        }

        /* Copies the selected findings as text, one line per finding. */
        private void CopySelection()
        {
            var text = new StringBuilder();

            foreach (ListViewItem item in findingsList.SelectedItems)
            {
                if (item.Tag is ValidationFinding finding)
                {
                    text.Append(SeverityText(finding.Severity)).Append('\t')
                        .Append(finding.RuleId).Append('\t')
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
