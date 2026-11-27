namespace Pacioli.Validation;

/* The result of the check of the PDF part of a file. */
public sealed class PdfPartResult
{
    public IReadOnlyList<ValidationFinding> Findings { get; init; } = Array.Empty<ValidationFinding>();

    public bool IsValid { get; init; }

    /* The program that made the PDF file, if a known text of it is in the file. */
    public string? Signature { get; init; }

    /* The PDF/A part and conformance that the XMP metadata gives, for example "3B". */
    public string? PdfAClaim { get; init; }

    /* The name of the attachment that holds the invoice, or null. */
    public string? InvoiceAttachmentName { get; init; }

    public TimeSpan Duration { get; init; }
}

/* The result of the check of the XML part of a file. */
public sealed class XmlPartResult
{
    public IReadOnlyList<ValidationFinding> Findings { get; init; } = Array.Empty<ValidationFinding>();

    public bool IsValid { get; init; }

    /* "CII" or "UBL". */
    public string? Format { get; init; }

    /* "1" for ZUGFeRD 1 and Order-X, "2" for ZUGFeRD 2, Factur-X, XRechnung and UBL. */
    public string? Generation { get; init; }

    /* The guideline ID (BT-24) of the document. */
    public string? Profile { get; init; }

    /* The number of fired rules of the last Schematron stylesheet (as in Mustang). */
    public int FiredRules { get; init; }

    /* The number of findings of all Schematron stylesheets. */
    public int FailedRules { get; init; }

    /* The stylesheets that the check applied, in the order of the check. */
    public IReadOnlyList<string> AppliedStylesheets { get; init; } = Array.Empty<string>();

    public TimeSpan Duration { get; init; }
}

/*
 * The result of the validation of one file.
 *
 * Mustang gives the validity of the XML part as the result of the file. Pacioli gives
 * both: IsXmlValid is the result of Mustang, IsValid also takes the PDF part into
 * account.
 */
public sealed class ValidationResult
{
    public string FileName { get; init; } = string.Empty;

    public DateTime ValidatedAt { get; init; }

    public TimeSpan Duration { get; init; }

    /* True if the file is a PDF file. */
    public bool IsPdf { get; init; }

    /* The check of the PDF part, or null for an XML file. */
    public PdfPartResult? Pdf { get; init; }

    /* The check of the XML part, or null if the file holds no XML. */
    public XmlPartResult? Xml { get; init; }

    /* The findings that belong to no part, for example "the file is not a PDF nor XML". */
    public IReadOnlyList<ValidationFinding> FileFindings { get; init; } = Array.Empty<ValidationFinding>();

    /* The validity of the XML. This is the result that Mustang gives for the file. */
    public bool IsXmlValid { get; init; }

    /* The validity of the PDF part. True for an XML file. */
    public bool IsPdfValid => Pdf?.IsValid ?? true;

    /* True if the XML and the PDF part are valid. */
    public bool IsValid => IsXmlValid && IsPdfValid;

    /* All findings: file, PDF part, XML part. */
    public IEnumerable<ValidationFinding> AllFindings =>
        FileFindings
            .Concat(Pdf?.Findings ?? Enumerable.Empty<ValidationFinding>())
            .Concat(Xml?.Findings ?? Enumerable.Empty<ValidationFinding>());

    public int Count(Severity severity) => AllFindings.Count(finding => finding.Severity == severity);

    /* The number of errors, fatal errors and exceptions. */
    public int ErrorCount => AllFindings.Count(finding => finding.Severity >= Severity.Error);

    public int WarningCount => Count(Severity.Warning);

    public int NoticeCount => Count(Severity.Notice);
}
