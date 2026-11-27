namespace Pacioli.Validation;

/*
 * The numeric codes of the findings. Mustang calls them "section" and writes them into
 * the attribute "type" of its report. Pacioli uses the same numbers, thus a report of
 * Pacioli and a report of Mustang can be compared.
 *
 * Some numbers have more than one use in Mustang. The comment names each use.
 */
public static class SectionCodes
{
    /* The file does not exist. */
    public const int FileNotFound = 1;

    /* An additional data attachment is not valid against its XSD. */
    public const int AdditionalDataSchema = 2;

    /* The root element is not known, or the file holds no XML. */
    public const int UnsupportedRootElement = 3;

    /* A finding of the main Schematron stylesheet of the profile. */
    public const int MainSchematron = 4;

    /* The file is too small or too big. */
    public const int FileSize = 5;

    /* The PDF file cannot be read. */
    public const int PdfReadError = 7;

    /* The file is neither a PDF file nor an XML file. */
    public const int NeitherPdfNorXml = 8;

    /* The XML file cannot be read. */
    public const int XmlReadError = 9;

    /* The arithmetic check, and the check of the sub-invoice lines. */
    public const int Arithmetic = 10;

    public const int XmpConformanceLevelMissing = 11;
    public const int XmpConformanceLevelInvalid = 12;
    public const int XmpDocumentTypeMissing = 13;
    public const int XmpDocumentTypeInvalid = 14;
    public const int XmpVersionMissing = 15;
    public const int XmpVersionInvalid = 16;

    /*
     * The XMP metadata is missing, a UBL invoice is in a PDF file, the XML cannot be
     * extracted, or an attachment has a wrong name.
     */
    public const int PdfStructure = 17;

    /* The XML is not valid against the XSD. */
    public const int XmlSchema = 18;

    public const int XmpDocumentFileNameInvalid = 19;

    /* The file does not start with "%PDF". */
    public const int NotAPdf = 20;

    public const int XmpDocumentFileNameMissing = 21;

    /* An unexpected error in the XML check. */
    public const int XmlException = 22;

    /* The PDF file is not PDF/A-3. */
    public const int NotPdfA3 = 23;

    /* A finding of the EN 16931 Schematron (CEN), or of the UBL main stylesheet. */
    public const int En16931Schematron = 24;

    /* The guideline ID (BT-24) is not a supported profile. */
    public const int UnsupportedProfile = 25;

    /* No rule of a Schematron stylesheet fired. */
    public const int NoRulesFired = 26;

    /* A finding of the XRechnung Schematron. */
    public const int XRechnungSchematron = 27;

    /* The XMP metadata is not well-formed XML. */
    public const int XmpParseError = 28;

    /* The Order-X XML is not valid against the XSD. */
    public const int OrderXSchema = 99;
}
