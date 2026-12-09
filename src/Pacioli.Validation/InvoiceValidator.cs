using System.Diagnostics;
using System.Xml;
using Pacioli.Validation.Pdf;
using Pacioli.Validation.Xml;

namespace Pacioli.Validation;

/* The options of the validation. The defaults are the defaults of Mustang. */
public sealed class InvoiceValidatorOptions
{
    /*
     * Do not report notices: the XRechnung findings of a BASIC or EN 16931 invoice, and the
     * elements and attributes that the profile does not use (Factur-X stylesheets).
     */
    public bool DisableNotices { get; init; }

    /* Do not do the arithmetic check. */
    public bool DisableArithmeticCheck { get; init; }

    /* A warning makes the result invalid. */
    public bool FailOnWarnings { get; init; }
}

/*
 * Validates an electronic invoice: a PDF file (ZUGFeRD, Factur-X, XRechnung in PDF,
 * Order-X) or an XML file (CII, UBL). ZUGFeRDValidator in Mustang.
 *
 * The class is thread-safe. The compiled stylesheets are shared between all calls, thus
 * the first validation of a profile takes longer than the next one. Call Prepare at the
 * start of a program to compile the usual stylesheets beforehand.
 */
public sealed class InvoiceValidator
{
    /* The stylesheets of the usual invoices of today. Prepare compiles them. */
    private static readonly string[] UsualStylesheets =
    {
        "en16931schematron/EN16931-CII-validation.xslt",
        "XR_30/XRechnung-CII-validation.xsl",
        "ZF_260/FACTUR-X_EN16931.xslt",
        "ZF_260/FACTUR-X_BASIC.xslt",
        "ZF_260/FACTUR-X_EXTENDED.xslt",
        "en16931schematron/EN16931-UBL-validation.xslt",
        "XR_30/XRechnung-UBL-validation.xsl"
    };

    private readonly InvoiceValidatorOptions options;

    public InvoiceValidator() : this(new InvoiceValidatorOptions()) { }

    public InvoiceValidator(InvoiceValidatorOptions options)
    {
        this.options = options;
    }

    /*
     * Compiles the stylesheets of the usual invoices. A program calls this method in the
     * background at its start, thus the first validation is fast. The method raises no
     * exception: a stylesheet that does not compile gives its finding at the validation.
     */
    public static void Prepare()
    {
        foreach (string stylesheet in UsualStylesheets)
        {
            try
            {
                SchematronRunner.Prepare(stylesheet);
            }
            catch (Exception)
            {
                /* The validation reports the problem. */
            }
        }
    }

    /* Validates a file. */
    public ValidationResult Validate(string path)
    {
        string fileName = Path.GetFileName(path);

        if (!File.Exists(path))
        {
            return FileResult(fileName, DateTime.Now, new ValidationFinding(Severity.Fatal, "File not found")
            {
                Section = SectionCodes.FileNotFound,
                Part = ValidationPart.Pdf
            });
        }

        byte[] content;

        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception e)
        {
            return FileResult(fileName, DateTime.Now, new ValidationFinding(Severity.Exception, "The file cannot be read: " + e.Message)
            {
                Section = SectionCodes.XmlReadError,
                StackTrace = e.ToString()
            });
        }

        return Validate(content, fileName);
    }

    /* Validates the content of a file. fileName is for the report only. */
    public ValidationResult Validate(byte[] content, string fileName)
    {
        var watch = Stopwatch.StartNew();
        DateTime start = DateTime.Now;

        if (content.Length < 32)
        {
            return FileResult(fileName, start, new ValidationFinding(Severity.Fatal, "File too small")
            {
                Section = SectionCodes.FileSize,
                Part = ValidationPart.Pdf
            });
        }

        bool isPdf = content.AsSpan().StartsWith("%PDF"u8);

        PdfPartResult? pdf = null;
        XmlPartResult? xml = null;
        var fileFindings = new List<ValidationFinding>();
        bool xmlValid;

        if (isPdf)
        {
            var pdfValidator = new PdfInvoiceValidator(options);
            pdf = pdfValidator.Validate(content);

            if (pdfValidator.InvoiceXml != null)
            {
                xml = new XmlInvoiceValidator(options).Validate(pdfValidator.InvoiceXml, hasPdf: true);
                xmlValid = xml.IsValid;
            }
            else
            {
                fileFindings.Add(new ValidationFinding(Severity.Exception, "XML could not be extracted")
                {
                    Section = SectionCodes.PdfStructure
                });
                xmlValid = false;
            }
        }
        else if (IsXml(content))
        {
            xml = new XmlInvoiceValidator(options).Validate(content, hasPdf: false);
            xmlValid = xml.IsValid;
        }
        else
        {
            fileFindings.Add(new ValidationFinding(Severity.Exception,
                "File does not look like PDF nor XML (contains neither %PDF nor <?xml)")
            {
                Section = SectionCodes.NeitherPdfNorXml
            });
            xmlValid = false;
        }

        return new ValidationResult
        {
            FileName = fileName,
            ValidatedAt = start,
            Duration = watch.Elapsed,
            IsPdf = isPdf,
            Pdf = pdf,
            Xml = xml,
            FileFindings = fileFindings,
            IsXmlValid = xmlValid
        };
    }

    private static ValidationResult FileResult(string fileName, DateTime start, ValidationFinding finding) => new()
    {
        FileName = fileName,
        ValidatedAt = start,
        FileFindings = new[] { finding },
        IsXmlValid = false
    };

    /* True if the content is well-formed XML. Mustang reads the content as UTF-8 text. */
    private static bool IsXml(byte[] content)
    {
        try
        {
            string text = System.Text.Encoding.UTF8.GetString(XmlInvoiceValidator.RemoveByteOrderMark(content));
            XmlInvoiceValidator.Parse(text);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
