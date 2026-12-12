using System;
using System.Collections.Generic;
using System.Text;
using En16931.Codes;

namespace Pacioli.Pdf.ERechnung
{
    /*
     * One attachment of an invoice.
     *
     * The class holds the data itself. Thus the application does not need the model of
     * the parser to show an attachment or to write it to a file.
     */
    public class AttachmentDescriptor
    {
        /* The name of the file, for example "Aufmass.pdf". */
        public string FileName { get; set; } = "";

        /* The name of the document, if the invoice gives one. */
        public string? Name { get; set; }

        /*
         * The number that the issuer gave to the document, for example "LV 1.1.1.1.1.".
         * An invoice can name a document without the data of its file. Then this number
         * is the only way to find the document.
         */
        public string? ReferenceId { get; set; }

        /*
         * Where the file stands, if the invoice does not hold its data (BT-124).
         *
         * A PDF file of the specification can hold the file beside the invoice. The XML
         * then names it with a URI of the form "#ef=Aufmass.png". InvoiceWriter reads
         * this name and takes the data out of the PDF file.
         */
        public string? Uri { get; set; }

        /* The content of the file, or null if the invoice holds a reference only. */
        public byte[]? Data { get; set; }

        /* The media type, for example "application/pdf". */
        public string? MimeType { get; set; }

        /*
         * Tells if EN 16931 permits the media type of the attachment (BT-125-1).
         *
         * The specification permits six types only: PDF, PNG, JPEG, CSV, XLSX and ODS.
         * An attachment without a media type does not agree with the specification.
         */
        public bool HasPermittedMimeType => IsPermittedMimeType(MimeType);

        /*
         * Tells if EN 16931 permits a media type for an attachment.
         *
         * The comparison ignores the case of the letters and parameters such as
         * "; charset=utf-8", because RFC 2045 permits them.
         */
        public static bool IsPermittedMimeType(string? mimeType)
        {
            string normalized = NormalizeMimeType(mimeType);
            return normalized.Length > 0 && CodeLists.MimeCode.Contains(normalized);
        }

        /* The media type without parameters, in lower case. Empty if there is no type. */
        public static string NormalizeMimeType(string? mimeType)
        {
            if (string.IsNullOrWhiteSpace(mimeType))
            {
                return string.Empty;
            }

            string value = mimeType!;
            int separator = value.IndexOf(';');
            if (separator >= 0)
            {
                value = value.Substring(0, separator);
            }

            return value.Trim().ToLowerInvariant();
        }
    }
}
