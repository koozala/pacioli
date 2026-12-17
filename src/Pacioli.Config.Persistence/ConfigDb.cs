using Microsoft.Data.Sqlite;
using System;
using System.IO;

namespace Pacioli.Config.Persistence
{
    /*
     * The preferences of the user, in a SQLite file beside the documents of the user.
     *
     * READING NEVER FAILS. If the file is not there, if an other program holds it, if the
     * disk gives an error, or if a value has the wrong form, ReadPreferences gives the
     * default preferences. A user who cannot read the settings must still be able to work
     * with the program: the settings are a comfort, not a condition.
     *
     * WRITING FAILS LOUDLY. SavePreferences raises its exception, because a user who asks
     * the program to keep a setting must learn that it did not happen. A caller that only
     * keeps a folder on the side uses TrySavePreferences.
     */
    public class ConfigDb
    {
        readonly string connectionString;

        /* The name of the file, for a message and for a test. */
        public string DatabasePath { get; }

        /*
         * True if the last call of ReadPreferences did not reach the database and gave the
         * default preferences. The application can show a note.
         */
        public bool UsedDefaults { get; private set; }

        /* The reason why the last read gave the default preferences, or null. */
        public Exception? LastReadError { get; private set; }

        public ConfigDb()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "pacioli.db"))
        {
        }

        /* Takes the path of the database file. A test gives a file of its own. */
        public ConfigDb(string databasePath)
        {
            DatabasePath = databasePath;
            connectionString = $"Data Source={databasePath}";

            RepairAnOldTable();
        }

        /*
         * An earlier version of Pacioli wrote the table with other columns. A read then
         * gives an error of SQLite, for example "no such column". The table holds nothing
         * that the program can use, thus it goes away and CreateTable makes it new.
         *
         * Only an error of SQLite about the form of the table leads to this step. A file
         * that an other program holds, or a disk without a right to write, must keep the
         * settings of the user: such an error goes away by itself, and the settings must
         * not go away with it.
         */
        void RepairAnOldTable()
        {
            try
            {
                ReadPreferencesOrThrow();
            }
            catch (SqliteException)
            {
                try
                {
                    DropTable();
                }
                catch (Exception)
                {
                    /* The table stays as it is. Each read then gives the defaults. */
                }
            }
            catch (Exception)
            {
                /* Not a question of the form of the table. Keep the table. */
            }
        }

        /*
         * The preferences of the user, or the default preferences if the database does not
         * answer. The method raises no exception.
         */
        public UserPreferences ReadPreferences()
        {
            try
            {
                UserPreferences preferences = ReadPreferencesOrThrow();
                UsedDefaults = false;
                LastReadError = null;
                return preferences;
            }
            catch (Exception error)
            {
                UsedDefaults = true;
                LastReadError = error;
                return new UserPreferences();
            }
        }

        UserPreferences ReadPreferencesOrThrow()
        {
            CreateTable();

            using (var connection = new SqliteConnection(connectionString))
            {
                UserPreferences preferences = new UserPreferences();
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
SELECT User, Folder, AttachmentFolder, Language, OpenAfterSave, PerformUpdateCheck, SendRatingData, ValidateOnOpen, Theme
FROM UserPreferences
WHERE User = $user
";
                command.Parameters.AddWithValue("$user", preferences.UserName);
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        /*
                         * Each value keeps the default of UserPreferences if the column is
                         * empty or holds an other type. Thus one bad column does not take
                         * the other settings with it.
                         */
                        preferences.DefaultFolder = Text(reader, "Folder", preferences.DefaultFolder);
                        preferences.AttachmentOutputFolder =
                            Text(reader, "AttachmentFolder", preferences.AttachmentOutputFolder);
                        preferences.LanguageCode = Text(reader, "Language", preferences.LanguageCode);
                        preferences.OpenAfterSave = Bool(reader, "OpenAfterSave", preferences.OpenAfterSave);
                        preferences.PerformUpdateCheck =
                            Bool(reader, "PerformUpdateCheck", preferences.PerformUpdateCheck);
                        preferences.SendRatingData = Bool(reader, "SendRatingData", preferences.SendRatingData);
                        preferences.ValidateOnOpen = Bool(reader, "ValidateOnOpen", preferences.ValidateOnOpen);
                        preferences.Theme = Text(reader, "Theme", preferences.Theme);
                    }
                }
                return preferences;
            }
        }

        public void SavePreferences(UserPreferences pref)
        {
            CreateTable();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
UPDATE UserPreferences
SET Folder = $folder, AttachmentFolder = $attachFlr, Language = $lang, OpenAfterSave = $openAfterSave, PerformUpdateCheck = $performUpdateCheck, SendRatingData = $sendRatingData, ValidateOnOpen = $validateOnOpen, Theme = $theme
WHERE User = $user
";
                AddParameters(command, pref);
                var r = command.ExecuteNonQuery();
                if (r == 0)
                {
                    var command2 = connection.CreateCommand();
                    command2.CommandText =
                        @"
INSERT INTO UserPreferences (User, Folder, AttachmentFolder, Language, OpenAfterSave, PerformUpdateCheck, SendRatingData, ValidateOnOpen, Theme)
VALUES ($user, $folder, $attachFlr, $lang, $openAfterSave, $performUpdateCheck, $sendRatingData, $validateOnOpen, $theme)
";
                    AddParameters(command2, pref);
                    r = command2.ExecuteNonQuery();
                }
            }
        }

        /*
         * Keeps the preferences, and gives false if the database does not take them.
         *
         * Use this method where the program keeps a value on the side, for example the
         * folder of the last save. There the work of the user must go on, also without the
         * database. Use SavePreferences where the user asked for the step.
         */
        public bool TrySavePreferences(UserPreferences pref)
        {
            try
            {
                SavePreferences(pref);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        void AddParameters(SqliteCommand command, UserPreferences pref)
        {
            command.Parameters.AddWithValue("$user", pref.UserName);
            command.Parameters.AddWithValue("$folder", pref.DefaultFolder);
            command.Parameters.AddWithValue("$attachFlr", pref.AttachmentOutputFolder);
            command.Parameters.AddWithValue("$lang", pref.LanguageCode);
            command.Parameters.AddWithValue("$openAfterSave", pref.OpenAfterSave);
            command.Parameters.AddWithValue("$performUpdateCheck", pref.PerformUpdateCheck);
            command.Parameters.AddWithValue("$sendRatingData", pref.SendRatingData);
            command.Parameters.AddWithValue("$validateOnOpen", pref.ValidateOnOpen);
            command.Parameters.AddWithValue("$theme", pref.Theme);
        }

        public void SaveProgramInfoVersionName(string versionName)
        {
            CreateTable_ProgramInfo();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
UPDATE ProgramInfo
SET VersionName = $name
";
                command.Parameters.AddWithValue("$name", versionName);
                var r = command.ExecuteNonQuery();
                if (r == 0)
                {
                    var command2 = connection.CreateCommand();
                    command2.CommandText =
                        @"
INSERT INTO ProgramInfo
VALUES ($name)
";
                    command2.Parameters.AddWithValue("$name", versionName);
                    r = command2.ExecuteNonQuery();
                }
            }
        }

        public string ReadProgramInfoVersionName()
        {
            CreateTable_ProgramInfo();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"SELECT VersionName FROM ProgramInfo";
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return reader.GetString(0);
                    }
                    else
                    {
                        return "noVersionAvailable";
                    }
                }
            }
        }

        /*
         * The files that the user opened last, the newest first.
         *
         * The list is a comfort, as the preferences are. Thus the read raises no
         * exception: if the database does not answer, the method gives false and an empty
         * list. The class RecentFiles keeps the rules of the list (length, order, no
         * duplicates); this method only gives what the table holds.
         */
        public bool TryReadRecentFiles(out List<string> files)
        {
            try
            {
                files = ReadRecentFilesOrThrow();
                return true;
            }
            catch (Exception)
            {
                files = new List<string>();
                return false;
            }
        }

        List<string> ReadRecentFilesOrThrow()
        {
            CreateTable_RecentFiles();

            var files = new List<string>();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
SELECT Path
FROM RecentFiles
WHERE User = $user
ORDER BY Position
";
                command.Parameters.AddWithValue("$user", Environment.UserName);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        /* A row without a path, for example from a change by hand, does not count. */
                        string path = Text(reader, "Path", string.Empty);
                        if (path.Length > 0)
                        {
                            files.Add(path);
                        }
                    }
                }
            }
            return files;
        }

        /*
         * Replaces the list of the user with the given files, in their order. The method
         * raises the exception of the database. The rows go in one transaction, thus a
         * failure does not leave half a list.
         */
        public void SaveRecentFiles(IEnumerable<string> files)
        {
            CreateTable_RecentFiles();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    var delete = connection.CreateCommand();
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM RecentFiles WHERE User = $user";
                    delete.Parameters.AddWithValue("$user", Environment.UserName);
                    delete.ExecuteNonQuery();

                    int position = 0;
                    foreach (string path in files)
                    {
                        var insert = connection.CreateCommand();
                        insert.Transaction = transaction;
                        insert.CommandText =
                            "INSERT INTO RecentFiles (User, Position, Path) VALUES ($user, $position, $path)";
                        insert.Parameters.AddWithValue("$user", Environment.UserName);
                        insert.Parameters.AddWithValue("$position", position++);
                        insert.Parameters.AddWithValue("$path", path);
                        insert.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }
            }
        }

        /*
         * Keeps the list, and gives false if the database does not take it. The program
         * records a file on the side while the user works, thus a failure must not stop
         * that work. See TrySavePreferences.
         */
        public bool TrySaveRecentFiles(IEnumerable<string> files)
        {
            try
            {
                SaveRecentFiles(files);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /*
         * The shares of the width of the views of a document, as the table holds them: the
         * name of the view and its share.
         *
         * The widths are a comfort, as the preferences are. Thus the read raises no
         * exception: if the database does not answer, the method gives false and an empty
         * list. The class ViewWidths examines the values; this method only gives what the
         * table holds. A value that is not a number comes as NaN.
         */
        public bool TryReadViewWidths(out List<KeyValuePair<string, double>> widths)
        {
            try
            {
                widths = ReadViewWidthsOrThrow();
                return true;
            }
            catch (Exception)
            {
                widths = new List<KeyValuePair<string, double>>();
                return false;
            }
        }

        List<KeyValuePair<string, double>> ReadViewWidthsOrThrow()
        {
            CreateTable_ViewWidths();

            var widths = new List<KeyValuePair<string, double>>();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
SELECT View, Share
FROM ViewWidths
WHERE User = $user
";
                command.Parameters.AddWithValue("$user", Environment.UserName);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        widths.Add(new KeyValuePair<string, double>(
                            Text(reader, "View", string.Empty),
                            Number(reader, "Share")));
                    }
                }
            }
            return widths;
        }

        /*
         * Replaces the shares of the user with the given shares. An empty list removes the
         * rows, thus the next read gives the defaults. The method raises the exception of
         * the database. The rows go in one transaction, thus a failure does not leave a
         * part of the shares.
         */
        public void SaveViewWidths(IEnumerable<KeyValuePair<string, double>> widths)
        {
            CreateTable_ViewWidths();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    var delete = connection.CreateCommand();
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM ViewWidths WHERE User = $user";
                    delete.Parameters.AddWithValue("$user", Environment.UserName);
                    delete.ExecuteNonQuery();

                    foreach (KeyValuePair<string, double> width in widths)
                    {
                        var insert = connection.CreateCommand();
                        insert.Transaction = transaction;
                        insert.CommandText =
                            "INSERT INTO ViewWidths (User, View, Share) VALUES ($user, $view, $share)";
                        insert.Parameters.AddWithValue("$user", Environment.UserName);
                        insert.Parameters.AddWithValue("$view", width.Key);
                        insert.Parameters.AddWithValue("$share", width.Value);
                        insert.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }
            }
        }

        /*
         * Keeps the shares, and gives false if the database does not take them. The end of
         * a drag of the user must not stop the work. See TrySavePreferences.
         */
        public bool TrySaveViewWidths(IEnumerable<KeyValuePair<string, double>> widths)
        {
            try
            {
                SaveViewWidths(widths);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /*
         * The number of a column, or NaN if the column is empty or holds no number. A
         * person can change the table by hand, thus a text that is a number also counts.
         */
        static double Number(SqliteDataReader reader, string column)
        {
            try
            {
                int position = reader.GetOrdinal(column);
                if (reader.IsDBNull(position))
                {
                    return double.NaN;
                }

                return reader.GetValue(position) switch
                {
                    double number => number,
                    long number => number,
                    string text => double.TryParse(text, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double parsed)
                        ? parsed
                        : double.NaN,
                    _ => double.NaN
                };
            }
            catch (Exception)
            {
                return double.NaN;
            }
        }

        /* The text of a column, or the given value if the column is empty or of an other type. */
        static string Text(SqliteDataReader reader, string column, string fallback)
        {
            try
            {
                int position = reader.GetOrdinal(column);
                if (reader.IsDBNull(position))
                {
                    return fallback;
                }

                string value = reader.GetString(position);
                return string.IsNullOrWhiteSpace(value) ? fallback : value;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        /*
         * The true or false value of a column.
         *
         * SQLite has no type for true and false. A version of Pacioli wrote a number, and
         * an other one can write a text. Thus the method takes both forms.
         */
        static bool Bool(SqliteDataReader reader, string column, bool fallback)
        {
            try
            {
                int position = reader.GetOrdinal(column);
                if (reader.IsDBNull(position))
                {
                    return fallback;
                }

                object value = reader.GetValue(position);

                return value switch
                {
                    long number => number != 0,
                    int number => number != 0,
                    bool flag => flag,
                    string text => bool.TryParse(text, out bool parsed)
                        ? parsed
                        : long.TryParse(text, out long number) ? number != 0 : fallback,
                    _ => fallback
                };
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        void CreateTable()
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
CREATE TABLE IF NOT EXISTS UserPreferences (User TEXT, Folder TEXT, AttachmentFolder TEXT, Language TEXT, OpenAfterSave BOOLEAN, PerformUpdateCheck BOOLEAN, SendRatingData BOOLEAN, ValidateOnOpen BOOLEAN, Theme TEXT)
";
                command.ExecuteNonQuery();

                AddColumnIfMissing(connection, "ValidateOnOpen", "BOOLEAN");
                AddColumnIfMissing(connection, "Theme", "TEXT");
            }
        }

        /*
         * Adds a column that a newer version of Pacioli needs to a table of an older
         * version. Without the column, the read gives "no such column", and
         * RepairAnOldTable would then drop the table with the settings of the user.
         * The new column holds no value; the read then gives the default.
         */
        static void AddColumnIfMissing(SqliteConnection connection, string column, string type)
        {
            var check = connection.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('UserPreferences') WHERE name = $column";
            check.Parameters.AddWithValue("$column", column);

            if (Convert.ToInt64(check.ExecuteScalar()) == 0)
            {
                var alter = connection.CreateCommand();
                alter.CommandText = $"ALTER TABLE UserPreferences ADD COLUMN {column} {type}";
                alter.ExecuteNonQuery();
            }
        }

        void CreateTable_ProgramInfo()
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
CREATE TABLE IF NOT EXISTS ProgramInfo (VersionName TEXT)
";
                command.ExecuteNonQuery();
            }
        }

        /*
         * The table of the recent files is new in this version. The database of an earlier
         * version does not have it; this statement adds it and does not touch the other
         * tables. The table is separate from UserPreferences, thus RepairAnOldTable never
         * drops the list, and the list never drops the settings.
         */
        void CreateTable_RecentFiles()
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
CREATE TABLE IF NOT EXISTS RecentFiles (User TEXT, Position INTEGER, Path TEXT)
";
                command.ExecuteNonQuery();
            }
        }

        /*
         * The table of the widths of the views is new in this version. As for the recent
         * files, the statement adds it to the database of an earlier version and does not
         * touch the other tables. One row per user and view: a new view needs no new
         * column, and RepairAnOldTable never drops the widths.
         */
        void CreateTable_ViewWidths()
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
CREATE TABLE IF NOT EXISTS ViewWidths (User TEXT, View TEXT, Share REAL)
";
                command.ExecuteNonQuery();
            }
        }

        void DropTable()
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText =
                    @"
DROP TABLE UserPreferences
";
                command.ExecuteNonQuery();
            }
        }
    }
}
