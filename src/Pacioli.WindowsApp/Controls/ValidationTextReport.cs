using Pacioli.Language.Resources;
using Pacioli.Validation;
using Pacioli.WindowsApp.Util;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * Makes a plain text report of a validation result, for the clipboard. The report
     * must be easy to read in a text editor with a fixed-width font:
     *
     *   - a header with the file, the time, the result and the counts,
     *   - a numbered list of the findings, the most serious first,
     *   - for each finding: severity, rule and part on the first line, then the message,
     *     the plain explanation (if the rule catalog has one), the part of the invoice,
     *     the location, the stylesheet and the link to the rule text, indented below it.
     *
     * The report wraps long messages. It does not wrap XPaths and stack traces, because
     * the user must be able to copy them without change.
     *
     * The XPaths of the SVRL name the namespace on each step, thus they are very long.
     * The report removes the namespaces. Each step then has the wildcard "*:", and the
     * path stays a valid XPath 2.0 expression.
     */
    public static class ValidationTextReport
    {
        private const int LineWidth = 100;

        public static string Create(ValidationResult result, bool includeNotices)
        {
            var text = new StringBuilder();

            AppendHeading(text, Resources.validationReportTitle, '=');
            text.AppendLine();

            var fields = new List<(string Label, string Value)>
            {
                (Resources.validationReportFile, result.FileName),
                (Resources.validationReportDate, result.ValidatedAt.ToString("G", CultureInfo.CurrentCulture)),
                (Resources.validationReportResult, ValidationPanel.StateText(result)),
                (Resources.validationReportFindings, string.Format(Resources.validationCounts,
                    result.ErrorCount, result.WarningCount, result.NoticeCount))
            };

            if (result.Xml?.Format != null)
            {
                fields.Add((Resources.validationReportFormat, result.Xml.Format));
            }

            /* The report goes to experts too, thus it also gives the ID if the name is not the ID. */
            if (result.Xml?.Profile != null)
            {
                string name = ProfileNames.DisplayName(result.Xml.Profile);
                fields.Add((Resources.validationReportProfile, name == result.Xml.Profile.Trim() ? name : $"{name} ({result.Xml.Profile.Trim()})"));
            }

            if (result.IsPdf)
            {
                fields.Add((Resources.validationReportPdfA, result.Pdf?.PdfAClaim ?? Resources.validationPdfANone));

                if (result.Pdf?.InvoiceAttachmentName != null)
                {
                    fields.Add((Resources.validationReportAttachment, result.Pdf.InvoiceAttachmentName));
                }
            }

            fields.Add((Resources.validationReportProgram, "Pacioli " + VersionInformation.GetVersion()));

            AppendFields(text, fields, string.Empty);

            if (result.IsPdf)
            {
                text.AppendLine();
                AppendWrapped(text, Resources.validationReportPdfANote, string.Empty, string.Empty);
            }

            var findings = FindingEntry.Create(result)
                .Where(entry => includeNotices || entry.Finding.Severity != Severity.Notice)
                .ToList();

            text.AppendLine();
            AppendHeading(text, string.Format(Resources.validationReportFindingsTitle, findings.Count), '-');
            text.AppendLine();

            if (findings.Count == 0)
            {
                text.AppendLine(Resources.validationNoFindings);
            }

            /* The messages start in the same column, also for numbers with more digits. */
            int number = 1;
            int numberWidth = findings.Count.ToString(CultureInfo.InvariantCulture).Length + 2;

            foreach (FindingEntry entry in findings)
            {
                ValidationFinding finding = entry.Finding;
                string part = entry.Part;
                string prefix = (number.ToString(CultureInfo.InvariantCulture) + ".").PadRight(numberWidth);
                string indent = new string(' ', numberWidth);

                var title = new StringBuilder(ValidationPanel.SeverityText(finding.Severity));

                if (finding.RuleId.Length > 0)
                {
                    title.Append(" [").Append(finding.RuleId).Append(']');
                }

                if (part.Length > 0)
                {
                    title.Append(" (").Append(part).Append(')');
                }

                text.Append(prefix).AppendLine(title.ToString());
                AppendWrapped(text, MessageWithoutRuleId(finding), indent, indent);

                /* The plain explanation of the rule catalog, if there is one. */
                if (entry.Explanation != null)
                {
                    AppendWrapped(text, Resources.validationExplanation + ": " + entry.Explanation, indent, indent);
                }

                var details = new List<(string Label, string Value)>
                {
                    (Resources.validationArea, entry.AreaText)
                };

                if (!string.IsNullOrEmpty(finding.Location))
                {
                    details.Add((Resources.validationReportLocation, ShortXPath(finding.Location!)));
                }

                if (!string.IsNullOrEmpty(finding.Source))
                {
                    details.Add((Resources.validationReportSource, finding.Source!));
                }

                if (entry.Link != null)
                {
                    details.Add((Resources.validationRuleText, entry.Link));
                }

                AppendFields(text, details, indent);

                if (!string.IsNullOrEmpty(finding.StackTrace))
                {
                    foreach (string line in SplitLines(finding.StackTrace!))
                    {
                        text.Append(indent).AppendLine(line);
                    }
                }

                text.AppendLine();
                number++;
            }

            if (!includeNotices && result.NoticeCount > 0)
            {
                AppendWrapped(text, string.Format(Resources.validationReportNoticesHidden, result.NoticeCount),
                    string.Empty, string.Empty);
            }

            return text.ToString().TrimEnd() + Environment.NewLine;
        }

        private static void AppendHeading(StringBuilder text, string heading, char underline)
        {
            text.AppendLine(heading);
            text.AppendLine(new string(underline, heading.Length));
        }

        /* Writes "Label:  value" lines. The values start in the same column. */
        private static void AppendFields(StringBuilder text, IReadOnlyList<(string Label, string Value)> fields, string indent)
        {
            if (fields.Count == 0)
            {
                return;
            }

            int labelWidth = fields.Max(field => field.Label.Length) + 2;

            foreach (var (label, value) in fields)
            {
                text.Append(indent).Append((label + ":").PadRight(labelWidth)).AppendLine(value);
            }
        }

        /* Writes the text with word wrap at LineWidth. Existing line breaks stay. */
        private static void AppendWrapped(StringBuilder text, string value, string firstIndent, string nextIndent)
        {
            string indent = firstIndent;

            foreach (string paragraph in SplitLines(value.Trim()))
            {
                var line = new StringBuilder();

                foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.Length > 0 && indent.Length + line.Length + 1 + word.Length > LineWidth)
                    {
                        text.Append(indent).AppendLine(line.ToString());
                        indent = nextIndent;
                        line.Clear();
                    }

                    if (line.Length > 0)
                    {
                        line.Append(' ');
                    }

                    line.Append(word);
                }

                text.Append(indent).AppendLine(line.ToString());
                indent = nextIndent;
            }
        }

        private static IEnumerable<string> SplitLines(string value) =>
            value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(line => line.TrimEnd());

        /*
         * Some rules (for example PEPPOL) start the message with the rule ID:
         * "[PEPPOL-EN16931-R008]-Document MUST not ...". The title line of the finding
         * already shows the rule ID, thus the report removes it from the message.
         */
        private static string MessageWithoutRuleId(ValidationFinding finding)
        {
            string prefix = "[" + finding.RuleId + "]";

            if (finding.RuleId.Length == 0 || !finding.Message.StartsWith(prefix, StringComparison.Ordinal))
            {
                return finding.Message;
            }

            string rest = finding.Message.Substring(prefix.Length).TrimStart(' ', '-', ':');
            return rest.Length > 0 ? rest : finding.Message;
        }

        private static readonly Regex NamespaceTest = new(@"\[namespace-uri\(\)='[^']*'\]", RegexOptions.Compiled);

        private static readonly Regex QualifiedName = new(@"Q\{[^}]*\}", RegexOptions.Compiled);

        /*
         * Both forms of the SVRL become the same short form:
         * "/*:Invoice[namespace-uri()='urn:...'][1]" and "/Q{urn:...}Invoice[1]" become "/*:Invoice[1]".
         */
        private static string ShortXPath(string location) =>
            QualifiedName.Replace(NamespaceTest.Replace(location, string.Empty), "*:");
    }
}
