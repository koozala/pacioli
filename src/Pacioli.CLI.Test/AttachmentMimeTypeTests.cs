using Pacioli.Pdf.ERechnung;

namespace Pacioli.CLI.Test
{
    /*
     * EN 16931 permits six media types for an attachment (BT-125-1). The application
     * opens only an attachment of these types. It writes other attachments to the
     * download folder, but it does not open them, because such a file can be a program.
     */
    [TestFixture]
    public class AttachmentMimeTypeTests
    {
        [TestCase("application/pdf")]
        [TestCase("image/png")]
        [TestCase("image/jpeg")]
        [TestCase("text/csv")]
        [TestCase("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [TestCase("application/vnd.oasis.opendocument.spreadsheet")]
        public void TheSpecificationPermitsTheType(string mimeType)
        {
            Assert.That(AttachmentDescriptor.IsPermittedMimeType(mimeType), Is.True);
        }

        [TestCase("Application/PDF")]
        [TestCase(" image/png ")]
        [TestCase("text/csv; charset=utf-8")]
        public void TheCheckIgnoresCaseSpacesAndParameters(string mimeType)
        {
            Assert.That(AttachmentDescriptor.IsPermittedMimeType(mimeType), Is.True);
        }

        [TestCase("application/xml")]
        [TestCase("text/xml")]
        [TestCase("application/x-msdownload")]
        [TestCase("application/octet-stream")]
        [TestCase("text/html")]
        [TestCase("application/zip")]
        [TestCase("pdf")]
        public void TheSpecificationDoesNotPermitTheType(string mimeType)
        {
            Assert.That(AttachmentDescriptor.IsPermittedMimeType(mimeType), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(";")]
        public void AnAttachmentWithoutTypeIsNotPermitted(string? mimeType)
        {
            var attachment = new AttachmentDescriptor { FileName = "a.pdf", MimeType = mimeType };

            Assert.That(attachment.HasPermittedMimeType, Is.False);
        }
    }
}
