using System;
using System.Collections.Generic;
using System.Linq;

namespace Pacioli.Config.Persistence
{
    /*
     * The rules that change the shares of ViewWidths into pixels, and a drag of the user
     * into new shares. The rules have no part of Windows Forms, thus the tests of this
     * project can examine them. The control of the views (ViewSplitPanel of the
     * application) only applies them.
     */
    public static class ViewWidthLayout
    {
        /*
         * The widths of the visible views, in pixels, from the shares of these views.
         *
         * The views divide the available width in the ratio of their shares. A view gets
         * at least the minimum width: a view below the minimum gets the minimum, and the
         * other views divide the rest in the ratio of their shares. If the width is too
         * small for the minimum of all views, the views get the same width.
         *
         * The sum of the widths is always the available width. The method rounds the
         * borders and not the widths, thus no pixel goes lost.
         */
        public static int[] Widths(IReadOnlyList<double> shares, int available, int minimum)
        {
            int count = shares.Count;
            var widths = new int[count];
            if (count == 0 || available <= 0)
            {
                return widths;
            }

            minimum = Math.Max(0, minimum);
            var exact = new double[count];

            if ((long)minimum * count > available)
            {
                Array.Fill(exact, (double)available / count);
            }
            else
            {
                /* Shares that are not valid count as equal shares. */
                double[] values = shares.Select(share => double.IsFinite(share) && share > 0.0 ? share : 0.0).ToArray();
                if (values.Sum() <= 0.0)
                {
                    Array.Fill(values, 1.0);
                }

                /*
                 * Each pass fixes the views that get less than the minimum. The views that
                 * stay divide a smaller rest, thus a next pass can fix more views. At most
                 * one pass per view.
                 */
                var atMinimum = new bool[count];
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    double rest = available - (double)minimum * atMinimum.Count(fixedView => fixedView);
                    double sum = Enumerable.Range(0, count).Where(i => !atMinimum[i]).Sum(i => values[i]);

                    for (int i = 0; i < count; i++)
                    {
                        if (atMinimum[i])
                        {
                            exact[i] = minimum;
                        }
                        else
                        {
                            exact[i] = sum > 0.0 ? rest * values[i] / sum : minimum;
                            if (exact[i] < minimum)
                            {
                                atMinimum[i] = true;
                                changed = true;
                            }
                        }
                    }
                }
            }

            double position = 0.0;
            int border = 0;
            for (int i = 0; i < count; i++)
            {
                position += exact[i];
                int next = i == count - 1 ? available : (int)Math.Round(position, MidpointRounding.AwayFromZero);
                widths[i] = next - border;
                border = next;
            }

            return widths;
        }

        /*
         * The shares after the user moved the border between two visible views that are
         * neighbors. The two views keep the sum of their shares and divide it in the ratio
         * of their new widths. Thus the other views keep their widths, and a view that is
         * not visible keeps its share.
         *
         * leftWidth and rightWidth are the widths of the two views at the start of the
         * drag. The new width of the left view stays between the minimum and the sum of
         * the two widths less the minimum. If the two views have less than two times the
         * minimum, the border does not move.
         */
        public static double[] MoveBorder(IReadOnlyList<double> shares, int leftView, int rightView,
            int leftWidth, int rightWidth, int newLeftWidth, int minimum)
        {
            double[] result = shares.ToArray();

            /* At least one pixel, thus no share becomes 0. */
            int pair = leftWidth + rightWidth;
            minimum = Math.Max(1, minimum);
            if (pair < 2 * minimum)
            {
                return result;
            }

            int width = Math.Clamp(newLeftWidth, minimum, pair - minimum);
            double pairShare = result[leftView] + result[rightView];

            result[leftView] = pairShare * width / pair;
            result[rightView] = pairShare - result[leftView];
            return result;
        }
    }
}
