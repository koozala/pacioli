using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Pacioli.Config.Persistence
{
    /*
     * The list of the files that the user opened last ("Zuletzt geöffnet").
     *
     * The list holds at most MaxCount files, the newest first, and each file only one
     * time. Two paths are the same file if they differ only in upper and lower case,
     * because the file system of Windows does not see that difference. A file that opens
     * again moves to the top.
     *
     * Each change goes to the database at once. A database that does not take the change
     * does not stop the program: the list then stays in memory until the program ends.
     *
     * Before each change, the list reads the database again. Thus two windows of Pacioli
     * do not delete the files of each other.
     */
    public sealed class RecentFiles
    {
        public const int MaxCount = 10;

        static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

        readonly ConfigDb db;

        /* A new array for each change, thus a caller can keep Items without a copy. */
        string[] items;

        /* Occurs after the list changed. The event comes on the thread of the change. */
        public event EventHandler? Changed;

        public RecentFiles(ConfigDb db)
        {
            this.db = db;
            db.TryReadRecentFiles(out List<string> files);
            items = Clean(files);
        }

        /* The list of the user from the usual database file. See UserPreferences.LoadPreferences. */
        public static RecentFiles Load()
        {
            return new RecentFiles(new ConfigDb());
        }

        /* The files, the newest first. */
        public IReadOnlyList<string> Items => items;

        /* True if the database did not take the last change. For a test and for a note. */
        public bool LastSaveFailed { get; private set; }

        /* Puts the file at the top of the list. An empty path does nothing. */
        public void Add(string path)
        {
            string fullPath = FullPath(path);
            if (fullPath.Length == 0)
            {
                return;
            }

            var list = new List<string> { fullPath };
            list.AddRange(Current().Where(item => !PathComparer.Equals(item, fullPath)));

            Apply(list);
        }

        /* Takes the file out of the list. A file that is not in the list does nothing. */
        public void Remove(string path)
        {
            string fullPath = FullPath(path);
            string[] current = Current();

            Apply(current.Where(item =>
                !PathComparer.Equals(item, fullPath) && !PathComparer.Equals(item, path)));
        }

        public void Clear()
        {
            Apply(Array.Empty<string>());
        }

        /*
         * Reads the list again from the database, for example before the menu opens. An
         * other window of Pacioli can have changed it. Changed occurs only if the list is
         * different.
         */
        public void Reload()
        {
            if (db.TryReadRecentFiles(out List<string> files))
            {
                SetItems(Clean(files));
            }
        }

        /* The list of the database, or the list in memory if the database does not answer. */
        string[] Current()
        {
            return db.TryReadRecentFiles(out List<string> files) ? Clean(files) : items;
        }

        void Apply(IEnumerable<string> files)
        {
            string[] list = Clean(files);

            LastSaveFailed = !db.TrySaveRecentFiles(list);
            SetItems(list);
        }

        void SetItems(string[] list)
        {
            if (list.SequenceEqual(items, StringComparer.Ordinal))
            {
                return;
            }

            items = list;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /*
         * Applies the rules of the list. The database can hold a list that breaks them,
         * for example after a change by hand.
         */
        static string[] Clean(IEnumerable<string> files)
        {
            return files
                .Where(file => !string.IsNullOrWhiteSpace(file))
                .Distinct(PathComparer)
                .Take(MaxCount)
                .ToArray();
        }

        /*
         * The full path of the file, thus the same file has the same text in each entry. A
         * path that Windows does not accept stays as it is.
         */
        static string FullPath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFullPath(path.Trim());
            }
            catch (Exception)
            {
                return path.Trim();
            }
        }
    }
}
