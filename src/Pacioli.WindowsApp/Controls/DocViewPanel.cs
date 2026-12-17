using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Pacioli.Preview.ImageGeneration;
using Pacioli.WindowsApp.Util;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static iText.IO.Util.IntHashtable;

namespace Pacioli.WindowsApp.Controls
{
    public partial class DocViewPanel : UserControl
    {
        /*
         * The browser environment that all panels share. Each panel used to make an
         * environment of its own, and it waited for it with ".Result" on the UI thread.
         * That stopped the window for each document. One environment is sufficient,
         * because all panels use the same folder for the browser data.
         *
         * Only the UI thread uses this field, thus it needs no lock. A failed creation
         * does not stay in the field: the next panel tries again.
         */
        private static Task<CoreWebView2Environment>? sharedEnvironment;

        public DocViewPanel(string title)
        {
            InitializeComponent();

            F_TopLabel.Text = title;
            F_TopLabel.ForeColor = Theme.Colors.TitleText;
            F_TitlePanel.BackColor = Theme.Colors.ContentTitle;
            F_WebView.DefaultBackgroundColor = Color.FromArgb(Theme.Colors.Content.ToArgb());
            RoundedCorners.Apply(F_TitlePanel);
        }

        private static Task<CoreWebView2Environment> GetEnvironmentAsync()
        {
            if (sharedEnvironment == null || sharedEnvironment.IsFaulted || sharedEnvironment.IsCanceled)
            {
                string userDataFolder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                sharedEnvironment = CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            }

            return sharedEnvironment;
        }

        public TableLayoutPanel FF_TitlePanel
        {
            get
            {
                return F_TitlePanel;
            }
        }

        public WebView2 FF_WebView
        {
            get
            {
                return F_WebView;
            }
        }

        /*
         * Shows a file in the browser. The browser starts first, without a stop of the
         * UI thread. The source goes to the browser only after the start, because a
         * source before the start makes the browser start with an environment of its
         * own, and the start with the shared environment then fails.
         *
         * If the panel goes away during the start, the method does nothing more.
         */
        public async Task SetDocumentAsync(string fileName)
        {
            CoreWebView2Environment environment = await GetEnvironmentAsync();
            if (IsDisposed)
            {
                return;
            }

            await F_WebView.EnsureCoreWebView2Async(environment);
            if (IsDisposed)
            {
                return;
            }

            /* The bar and the background of the PDF viewer follow the appearance. */
            F_WebView.CoreWebView2.Profile.PreferredColorScheme = Theme.IsDark
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;

            F_WebView.Source = new Uri(fileName);
        }

        public void Cleanup()
        {
            if (FF_WebView.CoreWebView2 != null)
            {
                var profile = FF_WebView.CoreWebView2.Profile;
                var task = profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile);
            }
        }

    }
}
