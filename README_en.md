# pacioli
A reader and converter for electronic invoices that adhere to the EN16931 standard.

_Lesen und Anzeigen von E-Rechnungen sowie Konvertierung nach PDF. Die neueste Version findet sich [hier](https://www.epacioli.de/FileDownload/Download?filename=paciolisetup.exe).

Pacioli can read XML and ZUGFeRD files representing electronic invoices, show a preview, and save a PDF version of the invoice.

You can download the latest release for Windows [here](https://www.epacioli.de/FileDownload/Download?filename=paciolisetup.exe).

To open an invoice (XML or ZUGFeRD PDF), use "Open file…" or drag the file into the window. Each invoice opens in its own tab. Pacioli loads the files in the background. Thus, the program does not stop when it loads a large PDF. If a file is already open, Pacioli does not open it again. It selects the tab of the file.

The "File" menu shows the last ten files that you opened, in the submenu "Recent files". The start screen also shows this list.

Any question, feedback? Please send to [pacioli@silent-pulse.com](mailto:pacioli@silent-pulse.com).

<img src="https://github.com/koozala/pacioli/blob/main/doc/Pacioli_Screenshot_1.png" width="450">

## Command Line Utility

The package includes a command line `pacioli-cmd.exe` that can be used to process E-Rechnung/Zugferd files in batch jobs and similar scenarios.

#### Beispiel: Lies eine XML-Datei ein und erzeuge ein PDF-Dokument dazu

`pacioli-cmd.exe -in erech.xml -pdfname erech.pdf`


#### Beispiel: XML-Anhang einer Zugferd-Datei extrahieren und abspeichern

Liest eine Zugferd-Datei mit dem Namen "zugferdfile.pdf" ein und speichert die darin integrierte XML-Datei unter dem Namen "erech.xml" in den Ordner "c:\tmp".

`pacioli-cmd.exe -in zugferdfile.pdf -output-folder c:\tmp -xmlname erech.xml`

#### Example: validate an electronic invoice

Validates the file against the XSD and the Schematron rules (EN 16931, ZUGFeRD/Factur-X, XRechnung) and writes a report in the format of the Mustang validator. The exit code is 0 (valid), 1 (invalid) or 2 (the file cannot be read).

`pacioli-cmd.exe -in zugferdfile.pdf -validate -output-folder c:\tmp -report report.xml`

## Validation

Pacioli validates each invoice when it opens. The button beside "XML" shows the result (green: valid, orange: warnings, red: invalid) and opens the list of findings. The automatic validation can be switched off in the settings; the button then validates on request.

For each finding, Pacioli shows a short explanation of the rule in German. Where an official source exists, a link opens the rule text. You can group the findings by the part of the invoice (seller, buyer, payment, totals, tax, lines and others). A search box filters the findings. Double-click a finding to select the related node in the XML view.

The button "Copy report" copies the result as structured text to the clipboard, for example for a text editor or an e-mail. The report contains the notices only if "Show notices" is selected. Ctrl+C copies the selected findings; without a selection, Ctrl+C copies the full report.

The validation is a port of the validator of the [Mustang project](https://github.com/ZUGFeRD/mustangproject) and uses its rules. Pacioli does not check the PDF/A conformance itself (Mustang uses veraPDF for this); it checks the XMP metadata and the PDF/A identification. Details: [doc/Validation-Migration.md](doc/Validation-Migration.md).



# Platform
This program is intended for use on Windows. It's based on .NET 8 and the GUI is implemented with Windows Forms.

# Dependencies
* Pacioli uses the [ZUGFeRD-csharp](https://github.com/stephanstapel/ZUGFeRD-csharp) library for reading electronic invoice files
* [iText](https://itextpdf.com/) is used for generating PDF files
* The preview function is supported by [PDFtoimage](https://github.com/sungaila/PDFtoImage) 
* The validation applies the Schematron stylesheets of the [Mustang project](https://github.com/ZUGFeRD/mustangproject) (Apache 2.0) with [SaxonCS-HE](https://www.saxonica.com/) (MPL 2.0). See `src/Pacioli.Validation/Resources/SOURCES.md`.

# Multi-language support

The goal is to support many languages for document creation, and possibly the UI. The foundation for multi-language support has been added. Currently German and English are supported for document creation.


