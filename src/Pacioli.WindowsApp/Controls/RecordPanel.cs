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

        public void SetFile(string fileName, string attachmentFolder)
        {
            /* Layout */
            docPanelDerived = new DocViewPanel(Resources.title_Content);
            docPanelOriginal = new DocViewPanel("ZUGFeRD PDF");
            docPanelXml = new XmlViewPanel();
            docPanelOriginal.FF_TitlePanel.BackColor = Color.Lavender;

            FF_TablePanel.Controls.Add(docPanelDerived);
            FF_TablePanel.SetCellPosition(docPanelDerived, new TableLayoutPanelCellPosition(1, 1));
            FF_TablePanel.SetRowSpan(docPanelDerived, 2);
            docPanelDerived.Dock = DockStyle.Fill;

            FF_TablePanel.Controls.Add(docPanelOriginal);
            FF_TablePanel.SetCellPosition(docPanelOriginal, new TableLayoutPanelCellPosition(2, 1));
            FF_TablePanel.SetRowSpan(docPanelOriginal, 2);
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

            /* Content */

            sourceFile = fileName;
            PdfPath = Path.GetTempFileName();
            FF_FileNameTb.Text = fileName;

            /* Convert to PDF and write to temp file */
            InvoiceWriter writer = new InvoiceWriter(fileName);
            writer.Write(PdfPath);

            PopulateAttachmentsPanel(writer.GetAttachments());

            docPanelDerived.SetDocument(PdfPath);

            if (writer.IsZugferd)
            {
                Original = new PdfToImageConverter(fileName);
                docPanelOriginal.SetDocument(fileName);
            }

            /* XML View */
            docPanelXml.LoadXml(writer.GetXml());

            RenderedDoc = new PdfToImageConverter(PdfPath);
            UpdateImage();
            UpdateColumns();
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
        public void StartValidation()
        {
            if (validationRunning || sourceFile == null)
            {
                return;
            }

            validationRunning = true;
            ValidationResult = null;
            validationPanel?.SetRunning();
            UpdateValidationButton();
            ValidationStateChanged?.Invoke(this, EventArgs.Empty);

            string file = sourceFile;

            Task.Run(() => new InvoiceValidator().Validate(file)).ContinueWith(task =>
            {
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke(new Action(() => ShowValidationResult(task)));
                    }
                }
                catch (InvalidOperationException)
                {
                    /* The user closed the document before the end of the validation. */
                }
            }, TaskScheduler.Default);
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

        public void Cleanup()
        {
            docPanelDerived!.Cleanup();
            if (Original != null)
            {
                docPanelOriginal!.Cleanup();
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
    }
}
