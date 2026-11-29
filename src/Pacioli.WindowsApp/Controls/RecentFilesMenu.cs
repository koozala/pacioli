using Pacioli.Config.Persistence;
using Pacioli.Language.Resources;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * The submenu "Zuletzt geöffnet" in the menu "Datei".
     *
     * The submenu has one entry for each recent file: the name of the file with a number
     * as access key (&1 to &9, then 1&0), and the full path as tool tip. Below the entries
     * are a separator and "Liste leeren". If the list is empty, the submenu is disabled.
     *
     * The class makes the submenu in code and puts it into the menu at run time, thus
     * MainForm.Designer.cs stays as it is.
     *
     * The entries come new each time the parent menu opens, and not at the moment the
     * list changes. A click on an entry can change the list (a file that is not there any
     * more goes out of it), and an entry must not go away during its own click.
     */
    internal sealed class RecentFilesMenu
    {
        private readonly RecentFiles recentFiles;
        private readonly ToolStripMenuItem submenu;

        /* Occurs when the user selects an entry. The argument is the full path of the file. */
        public event EventHandler<string>? FileRequested;

        /*
         * Puts the submenu into the parent menu, directly below the item "after". If
         * "after" is not in the parent menu, the submenu goes to the top.
         */
        public RecentFilesMenu(ToolStripMenuItem parent, ToolStripItem? after, RecentFiles recentFiles)
        {
            this.recentFiles = recentFiles;

            submenu = new ToolStripMenuItem(Resources.RecentFilesMenu)
            {
                Name = "recentFilesToolStripMenuItem"
            };
            submenu.DropDown.ShowItemToolTips = true;

            int index = after == null ? -1 : parent.DropDownItems.IndexOf(after);
            parent.DropDownItems.Insert(index + 1, submenu);

            /* An other window of Pacioli can have changed the list in the database. */
            parent.DropDownOpening += (sender, e) =>
            {
                recentFiles.Reload();
                Rebuild();
            };

            Rebuild();
        }

        private void Rebuild()
        {
            IReadOnlyList<string> files = recentFiles.Items;

            var oldItems = submenu.DropDownItems.Cast<ToolStripItem>().ToList();
            submenu.DropDownItems.Clear();
            foreach (ToolStripItem item in oldItems)
            {
                item.Dispose();
            }

            for (int i = 0; i < files.Count; i++)
            {
                string path = files[i];
                var entry = new ToolStripMenuItem(MenuText(i + 1, path))
                {
                    ToolTipText = path
                };
                entry.Click += (sender, e) => FileRequested?.Invoke(this, path);
                submenu.DropDownItems.Add(entry);
            }

            if (files.Count > 0)
            {
                submenu.DropDownItems.Add(new ToolStripSeparator());

                var clear = new ToolStripMenuItem(Resources.RecentFilesClear);
                clear.Click += (sender, e) => recentFiles.Clear();
                submenu.DropDownItems.Add(clear);
            }

            submenu.Enabled = files.Count > 0;
        }

        /*
         * The text of an entry. The number is the access key: 1 to 9, and 0 of the 10. An
         * ampersand in the name of the file is doubled, else the menu shows it as an
         * access key.
         */
        internal static string MenuText(int number, string path)
        {
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name))
            {
                name = path;
            }

            name = name.Replace("&", "&&");

            string key = number switch
            {
                < 10 => "&" + number,
                10 => "1&0",
                _ => number.ToString()
            };

            return key + " " + name;
        }
    }
}
