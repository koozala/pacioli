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

        /* The column of the validation view. The designer has columns 0 to 4; see InsertValidationColumn. */
        private const int ValidationColumn = 4;

        public RecordPanel()
        {
            InitializeComponent();

            FF_CloseButton.Text = Resources.Schliessen;
            closeButtonTip.SetToolTip(FF_CloseButton, Resources.DokumentSchliessen);

            InsertValidationColumn();
            InitializeValidationButton();
            F_TablePanel.ControlAdded += TablePanel_ControlAdded;

            Disposed += RecordPanel_Disposed;
        }

        /*
         * Stops a load that still runs. The views of the PDF files go into the table only
         * at the end of the load, thus after a failed or stopped load they have no parent
         * that disposes them.
         */
        private void RecordPanel_Disposed(object? sender, EventArgs e)
        {
            loadCancellation.Cancel();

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
         * Puts a column for the validation view between the XML view and the attachments.
         * The table of the designer has five columns: the margin, the rendered document,
         * the original PDF, the XML, and the attachments. The code adds the column, thus
         * the designer file stays as it is.
         */
        private void InsertValidationColumn()
        {
            F_TablePanel.SuspendLayout();

            F_TablePanel.ColumnCount = 6;
            F_TablePanel.ColumnStyles.Insert(ValidationColumn, new ColumnStyle(SizeType.Percent, 0F));

            F_TablePanel.SetCellPosition(F_AttachmentsPanel, new TableLayoutPanelCellPosition(ValidationColumn + 1, 1));
            F_TablePanel.SetCellPosition(F_DragDropPanel, new TableLayoutPanelCellPosition(ValidationColumn + 1, 2));
            F_TablePanel.SetColumnSpan(F_FileNameTb, 5);

            F_TablePanel.ResumeLayout(true);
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

        /* The part of the width of one view. Each view that is open gets the same part. */
        private const float ColumnWidth = 30.0f;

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
         * Makes the views of the document. The views for the PDF files go into the table
         * only at the end of the load; until then the text of the load has their place.
         */
        private void CreateViews()
        {
            docPanelDerived = new DocViewPanel(Resources.title_Content);
            docPanelOriginal = new DocViewPanel("ZUGFeRD PDF");
            docPanelXml = new XmlViewPanel();
            docPanelOriginal.FF_TitlePanel.BackColor = Color.Lavender;
            docPanelDerived.Dock = DockStyle.Fill;
            docPanelOriginal.Dock = DockStyle.Fill;

            FF_TablePanel.Controls.Add(docPanelXml);
            FF_TablePanel.SetCellPosition(docPanelXml, new TableLayoutPanelCellPosition(3, 1));
            FF_TablePanel.SetRowSpan(docPanelXml, 2);
            docPanelXml.Dock = DockStyle.Fill;

            validationPanel = new ValidationPanel();
            validationPanel.StartRequested += (sender, e) => StartValidation();
            FF_TablePanel.Controls.Add(validationPanel);
            FF_TablePanel.SetCellPosition(validationPanel, new TableLayoutPanelCellPosition(ValidationColumn, 1));
            FF_TablePanel.SetRowSpan(validationPanel, 2);
            validationPanel.Dock = DockStyle.Fill;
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
            loadingLabel.ForeColor = SystemColors.GrayText;
            loadingLabel.BackColor = SystemColors.Window;
            loadingLabel.BorderStyle = BorderStyle.FixedSingle;
            loadingLabel.TextAlign = ContentAlignment.MiddleCenter;
            loadingLabel.Dock = DockStyle.Fill;
            loadingLabel.UseWaitCursor = true;

            loadingLabel.AllowDrop = true;
            loadingLabel.DragEnter += (sender, e) => OnDragEnter(e);
            loadingLabel.DragDrop += (sender, e) => OnDragDrop(e);

            FF_TablePanel.Controls.Add(loadingLabel);
            FF_TablePanel.SetCellPosition(loadingLabel, new TableLayoutPanelCellPosition(1, 1));
            FF_TablePanel.SetRowSpan(loadingLabel, 2);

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

            F_TablePanel.SuspendLayout();

            FF_TablePanel.Controls.Remove(loadingLabel);
            loadingLabel.Dispose();

            FF_TablePanel.Controls.Add(docPanelDerived!);
            FF_TablePanel.SetCellPosition(docPanelDerived!, new TableLayoutPanelCellPosition(1, 1));
            FF_TablePanel.SetRowSpan(docPanelDerived!, 2);

            FF_TablePanel.Controls.Add(docPanelOriginal!);
            FF_TablePanel.SetCellPosition(docPanelOriginal!, new TableLayoutPanelCellPosition(2, 1));
            FF_TablePanel.SetRowSpan(docPanelOriginal!, 2);

            UpdateImage();
            UpdateColumns();

            F_TablePanel.ResumeLayout(true);

            FF_ShowXmlButton.Enabled = true;
            validationButton.Enabled = true;
        }

        /*
         * Gives each view its part of the width.
         *
         * The panel has one column for the rendered document, one for the original PDF,
         * and one for the XML. A document in XML form has no original PDF, thus that
         * column stays empty: the rendered document then takes the width of both columns.
         * If the user asks for the XML, the XML takes the second part, and the rendered
         * document and the XML get the same width.
         */
        private void UpdateColumns()
        {
            bool hasOriginal = Original != null;

            FF_TablePanel.ColumnStyles[1].Width = hasOriginal || ShowXml || ShowValidation
                ? ColumnWidth
                : ColumnWidth * 2.0f;

            FF_TablePanel.ColumnStyles[2].Width = hasOriginal ? ColumnWidth : 0.0f;
            FF_TablePanel.ColumnStyles[3].Width = ShowXml ? ColumnWidth : 0.0f;
            FF_TablePanel.ColumnStyles[ValidationColumn].Width = ShowValidation ? ColumnWidth : 0.0f;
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

        private void AttachmentLink_Clicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            var att = (AttachmentDescriptor)((LinkLabel)sender!).Tag!;

            try
            {
                string path = AttachmentStore.Save(att);
                AttachmentStore.Open(path);
            }
            catch (Exception ex)
            {
                /* A file that the system cannot open must not stop the application. */
                MessageBox.Show(
                    $"{Resources.AnlageNichtGeoeffnet}{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                    Resources.invoice, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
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
         * The validation view comes into the table during the load, after the
         * constructor. Thus the panel connects the event of the validation view when the
         * view comes into the table, and the code of the load stays as it is.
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
