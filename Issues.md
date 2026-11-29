# Issues

## Payment terms and discounts (Skonto)

Status of 2026-10-31.

### Done

- The parsers read the discounts of XRechnung from the text of the payment terms
  (BT-20). The form is `#SKONTO#TAGE=7#PROZENT=3.00#` with an optional
  `BASISBETRAG=100.00#` (rule BR-DE-18). A term can have more than one discount line.
  See `src/En16931/Parsing/XRechnungDiscounts.cs`.
- The PDF shows each discount on its own line, with the last day of the discount, for
  example "Skonto: 3,00% 10 Tage (bis 25.11.2024)".

### Open

1. **Title of the box.** The box of a payment term always has the title "Fälligkeit"
   (`PaymentTermsSection`). This also applies if the term has no due date, and holds
   only a text or a discount. A better title is "Zahlungsbedingungen".
2. **Due date in the Windows app.** The Windows app shows the due date (BT-9) only in
   the PDF. An overview of the invoices could show it in a column.
3. **Start day of the discount days.** If a discount has no start day (`BasisDate`),
   the PDF counts the days from the invoice date (BT-2). This is the rule of XRechnung.
   For a discount of CII EXTENDED without `BasisDateTime`, the PDF uses the same rule.
   Make sure that this agrees with the ZUGFeRD specification.
4. **Coverage report.** The content check does not look for the full text of a payment
   term that holds a `#SKONTO#` line, because the PDF shows the discount in a different
   form (`XmlValueExclusions`). The free text of such a term is on the page, but the
   check does not control it.
5. **Penalty of XRechnung.** XRechnung specifies no text form for a penalty
   (Verzugszinsen). If a sender writes one, for example `#VERZUG#...`, the PDF shows it
   as text.

## Validation (port of the Mustang validator)

Status of 2026-11-20. Done. See `doc/Validation-Migration.md`.

### Findings

1. **XSLT 2.0.** All Schematron stylesheets of Mustang are XSLT 2.0. The .NET class
   `XslCompiledTransform` supports XSLT 1.0 only. Pacioli uses SaxonCS-HE 13.1.0
   (open source, MPL 2.0, native .NET). The plan named Saxon through IKVM; that was not
   necessary.
2. **Global context item.** With the XSLT 3.0 API of Saxon, the compiled Schematron of
   XRechnung 3 fails ("XPDY0002 the context item is absent") if
   `Xslt30Transformer.GlobalContextItem` is not set. `SchematronRunner` sets it.
3. **Arithmetic check.** The plan was wrong: Mustang does not only check the sub-invoice
   lines. Its importer also calculates the payable amount again and gives the warning
   "Arithmetical issue" (section 10). It does this only for an invoice with lines, and it
   reads the allowances of the document only from the ZUGFeRD 2 and UBL elements.
   `ArithmeticCheck` does the same calculation on the XML.
4. **Encoding.** Mustang reads the XML as UTF-8 text and ignores the attribute
   `encoding` for the Schematron checks; only the XSD check reads the bytes. Pacioli does
   the same, else a wrong attribute stops all checks.
5. **XSD in .NET.** The XSD processor of .NET reports content without a declaration under
   `processContents="lax"` as a warning, and a root element without a declaration not at
   all. `XsdValidator` checks the root element itself (as `cvc-elt.1` of Java) and ignores
   the warnings.
6. **Result.** 420 of 422 samples (Mustang tests, FeRD 2.5.2 examples, ZUGFeRD corpus)
   give the same findings as Mustang 2.26.1-SNAPSHOT.

### Known differences to Mustang

1. **No veraPDF.** The PDF/A conformance is not checked. Pacioli reads the PDF/A
   identification of the XMP metadata only. The UI and the command line say this.
2. **Damaged PDF.** iText repairs a damaged cross-reference table, veraPDF does not
   (sample `corruptedV2PDF.pdf`).
3. **Wrong attachment name.** Pacioli validates the XML of an attachment with a wrong
   name and gives an error for the name. Mustang stops (sample `wrongFilename.pdf`).
4. **XSD.** Mustang reports the first XSD error, Pacioli up to 20.

### Open

1. **Setup.** The setup program (`paciolisetup.exe`) is not in this repository. It must
   include the folder `Validation` (25 MB) beside `Pacioli.exe` and `pacioli-cmd.exe`.
   Without it, the validation view says "Die Prüfregeln fehlen …".
2. **Memory.** The compiled stylesheets stay in memory until the program ends. A
   ZUGFeRD 1.0 invoice needs approximately 360 MB for its stylesheet (6 MB XSLT).
3. **Order-X.** The validation accepts Order-X (as Mustang). The renderer of Pacioli
   reads invoices only; for an Order-X file the document does not open, thus the app shows
   no validation for it. The command line validates it.
4. **Location of a finding.** A finding has the XPath of the node. The XML view could
   select the node on a double click. Not done.
5. **Older Pacioli version.** After a downgrade, an older version writes a row without
   the new column. This fails only if the table has no row for the user. The new version
   uses a column list in its INSERT.
6. **Update of the rules.** The stylesheets are a copy of Mustang commit `b04466af`. See
   `src/Pacioli.Validation/Resources/SOURCES.md` for the update steps.
7. **Not related to the validation:** the build reports NU1903, a known high-severity
   vulnerability in `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 (dependency of
   `Microsoft.Data.Sqlite`). Update the package.

## Load of documents in the background

The main window stopped while a document loaded, and for a drop of many files it did not
answer for a long time.

### Done

1. **PDF in the background.** `RecordPanel.LoadFileAsync` shows the tab at once and gives
   the slow work to `DocumentLoader` (read of the invoice, PDF of iText, attachments, tree
   of the XML). The controls get the result on the UI thread after the await.
2. **One browser environment.** `DocViewPanel` used `CoreWebView2Environment.CreateAsync(...).Result`
   on the UI thread, one time for each panel. Now all panels share one environment, and
   the panel awaits it (`SetDocumentAsync`).
3. **Loading state.** The tab name starts with "⌛" and the place of the document shows
   "Dokument wird geladen …". The buttons "XML" and the validation are disabled during
   the load. The flag is `RecordPanel.IsLoading`. The validation starts after the load.
4. **Parallel loads.** `DocumentLoader` lets at most `ProcessorCount / 2` documents (1 to 4)
   load at the same time. Checked: iText 9.7 keeps its font cache in a
   `ConcurrentDictionary`, each load has its own `PdfDocument`, the parsers of En16931
   have no fields, the code lists use `Lazy`, and PDFtoImage locks each call of PDFium.
5. **Close during the load.** The close of a tab or of the window stops the load
   (`CancellationToken`). The load then deletes its temporary PDF file itself.
6. **Validation result lost.** `StartValidation` gave its result through `BeginInvoke` and
   dropped it if the panel had no window handle (for example a tab that the user did not
   open yet). It now uses `await`.
7. **Drop on the original PDF.** `AddFile` removed the drop handler of the view of the
   original PDF (`-=`) and did not add it. Fixed.
8. **No second tab for one file.** `AddFile` compares the full path (`RecordPanel.FilePath`,
   no difference between upper and lower case) and selects the open tab. A document that
   still loads counts as open.
9. **Filter in the open dialog.** "E-Rechnungen (*.xml;*.pdf)" is the default entry, "Alle
   Dateien (*.*)" the second one (`Resources.OeffnenFilter`).

### Open

1. **Not tested in the GUI.** The changes compile, but nobody ran the application with a
   drop of many files, a close during the load, or a missing WebView2 runtime.
2. **Hourglass in the tab name.** The sign "⌛" (U+231B) comes from the font fallback of
   Windows, like ✔ ⚠ ✖. Check that it shows on Windows 10 and 11.
3. **Browser data.** All browsers use `%APPDATA%` (the root folder, not a folder of
   Pacioli) for their data. `DocViewPanel.Cleanup` deletes the data of the full profile at
   the close of each document, thus also of the documents that stay open. Use a folder
   of Pacioli, for example `%LOCALAPPDATA%\Pacioli\WebView2`, and examine if the delete is
   necessary.
4. **Original PDF read twice.** For a PDF file, `PdfToImageConverter` reads the full file
   and asks PDFium for the page size and count, but the application uses only the fact
   that `Original` is not null. The same for the rendered PDF, where only `PdfData` is used
   (for the save). This costs time in the background only.
5. **Temporary file at the end of the program.** If the user closes the window while a
   PDF is written, the thread pool stops with the process, and the temporary file can
   stay in the temporary folder.
6. **Unused parameter.** `RecordPanel.LoadFileAsync` (before `SetFile`) does not use
   `attachmentFolder`.
7. **Many errors.** A drop of many files that all fail shows one message box for each
   file, as before.
