using System.Diagnostics;
using System.Text;
using System.Xml;
using iText.Kernel.Pdf;
using Pacioli.Validation.Xml;

namespace Pacioli.Validation.Pdf;

/*
 * Validates the PDF part of a Factur-X / ZUGFeRD / XRechnung PDF file and extracts the
 * XML. PDFValidator in Mustang.
 *
 * Mustang uses veraPDF for the PDF/A-3 conformance. veraPDF is a Java program, and no
 * .NET library does the same. Thus this class does the other checks of Mustang only:
 *
 *   1. The XMP metadata: ConformanceLevel, DocumentType, DocumentFileName, Version.
 *   2. The PDF/A identification of the XMP metadata (pdfaid:part, pdfaid:conformance)
 *      must be PDF/A-3A, 3B or 3U. veraPDF selects its profile from the same values.
 *      The class does not check that the file conforms to PDF/A-3.
 *   3. The program that made the file (information only).
 *   4. Each additional data attachment against its XSD.
 */
internal sealed class PdfInvoiceValidator
{
    /* The names that Mustang accepts for the invoice. The comparison is case-sensitive. */
    private static readonly string[] InvoiceFileNames =
    {
        "ZUGFeRD-invoice.xml",
        "zugferd-invoice.xml",
        "factur-x.xml",
        "xrechnung.xml",
        "order-x.xml",
        "cida.xml"
    };

    private static readonly string[] ValidConformanceLevels =
        { "BASIC WL", "BASIC", "MINIMUM", "EN 16931", "COMFORT", "CIUS", "EXTENDED", "EXTENDED-CTC-FR", "XRECHNUNG" };

    private static readonly string[] ValidDocumentTypes = { "INVOICE", "ORDER", "ORDER_RESPONSE", "ORDER_CHANGE" };

    private static readonly string[] ValidDocumentFileNames =
        { "factur-x.xml", "ZUGFeRD-invoice.xml", "zugferd-invoice.xml", "xrechnung.xml", "order-x.xml" };

    /* 1.2, 2.0, 2.1, 2.2, 2.3 and 3.0 are for XRechnung; 2p0 can be ZUGFeRD 2.0, 2.1, 2.1.1. */
    private static readonly string[] ValidVersions = { "1.0", "1p0", "2p0", "3p0", "1.2", "2.0", "2.1", "2.2", "2.3", "3.0" };

    /* The texts that programs write into a PDF file. The order is the order of Mustang. */
    private static readonly (string Text, string Name)[] Signatures =
    {
        ("Symtrax", "Symtrax"),
        ("via mustangproject", "Mustang"),
        ("by Alexis de Lattre", "Factur/X Python"),
        ("intarsys ", "Intarsys"),
        ("Konik", "Konik"),
        ("pdfMachine from Broadgun Software", "pdfMachine"),
        ("%%Invocation:", "Ghostscript"),
        ("CIB pdf brewer", "CIB pdf brewer"),
        ("lexoffice", "Lexware office"),
        ("s2industries.ZUGFeRD.PDF", "ZUGFeRD.PDF-csharp"),
        ("FactoorSharp", "FactoorSharp"),
        ("sevdesk", "sevdesk")
    };

    private readonly FindingCollector collector;

    public PdfInvoiceValidator(InvoiceValidatorOptions options)
    {
        collector = new FindingCollector(options.FailOnWarnings);
    }

    /* The XML of the invoice, or null if the file holds none. */
    public byte[]? InvoiceXml { get; private set; }

    public PdfPartResult Validate(byte[] content)
    {
        var watch = Stopwatch.StartNew();
        string? signature = null;
        string? claim = null;
        string? attachmentName = null;

        try
        {
            if (!StartsWith(content, "%PDF"u8))
            {
                collector.Add(new ValidationFinding(Severity.Fatal, "Not a PDF file")
                {
                    Section = SectionCodes.NotAPdf,
                    Part = ValidationPart.Pdf
                });
            }

            string? xmp;
            List<(string Name, byte[] Data)> attachments;

            try
            {
                (xmp, attachments) = Read(content);
            }
            catch (Exception e)
            {
                collector.Add(new ValidationFinding(Severity.Exception, "The PDF file cannot be read: " + e.Message)
                {
                    Section = SectionCodes.PdfReadError,
                    Part = ValidationPart.Pdf,
                    StackTrace = e.ToString()
                });
                return Result();
            }

            claim = CheckXmp(xmp, attachments);

            (InvoiceXml, attachmentName) = FindInvoice(attachments);

            signature = FindSignature(content);

            foreach (var attachment in attachments.Where(a => a.Name.StartsWith("additional_data", StringComparison.Ordinal)))
            {
                foreach (string error in XsdValidator.Validate(attachment.Data, "ad/basic/additional_data_base_schema.xsd"))
                {
                    collector.Add(new ValidationFinding(Severity.Error, "schema validation fails: " + error)
                    {
                        Section = SectionCodes.AdditionalDataSchema,
                        Part = ValidationPart.Pdf,
                        Source = attachment.Name
                    });
                }
            }

            if (claim is not ("3A" or "3B" or "3U"))
            {
                collector.Add(new ValidationFinding(Severity.Error, "Not a PDF/A-3")
                {
                    Section = SectionCodes.NotPdfA3,
                    Part = ValidationPart.Pdf
                });
            }
        }
        catch (IrrecoverableValidationException)
        {
            /* The finding is in the list. */
        }

        return Result();

        PdfPartResult Result() => new()
        {
            Findings = collector.Findings,
            IsValid = collector.IsValid,
            Signature = signature,
            PdfAClaim = claim,
            InvoiceAttachmentName = attachmentName,
            Duration = watch.Elapsed
        };
    }

    /* ---------------------------------------------------------------- reading */

    private static (string? Xmp, List<(string Name, byte[] Data)> Attachments) Read(byte[] content)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var reader = new PdfReader(stream);
        reader.SetUnethicalReading(true);
        using var document = new PdfDocument(reader);

        PdfDictionary catalog = document.GetCatalog().GetPdfObject();
        byte[]? metadata = null;

        try
        {
            metadata = catalog.GetAsStream(PdfName.Metadata)?.GetBytes();
        }
        catch (Exception)
        {
            /* A metadata stream with a defect counts as no metadata. */
        }

        string? xmp = metadata == null ? null : Encoding.UTF8.GetString(metadata);

        var attachments = new List<(string Name, byte[] Data)>();
        PdfNameTree tree = document.GetCatalog().GetNameTree(PdfName.EmbeddedFiles);

        foreach (var entry in tree.GetNames())
        {
            if (entry.Value is not PdfDictionary specification)
            {
                continue;
            }

            string name = specification.GetAsString(PdfName.UF)?.ToUnicodeString()
                          ?? specification.GetAsString(PdfName.F)?.ToUnicodeString()
                          ?? entry.Key?.ToUnicodeString()
                          ?? string.Empty;

            PdfDictionary? embedded = specification.GetAsDictionary(PdfName.EF);
            PdfStream? file = embedded?.GetAsStream(PdfName.F) ?? embedded?.GetAsStream(PdfName.UF);

            byte[]? data = null;
            try
            {
                data = file?.GetBytes();
            }
            catch (Exception)
            {
                /* A stream with a filter that iText does not know. */
            }

            if (data != null)
            {
                attachments.Add((name, data));
            }
        }

        return (xmp, attachments);
    }

    /*
     * The invoice of the file. Mustang takes the attachment with a name of the
     * specification; if more than one has such a name, the last one.
     *
     * DIFFERENCE TO MUSTANG. If no attachment has a name of the specification, Mustang
     * stops with "XML could not be extracted". Pacioli then takes the first XML
     * attachment that is an invoice, gives an error for the name, and validates the XML.
     * Thus the user also sees the findings of the XML.
     */
    private (byte[]? Xml, string? Name) FindInvoice(List<(string Name, byte[] Data)> attachments)
    {
        (byte[]? Xml, string? Name) found = (null, null);

        foreach (var attachment in attachments)
        {
            if (InvoiceFileNames.Contains(attachment.Name, StringComparer.Ordinal))
            {
                found = (attachment.Data, attachment.Name);
            }
        }

        if (found.Xml != null)
        {
            return found;
        }

        foreach (var attachment in attachments.Where(a => a.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
        {
            if (IsInvoiceRoot(attachment.Data))
            {
                collector.Add(new ValidationFinding(Severity.Error,
                    $"The invoice is in the attachment \"{attachment.Name}\". The specification permits only the names {string.Join(", ", InvoiceFileNames)}.")
                {
                    Section = SectionCodes.PdfStructure,
                    Part = ValidationPart.Pdf
                });

                return (attachment.Data, attachment.Name);
            }
        }

        return (null, null);
    }

    private static bool IsInvoiceRoot(byte[] data)
    {
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var stream = new MemoryStream(data, writable: false);
            using var reader = XmlReader.Create(stream, settings);
            reader.MoveToContent();

            return reader.LocalName is "CrossIndustryInvoice" or "CrossIndustryDocument" or "Invoice" or "CreditNote"
                or "SCRDMCCBDACIOMessageStructure";
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /* ---------------------------------------------------------------- XMP */

    /* Checks the XMP metadata. Returns the PDF/A identification, for example "3B", or null. */
    private string? CheckXmp(string? xmp, List<(string Name, byte[] Data)> attachments)
    {
        if (xmp != null && xmp.IndexOf('<') > 0)
        {
            xmp = xmp.Substring(xmp.IndexOf('<'));
        }

        if (string.IsNullOrEmpty(xmp))
        {
            collector.Add(new ValidationFinding(Severity.Error, "Invalid XMP Metadata not found")
            {
                Section = SectionCodes.PdfStructure,
                Part = ValidationPart.Pdf
            });
            return null;
        }

        XmlDocument document;

        try
        {
            document = ParseWithoutNamespaces(xmp);
        }
        catch (XmlException)
        {
            collector.Add(new ValidationFinding(Severity.Error, "XMP Metadata: Could not parse XMP metadata (XML invalid)")
            {
                Section = SectionCodes.XmpParseError,
                Part = ValidationPart.Pdf
            });
            return null;
        }

        CheckValue(document, "ConformanceLevel", ValidConformanceLevels,
            SectionCodes.XmpConformanceLevelMissing, "XMP Metadata: ConformanceLevel not found",
            SectionCodes.XmpConformanceLevelInvalid, "XMP Metadata: ConformanceLevel contains invalid value");

        CheckValue(document, "DocumentType", ValidDocumentTypes,
            SectionCodes.XmpDocumentTypeMissing, "XMP Metadata: DocumentType not found",
            SectionCodes.XmpDocumentTypeInvalid, "XMP Metadata: DocumentType invalid");

        List<string> fileNames = Values(document, "DocumentFileName");

        if (fileNames.Count == 0)
        {
            collector.Add(new ValidationFinding(Severity.Error, "XMP Metadata: DocumentFileName not found")
            {
                Section = SectionCodes.XmpDocumentFileNameMissing,
                Part = ValidationPart.Pdf
            });
        }

        if (!fileNames.Any(name => ValidDocumentFileNames.Contains(name, StringComparer.Ordinal)))
        {
            if (attachments.Any(a => a.Name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase)))
            {
                collector.Add(new ValidationFinding(Severity.Notice, "Potentially incorrectly named XML file attachments detected")
                {
                    Section = SectionCodes.PdfStructure,
                    Part = ValidationPart.Pdf
                });
            }

            collector.Add(new ValidationFinding(Severity.Error, "XMP Metadata: DocumentFileName contains invalid value")
            {
                Section = SectionCodes.XmpDocumentFileNameInvalid,
                Part = ValidationPart.Pdf
            });
        }

        CheckValue(document, "Version", ValidVersions,
            SectionCodes.XmpVersionMissing, "XMP Metadata: Version not found",
            SectionCodes.XmpVersionInvalid, "XMP Metadata: Version contains invalid value");

        return PdfAIdentification(xmp, document);
    }

    private void CheckValue(XmlDocument document, string name, string[] permitted,
        int missingSection, string missingText, int invalidSection, string invalidText)
    {
        List<string> values = Values(document, name);

        if (values.Count == 0)
        {
            collector.Add(new ValidationFinding(Severity.Error, missingText) { Section = missingSection, Part = ValidationPart.Pdf });
        }

        if (!values.Any(value => permitted.Contains(value, StringComparer.Ordinal)))
        {
            collector.Add(new ValidationFinding(Severity.Error, invalidText) { Section = invalidSection, Part = ValidationPart.Pdf });
        }
    }

    /*
     * The values of a property: the text of each element with the local name, and each
     * attribute with the local name on an element "Description". Mustang reads the XMP
     * without namespaces and compares the part of the name after the colon. This method
     * does the same, thus an XMP file with an undeclared prefix is also readable.
     */
    private static List<string> Values(XmlDocument document, string localName)
    {
        var values = new List<string>();

        foreach (XmlElement element in document.GetElementsByTagName("*").OfType<XmlElement>())
        {
            if (LocalPart(element.Name) == localName)
            {
                values.Add(element.InnerText);
            }

            if (LocalPart(element.Name) == "Description")
            {
                foreach (XmlAttribute attribute in element.Attributes)
                {
                    if (LocalPart(attribute.Name) == localName)
                    {
                        values.Add(attribute.Value);
                    }
                }
            }
        }

        return values;
    }

    /* "3B" from pdfaid:part = 3 and pdfaid:conformance = B, or null. */
    private static string? PdfAIdentification(string xmp, XmlDocument withoutNamespaces)
    {
        const string PdfAIdNamespace = "http://www.aiim.org/pdfa/ns/id/";

        string? part = null;
        string? conformance = null;

        try
        {
            /* With namespaces, the prefix does not matter. */
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(xmp);

            foreach (XmlElement element in document.GetElementsByTagName("*").OfType<XmlElement>())
            {
                if (element.NamespaceURI == PdfAIdNamespace)
                {
                    if (element.LocalName == "part") part ??= element.InnerText.Trim();
                    if (element.LocalName == "conformance") conformance ??= element.InnerText.Trim();
                }

                foreach (XmlAttribute attribute in element.Attributes)
                {
                    if (attribute.NamespaceURI == PdfAIdNamespace)
                    {
                        if (attribute.LocalName == "part") part ??= attribute.Value.Trim();
                        if (attribute.LocalName == "conformance") conformance ??= attribute.Value.Trim();
                    }
                }
            }
        }
        catch (XmlException)
        {
            /* An undeclared prefix: take the usual prefix "pdfaid". */
            foreach (XmlElement element in withoutNamespaces.GetElementsByTagName("*").OfType<XmlElement>())
            {
                if (element.Name == "pdfaid:part") part ??= element.InnerText.Trim();
                if (element.Name == "pdfaid:conformance") conformance ??= element.InnerText.Trim();

                foreach (XmlAttribute attribute in element.Attributes)
                {
                    if (attribute.Name == "pdfaid:part") part ??= attribute.Value.Trim();
                    if (attribute.Name == "pdfaid:conformance") conformance ??= attribute.Value.Trim();
                }
            }
        }

        return part == null ? null : part + (conformance ?? string.Empty).ToUpperInvariant();
    }

    private static XmlDocument ParseWithoutNamespaces(string xml)
    {
        using var text = new StringReader(xml);
        using var reader = new XmlTextReader(text)
        {
            Namespaces = false,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);
        return document;
    }

    private static string LocalPart(string name)
    {
        int colon = name.IndexOf(':');
        return colon < 0 ? name : name.Substring(colon + 1);
    }

    /* ---------------------------------------------------------------- bytes */

    private static string? FindSignature(byte[] content)
    {
        foreach (var (text, name) in Signatures)
        {
            if (content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) >= 0)
            {
                return name;
            }
        }

        return null;
    }

    private static bool StartsWith(byte[] content, ReadOnlySpan<byte> prefix) =>
        content.AsSpan().StartsWith(prefix);
}
