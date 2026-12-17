using iText.Commons.Utils;
using Microsoft.Web.WebView2.Core;
using Pacioli.Config.Persistence;
using Pacioli.Language.Resources;
using Pacioli.Pdf.Invoice;
using Pacioli.Preview.ImageGeneration;
using Pacioli.Updater.AutoUpdate;
using Pacioli.WindowsApp.Controls;
using Pacioli.WindowsApp.Util;
using System.Diagnostics;
using System.Drawing.Printing;
using System.Globalization;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Windows.Forms;

namespace Pacioli.WindowsApp
{
    public partial class MainForm : Form
    {
        /*
         * The preferences of the user. The field held no value before, because each
         * handler made a ConfigDb of its own in a local variable with the same name. The
         * save of a PDF file then went to the field, and it ended with a
         * NullReferenceException.
         */
        readonly ConfigDb cdb = new ConfigDb();

        UserPreferences preferences = UserPreferences.LoadPreferences();

        /*
         * The place of the tab control in the table, and the two things that it holds: the
         * tab control with the open documents, and the logo of the start screen. Only one
         * of the two is visible.
         */
        private readonly Panel contentHost = new Panel();
        private readonly LogoPanel logoPanel = new LogoPanel();

        /*
         * The files that the user opened last. The list shows in the menu "Datei" and on
         * the start screen. AddFile records each file that opens without an error.
         */
        private readonly RecentFiles recentFiles = RecentFiles.Load();

        /*
         * The shares of the widths of the views of a document. All tabs use the same
         * shares: a drag in one tab changes all tabs, and a new tab gets the shares at once.
         */
        private readonly ViewWidths viewWidths = ViewWidths.Load();

        public MainForm()
        {
            InitializeComponent();
            InitializePacioli();
            Theme.Apply(this);

            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Refresh();

            hinweisFeld2.Dock = DockStyle.Fill;
            hinweisFeld2.Refresh();

            this.Refresh();
        }

        public MainForm(string[] args)
        {
            InitializeComponent();
            InitializePacioli();
            Theme.Apply(this);

            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Refresh();

            hinweisFeld2.Dock = DockStyle.Fill;
            hinweisFeld2.Refresh();

            this.Refresh();

            foreach (var file in args)
            {
                AddFile(file);
            }
        }

        private void InitializePacioli()
        {
            this.WindowState = FormWindowState.Maximized;

            F_TabControl.Controls.Clear();
            F_TabControl.AllowDrop = true;
            F_TabControl.ShowToolTips = true;
            F_TabControl.DragEnter += MainForm_DragEnter;
            F_TabControl.DragDrop += MainForm_DragDrop;

            /* The cross at the right side of each tab header closes that document. */
            TabCloseIcon closeIcons = new TabCloseIcon(F_TabControl);
            closeIcons.CloseRequested += (sender, page) => CloseDocument(page);
            closeIcons.SetSignColour(InvalidSign, ValidationPanel.InvalidColor);

            InitializeStartScreen();
            InitializeRecentFiles();
            PrepareValidation();
        }

        /*
         * Puts the recent files into the menu "Datei" (below "Öffnen") and on the start
         * screen. The start screen reads the list again each time it comes back, because
         * an other window of Pacioli can have changed the list.
         */
        private void InitializeRecentFiles()
        {
            var menu = new RecentFilesMenu(dateiToolStripMenuItem, öffnenToolStripMenuItem, recentFiles);
            menu.FileRequested += (sender, path) => OpenRecentFile(path);

            logoPanel.FileRequested += (sender, path) => OpenRecentFile(path);
            logoPanel.OpenRequested += (sender, e) => öffnenToolStripMenuItem_Click(this, EventArgs.Empty);
            logoPanel.VisibleChanged += (sender, e) =>
            {
                if (logoPanel.Visible)
                {
                    recentFiles.Reload();
                }
            };

            recentFiles.Changed += (sender, e) => logoPanel.SetRecentFiles(recentFiles.Items);
            logoPanel.SetRecentFiles(recentFiles.Items);
        }

        /*
         * Opens a file of the list of recent files. A file that is not there any more
         * (deleted, moved, or on a drive that is not connected) goes out of the list, and
         * the user gets a message. AddFile then does not run.
         */
        private void OpenRecentFile(string path)
        {
            if (!File.Exists(path))
            {
                MessageBox.Show(this, string.Format(Resources.RecentFileMissing, path), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                recentFiles.Remove(path);
                return;
            }

            AddFile(path);
        }

        /*
         * Compiles the stylesheets of the usual invoices in the background. The
         * compilation takes some seconds; without this step the first document would
         * wait for it. The step runs only if the user wants the automatic validation.
         */
        private void PrepareValidation()
        {
            if (!preferences.ValidateOnOpen)
            {
                return;
            }

            Task.Run(() => Pacioli.Validation.InvoiceValidator.Prepare());
        }

        /* The sign of an invalid document: a solid circle, red in the tab header. */
        private const string InvalidSign = "●";

        /*
         * The name of the tab shows the state of the validation with a sign before the
         * name of the file: a check mark, a warning sign, or a red solid circle.
         */
        private static void UpdateTabState(TabPage page, RecordPanel rp, string fileName)
        {
            string name = Path.GetFileName(fileName);
            var result = rp.ValidationResult;

            /* An hourglass while the document loads. The validation starts after the load. */
            if (rp.IsLoading)
            {
                page.Text = "⌛ " + name;
                page.ToolTipText = $"{fileName}{Environment.NewLine}{Resources.DokumentWirdGeladen}";
                return;
            }

            if (rp.IsValidating || result == null)
            {
                page.Text = name;
            }
            else if (!result.IsValid)
            {
                page.Text = InvalidSign + " " + name;
            }
            else if (result.WarningCount > 0)
            {
                page.Text = "⚠ " + name;
            }
            else
            {
                page.Text = "✔ " + name;
            }

            page.ToolTipText = result == null ? fileName : $"{fileName}{Environment.NewLine}{ValidationPanel.StateText(result)}";
        }

        /*
         * Puts the logo on the screen that the user sees at the start.
         *
         * The tab control holds no page before the user opens the first document, thus the
         * screen is empty. A host panel takes the place of the tab control in the table,
         * and holds both the tab control and the logo. The application shows the logo while
         * no document is open, and the tab control after that.
         *
         * The logo takes the drag and drop of the tab control, because the user drops a
         * document on the start screen too.
         */
        private void InitializeStartScreen()
        {
            TableLayoutPanelCellPosition cell = tableLayoutPanel1.GetCellPosition(F_TabControl);

            contentHost.Dock = DockStyle.Fill;
            contentHost.Margin = F_TabControl.Margin;

            tableLayoutPanel1.Controls.Remove(F_TabControl);

            F_TabControl.Dock = DockStyle.Fill;
            logoPanel.Dock = DockStyle.Fill;

            logoPanel.AllowDrop = true;
            logoPanel.DragEnter += MainForm_DragEnter;
            logoPanel.DragDrop += MainForm_DragDrop;

            contentHost.Controls.Add(F_TabControl);
            contentHost.Controls.Add(logoPanel);

            tableLayoutPanel1.Controls.Add(contentHost, cell.Column, cell.Row);

            F_TabControl.ControlAdded += (sender, e) => UpdateStartScreen();

            /*
             * At the moment of ControlRemoved, the tab control still counts the page that
             * goes away. Thus the check waits for the end of the removal.
             */
            F_TabControl.ControlRemoved += (sender, e) => BeginInvoke(new Action(UpdateStartScreen));

            UpdateStartScreen();
        }

        /* Shows the logo while no document is open, and the documents after that. */
        private void UpdateStartScreen()
        {
            bool empty = F_TabControl.TabCount == 0;

            logoPanel.Visible = empty;
            F_TabControl.Visible = !empty;
        }

        private void öffnenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            UserPreferences preferences = cdb.ReadPreferences();

            openFileDialog1.FileName = string.Empty;
            openFileDialog1.InitialDirectory = preferences.DefaultFolder;
            openFileDialog1.Multiselect = true;

            /* The e-invoices first, because the user mostly opens these. "All files" is the second entry. */
            openFileDialog1.Filter = Resources.OeffnenFilter;
            openFileDialog1.FilterIndex = 1;
            DialogResult dr = openFileDialog1.ShowDialog();

            if (dr == DialogResult.OK)
            {
                foreach (var fileName in openFileDialog1.FileNames)
                {
                    AddFile(fileName);
                }
            }

            var path = Path.GetDirectoryName(openFileDialog1.FileName);
            if (path != null)
            {
                /* The folder of the last open is a comfort. See the save of the PDF file. */
                preferences.DefaultFolder = path;
                cdb.TrySavePreferences(preferences);
            }
        }

        /*
         * Opens a document in a new tab.
         *
         * The tab shows at once, with an hourglass in its name and a text in the place of
         * the document. The slow work runs in the background (see RecordPanel.LoadFileAsync),
         * thus the window stays usable, also for a drop of many files. The validation
         * starts after the load.
         *
         * A file that is open already gets no second tab: its tab comes to the front. A
         * document that still loads counts as open. The test uses the full path, because
         * the name of the tab gets the signs of the validation.
         *
         * If the load fails, the tab goes away and a message tells the user why. If the
         * user closes the tab during the load, nothing more occurs.
         */
        private async void AddFile(string fileName)
        {
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(fileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(Resources.errorFileReadMessage, fileName, ex.Message));
                return;
            }

            TabPage? openPage = FindOpenDocument(fullPath);
            if (openPage != null)
            {
                F_TabControl.SelectedTab = openPage;

                /* A second open of the same file puts it again at the top of the list. */
                recentFiles.Add(fullPath);
                return;
            }

            RecordPanel rp = new RecordPanel();
            rp.UseViewWidths(viewWidths);
            TabPage page = new TabPage();

            rp.Dock = DockStyle.Fill;
            page.Controls.Add(rp);
            F_TabControl.Controls.Add(page);
            F_TabControl.SelectedTab = page;

            rp.CloseRequested += (sender, args) => CloseDocument(page);
            rp.ValidationStateChanged += (sender, args) => UpdateTabState(page, rp, fileName);

            try
            {
                /*
                 * The first part of the load runs before the method gives control back:
                 * it makes the views of the panel. Thus the views are there for the drop
                 * of files below.
                 */
                Task load = rp.LoadFileAsync(fileName, preferences.AttachmentOutputFolder);
                UpdateTabState(page, rp, fileName);

                AllowFileDrop(rp);
                AllowFileDrop(rp.FF_TablePanel);
                AllowFileDrop(rp.DocPanelDerived);
                AllowFileDrop(rp.DocPanelOriginal);
                AllowFileDrop(rp.FF_DragDropPanel);

                await load;

                if (page.IsDisposed)
                {
                    return;
                }

                UpdateTabState(page, rp, fileName);

                /* Only a document that opened goes into the list of recent files. */
                recentFiles.Add(fullPath);

                /*
                 * The validation runs after the document is on the screen. The setting
                 * comes from the database each time, thus a change in the settings
                 * applies to the next document at once.
                 */
                if (cdb.ReadPreferences().ValidateOnOpen)
                {
                    rp.StartValidation();
                }
            }
            catch (OperationCanceledException)
            {
                /* The user closed the document, or the window, during the load. */
            }
            catch (Exception ex)
            {
                if (IsDisposed)
                {
                    return;
                }

                if (!page.IsDisposed && F_TabControl.TabPages.Contains(page))
                {
                    CloseDocument(page);
                }

                MessageBox.Show(string.Format(Resources.errorFileReadMessage, fileName, ex.Message));
            }
        }

        /* The tab of the document with this full path, or null. */
        private TabPage? FindOpenDocument(string fullPath)
        {
            foreach (TabPage page in F_TabControl.TabPages)
            {
                foreach (Control control in page.Controls)
                {
                    if (control is RecordPanel rp && string.Equals(rp.FilePath, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return page;
                    }
                }
            }

            return null;
        }

        /*
         * Lets the user drop files on a part of a document. Before, the view of the
         * original PDF removed the handler of the drop and did not add it, thus a drop
         * there did nothing.
         */
        private void AllowFileDrop(Control? control)
        {
            if (control == null)
            {
                return;
            }

            control.AllowDrop = true;
            control.DragEnter += MainForm_DragEnter;
            control.DragDrop += MainForm_DragDrop;
        }

        /*
         * Closes one document. The other documents stay open.
         *
         * The panel of the document gives its files and its browser free before the page
         * goes away, because the application keeps a rendered document in a file of the
         * temporary folder. The tab control then shows the page at the side, and the start
         * screen comes back if this page was the last one.
         */
        private void CloseDocument(TabPage page)
        {
            string? temporaryPdf = null;

            foreach (Control control in page.Controls)
            {
                if (control is RecordPanel rp)
                {
                    temporaryPdf = rp.PdfPath;
                    rp.Cleanup();
                }
            }

            F_TabControl.Controls.Remove(page);
            page.Dispose();

            DeleteTemporaryFile(temporaryPdf);
        }

        /*
         * The keyboard shortcuts of the main window.
         *
         * Ctrl+W closes the document that the user sees. The form gets the key also if the
         * focus is in the browser of the PDF, because the WebView2 control gives its
         * accelerator keys to ProcessCmdKey of its parents.
         *
         * Ctrl+O opens files, Ctrl+S saves the PDF, F5 validates again, and Ctrl+F opens
         * the search in the XML view. The menu items show Ctrl+O and Ctrl+S only as text
         * (ShortcutKeyDisplayString), and not as ShortcutKeys. Thus this method is the only
         * place that handles the keys, and a key cannot start its action two times.
         *
         * The actions wait for the end of the key event, as the close does: a key from the
         * browser comes in an event of the browser, and a dialog or a change of the focus
         * must not occur inside that event.
         */
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.W:
                    CloseSelectedDocument();
                    return true;

                case Keys.Control | Keys.O:
                    BeginInvoke(new Action(() => öffnenToolStripMenuItem_Click(this, EventArgs.Empty)));
                    return true;

                case Keys.Control | Keys.S:
                    SaveSelectedDocument();
                    return true;

                case Keys.F5:
                    ValidateSelectedDocument();
                    return true;

                case Keys.Control | Keys.F:
                    SearchSelectedDocument();
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /* The panel of the selected tab, or null if no document is open. */
        private RecordPanel? SelectedRecordPanel()
        {
            return F_TabControl.SelectedTab?.Controls.OfType<RecordPanel>().FirstOrDefault();
        }

        /* Ctrl+S. Without an open document the key does nothing; the menu item tells the user. */
        private void SaveSelectedDocument()
        {
            if (SelectedRecordPanel() == null)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (SelectedRecordPanel() != null)
                {
                    speichernToolStripMenuItem_Click(this, EventArgs.Empty);
                }
            }));
        }

        /*
         * F5. A validation that runs already continues; a second one would give the same
         * result. A document that still loads has no content for the validation.
         */
        private void ValidateSelectedDocument()
        {
            RecordPanel? rp = SelectedRecordPanel();
            if (rp == null || rp.IsValidating || rp.IsLoading)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (!rp.IsDisposed && !rp.IsValidating && !rp.IsLoading)
                {
                    rp.StartValidation();
                }
            }));
        }

        /* Ctrl+F. The focus goes to the search box after the key event. */
        private void SearchSelectedDocument()
        {
            RecordPanel? rp = SelectedRecordPanel();
            if (rp == null)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (!rp.IsDisposed)
                {
                    rp.ShowXmlSearch();
                }
            }));
        }

        /*
         * Closes the document of the selected tab. If no document is open, nothing occurs.
         *
         * The close waits for the end of the key event. The event can come from the browser
         * of the document, and the close removes that browser.
         */
        private void CloseSelectedDocument()
        {
            TabPage? page = F_TabControl.SelectedTab;
            if (page == null)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (!page.IsDisposed && F_TabControl.TabPages.Contains(page))
                {
                    CloseDocument(page);
                }
            }));
        }

        /*
         * Gives the temporary file of a rendered document free.
         *
         * The application writes the PDF of each document into a file of the temporary
         * folder. The browser of the panel can still hold that file at this moment, thus a
         * failure is of no importance.
         */
        private static void DeleteTemporaryFile(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private void beendenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }


        private void speichernToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var currentPage = F_TabControl.SelectedTab;

            if (currentPage == null)
            {
                MessageBox.Show(Resources.msgNoActiveDocument);
                return;
            }

            RecordPanel rp = (RecordPanel)currentPage.Controls[0];

            if (rp.RenderedDoc == null)
            {
                MessageBox.Show(Resources.msgNoDocumentLoaded);
                return;
            }

            var pref = cdb.ReadPreferences();

            saveFileDialog1.InitialDirectory = pref.AttachmentOutputFolder;
            saveFileDialog1.FileName = Path.GetFileNameWithoutExtension(rp.FF_FileNameTb.Text) + ".pdf";
            var result = saveFileDialog1.ShowDialog();
            if (result == DialogResult.OK)
            {
                /*
                 * The file comes first. The folder of the last save is a comfort, thus a
                 * database that does not answer must not take the PDF file with it.
                 */
                File.WriteAllBytes(saveFileDialog1.FileName, rp.RenderedDoc.PdfData!);

                string? folder = Path.GetDirectoryName(saveFileDialog1.FileName);
                if (folder != null)
                {
                    pref.AttachmentOutputFolder = folder;
                    cdb.TrySavePreferences(pref);
                }

                if (pref.OpenAfterSave)
                {
                    ProcessStartInfo info = new ProcessStartInfo
                    {
                        FileName = saveFileDialog1.FileName,
                        UseShellExecute = true
                    };
                    Process.Start(info);
                }
            }
        }

        private async void überPacioliToolStripMenuItem_Click(object sender, EventArgs e)
        {
            string version = VersionInformation.GetVersion();
            var repo = await PacioliRepository.CreateAsync();

            /* A server without an answer names no version, thus the message says so. */
            string available = repo.HasVersion ? repo.VersionName : Resources.VersionUnbekannt;

            MessageBox.Show(string.Format(Resources.msgInfoText, version, available, repo.DownloadUrl));
        }

        private void einstellungenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var settingsForm = new AppSettingsForm();
            settingsForm.ShowDialog();
        }

        private async void aufNeueVersionPrüfenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var check = await UpdateCheck.CreateAsync();
            await check.ExecuteAsync(false);
        }

        /* The box in the top right corner that offers a new version. Null if no box shows. */
        private UpdateNotice? updateNotice;

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            await CheckForUpdateAsync();
        }

        /*
         * Asks the server for a new version, in the background. If the server offers one,
         * a box shows in the top right corner of the window.
         *
         * The check must never stop the work of the user. A server that sleeps, a network
         * without a way out, or a proxy that asks for a name: the check keeps quiet in
         * each of these cases.
         */
        private async Task CheckForUpdateAsync()
        {
            if (!preferences.PerformUpdateCheck)
            {
                return;
            }

            UpdateCheck check;
            try
            {
                check = await Task.Run(UpdateCheck.CreateAsync);
            }
            catch (Exception)
            {
                return;
            }

            if (IsDisposed || !check.NewVersionAvailable())
            {
                return;
            }

            ShowUpdateNotice(check);
        }

        private void ShowUpdateNotice(UpdateCheck check)
        {
            updateNotice = new UpdateNotice(check);
            updateNotice.UpdateStarted += (sender, e) => Close();
            updateNotice.SizeChanged += (sender, e) => PlaceUpdateNotice();
            updateNotice.Disposed += (sender, e) => updateNotice = null;

            Controls.Add(updateNotice);
            updateNotice.BringToFront();
            PlaceUpdateNotice();
        }

        /* Puts the box below the menu, at the right edge of the window. */
        private void PlaceUpdateNotice()
        {
            if (updateNotice == null)
            {
                return;
            }

            int gap = Font.Height / 2;
            updateNotice.Location = new Point(ClientSize.Width - updateNotice.Width - gap, menuStrip1.Bottom + gap);
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data!.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.All;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data!.GetData(DataFormats.FileDrop, false);
            StringBuilder sb = new StringBuilder();
            foreach (var fn in files)
            {
                AddFile(fn);
            }
        }

        private void MainForm_SizeChanged(object sender, EventArgs e)
        {
            var currentPage = F_TabControl.SelectedTab;
            if (currentPage == null)
            {
                return;
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            foreach (TabPage tp in F_TabControl.Controls)
            {
                foreach (var rp in tp.Controls)
                {
                    if (rp.GetType() == typeof(RecordPanel))
                    {
                        ((RecordPanel)rp).Cleanup();
                    }
                }
            }
        }

        private void applikationBewertenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var ratingForm = new RatingForm();
            ratingForm.ShowDialog();
        }

        private void hinweisFeld2_Load(object sender, EventArgs e)
        {
        }
    }
}

