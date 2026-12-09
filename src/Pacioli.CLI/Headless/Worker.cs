using Pacioli.Pdf.ERechnung;
using Pacioli.Pdf.Invoice;
using Pacioli.Validation;
using Pacioli.Validation.Report;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Pacioli.CLI.Headless
{
    public class Worker
    {
        Arguments Args;

        public Worker(string[] args)
        {
            Args = new Arguments(args);
        }

        public void Usage()
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("pacioli-cmd.exe -in <file> [-output-folder <folder>] [-genpdf [-pdfname <file>]] [-xmlname <file>] [-validate] [-report <file>] [-no-notices]");
            Console.WriteLine(" -?                        Show usage");
            Console.WriteLine(" -in <file>                Read input from file, could be a XML or a PDF file (Zugferd input)");
            Console.WriteLine(" -genpdf                   Generate PDF rendering; if no pdfname is given, the filename will be generated");
            Console.WriteLine(" -output-folder <folder>   Where to put output files");
            Console.WriteLine(" -pdfname <file>           Name of the generated PDF file");
            Console.WriteLine(" -xmlname <file>           If given, the XML file will be copied/extracted");
            Console.WriteLine(" -validate                 Validate the input file (XSD, Schematron of EN 16931, Factur-X/ZUGFeRD, XRechnung)");
            Console.WriteLine(" -report <file>            Write the validation report as XML (the form of the Mustang report); implies -validate");
            Console.WriteLine(" -no-notices               Do not report notices (XRechnung findings of a BASIC or EN 16931 invoice, unused elements)");
            Console.WriteLine();
            Console.WriteLine("Exit code with -validate: 0 = valid, 1 = invalid, 2 = the file cannot be read.");
        }

        public int Run()
        {
            if (Args.NoArgs || (Args.Help ?? false) || Args.InputFile == null)
            {
                Usage();
                return 0;
            }

            int exitCode = 0;

            if (Args.Validate)
            {
                exitCode = Validate(Args.InputFile);
            }

            EInvoiceExtractor extractor = new EInvoiceExtractor(Args.InputFile);

            if (Args.GenPdf ?? false)
            {
                string p1 = Args.OutputFolder ?? ".";
                string p2 = Args.PdfName ?? "blah.pdf";
                InvoiceWriter writer = new InvoiceWriter(Args.InputFile);
                writer.Write(Path.Combine(p1, p2));
            }

            if (Args.XmlName != null)
            {
                string p1 = Args.OutputFolder ?? ".";

                if (extractor.HasInvoice)
                {
                    using (FileStream fs = new FileStream(Path.Combine(p1, Args.XmlName ?? "boo.xml"), FileMode.Create, FileAccess.Write))
                    {
                        extractor.XmlDataStream!.CopyTo(fs);
                    }
                }
                else
                {
                    // just copy the input file

                    using (FileStream inf = new FileStream(Args.InputFile, FileMode.Open, FileAccess.Read))
                    using (FileStream outf = new FileStream(Path.Combine(p1, Args.XmlName ?? "boo.xml"), FileMode.Create, FileAccess.Write))
                    {
                        inf.CopyTo(outf);
                    }
                }
            }

            //InvoiceWriter writer = new InvoiceWriter(Args.InputFile, null);
            //writer.Write(Args.OutputFile);

            return exitCode;
        }

        /*
         * Validates the file and writes the result to the console. The text names each
         * error and each warning; the notices are counted only, because a BASIC or
         * EN 16931 invoice has many of them (the XRechnung rules).
         */
        private int Validate(string inputFile)
        {
            var validator = new InvoiceValidator(new InvoiceValidatorOptions { DisableNotices = Args.NoNotices });
            ValidationResult result = validator.Validate(inputFile);

            if (Args.ReportName != null)
            {
                string path = Path.Combine(Args.OutputFolder ?? ".", Args.ReportName);
                File.WriteAllText(path, XmlReportWriter.Write(result), new UTF8Encoding(false));
            }

            Console.WriteLine($"Validation of {result.FileName}: {(result.IsValid ? "valid" : "invalid")}");

            if (result.Xml?.Profile != null)
            {
                Console.WriteLine($"  Profile: {result.Xml.Profile}");
            }

            if (result.IsPdf)
            {
                Console.WriteLine($"  PDF part: {(result.IsPdfValid ? "valid" : "invalid")} (PDF/A: {result.Pdf?.PdfAClaim ?? "none"}; the PDF/A conformance itself is not checked)");
            }

            Console.WriteLine($"  XML part: {(result.IsXmlValid ? "valid" : "invalid")}");
            Console.WriteLine($"  Errors: {result.ErrorCount}, warnings: {result.WarningCount}, notices: {result.NoticeCount}");

            foreach (ValidationFinding finding in result.AllFindings.Where(f => f.Severity >= Severity.Warning))
            {
                string rule = finding.RuleId.Length > 0 ? $" [{finding.RuleId}]" : string.Empty;
                Console.WriteLine($"  {finding.Severity.ToString().ToUpperInvariant()}{rule}: {finding.Message}");
            }

            bool unreadable = result.FileFindings.Any(f => f.Section is SectionCodes.FileNotFound or SectionCodes.XmlReadError);

            return unreadable ? 2 : result.IsValid ? 0 : 1;
        }
    }
}
