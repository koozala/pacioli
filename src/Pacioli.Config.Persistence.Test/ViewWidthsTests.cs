using Microsoft.Data.Sqlite;

namespace Pacioli.Config.Persistence.Test
{
    /*
     * The shares of the widths of the views of a document, their storage, and the rules
     * that change them into pixels.
     *
     * The tests use a database file of their own, thus they do not touch the file of the
     * person that runs them.
     */
    public class ViewWidthsTests
    {
        const double Tolerance = 1e-9;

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

        static readonly double[] Custom = { 0.4, 0.1, 0.3, 0.2 };

        /* ---- Storage ---- */

        [Test]
        public void ANewDatabaseGivesNoRows()
        {
            var db = new ConfigDb(databasePath);

            Assert.That(db.TryReadViewWidths(out var rows), Is.True, "A new file is not an error.");
            Assert.That(rows, Is.Empty);
        }

        [Test]
        public void TheRowsComeBackFromTheDatabase()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));

            Assert.That(new ConfigDb(databasePath).TryReadViewWidths(out var rows), Is.True);
            Assert.That(rows.Select(row => row.Key),
                Is.EquivalentTo(new[] { "Rendered", "Original", "Xml", "Validation" }));
            Assert.That(rows.Single(row => row.Key == "Xml").Value, Is.EqualTo(0.3).Within(Tolerance));
        }

        [Test]
        public void ASaveReplacesTheRowsAndAnEmptySaveRemovesThem()
        {
            var db = new ConfigDb(databasePath);
            db.SaveViewWidths(ViewWidths.ToRows(Custom));
            db.SaveViewWidths(ViewWidths.ToRows(ViewWidths.DefaultShares));

            db.TryReadViewWidths(out var rows);
            Assert.That(rows, Has.Count.EqualTo(ViewWidths.ViewCount), "No second set of rows.");

            db.SaveViewWidths(Array.Empty<KeyValuePair<string, double>>());
            db.TryReadViewWidths(out rows);
            Assert.That(rows, Is.Empty);
        }

        /* The shares are per user, as the preferences are. */
        [Test]
        public void TheRowsOfAnOtherUserDoNotShow()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, "INSERT INTO ViewWidths (User, View, Share) VALUES ('someone else', 'Xml', 0.9)");

            var widths = new ViewWidths(new ConfigDb(databasePath));

            Assert.That(widths.Shares, Is.EqualTo(Custom).Within(Tolerance));
        }

        /*
         * The database of an earlier version has no table for the widths. The widths must
         * work, and the settings and the recent files of the user must stay.
         */
        [Test]
        public void ADatabaseWithoutTheTableKeepsTheSettings()
        {
            Execute(databasePath,
                "CREATE TABLE UserPreferences (User TEXT, Folder TEXT, AttachmentFolder TEXT, Language TEXT, OpenAfterSave BOOLEAN, PerformUpdateCheck BOOLEAN, SendRatingData BOOLEAN, ValidateOnOpen BOOLEAN)");
            Execute(databasePath,
                $"INSERT INTO UserPreferences VALUES ('{Environment.UserName}', 'C:\\old', '{folder}', 'en', 0, 0, 0, 0)");
            Execute(databasePath, "CREATE TABLE RecentFiles (User TEXT, Position INTEGER, Path TEXT)");
            Execute(databasePath, $"INSERT INTO RecentFiles VALUES ('{Environment.UserName}', 0, 'C:\\a.xml')");

            var widths = new ViewWidths(new ConfigDb(databasePath));
            Assert.That(widths.Shares, Is.EqualTo(ViewWidths.DefaultShares));

            widths.Set(Custom);
            Assert.That(widths.LastSaveFailed, Is.False);
            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(Custom).Within(Tolerance));

            var preferences = new ConfigDb(databasePath).ReadPreferences();
            Assert.That(preferences.DefaultFolder, Is.EqualTo("C:\\old"), "The settings of the user stay.");
            Assert.That(preferences.OpenAfterSave, Is.False);
            Assert.That(new RecentFiles(new ConfigDb(databasePath)).Items, Is.EqualTo(new[] { "C:\\a.xml" }),
                "The recent files stay.");
        }

        /* An old table UserPreferences that RepairAnOldTable drops does not take the widths with it. */
        [Test]
        public void TheRepairOfAnOldTableKeepsTheWidths()
        {
            new ViewWidths(new ConfigDb(databasePath)).Set(Custom);

            Execute(databasePath, "DROP TABLE UserPreferences");
            Execute(databasePath, "CREATE TABLE UserPreferences (User TEXT, SomethingOld TEXT)");

            var db = new ConfigDb(databasePath);

            Assert.That(new ViewWidths(db).Shares, Is.EqualTo(Custom).Within(Tolerance));
        }

        /* A directory in the place of the file: no connection can open it. */
        [Test]
        public void ADatabaseThatTheProgramCannotOpenGivesTheDefaults()
        {
            string path = Path.Combine(folder, "a-directory.db");
            Directory.CreateDirectory(path);

            Assert.That(new ConfigDb(path).TryReadViewWidths(out var rows), Is.False);
            Assert.That(rows, Is.Empty);
            Assert.That(new ConfigDb(path).TrySaveViewWidths(ViewWidths.ToRows(Custom)), Is.False);

            ViewWidths? widths = null;
            Assert.DoesNotThrow(new Action(() => widths = new ViewWidths(new ConfigDb(path))));
            Assert.That(widths!.Shares, Is.EqualTo(ViewWidths.DefaultShares));

            /* The shares then stay in memory until the program ends. */
            Assert.DoesNotThrow(new Action(() => widths.Set(Custom)));
            Assert.That(widths.LastSaveFailed, Is.True);
            Assert.That(widths.Shares, Is.EqualTo(Custom).Within(Tolerance));

            Assert.DoesNotThrow(new Action(() => widths.Reset()));
            Assert.That(widths.Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        /* ---- ViewWidths ---- */

        [Test]
        public void ANewDatabaseGivesTheDefaultShares()
        {
            var widths = new ViewWidths(new ConfigDb(databasePath));

            Assert.That(widths.Shares, Is.EqualTo(new[] { 0.25, 0.25, 0.25, 0.25 }));
        }

        [Test]
        public void SetKeepsTheSharesInTheDatabase()
        {
            var widths = new ViewWidths(new ConfigDb(databasePath));

            widths.Set(Custom);

            Assert.That(widths.LastSaveFailed, Is.False);
            Assert.That(widths.Shares, Is.EqualTo(Custom).Within(Tolerance));
            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(Custom).Within(Tolerance));
        }

        [Test]
        public void ChangedOccursOnlyForAChange()
        {
            var widths = new ViewWidths(new ConfigDb(databasePath));
            int count = 0;
            widths.Changed += (sender, e) => count++;

            widths.Set(Custom);
            Assert.That(count, Is.EqualTo(1), "Set");

            widths.Set(Custom);
            Assert.That(count, Is.EqualTo(1), "The same shares are no change.");

            widths.Set(new[] { -0.1, 0.5, 0.3, 0.3 });
            Assert.That(count, Is.EqualTo(1), "Shares that are not valid do nothing.");
            Assert.That(widths.Shares, Is.EqualTo(Custom).Within(Tolerance));

            widths.Reset();
            Assert.That(count, Is.EqualTo(2), "Reset");

            widths.Reset();
            Assert.That(count, Is.EqualTo(2), "A second reset is no change.");
        }

        [Test]
        public void ResetGivesTheDefaultsAndRemovesTheRows()
        {
            var widths = new ViewWidths(new ConfigDb(databasePath));
            widths.Set(Custom);

            widths.Reset();

            Assert.That(widths.Shares, Is.EqualTo(ViewWidths.DefaultShares));
            Assert.That(new ConfigDb(databasePath).TryReadViewWidths(out var rows), Is.True);
            Assert.That(rows, Is.Empty);
            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        /* The program writes a sum of exactly 1. A small difference from a change by hand counts. */
        [Test]
        public void SharesWithASumNearOneGetASumOfOne()
        {
            Assert.That(ViewWidths.TryNormalize(new[] { 0.4, 0.1, 0.3, 0.205 }, out double[] normalized), Is.True);
            Assert.That(normalized.Sum(), Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(normalized[0] / normalized[1], Is.EqualTo(4.0).Within(Tolerance), "The ratio stays.");
        }

        [TestCase(new[] { -0.1, 0.5, 0.3, 0.3 }, TestName = "A negative share")]
        [TestCase(new[] { 0.0, 0.4, 0.3, 0.3 }, TestName = "A share of zero")]
        [TestCase(new[] { double.NaN, 0.4, 0.3, 0.3 }, TestName = "A share that is NaN")]
        [TestCase(new[] { double.PositiveInfinity, 0.4, 0.3, 0.3 }, TestName = "An infinite share")]
        [TestCase(new[] { 0.5, 0.5, 0.5, 0.5 }, TestName = "A sum far from 1")]
        [TestCase(new[] { 0.5, 0.5 }, TestName = "Too few shares")]
        [TestCase(new[] { 0.2, 0.2, 0.2, 0.2, 0.2 }, TestName = "Too many shares")]
        public void SharesThatAreNotValidGiveTheDefaults(double[] values)
        {
            Assert.That(ViewWidths.TryNormalize(values, out double[] normalized), Is.False);
            Assert.That(normalized, Is.EqualTo(ViewWidths.DefaultShares));
        }

        [TestCase("-0.1", TestName = "A stored negative share")]
        [TestCase("NULL", TestName = "A stored empty share")]
        [TestCase("'wide'", TestName = "A stored text")]
        [TestCase("0.9", TestName = "A stored sum far from 1")]
        public void StoredValuesThatAreNotValidGiveTheDefaults(string xmlShare)
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, $"UPDATE ViewWidths SET Share = {xmlShare} WHERE View = 'Xml'");

            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        [Test]
        public void AStoredNumberAsTextCounts()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, "UPDATE ViewWidths SET Share = '0.3' WHERE View = 'Xml'");

            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(Custom).Within(Tolerance));
        }

        [Test]
        public void AnUnknownViewGivesTheDefaults()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, $"INSERT INTO ViewWidths VALUES ('{Environment.UserName}', 'Preview3D', 0.0001)");

            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        [Test]
        public void ANumberInThePlaceOfTheNameGivesTheDefaults()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, "UPDATE ViewWidths SET View = '2' WHERE View = 'Xml'");

            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        [Test]
        public void AMissingViewGivesTheDefaults()
        {
            new ConfigDb(databasePath).SaveViewWidths(ViewWidths.ToRows(Custom));
            Execute(databasePath, "DELETE FROM ViewWidths WHERE View = 'Validation'");

            Assert.That(new ViewWidths(new ConfigDb(databasePath)).Shares, Is.EqualTo(ViewWidths.DefaultShares));
        }

        [Test]
        public void AViewTwoTimesGivesTheDefaults()
        {
            var rows = ViewWidths.ToRows(Custom).ToList();
            rows.Add(new KeyValuePair<string, double>("Xml", 0.3));

            Assert.That(ViewWidths.FromRows(rows), Is.EqualTo(ViewWidths.DefaultShares));
        }

        /* ---- Layout ---- */

        [Test]
        public void EqualSharesGiveEqualWidths()
        {
            Assert.That(ViewWidthLayout.Widths(new[] { 0.25, 0.25 }, 1000, 150), Is.EqualTo(new[] { 500, 500 }));
        }

        /* Hidden views do not count: the visible views divide the width in the ratio of their shares. */
        [Test]
        public void TheVisibleViewsDivideTheWidthInTheRatioOfTheirShares()
        {
            Assert.That(ViewWidthLayout.Widths(new[] { 0.4, 0.3, 0.1 }, 1600, 150), Is.EqualTo(new[] { 800, 600, 200 }));
        }

        [Test]
        public void TheSumOfTheWidthsIsTheAvailableWidth()
        {
            int[] widths = ViewWidthLayout.Widths(new[] { 1.0, 1.0, 1.0 }, 1001, 150);

            Assert.That(widths.Sum(), Is.EqualTo(1001));
            Assert.That(widths.Max() - widths.Min(), Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void AViewGetsAtLeastTheMinimum()
        {
            int[] widths = ViewWidthLayout.Widths(new[] { 0.9, 0.05, 0.05 }, 1000, 150);

            Assert.That(widths, Is.EqualTo(new[] { 700, 150, 150 }));
        }

        /* A view that the minimum of an other view makes smaller can fall below the minimum, too. */
        [Test]
        public void TheMinimumAppliesAgainAfterTheRestBecomesSmaller()
        {
            int[] widths = ViewWidthLayout.Widths(new[] { 0.6, 0.2, 0.18, 0.02 }, 800, 150);

            Assert.That(widths.Sum(), Is.EqualTo(800));
            Assert.That(widths.Min(), Is.GreaterThanOrEqualTo(150));
            Assert.That(widths[3], Is.EqualTo(150));
        }

        [Test]
        public void AWindowThatIsTooNarrowGivesEqualWidths()
        {
            Assert.That(ViewWidthLayout.Widths(new[] { 0.7, 0.2, 0.1 }, 300, 150), Is.EqualTo(new[] { 100, 100, 100 }));
        }

        [Test]
        public void NoWidthGivesNoPixels()
        {
            Assert.That(ViewWidthLayout.Widths(new[] { 0.5, 0.5 }, 0, 150), Is.EqualTo(new[] { 0, 0 }));
            Assert.That(ViewWidthLayout.Widths(Array.Empty<double>(), 500, 150), Is.Empty);
        }

        /* The two views keep the sum of their shares, and a hidden view keeps its share. */
        [Test]
        public void AMoveOfABorderChangesOnlyTheTwoViews()
        {
            /* Visible: Rendered (500 px) and Xml (500 px). Original and Validation are hidden. */
            double[] moved = ViewWidthLayout.MoveBorder(ViewWidths.DefaultShares,
                (int)DocumentView.Rendered, (int)DocumentView.Xml, 500, 500, 700, 150);

            Assert.That(moved[(int)DocumentView.Rendered], Is.EqualTo(0.35).Within(Tolerance));
            Assert.That(moved[(int)DocumentView.Xml], Is.EqualTo(0.15).Within(Tolerance));
            Assert.That(moved[(int)DocumentView.Original], Is.EqualTo(0.25), "A hidden view keeps its share.");
            Assert.That(moved[(int)DocumentView.Validation], Is.EqualTo(0.25));
            Assert.That(moved.Sum(), Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(ViewWidths.TryNormalize(moved, out _), Is.True, "The result is valid for the database.");

            int[] widths = ViewWidthLayout.Widths(new[] { moved[0], moved[2] }, 1000, 150);
            Assert.That(widths, Is.EqualTo(new[] { 700, 300 }), "The layout follows the mouse.");
        }

        [Test]
        public void ABorderStopsAtTheMinimum()
        {
            double[] moved = ViewWidthLayout.MoveBorder(new[] { 0.5, 0.5, 0.0, 0.0 }, 0, 1, 500, 500, 980, 150);

            Assert.That(ViewWidthLayout.Widths(new[] { moved[0], moved[1] }, 1000, 150), Is.EqualTo(new[] { 850, 150 }));

            moved = ViewWidthLayout.MoveBorder(new[] { 0.5, 0.5, 0.0, 0.0 }, 0, 1, 500, 500, -40, 150);
            Assert.That(ViewWidthLayout.Widths(new[] { moved[0], moved[1] }, 1000, 150), Is.EqualTo(new[] { 150, 850 }));
        }

        [Test]
        public void ABorderBetweenTwoNarrowViewsDoesNotMove()
        {
            double[] moved = ViewWidthLayout.MoveBorder(ViewWidths.DefaultShares, 0, 1, 120, 120, 200, 150);

            Assert.That(moved, Is.EqualTo(ViewWidths.DefaultShares));
        }

        /* The shares fit each width of the window: the same shares give the same ratio. */
        [Test]
        public void TheSharesFitAnOtherWidthOfTheWindow()
        {
            double[] shares = { 0.5, 0.25, 0.25 };

            Assert.That(ViewWidthLayout.Widths(shares, 1000, 150), Is.EqualTo(new[] { 500, 250, 250 }));
            Assert.That(ViewWidthLayout.Widths(shares, 2000, 225), Is.EqualTo(new[] { 1000, 500, 500 }));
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
