
using Microsoft.Web.WebView2.Core;
using Pacioli.Config.Persistence;
using Pacioli.Language.Resources;
using Pacioli.WindowsApp.Util;
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Pacioli.WindowsApp
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.

            /*
             * The check for a new version runs in the background after the main window
             * opens. See MainForm.CheckForUpdateAsync.
             */
            ApplicationConfiguration.Initialize();

            /* The appearance must come before the first window. See Theme. */
            Theme.Initialize(Theme.Parse(new ConfigDb().ReadPreferences().Theme));

            Application.Run(new MainForm(args));
        }
    }
}