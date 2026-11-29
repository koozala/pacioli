using Pacioli.Pdf.ERechnung;
using Pacioli.Pdf.Invoice;
using Pacioli.Preview.ImageGeneration;

namespace Pacioli.WindowsApp.Controls
{
    /*
     * Does the slow work to open a document: it reads the invoice, writes the PDF of the
     * invoice into a temporary file, reads the attachments, and makes the tree of the
     * XML. This work ran on the UI thread before, and the window stopped for each
     * document. Now it runs on a thread of the thread pool, and it touches no control.
     *
     * HOW MANY DOCUMENTS LOAD AT THE SAME TIME
     *
     * The gate lets only some documents load at the same time. A drop of many files thus
     * does not take all processors, and the UI thread keeps time to draw the window.
     *
     * The libraries permit parallel work (checked for iText 9.7 and PDFtoImage 5.3):
     *   - Each load has its own PdfDocument of iText. The one shared thing of iText that
     *     the sections use, the cache of the fonts, is a ConcurrentDictionary.
     *   - The parsers of En16931 have no fields, and the code lists use Lazy, which is
     *     thread-safe.
     *   - PDFtoImage puts a lock around each call of PDFium, because PDFium itself is not
     *     thread-safe.
     */
    internal static class DocumentLoader
    {
        private static readonly SemaphoreSlim Gate =
            new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));

        /* The result of a load. The UI thread puts it into the controls. */
        internal sealed class LoadedDocument
        {
            public required string PdfPath { get; init; }
            public required IReadOnlyList<AttachmentDescriptor> Attachments { get; init; }
            public required TreeNode? XmlTree { get; init; }
            public required PdfToImageConverter RenderedDoc { get; init; }
            public required PdfToImageConverter? Original { get; init; }
        }

        /*
         * Loads the document on a background thread.
         *
         * If the user closes the document before the end, the load stops at the next
         * step, and it deletes its temporary file itself. The panel of the document is
         * then gone and cannot do that any more.
         */
        public static Task<LoadedDocument> LoadAsync(string fileName, CancellationToken cancellation)
        {
            return Task.Run(async () =>
            {
                await Gate.WaitAsync(cancellation).ConfigureAwait(false);
                try
                {
                    cancellation.ThrowIfCancellationRequested();
                    return Load(fileName, cancellation);
                }
                finally
                {
                    Gate.Release();
                }
            }, cancellation);
        }

        private static LoadedDocument Load(string fileName, CancellationToken cancellation)
        {
            string pdfPath = Path.GetTempFileName();
            try
            {
                InvoiceWriter writer = new InvoiceWriter(fileName);
                cancellation.ThrowIfCancellationRequested();

                writer.Write(pdfPath);
                cancellation.ThrowIfCancellationRequested();

                var document = new LoadedDocument
                {
                    PdfPath = pdfPath,
                    Attachments = writer.GetAttachments(),
                    XmlTree = XmlViewPanel.BuildTree(writer.GetXml()),
                    RenderedDoc = new PdfToImageConverter(pdfPath),
                    Original = writer.IsZugferd ? new PdfToImageConverter(fileName) : null
                };
                cancellation.ThrowIfCancellationRequested();

                return document;
            }
            catch
            {
                /* A document that is not on the screen must not leave a file behind. */
                DeleteTemporaryFile(pdfPath);
                throw;
            }
        }

        /*
         * Deletes a temporary file. A failure is of no importance, because the file is in
         * the temporary folder.
         */
        internal static void DeleteTemporaryFile(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
