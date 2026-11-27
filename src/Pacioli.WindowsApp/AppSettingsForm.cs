using Pacioli.Config.Persistence;
using Pacioli.Language;
using Pacioli.Language.Languages;
using Pacioli.Language.Resources;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pacioli.WindowsApp
{
    public partial class AppSettingsForm : Form
    {
        /* The setting of the automatic validation. See AddValidationSetting. */
        private readonly Label validationLabel = new Label();
        private readonly CheckBox F_ValidateOnOpen = new CheckBox();

        public AppSettingsForm()
        {
            InitializeComponent();
            AddValidationSetting();
            var cdb = new ConfigDb();
            var pref = cdb.ReadPreferences();
            attDestTb.Text = pref.AttachmentOutputFolder;
            folderBrowserDialog1.SelectedPath = pref.AttachmentOutputFolder;
            SupportedLanguages languages = new SupportedLanguages();
            languageCombo.Items.Clear();
            foreach (var lang in languages.Languages)
            {
                languageCombo.Items.Add(lang);
            }
            var selectedLanguage = languages.Languages.FirstOrDefault(x => x.Code == pref.LanguageCode);
            if (selectedLanguage != null)
            {
                languageCombo.SelectedItem = selectedLanguage;
            }
            F_OpenAfterSave.Checked = pref.OpenAfterSave;
            F_PerformUpdateCheck.Checked = pref.PerformUpdateCheck;
            F_ValidateOnOpen.Checked = pref.ValidateOnOpen;
        }

        /*
         * Adds the line "Validation" below the line "Updates".
         *
         * The layout of this form is in three resource files, one for each language, and
         * the positions are not the same in them. Thus the code puts the new line below
         * the last line of the active layout, and moves the button and the bottom of the
         * form down by the same distance.
         */
        private void AddValidationSetting()
        {
            int step = F_PerformUpdateCheck.Top - F_OpenAfterSave.Top;
            if (step <= 0)
            {
                step = F_PerformUpdateCheck.Height + 20;
            }

            validationLabel.AutoSize = false;
            validationLabel.Text = Resources.settingValidationLabel;
            validationLabel.Location = new Point(label5.Left, label5.Top + step);
            validationLabel.Size = new Size(F_PerformUpdateCheck.Left - label5.Left - 6, label5.Height);

            F_ValidateOnOpen.AutoSize = true;
            F_ValidateOnOpen.Text = Resources.settingValidateOnOpen;
            F_ValidateOnOpen.Location = new Point(F_PerformUpdateCheck.Left, F_PerformUpdateCheck.Top + step);
            F_ValidateOnOpen.UseVisualStyleBackColor = true;

            Controls.Add(validationLabel);
            Controls.Add(F_ValidateOnOpen);

            int bottom = F_ValidateOnOpen.Top + F_ValidateOnOpen.Height + 20;
            if (saveBtn.Top < bottom)
            {
                int shift = bottom - saveBtn.Top;
                saveBtn.Top += shift;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + shift);
            }
        }

        private void selectFolderBtn_Click(object sender, EventArgs e)
        {
            var r = folderBrowserDialog1.ShowDialog();
            if (r == DialogResult.OK)
            {
                attDestTb.Text = folderBrowserDialog1.SelectedPath;
            }
        }

        private void saveBtn_Click(object sender, EventArgs e)
        {
            var cdb = new ConfigDb();
            var pref = cdb.ReadPreferences();
            pref.AttachmentOutputFolder = folderBrowserDialog1.SelectedPath;
            if (languageCombo.SelectedItem != null)
            {
                pref.LanguageCode = ((LanguageDescriptor)languageCombo.SelectedItem).Code;
            }
            pref.OpenAfterSave = F_OpenAfterSave.Checked;
            pref.PerformUpdateCheck = F_PerformUpdateCheck.Checked;
            pref.ValidateOnOpen = F_ValidateOnOpen.Checked;

            /*
             * Here the user asked for the step, thus a database that does not answer gets
             * a message. The program goes on: the language of this session still follows
             * the choice, and the next start reads the values of before.
             */
            if (!cdb.TrySavePreferences(pref))
            {
                MessageBox.Show(Resources.msgSettingsNotSaved);
            }

            this.Close();

            pref.SetCulture();
        }
    }
}
