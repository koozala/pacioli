using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml;

namespace Pacioli.Validation.Report;

/*
 * Writes a validation result as XML, in the form of the report of Mustang:
 *
 *   <validation filename="..." datetime="...">
 *     <pdf> <info/> <messages/> <summary status="valid|invalid"/> </pdf>
 *     <xml> <info/> <messages/> <summary status="valid|invalid"/> </xml>
 *     <messages/>
 *     <summary status="valid|invalid"/>
 *   </validation>
 *
 * The report of the PDF part has no veraPDF report, because Pacioli does not use
 * veraPDF. The text of a Schematron finding has the form of Mustang:
 * "<text> [ID <id>] from /xslt/<stylesheet>)".
 */
public static class XmlReportWriter
{
    public static string Write(ValidationResult result)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            Encoding = new UTF8Encoding(false),
            OmitXmlDeclaration = false
        };

        var builder = new StringBuilder();

        using (var writer = XmlWriter.Create(new StringWriterUtf8(builder), settings))
        {
            writer.WriteStartElement("validation");
            writer.WriteAttributeString("filename", result.FileName);
            writer.WriteAttributeString("datetime", result.ValidatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

            if (result.Pdf != null)
            {
                writer.WriteStartElement("pdf");
                writer.WriteStartElement("info");
                writer.WriteElementString("signature", result.Pdf.Signature ?? "unknown");
                writer.WriteElementString("pdfa", result.Pdf.PdfAClaim ?? "none");
                WriteDuration(writer, result.Pdf.Duration);
                writer.WriteEndElement();
                WriteMessages(writer, result.Pdf.Findings);
                WriteSummary(writer, result.Pdf.IsValid);
                writer.WriteEndElement();
            }

            if (result.Xml != null)
            {
                writer.WriteStartElement("xml");
                writer.WriteStartElement("info");
                writer.WriteElementString("version", result.Xml.Generation ?? "invalid");
                writer.WriteElementString("profile", result.Xml.Profile ?? "invalid");
                writer.WriteStartElement("validator");
                writer.WriteAttributeString("version", "Pacioli " + Version);
                writer.WriteEndElement();
                writer.WriteStartElement("rules");
                writer.WriteElementString("fired", result.Xml.FiredRules.ToString(CultureInfo.InvariantCulture));
                writer.WriteElementString("failed", result.Xml.FailedRules.ToString(CultureInfo.InvariantCulture));
                writer.WriteEndElement();
                WriteDuration(writer, result.Xml.Duration);
                writer.WriteEndElement();
                WriteMessages(writer, result.Xml.Findings);
                WriteSummary(writer, result.Xml.IsValid);
                writer.WriteEndElement();
            }

            WriteMessages(writer, result.FileFindings);
            WriteSummary(writer, result.IsXmlValid);

            writer.WriteEndElement();
        }

        return builder.ToString();
    }

    /* The text of a finding in the form of Mustang. */
    public static string MustangText(ValidationFinding finding)
    {
        if (finding.Source != null && (finding.Section is SectionCodes.MainSchematron or SectionCodes.En16931Schematron
                or SectionCodes.XRechnungSchematron) && finding.Severity != Severity.Exception)
        {
            string id = finding.RuleId.Length > 0 ? $" [ID {finding.RuleId}]" : string.Empty;
            return $"{finding.Message}{id} from /xslt/{finding.Source})";
        }

        return finding.Message;
    }

    private static void WriteMessages(XmlWriter writer, IReadOnlyList<ValidationFinding> findings)
    {
        if (findings.Count == 0)
        {
            return;
        }

        writer.WriteStartElement("messages");

        foreach (ValidationFinding finding in findings)
        {
            /* Mustang writes a fatal error as "error". */
            string name = finding.Severity switch
            {
                Severity.Exception => "exception",
                Severity.Warning => "warning",
                Severity.Notice => "notice",
                _ => "error"
            };

            writer.WriteStartElement(name);

            if (finding.Section != -1)
            {
                writer.WriteAttributeString("type", finding.Section.ToString(CultureInfo.InvariantCulture));
            }

            if (finding.Location != null)
            {
                writer.WriteAttributeString("location", finding.Location);
            }

            if (finding.Criterion != null)
            {
                writer.WriteAttributeString("criterion", finding.Criterion);
            }

            writer.WriteString(MustangText(finding));

            if (finding.StackTrace != null)
            {
                writer.WriteElementString("stacktrace", finding.StackTrace);
            }

            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    private static void WriteSummary(XmlWriter writer, bool isValid)
    {
        writer.WriteStartElement("summary");
        writer.WriteAttributeString("status", isValid ? "valid" : "invalid");
        writer.WriteEndElement();
    }

    private static void WriteDuration(XmlWriter writer, TimeSpan duration)
    {
        writer.WriteStartElement("duration");
        writer.WriteAttributeString("unit", "ms");
        writer.WriteString(((long)duration.TotalMilliseconds).ToString(CultureInfo.InvariantCulture));
        writer.WriteEndElement();
    }

    private static string Version =>
        typeof(XmlReportWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(XmlReportWriter).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    /* A StringWriter that says UTF-8 in the XML declaration. */
    private sealed class StringWriterUtf8 : StringWriter
    {
        public StringWriterUtf8(StringBuilder builder) : base(builder, CultureInfo.InvariantCulture) { }

        public override Encoding Encoding => new UTF8Encoding(false);
    }
}
