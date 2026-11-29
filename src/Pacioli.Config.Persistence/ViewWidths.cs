using System;
using System.Collections.Generic;
using System.Linq;

namespace Pacioli.Config.Persistence
{
    /* The views of a document, in their order from left to right. */
    public enum DocumentView
    {
        Rendered = 0,
        Original = 1,
        Xml = 2,
        Validation = 3
    }

    /*
     * The shares of the width of the views of a document. All tabs use the same shares.
     *
     * Each view has one share, also a view that is not visible. The visible views divide
     * the width in the ratio of their shares (see ViewWidthLayout). Thus a view that the
     * user hides and shows again gets its width back, and the other views keep their
     * ratio. The shares are parts of 1 and not pixels, thus they fit each size of the
     * window and each scale of the screen.
     *
     * The database keeps the shares. A database that does not answer, or values that are
     * not valid, give the default shares: the widths are a comfort, not a condition.
     */
    public sealed class ViewWidths
    {
        public const int ViewCount = 4;

        /*
         * The sum of the stored shares can differ from 1 by this value. The program writes
         * a sum of 1, thus a larger difference comes from a change by hand.
         */
        public const double SumTolerance = 0.01;

        /* Each view gets the same width. This is the behaviour of earlier versions. */
        static readonly double[] Defaults = { 0.25, 0.25, 0.25, 0.25 };

        readonly ConfigDb db;

        /* A new array for each change, thus a caller can keep Shares without a copy. */
        double[] shares;

        /* Occurs after the shares changed. The event comes on the thread of the change. */
        public event EventHandler? Changed;

        public ViewWidths(ConfigDb db)
        {
            this.db = db;
            db.TryReadViewWidths(out List<KeyValuePair<string, double>> rows);
            shares = FromRows(rows);
        }

        /* The shares of the user from the usual database file. See RecentFiles.Load. */
        public static ViewWidths Load()
        {
            return new ViewWidths(new ConfigDb());
        }

        /* The default shares, in the order of DocumentView. */
        public static IReadOnlyList<double> DefaultShares => Array.AsReadOnly(Defaults);

        /* The shares, in the order of DocumentView. Their sum is 1. */
        public IReadOnlyList<double> Shares => shares;

        /* True if the database did not take the last change. For a test and for a note. */
        public bool LastSaveFailed { get; private set; }

        /*
         * Takes new shares, for example at the end of a drag, and keeps them in the
         * database. Shares that are not valid do nothing. Changed occurs only if the shares
         * are different.
         */
        public void Set(IReadOnlyList<double> newShares)
        {
            if (!TryNormalize(newShares, out double[] normalized) || normalized.SequenceEqual(shares))
            {
                return;
            }

            LastSaveFailed = !db.TrySaveViewWidths(ToRows(normalized));
            SetShares(normalized);
        }

        /*
         * Goes back to the default shares. The rows go out of the database, thus a later
         * version with other defaults applies its defaults.
         */
        public void Reset()
        {
            LastSaveFailed = !db.TrySaveViewWidths(Array.Empty<KeyValuePair<string, double>>());
            SetShares(Defaults.ToArray());
        }

        void SetShares(double[] newShares)
        {
            if (newShares.SequenceEqual(shares))
            {
                return;
            }

            shares = newShares;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /*
         * Examines shares and gives them with a sum of exactly 1. Valid shares are one
         * value per view, each a finite number larger than 0, with a sum near 1.
         */
        public static bool TryNormalize(IReadOnlyList<double>? values, out double[] normalized)
        {
            normalized = Defaults.ToArray();

            if (values == null || values.Count != ViewCount)
            {
                return false;
            }

            double sum = 0.0;
            foreach (double value in values)
            {
                if (!double.IsFinite(value) || value <= 0.0)
                {
                    return false;
                }
                sum += value;
            }

            if (Math.Abs(sum - 1.0) > SumTolerance)
            {
                return false;
            }

            normalized = values.Select(value => value / sum).ToArray();
            return true;
        }

        /*
         * The shares from the rows of the database. Each view must have exactly one row,
         * and a row must name a known view. Else the rows come from an other version or
         * from a change by hand, and the defaults apply. No rows also give the defaults.
         */
        public static double[] FromRows(IEnumerable<KeyValuePair<string, double>> rows)
        {
            var values = new double[ViewCount];
            var found = new bool[ViewCount];

            foreach (KeyValuePair<string, double> row in rows)
            {
                if (!TryParseView(row.Key, out DocumentView view) || found[(int)view])
                {
                    return Defaults.ToArray();
                }

                found[(int)view] = true;
                values[(int)view] = row.Value;
            }

            if (found.Contains(false))
            {
                return Defaults.ToArray();
            }

            return TryNormalize(values, out double[] normalized) ? normalized : Defaults.ToArray();
        }

        /* The rows for the database: the name of each view and its share. */
        public static IEnumerable<KeyValuePair<string, double>> ToRows(IReadOnlyList<double> values)
        {
            return Enum.GetValues<DocumentView>()
                .Select(view => new KeyValuePair<string, double>(view.ToString(), values[(int)view]))
                .ToArray();
        }

        /*
         * Only the exact name of a view counts. Enum.TryParse also takes a number, for
         * example "1", and that is not a name that the program writes.
         */
        static bool TryParseView(string name, out DocumentView view)
        {
            foreach (DocumentView candidate in Enum.GetValues<DocumentView>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.Ordinal))
                {
                    view = candidate;
                    return true;
                }
            }

            view = DocumentView.Rendered;
            return false;
        }
    }
}
