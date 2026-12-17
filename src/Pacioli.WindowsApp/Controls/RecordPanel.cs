using Pacioli.Config.Persistence;
using Pacioli.Language.Resources;
using Pacioli.Pdf.ERechnung;
using Pacioli.Pdf.Invoice;
using Pacioli.Preview.ImageGeneration;
using Pacioli.Validation;
using Pacioli.WindowsApp.Util;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Pacioli.WindowsApp.Controls
{
    public partial class RecordPanel : UserControl
    {
        /* Tells the parent that the user wants to close this document. */
        public event EventHandler? CloseRequested;

        /* Tells the parent that the validation of the document has a new state. */
        public event EventHandler? ValidationStateChanged;

        private readonly ToolTip closeButtonTip = new ToolTip();

        /* The button that shows the state of the validation and opens its view. */
        private readonly Button validationButton = new Button();

        /*
         * The area of the views: the rendered document, the original PDF, the XML and the
         * validation, with splitters between them. See InitializeViewArea.
         */
        private readonly ViewSplitPanel viewArea = new ViewSplitPanel();

        /* The shares of the widths of the views that all tabs use, or null. See UseViewWidths. */
        private ViewWidths? viewWidths;

        public RecordPanel()
        {
            InitializeComponent();

            FF_CloseButton.Text = Resources.Schliessen;
            closeButtonTip.SetToolTip(FF_CloseButton, Resources.DokumentSchliessen);

            InitializeViewArea();
            InitializeValidationButton();
            InitializeRoundedCorners();
            F_TablePanel.ControlAdded += TablePanel_ControlAdded;
            viewArea.Host(DocumentView.Validation).ControlAdded += TablePanel_ControlAdded;

            Disposed += RecordPanel_Disposed;
        }

        /*
         * Gives the panel the shares of the widths that all tabs use. The panel shows the
         * shares at once and follows each change, also a change from an other tab. The end
         * of a drag in this panel goes to the shares, thus to the database and to all tabs.
         * Without this call, the panel uses the default shares and keeps a drag for itself.
         */
        public void UseViewWidths(ViewWidths widths)
        {
            if (viewWidths != null)
            {
                viewWidths.Changed -= ViewWidths_Changed;
            }

            viewWidths = widths;
            viewWidths.Changed += ViewWidths_Changed;
            viewArea.SetShares(viewWidths.Shares);
        }

        private void ViewWidths_Changed(object? sender, EventArgs e)
        {
            if (viewWidths != null && !IsDisposed)
            {
                viewArea.SetShares(viewWidths.Shares);
            }
        }

        /*
         * Stops a load that still runs. The views of the PDF files go into the table only
         * at the end of the load, thus after a failed or stopped load they have no parent
         * that disposes them.
         *
         * The panel also stops to follow the shares of the widths. The shares live as long
         * as the main window, thus without this step they would keep the closed panel.
         */
        private void RecordPanel_Disposed(object? sender, EventArgs e)
        {
            loadCancellation.Cancel();

            if (viewWidths != null)
            {
                viewWidths.Changed -= ViewWidths_Changed;
                viewWidths = null;
            }

            if (docPanelDerived != null && docPanelDerived.Parent == null)
            {
                docPanelDerived.Dispose();
            }

            if (docPanelOriginal != null && docPanelOriginal.Parent == null)
            {
                docPanelOriginal.Dispose();
            }
        }

        /*
         * Puts the area of the views into the table.
         *
         * The table of the designer has five columns: the margin, the rendered document,
         * the original PDF, the XML, and the attachments. Now one column holds all views
         * (ViewSplitPanel), because the views get their widths from the shares of the user
         * and not from the percent widths of the table. Thus the code removes the columns
         * of the original PDF and the XML, and the designer file stays as it is.
         *
         * The views column and the attachments keep the ratio 60 : 10. Before, that ratio
         * applied to a document with one or two views; with more views the attachments got
         * a little less width.
         *
         * The area takes the drop of files like the rest of the panel.
         */
        private void InitializeViewArea()
        {
            F_TablePanel.SuspendLayout();

            F_TablePanel.ColumnStyles.RemoveAt(3);
            F_TablePanel.ColumnStyles.RemoveAt(2);
            F_TablePanel.ColumnCount = 3;
            F_TablePanel.ColumnStyles[1].SizeType = SizeType.Percent;
            F_TablePanel.ColumnStyles[1].Width = 60F;
            F_TablePanel.ColumnStyles[2].SizeType = SizeType.Percent;
            F_TablePanel.ColumnStyles[2].Width = 10F;

            F_TablePanel.SetCellPosition(F_AttachmentsPanel, new TableLayoutPanelCellPosition(2, 1));
            F_TablePanel.SetCellPosition(F_DragDropPanel, new TableLayoutPanelCellPosition(2, 2));
            F_TablePanel.SetColumnSpan(F_FileNameTb, 2);

            viewArea.Dock = DockStyle.Fill;
            F_TablePanel.Controls.Add(viewArea);
            F_TablePanel.SetCellPosition(viewArea, new TableLayoutPanelCellPosition(1, 1));
            F_TablePanel.SetRowSpan(viewArea, 2);

            viewArea.DragEnter += (sender, e) => OnDragEnter(e);
            viewArea.DragDrop += (sender, e) => OnDragDrop(e);
            viewArea.SharesCommitted += ViewArea_SharesCommitted;
            viewArea.ResetRequested += ViewArea_ResetRequested;

            F_TablePanel.ResumeLayout(true);
        }

        /* The end of a drag: the shares go to all tabs and to the database. */
        private void ViewArea_SharesCommitted(object? sender, IReadOnlyList<double> shares)
        {
            if (viewWidths != null)
            {
                viewWidths.Set(shares);
                viewArea.SetShares(viewWidths.Shares);
            }
        }

        /* "Standardbreiten" in the context menu of a splitter. */
        private void ViewArea_ResetRequested(object? sender, EventArgs e)
        {
            if (viewWidths != null)
            {
                viewWidths.Reset();
                viewArea.SetShares(viewWidths.Shares);
            }
            else
            {
                viewArea.SetShares(ViewWidths.DefaultShares);
            }
        }

        private void InitializeValidationButton()
        {
            validationButton.AutoSize = true;
            validationButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            validationButton.MinimumSize = new Size(112, 46);
            validationButton.ForeColor = Color.White;
            validationButton.BackColor = ValidationPanel.NeutralColor;
            validationButton.UseVisualStyleBackColor = false;
            validationButton.Text = Resources.validationButton;
            validationButton.Click += ValidationButton_Click;

            FF_ButtonPanel.Controls.Add(validationButton);
            FF_ButtonPanel.Controls.SetChildIndex(validationButton, FF_ButtonPanel.Controls.GetChildIndex(FF_CloseButton));
        }

        /*
         * The boxes get slightly rounded corners. The panels with a border get a small
         * inset, because their contents would otherwise cover the painted border.
         */
        private void InitializeRoundedCorners()
        {
            FF_ShowXmlButton.BackColor = Theme.Colors.XmlButton;
            FF_CloseButton.BackColor = Theme.Colors.NeutralButton;
            F_DragDropPanel.BackColor = Theme.Colors.DropZone;

            int inset = LogicalToDeviceUnits(RoundedCorners.Inset);
            F_AttachmentsPanel.Padding = new Padding(inset);
            F_DragDropPanel.Padding = new Padding(inset);

            RoundedCorners.Apply(F_AttachmentsPanel, border: true);
            RoundedCorners.Apply(F_DragDropPanel, border: true);
            RoundedCorners.Apply(FF_ShowXmlButton);
            RoundedCorners.Apply(FF_CloseButton);
            RoundedCorners.Apply(validationButton);
            RoundedCorners.Apply(loadingLabel, border: true);
        }

        public TableLayoutPanel FF_TablePanel
        {
            get { return F_TablePanel; }
        }

        public TextBox FF_FileNameTb
        {
            get { return F_FileNameTb; }
        }

        public Label FF_AttachmentInfoLbl
        {
            get { return attachmentInfoLbl; }
        }

        public Panel FF_DragDropPanel
        {
            get { return F_DragDropPanel; }
        }

        [DefaultValue(null)]
        public PdfToImageConverter? RenderedDoc { get; set; } = null;

        [DefaultValue(null)]
        public PdfToImageConverter? Original { get; set; } = null;

        [DefaultValue(null)]
        public string? PdfPath { get; set; } = null;

        DocViewPanel? docPanelDerived = null;
        DocViewPanel? docPanelOriginal = null;
        XmlViewPanel? docPanelXml = null;
        ValidationPanel? validationPanel = null;

        bool ShowXml = false;
        bool ShowValidation = false;

        /* The file of the document, for the validation. */
        private string? sourceFile;

        private bool validationRunning;

        /* The result of the last validation, or null. */
        public ValidationResult? ValidationResult { get; private set; }

        /* True while the validation runs. */
        public bool IsValidating => validationRunning;

        public DocViewPanel? DocPanelDerived { get { return docPanelDerived; } }
        public DocViewPanel? DocPanelOriginal { get { return docPanelOriginal; } }

        /*
         * The full path of the file of this document. The main window uses it to find a
         * document that is open already. It is set at the start of the load, thus a
         * document that still loads counts as open.
         */
        public string? FilePath { get; private set; }

        /*
         * True from the start of LoadFileAsync until the document is on the screen, or
         * until the load fails. During that time the panel has no content: no validation,
         * no save, no XML.
         */
        public bool IsLoading { get; private set; }

        /* Stops a load that still runs, when the user closes the document. */
        private readonly CancellationTokenSource loadCancellation = new CancellationTokenSource();

        /* The text in the place of the document while the document loads. */
        private readonly Label loadingLabel = new Label();

        private static readonly Font LoadingFont = new Font("Segoe UI", 14F, FontStyle.Regular, GraphicsUnit.Point);

        /*
         * Opens a document. The method gives control back to the UI thread at once: the
         * panel shows a text that tells the user that the document loads, and the slow
         * work runs in the background (see DocumentLoader). After the work, the panel
         * puts the content into its views on the UI thread.
         *
         * The task ends when the document is on the screen. It fails with the error of
         * the load, or with an OperationCanceledException if the user closed the document
         * before the end of the load.
         */
        public async Task LoadFileAsync(string fileName, string attachmentFolder)
        {
            FilePath = Path.GetFullPath(fileName);
            FF_FileNameTb.Text = fileName;

            CreateViews();

            IsLoading = true;
            ShowLoadingState();

            CancellationToken cancellation = loadCancellation.Token;
            try
            {
                DocumentLoader.LoadedDocument document = await DocumentLoader.LoadAsync(fileName, cancellation);

                if (IsDisposed || cancellation.IsCancellationRequested)
                {
                    DocumentLoader.DeleteTemporaryFile(document.PdfPath);
                    throw new OperationCanceledException(cancellation);
                }

                ShowDocument(fileName, document);

                var browsers = new List<Task> { docPanelDerived!.SetDocumentAsync(document.PdfPath) };
                if (Original != null)
                {
                    browsers.Add(docPanelOriginal!.SetDocumentAsync(fileName));
                }
                await Task.WhenAll(browsers);

                cancellation.ThrowIfCancellationRequested();
            }
            catch (Exception ex) when (cancellation.IsCancellationRequested && ex is not OperationCanceledException)
            {
                /*
                 * The user closed the document during the start of the browser. The
                 * browser can then fail, but the user does not want the document any
                 * more, thus this is not an error.
                 */
                throw new OperationCanceledException(cancellation);
            }
            finally
            {
                IsLoading = false;
            }
        }

        /*
         * Makes the views of the document. Each view goes into its host in the area of the
         * views. The views for the PDF files go into their hosts only at the end of the
         * load; until then the text of the load has their place.
         */
        private void CreateViews()
        {
            docPanelDerived = new DocViewPanel(Resources.title_Content);
            docPanelOriginal = new DocViewPanel("ZUGFeRD PDF");
            docPanelXml = new XmlViewPanel();
            docPanelOriginal.FF_TitlePanel.BackColor = Theme.Colors.OriginalTitle;
            docPanelDerived.Dock = DockStyle.Fill;
            docPanelOriginal.Dock = DockStyle.Fill;

            docPanelXml.Dock = DockStyle.Fill;
            viewArea.Host(DocumentView.Xml).Controls.Add(docPanelXml);

            validationPanel = new ValidationPanel();
            validationPanel.StartRequested += (sender, e) => StartValidation();
            validationPanel.Dock = DockStyle.Fill;
            viewArea.Host(DocumentView.Validation).Controls.Add(validationPanel);
        }

        /*
         * Puts the text of the load in the place of the rendered document. The buttons
         * for the XML and the validation wait for the end of the load, because the
         * document has no content before that.
         *
         * The text takes the drop of files like the rest of the panel, because the user
         * can drop more files while a document loads.
         */
        private void ShowLoadingState()
        {
            loadingLabel.Text = Resources.DokumentWirdGeladen;
            loadingLabel.Font = LoadingFont;
            loadingLabel.ForeColor = Theme.Colors.SubtleText;
            loadingLabel.BackColor = Theme.Colors.Content;
            loadingLabel.TextAlign = ContentAlignment.MiddleCenter;
            loadingLabel.Dock = DockStyle.Fill;
            loadingLabel.UseWaitCursor = true;

            loadingLabel.AllowDrop = true;
            loadingLabel.DragEnter += (sender, e) => OnDragEnter(e);
            loadingLabel.DragDrop += (sender, e) => OnDragDrop(e);

            viewArea.Host(DocumentView.Rendered).Controls.Add(loadingLabel);

            FF_ShowXmlButton.Enabled = false;
            validationButton.Enabled = false;

            UpdateColumns();
        }

        /* Puts the result of the load into the views. Only on the UI thread. */
        private void ShowDocument(string fileName, DocumentLoader.LoadedDocument document)
        {
            sourceFile = fileName;
            PdfPath = document.PdfPath;
            RenderedDoc = document.RenderedDoc;
            Original = document.Original;

            PopulateAttachmentsPanel(document.Attachments);
            docPanelXml!.ShowTree(document.XmlTree);

            viewArea.SuspendLayout();

            Panel renderedHost = viewArea.Host(DocumentView.Rendered);
            renderedHost.Controls.Remove(loadingLabel);
            loadingLabel.Dispose();

            renderedHost.Controls.Add(docPanelDerived!);
            viewArea.Host(DocumentView.Original).Controls.Add(docPanelOriginal!);

            UpdateImage();
            UpdateColumns();

            viewArea.ResumeLayout(true);

            FF_ShowXmlButton.Enabled = true;
            validationButton.Enabled = true;
        }

        /*
         * Shows the views that the document has and that the user asked for.
         *
         * The rendered document is always visible. A document in XML form has no original
         * PDF, and the XML and the validation are visible only on request. A view that is
         * not visible takes no space and has no splitter. The visible views divide the
         * width in the ratio of their shares (see ViewSplitPanel), thus a view that comes
         * back gets its last width, and the other views keep their ratio.
         */
        private void UpdateColumns()
        {
            viewArea.SuspendLayout();

            viewArea.SetShown(DocumentView.Original, Original != null);
            viewArea.SetShown(DocumentView.Xml, ShowXml);
            viewArea.SetShown(DocumentView.Validation, ShowValidation);

            viewArea.ResumeLayout(true);
        }

        /*
         * Validates the document in the background. The window stays usable: the first
         * validation of a profile compiles its stylesheets, and that takes some seconds.
         * The result goes to the validation view and to the button.
         */
        public async void StartValidation()
        {
            /* A document that still loads has no content to validate. */
            if (validationRunning || IsLoading || sourceFile == null)
            {
                return;
            }

            validationRunning = true;
            ValidationResult = null;
            validationPanel?.SetRunning();
            UpdateValidationButton();
            ValidationStateChanged?.Invoke(this, EventArgs.Empty);

            string file = sourceFile;

            /*
             * The await comes back on the UI thread, also if the panel has no window
             * handle yet. Before, the result went through BeginInvoke of the panel, and a
             * panel without a handle lost the result. That occurs for a document in a
             * tab that the user did not open yet. ShowValidationResult does nothing if
             * the user closed the document.
             */
            Task<ValidationResult> task = Task.Run(() => new InvoiceValidator().Validate(file));
            try
            {
                await task;
            }
            catch (Exception)
            {
                /* ShowValidationResult reads the error from the task. */
            }

            ShowValidationResult(task);
        }

        private void ShowValidationResult(Task<ValidationResult> task)
        {
            if (IsDisposed)
            {
                return;
            }

            validationRunning = false;

            if (task.IsFaulted)
            {
                Exception error = task.Exception?.GetBaseException() ?? new InvalidOperationException();

                if (!ValidationResources.Exist)
                {
                    error = new InvalidOperationException(Resources.validationResourcesMissing, error);
                }

                validationPanel?.SetFailed(error);
            }
            else
            {
                ValidationResult = task.Result;
                validationPanel?.SetResult(task.Result);
            }

            UpdateValidationButton();
            ValidationStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateValidationButton()
        {
            if (validationRunning)
            {
                validationButton.Text = Resources.validationRunning;
                validationButton.BackColor = ValidationPanel.NeutralColor;
            }
            else if (ValidationResult != null)
            {
                validationButton.Text = ValidationPanel.StateText(ValidationResult);
                validationButton.BackColor = ValidationPanel.StateColor(ValidationResult);
            }
            else
            {
                validationButton.Text = Resources.validationButton;
                validationButton.BackColor = ValidationPanel.NeutralColor;
            }
        }

        /*
         * Opens and closes the validation view. A document without a validation gets one,
         * because the user asks for the result.
         */
        private void ValidationButton_Click(object? sender, EventArgs e)
        {
            ShowValidation = !ShowValidation;

            if (ShowValidation && ValidationResult == null && !validationRunning)
            {
                StartValidation();
            }

            UpdateColumns();
        }

        private void PopulateAttachmentsPanel(IReadOnlyList<AttachmentDescriptor> attachments)
        {
            F_AttachmentsPanel.Controls.Clear();

            attachmentInfoLbl.Text = attachments.Count == 0
                ? Resources.attachmentsNone
                : string.Format(Resources.attachmentsTxt, attachments.Count);
            F_AttachmentsPanel.Controls.Add(attachmentInfoLbl);

            foreach (var att in attachments)
            {
                /*
                 * An invoice can name a document without the data of its file. Such an
                 * attachment gets a plain label, and not a link. Before, it got a link
                 * that did nothing when the user clicked it.
                 */
                if (AttachmentStore.HasContent(att))
                {
                    var link = new LinkLabel
                    {
                        Text = BuildAttachmentLabel(att),
                        AutoSize = true,
                        //MaximumSize = new Size(F_AttachmentsPanel.Width - 10, 0),
                        Tag = att
                    };
                    link.LinkClicked += AttachmentLink_Clicked;
                    F_AttachmentsPanel.Controls.Add(link);
                }
                else
                {
                    F_AttachmentsPanel.Controls.Add(new Label
                    {
                        Text = $"{BuildAttachmentLabel(att)} ({Resources.NurVerweis})",
                        AutoSize = true
                    });
                }
            }
        }

        /* The text of one attachment: its name, its file name, and its number. */
        private static string BuildAttachmentLabel(AttachmentDescriptor att)
        {
            string name = !string.IsNullOrWhiteSpace(att.Name) ? att.Name! : att.FileName;

            if (string.IsNullOrWhiteSpace(name))
            {
                name = att.ReferenceId ?? string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(att.ReferenceId))
            {
                name = $"{name} ({att.ReferenceId})";
            }

            return string.IsNullOrWhiteSpace(name) ? Resources.Anlage : name;
        }

        /*
         * Writes the attachment to the download folder, and opens it.
         *
         * Before the application opens the file, it makes two checks:
         * 1. EN 16931 permits six media types only (BT-125-1). A file of a different type
         *    can be a program.
         * 2. Microsoft Defender examines the file.
         * If a check fails, the user decides if the application opens the file. The file
         * stays in the download folder in each case.
         */
        private async void AttachmentLink_Clicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            var link = (LinkLabel)sender!;
            var att = (AttachmentDescriptor)link.Tag!;

            /* A second click during the scan must not start a second scan. */
            link.Enabled = false;
            UseWaitCursor = true;

            try
            {
                string path = AttachmentStore.Save(att);
                string fileName = Path.GetFileName(path);

                if (!att.HasPermittedMimeType)
                {
                    string type = AttachmentDescriptor.NormalizeMimeType(att.MimeType);
                    string message = string.Format(
                        Resources.AnlageTypNichtZulaessig,
                        type.Length > 0 ? type : Resources.MedientypFehlt,
                        path);

                    if (!AskToOpen(message))
                    {
                        return;
                    }
                }

                ScanResult scan = await DefenderScanner.ScanAsync(path);

                switch (scan.Outcome)
                {
                    case ScanOutcome.Clean:
                        break;

                    case ScanOutcome.ThreatFound:
                        string threat = scan.Detail.Length > 0 ? scan.Detail : Resources.BedrohungOhneName;
                        if (!AskToOpen(string.Format(Resources.AnlageBedrohung, fileName, threat, path)))
                        {
                            return;
                        }
                        break;

                    case ScanOutcome.Removed:
                        /* There is no file, thus there is nothing to open. */
                        MessageBox.Show(
                            string.Format(Resources.AnlageEntfernt, fileName),
                            Resources.invoice, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;

                    default:
                        if (!AskToOpen(string.Format(Resources.AnlagePruefungFehlgeschlagen, fileName, scan.Detail, path)))
                        {
                            return;
                        }
                        break;
                }

                AttachmentStore.Open(path);
            }
            catch (Exception ex)
            {
                /* A file that the system cannot open must not stop the application. */
                MessageBox.Show(
                    $"{Resources.AnlageNichtGeoeffnet}{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                    Resources.invoice, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                UseWaitCursor = false;
                link.Enabled = true;
            }
        }

        /* Asks the user if the application opens the attachment. The safe answer "No" is the default. */
        private static bool AskToOpen(string message)
        {
            return MessageBox.Show(
                message, Resources.invoice, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void UpdateImage()
        {
            if (RenderedDoc != null)
            {
                docPanelDerived!.Visible = true;
            }

            if (Original != null)
            {
                docPanelOriginal!.Visible = true;
            }
            else
            {
                docPanelOriginal!.Visible = false;
            }
        }

        /*
         * Gives the browsers free before the document closes. The method also stops a
         * load that still runs; a document that loads has no browser yet. The main window
         * can call the method more than once, for example at the close of the window.
         */
        public void Cleanup()
        {
            loadCancellation.Cancel();

            docPanelDerived?.Cleanup();
            if (Original != null)
            {
                docPanelOriginal?.Cleanup();
            }
        }

        /*
         * The panel does not close itself, because the tab page that holds it belongs to
         * the main window. Thus the panel gives the wish to the main window only.
         */
        private void FF_CloseButton_Click(object sender, EventArgs e)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void FF_ShowXmlButton_Click(object sender, EventArgs e)
        {
            ShowXml = !ShowXml;

            UpdateColumns();
        }

        /* Opens the XML view. If it is open already, nothing changes. */
        private void ShowXmlView()
        {
            if (!ShowXml)
            {
                ShowXml = true;
                UpdateColumns();
            }
        }

        /*
         * Opens the XML view and its search bar (Ctrl+F of the main window). A document
         * that still loads has no XML yet, thus nothing occurs.
         */
        public void ShowXmlSearch()
        {
            if (IsLoading || docPanelXml == null)
            {
                return;
            }

            ShowXmlView();
            docPanelXml.ShowSearch();
        }

        /* Tells the user that the XML view cannot show the location of a finding. */
        private readonly ToolTip locationTip = new ToolTip();

        /*
         * The validation view comes into its host in the area of the views during the
         * load, after the constructor. Thus the panel connects the event of the validation
         * view when the view comes into the host (or into the table, as before), and the
         * code of the load stays as it is.
         */
        private void TablePanel_ControlAdded(object? sender, ControlEventArgs e)
        {
            if (e.Control is ValidationPanel panel)
            {
                panel.LocationRequested -= ValidationPanel_LocationRequested;
                panel.LocationRequested += ValidationPanel_LocationRequested;
            }
        }

        /*
         * Shows the node of a finding in the XML view. If the finding has no location,
         * or the node is not in the XML view, the user gets a sound and a short hint at
         * the mouse, but the views do not change.
         */
        private void ValidationPanel_LocationRequested(object? sender, string location)
        {
            if (IsLoading || docPanelXml == null)
            {
                return;
            }

            TreeNode? node = docPanelXml.FindLocation(location);
            if (node == null)
            {
                System.Media.SystemSounds.Beep.Play();
                if (sender is Control panel)
                {
                    Point point = panel.PointToClient(Cursor.Position);
                    locationTip.Show(Resources.xmlLocationNotFound, panel, point.X + 16, point.Y + 16, 3000);
                }
                return;
            }

            ShowXmlView();
            docPanelXml.SelectNode(node);
        }
    }
}
