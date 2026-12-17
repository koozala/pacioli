using Pacioli.Language.Resources;
using Pacioli.WindowsApp.Util;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * A small box in the top right corner of the main window. The box tells the user that
     * the server offers a new version, and it has two buttons: one starts the update, the
     * other one removes the box.
     *
     * Before, the program asked with a message box before the main window opened. The
     * check of the server can take some seconds, and during that time the user saw no
     * window. The box does not stop the work of the user.
     */
    internal sealed class UpdateNotice : TableLayoutPanel
    {
        /* The text breaks into lines at this width, in units of the height of the font. */
        private const int TextWidthInLines = 22;

        private readonly UpdateCheck check;

        private readonly Label titleLabel = new Label();
        private readonly Label textLabel = new Label();
        private readonly Button updateButton = new Button();
        private readonly Button dismissButton = new Button();

        /* Occurs after the setup program started. The main window closes then. */
        public event EventHandler? UpdateStarted;

        public UpdateNotice(UpdateCheck check)
        {
            this.check = check;

            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = SystemColors.Info;
            ForeColor = SystemColors.InfoText;
            ColumnCount = 1;
            RowCount = 3;
            Anchor = AnchorStyles.Top | AnchorStyles.Right;

            int gap = Font.Height / 2;
            Padding = new Padding(gap);

            titleLabel.AutoSize = true;
            titleLabel.Font = new Font(Font, FontStyle.Bold);
            titleLabel.Text = Resources.msgUpdateAnnounce;
            titleLabel.Margin = new Padding(0, 0, 0, gap / 2);

            textLabel.AutoSize = true;
            textLabel.MaximumSize = new Size(Font.Height * TextWidthInLines, 0);
            textLabel.Text = NoticeText;
            textLabel.Margin = new Padding(0, 0, 0, gap);

            updateButton.AutoSize = true;
            updateButton.UseVisualStyleBackColor = true;
            updateButton.Text = Resources.UpdateAusfuehren;
            updateButton.Click += UpdateButton_Click;

            dismissButton.AutoSize = true;
            dismissButton.UseVisualStyleBackColor = true;
            dismissButton.Text = Resources.UpdateAusblenden;
            dismissButton.Click += (sender, e) => Dismiss();

            /* The flow from right to left puts the update button at the right edge. */
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            buttons.Controls.Add(updateButton);
            buttons.Controls.Add(dismissButton);

            Controls.Add(titleLabel, 0, 0);
            Controls.Add(textLabel, 0, 1);
            Controls.Add(buttons, 0, 2);

            /* The box floats above the other controls, thus it removes its corners. */
            RoundedCorners.Apply(this, border: true, clip: true);
        }

        private string NoticeText => string.Format(Resources.UpdateHinweis, VersionInformation.GetVersion(), check.LatestVersion);

        /* Removes the box from the window. The program asks again at the next start. */
        private void Dismiss()
        {
            Parent?.Controls.Remove(this);
            Dispose();
        }

        private async void UpdateButton_Click(object? sender, EventArgs e)
        {
            updateButton.Enabled = false;
            dismissButton.Enabled = false;
            textLabel.Text = Resources.UpdateWirdGeladen;

            try
            {
                await check.PerformUpdate();
                UpdateStarted?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                /* The box stays, thus the user can try again or remove it. */
                textLabel.Text = NoticeText;
                updateButton.Enabled = true;
                dismissButton.Enabled = true;

                MessageBox.Show(string.Format(Resources.msgServerErrorText, ex.Message), Resources.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                titleLabel.Font.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
