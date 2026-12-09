# Pacioli

_For the German version, see [here](README.md)._

## Purpose

A Windows tool to read, validate and convert electronic invoices (e-invoices) that agree with the EN 16931 standard.

**To download the latest version, go to [www.epacioli.de](https://www.epacioli.de/).**

An e-invoice is mainly an XML file. It is difficult to read an XML file directly. Pacioli makes readable PDF files from these XML files. These PDF files **do not replace** the XML files!
For the processing and the archiving of invoices, the XML file is the valid document. A related PDF file only makes it easier to examine the data in the XML file.

Pacioli also reads ZUGFeRD files. A ZUGFeRD file is a PDF file that contains the XML file as an attachment. Pacioli can make an independent PDF file from the XML attachment. Thus, you can examine the data in the ZUGFeRD PDF.

Pacioli also validates each invoice when it opens. It examines the invoice against the XML schema and the rules of EN 16931, ZUGFeRD/Factur-X and XRechnung. Pacioli validates ZUGFeRD invoices according to **ZUGFeRD 2.6** (Factur-X 1.10.0). Pacioli shows the errors and warnings that it finds, each with an easy-to-understand explanation (see [Validation](#validation)).

Do you have feedback, ideas or questions? Send them to [pacioli@silent-pulse.com](mailto:pacioli@silent-pulse.com).

## Use

To download the latest version of Pacioli, go to [Current Pacioli version](https://www.epacioli.de/FileDownload/Download?filename=paciolisetup.exe). Pacioli is free of charge. You can use it without limits.

After the installation, start the program from the Windows start menu.

To open an invoice (XML or ZUGFeRD PDF), use "Open file…" or drag the file into the window. Each invoice opens in its own tab. Pacioli loads the files in the background. Thus, the program does not stop when it loads a large PDF. If a file is already open, Pacioli does not open it again. It selects the tab of the file.

The "File" menu shows the last ten files that you opened, in the submenu "Recent files". The start screen also shows this list.

<img src="https://github.com/koozala/pacioli/blob/main/doc/Pacioli_Screenshot_1.png" width="450">


## Command line tool

The program folder contains a separate tool: `pacioli-cmd.exe`. Use it to process many e-invoices automatically.


#### Example: read an XML file and make a PDF document from it

`pacioli-cmd.exe -in erech.xml -pdfname erech.pdf`


#### Example: extract the XML attachment of a ZUGFeRD file and save it

Reads the ZUGFeRD file "zugferdfile.pdf" and saves the XML file that it contains as "erech.xml" in the folder "c:\tmp".

`pacioli-cmd.exe -in zugferdfile.pdf -output-folder c:\tmp -xmlname erech.xml`

#### Example: validate an e-invoice

Validates the file against the XSD and the Schematron rules (EN 16931, ZUGFeRD/Factur-X, XRechnung) and writes a report in the format of the Mustang validator. The exit code is 0 (valid), 1 (invalid) or 2 (the file cannot be read).

`pacioli-cmd.exe -in zugferdfile.pdf -validate -output-folder c:\tmp -report report.xml`

#### Show all options

```
pacioli-cmd.exe -?
Usage:
pacioli-cmd.exe -in <file> [-output-folder <folder>] [-genpdf [-pdfname <file>]] [-xmlname <file>] [-validate] [-report <file>] [-no-notices]
 -?                        Show usage
 -in <file>                Read input from file, could be a XML or a PDF file (Zugferd input)
 -genpdf                   Generate PDF rendering; if no pdfname is given, the filename will be generated
 -output-folder <folder>   Where to put output files
 -pdfname <file>           Name of the generated PDF file
 -xmlname <file>           If given, the XML file will be copied/extracted
 -validate                 Validate the input file (XSD, Schematron of EN 16931, Factur-X/ZUGFeRD, XRechnung)
 -report <file>            Write the validation report as XML (the form of the Mustang report); implies -validate
 -no-notices               Do not report notices (XRechnung findings of a BASIC or EN 16931 invoice, unused elements)

Exit code with -validate: 0 = valid, 1 = invalid, 2 = the file cannot be read.
```

## Validation

> **Note:** Pacioli validates according to **ZUGFeRD 2.6** (Factur-X 1.10.0). The schemas and the rules come from the specification of FeRD. ZUGFeRD 2.6 applies from 4 January 2027. ZUGFeRD 2.6 is backward compatible: an invoice that is valid according to ZUGFeRD 2.x stays valid. New are notices about data that the profile of the invoice does not use (option `-no-notices` or "Show notices"), and some warnings, for example BR-CO-25 (the payment due date or the payment terms are missing).

Pacioli validates each invoice when it opens. The button beside "XML" shows the result (green: valid, orange: warnings, red: invalid) and opens the list of findings. You can switch off the automatic validation in the settings. The button then validates on request.

For each finding, Pacioli shows a short explanation of the rule in German. Where an official source exists, a link opens the rule text. You can group the findings by the part of the invoice (seller, buyer, payment, totals, tax, lines and others). A search box filters the findings. Double-click a finding to select the related node in the XML view.

The button "Copy report" copies the result as structured text to the clipboard, for example for a text editor or an e-mail. The report contains the notices only if "Show notices" is selected. Ctrl+C copies the selected findings. Without a selection, Ctrl+C copies the full report.

The validation is a port of the validator of the [Mustang project](https://github.com/ZUGFeRD/mustangproject) and uses its rules. The rules for ZUGFeRD/Factur-X come directly from the specification ZUGFeRD 2.6 of FeRD. Pacioli does not check the PDF/A conformance itself (Mustang uses veraPDF for this). It checks the XMP metadata and the PDF/A identification. Details: [doc/Validation-Migration.md](doc/Validation-Migration.md).


## Platform

This program is for use on Windows. It uses .NET 10. The user interface uses Windows Forms.

## Dependencies

* Pacioli uses its own library `En16931` (folder `src/En16931`) to read e-invoice files. This library reads the two XML syntaxes that EN 16931 permits: UN/CEFACT CII (ZUGFeRD/Factur-X) and OASIS UBL 2.1.
* Pacioli uses [iText](https://itextpdf.com/) to make PDF files.
* The preview uses [PDFtoimage](https://github.com/sungaila/PDFtoImage).
* Pacioli uses [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) to show the PDF documents.
* Pacioli uses [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/) to save the settings and the list of recent files.
* The validation applies the Schematron stylesheets of the [Mustang project](https://github.com/ZUGFeRD/mustangproject) (Apache 2.0) and of ZUGFeRD 2.6 ([FeRD](https://www.ferd-net.de/)) with [SaxonCS-HE](https://www.saxonica.com/) (MPL 2.0). See `src/Pacioli.Validation/Resources/SOURCES.md`.

## Multi-language support

The objective is to support many languages for the documents, and possibly for the user interface. The base for multi-language support is available. At this time, Pacioli makes documents in German and English.
