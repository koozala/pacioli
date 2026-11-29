using Microsoft.Data.Sqlite;

namespace Pacioli.Config.Persistence.Test
{
    /*
     * The list of the files that the user opened last.
     *
     * The tests use a database file of their own, thus they do not touch the file of the
     * person that runs them. The paths of the files are only text: the list does not open
     * the files.
     */
    public class RecentFilesTests
    {
        string folder = string.Empty;
        string databasePath = string.Empty;

        [SetUp]
        public void Setup()
        {
            folder = Path.Combine(Path.GetTempPath(), "Pacioli.Config.Test", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            databasePath = Path.Combine(folder, "pacioli.db");
        }

        [TearDown]
        public void RemoveTheDatabase()
        {
            SqliteConnection.ClearAllPools();

            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
                /* A file that stays on the disk must not make the test run fail. */
            }
        }

        string FileName(int number) => Path.Combine(folder, $"invoice-{number}.xml");

        [Test]
        public void ANewDatabaseGivesAnEmptyList()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));

            Assert.That(recent.Items, Is.Empty);
        }

        [Test]
        public void AFileComesBackFromTheDatabase()
        {
            new RecentFiles(new ConfigDb(databasePath)).Add(FileName(1));

            var read = new RecentFiles(new ConfigDb(databasePath));

            Assert.That(read.Items, Is.EqualTo(new[] { FileName(1) }));
        }

        [Test]
        public void TheNewestFileIsFirst()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));

            recent.Add(FileName(1));
            recent.Add(FileName(2));
            recent.Add(FileName(3));

            Assert.That(recent.Items, Is.EqualTo(new[] { FileName(3), FileName(2), FileName(1) }));
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(recent.Items),
                "The database keeps the order.");
        }

        /* A file that opens again moves to the top, and it is in the list only one time. */
        [Test]
        public void AFileThatOpensAgainMovesToTheTop()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            recent.Add(FileName(1));
            recent.Add(FileName(2));
            recent.Add(FileName(3));

            recent.Add(FileName(1));

            Assert.That(recent.Items, Is.EqualTo(new[] { FileName(1), FileName(3), FileName(2) }));
        }

        /* The file system of Windows does not see upper and lower case. */
        [Test]
        public void TheSameFileInOtherCaseIsNoDuplicate()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            recent.Add(FileName(1));
            recent.Add(FileName(2));

            recent.Add(FileName(1).ToUpperInvariant());

            Assert.That(recent.Items, Has.Count.EqualTo(2));
            Assert.That(recent.Items[0], Is.EqualTo(FileName(1).ToUpperInvariant()), "The new text applies.");
        }

        [Test]
        public void AFileWithARelativePathGetsItsFullPath()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));

            recent.Add("invoice.xml");

            Assert.That(recent.Items[0], Is.EqualTo(Path.GetFullPath("invoice.xml")));
        }

        [Test]
        public void TheListKeepsTheTenNewestFiles()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));

            for (int number = 1; number <= 12; number++)
            {
                recent.Add(FileName(number));
            }

            Assert.That(recent.Items, Has.Count.EqualTo(RecentFiles.MaxCount));
            Assert.That(recent.Items[0], Is.EqualTo(FileName(12)));
            Assert.That(recent.Items[RecentFiles.MaxCount - 1], Is.EqualTo(FileName(3)));
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Has.Count.EqualTo(RecentFiles.MaxCount));
        }

        [Test]
        public void RemoveTakesTheFileOut()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            recent.Add(FileName(1));
            recent.Add(FileName(2));

            recent.Remove(FileName(1).ToUpperInvariant());

            Assert.That(recent.Items, Is.EqualTo(new[] { FileName(2) }));
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(new[] { FileName(2) }));
        }

        [Test]
        public void ClearEmptiesTheList()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            recent.Add(FileName(1));
            recent.Add(FileName(2));

            recent.Clear();

            Assert.That(recent.Items, Is.Empty);
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.Empty);
        }

        [Test]
        public void ChangedOccursOnlyForAChange()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            int count = 0;
            recent.Changed += (sender, e) => count++;

            recent.Add(FileName(1));
            Assert.That(count, Is.EqualTo(1), "Add");

            recent.Add(FileName(1));
            Assert.That(count, Is.EqualTo(1), "The same file at the top is no change.");

            recent.Remove(FileName(2));
            Assert.That(count, Is.EqualTo(1), "A file that is not in the list is no change.");

            recent.Remove(FileName(1));
            Assert.That(count, Is.EqualTo(2), "Remove");

            recent.Add(FileName(1));
            recent.Clear();
            Assert.That(count, Is.EqualTo(4), "Add and Clear");
        }

        /* Two windows of Pacioli must not delete the files of each other. */
        [Test]
        public void AChangeKeepsTheFilesOfAnOtherWindow()
        {
            var first = new RecentFiles(new ConfigDb(databasePath));
            var second = new RecentFiles(new ConfigDb(databasePath));

            first.Add(FileName(1));
            second.Add(FileName(2));

            Assert.That(second.Items, Is.EqualTo(new[] { FileName(2), FileName(1) }));

            first.Reload();
            Assert.That(first.Items, Is.EqualTo(second.Items));
        }

        /*
         * The database of an earlier version has no table for the list. The list must
         * work, and the settings of the user must stay.
         */
        [Test]
        public void ADatabaseWithoutTheTableKeepsTheSettings()
        {
            Execute(databasePath,
                "CREATE TABLE UserPreferences (User TEXT, Folder TEXT, AttachmentFolder TEXT, Language TEXT, OpenAfterSave BOOLEAN, PerformUpdateCheck BOOLEAN, SendRatingData BOOLEAN, ValidateOnOpen BOOLEAN)");
            Execute(databasePath,
                $"INSERT INTO UserPreferences VALUES ('{Environment.UserName}', 'C:\\old', '{folder}', 'en', 0, 0, 0, 0)");

            var db = new ConfigDb(databasePath);
            var recent = new RecentFiles(db);

            Assert.That(recent.Items, Is.Empty);

            recent.Add(FileName(1));

            Assert.That(recent.LastSaveFailed, Is.False);
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(new[] { FileName(1) }));

            var preferences = new ConfigDb(databasePath).ReadPreferences();
            Assert.That(preferences.DefaultFolder, Is.EqualTo("C:\\old"), "The settings of the user stay.");
            Assert.That(preferences.OpenAfterSave, Is.False);
        }

        /* The list is per user, as the preferences are. */
        [Test]
        public void TheListOfAnOtherUserDoesNotShow()
        {
            var recent = new RecentFiles(new ConfigDb(databasePath));
            recent.Add(FileName(1));

            Execute(databasePath, "INSERT INTO RecentFiles (User, Position, Path) VALUES ('someone else', 0, 'C:\\other.xml')");

            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(new[] { FileName(1) }));
        }

        /* A list that a person changed by hand can break the rules. The read applies them. */
        [Test]
        public void TheReadRemovesDuplicatesAndEmptyRows()
        {
            new RecentFiles(new ConfigDb(databasePath)).Clear();

            string user = Environment.UserName;
            Execute(databasePath, $"INSERT INTO RecentFiles VALUES ('{user}', 0, 'C:\\a.xml')");
            Execute(databasePath, $"INSERT INTO RecentFiles VALUES ('{user}', 1, NULL)");
            Execute(databasePath, $"INSERT INTO RecentFiles VALUES ('{user}', 2, 'C:\\A.XML')");
            Execute(databasePath, $"INSERT INTO RecentFiles VALUES ('{user}', 3, 'C:\\b.xml')");

            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(new[] { "C:\\a.xml", "C:\\b.xml" }));
        }

        /*
         * A database that the program cannot open must not stop the program. The list
         * then stays in memory.
         */
        [Test]
        public void ADatabaseThatTheProgramCannotReadGivesAListInMemory()
        {
            /* A directory in the place of the file: no connection can open it. */
            string path = Path.Combine(folder, "a-directory.db");
            Directory.CreateDirectory(path);

            RecentFiles? recent = null;
            Assert.DoesNotThrow(new Action(() => recent = new RecentFiles(new ConfigDb(path))));
            Assert.That(recent!.Items, Is.Empty);

            Assert.DoesNotThrow(new Action(() => recent.Add(FileName(1))));
            Assert.That(recent.LastSaveFailed, Is.True);
            Assert.That(recent.Items, Is.EqualTo(new[] { FileName(1) }));

            Assert.DoesNotThrow(new Action(() => recent.Add(FileName(2))));
            Assert.That(recent.Items, Is.EqualTo(new[] { FileName(2), FileName(1) }));

            Assert.DoesNotThrow(new Action(() => recent.Clear()));
            Assert.That(recent.Items, Is.Empty);
        }

        [Test]
        public void TrySaveRecentFilesGivesFalseForADatabaseThatDoesNotTakeIt()
        {
            string path = Path.Combine(folder, "one-more-directory.db");
            Directory.CreateDirectory(path);

            Assert.That(new ConfigDb(path).TrySaveRecentFiles(new[] { FileName(1) }), Is.False);
            Assert.That(new ConfigDb(path).TryReadRecentFiles(out List<string> files), Is.False);
            Assert.That(files, Is.Empty);
        }

        static void Execute(string databasePath, string sql)
        {
            using var connection = new SqliteConnection($"Data Source={databasePath}");
            connection.Open();
            var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }
}
