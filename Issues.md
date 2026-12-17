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
4. **Location of a finding.** Done: a double-click or Enter on a finding selects its node
   in the XML view (see "Keyboard shortcuts and search in the XML view"). Open: not tested
   in the GUI; findings without a location (XSD, PDF, arithmetic) give only a hint.
5. **Older Pacioli version.** After a downgrade, an older version writes a row without
   the new column. This fails only if the table has no row for the user. The new version
   uses a column list in its INSERT.
6. **Update of the rules.** The stylesheets are a copy of Mustang commit `b04466af`. See
   `src/Pacioli.Validation/Resources/SOURCES.md` for the update steps.
7. **Not related to the validation:** the build reports NU1903, a known high-severity
   vulnerability in `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 (dependency of
   `Microsoft.Data.Sqlite`). Update the package.

## ZUGFeRD 2.6 / Factur-X 1.10.0

Status of 2026-12-09. Pacioli validates according to ZUGFeRD 2.6.

Source: `E:\_wrk\Projekte\E-Rechnungsdruck_AS400_PDF\FeRD Spezifikation\Version 2.6`.
Release date 2026-12-08, effective date 2027-01-04 (header of the XSLT files).
Mustang (`main`, 2026-12-04) still uses `ZF_250`.

### Done

1. **Rules and XSD.** `Resources/xslt/ZF_260` and `Resources/schema/ZF_260` come from
   FeRD 2.6 (files renamed to the names of Mustang, `schemaLocation` changed). `ZF_250` is
   removed. `CurrentZfVersionDir = "ZF_260"`, stylesheet names in `InvoiceValidator.cs`,
   `SOURCES.md` and `doc/Validation-Migration.md` changed. The old `ZF_250` folders were
   also removed from the `bin` folders (the build does not delete them).
2. **Unused elements are notices.** `XmlInvoiceValidator.ValidateSchematron` gives a
   successful report with the flag `warning` (`FX-SCH-R-*`, "Element ... is marked as not
   used in the given context") as a notice. `-no-notices` (CLI) and `DisableNotices` leave
   them out. Help text of the CLI and both READMEs changed. Tests:
   `InvoiceValidatorTests.AnElementThatTheProfileDoesNotUseGivesANotice` and
   `DisableNoticesLeavesOutTheElementsThatTheProfileDoesNotUse`.
3. **Parser (EXTENDED).** The applied price is the price without `TypeCode`
   (`CiiInvoiceParser.AppliedPrice`). New in the model: `PriceExtensions.TypedPrices`
   (old/new gross and net prices with BT-X-617/618), `EffectiveNetPrice` and
   `EffectiveNetBaseQuantity` (BT-X-623/624), the prices including VAT (BT-X-619/621),
   `AllowanceCharge.Extensions.AmountIncludingVat`, `TaxDetail.GrandTotalAmount`,
   `InvoiceLineExtensions.PrecedingInvoices` (line level `InvoiceReferencedDocument`,
   unbounded) with `PrecedingInvoiceExtensions.TypeCode` (BT-X-332). Tests:
   `En16931.Test/Zugferd26Tests.cs`.
4. **PDF.** The line table shows the typed prices (with the name of the price type code
   list), the effective net price, the prices including VAT and each preceding invoice of
   the line. The tax summary, the allowances and charges and the services show the
   amounts including VAT. A line without tax (for example a group without
   `SpecifiedLineTradeSettlement`) showed a single "%"; now the cell stays empty. An
   invoice without `ApplicableHeaderTradeDelivery` renders.
5. **Code lists v18.** `src/En16931/Codes/generate-codelists.py` (new, in the repository)
   makes `CodeListData.g.cs` from the workbook. With v17b it gives the same file as
   before. With v18: new list `PriceType` (UNTDID 5387, German names in
   `CodeListDataDe.cs`), 25 lists.
6. **Rule catalog.** Texts for `BR-FXEXT-13`, `-14`, `-27`, `-CO-32`, `-IG-01`, `-IP-01`;
   message patterns for `BR-IG-*` and `BR-IP-*` and for the `FX-SCH-R-*` reports; new
   families `^BR-FXEXT-` and `^FX-SCH-R-` (link to FeRD).
7. **Golden files.** `WriteGoldenFileFromPacioli` (explicit test) writes a golden file
   from the results of Pacioli. `mustang.tsv`, `ferd-2.5.2.tsv` and `zugferd-corpus.tsv`
   were made again; the lines of the two known differences to Mustang
   (`corruptedV2PDF.pdf`, `wrongFilename.pdf`) stay from Mustang. New: `ferd-2.6.tsv`
   (140 files: 130 invoices, all valid; 10 attachments in `attachments` folders, invalid
   as no invoices). Each change against Mustang was examined (status of no sample
   changed):
   - `notice|4|FX-SCH-R-*`: new notices for unused elements (28 in the Mustang samples,
     216 in the corpus).
   - `BR-CO-25`: error in EXTENDED of 2.5.2 (no flag), warning in 2.6, and new in BASIC
     and EN 16931 (`validZREtestZugferd.xml`, `valid_with_VAT_O.xml`). The CEN
     stylesheet 1.3.17 does not contain BR-CO-25.
   - `BR-FXEXT-CO-32`: new warning of EXTENDED (`validZREtestZugferd.xml`, two
     `Kostenrechnung` samples of the corpus).
   - `PEPPOL-EN16931-R008`: removed from BASIC in 2.6 (6 corpus files).
   - `ferd-2.5.2.tsv`: no change.
8. **Test settings.** `Version 2.6\Beispiele` is in `testsettings.json` of
   `Pacioli.Validation.Test`, `En16931.Test` and `Pacioli.CLI.Test`.
9. **READMEs.** `README.md` and `README_en.md` say that Pacioli validates according to
   ZUGFeRD 2.6 (Factur-X 1.10.0). The README of `Pacioli.Validation.Test` describes the
   golden files of Pacioli.
10. **Example X22 (central settlement).** The new FeRD example is the first one with the
    reference of the invoice issuer (BT-X-204, `InvoiceIssuerReference`), the payer
    (`PayerTradeParty`) and the role of a party (`RoleCode`, UNTDID 3035). These elements
    were already in ZUGFeRD 2.5, but Pacioli did not read them. New:
    `InvoiceExtensions.InvoiceIssuerReference`, `InvoiceExtensions.Payer`,
    `PartyExtensions.RoleCode`. The PDF shows a box "Zahler", the line "Rolle" in each
    party box (code only, Pacioli has no names for UNTDID 3035) and the line "Referenz des
    Rechnungsstellers". Test: `Zugferd26Tests.ReadsThePayerTheRoleOfAPartyAndTheReferenceOfTheIssuer`.

### Findings

1. **XSD changes (only relaxations and EXTENDED additions).**
   - All profiles: `ApplicableHeaderTradeDelivery` is optional.
   - All profiles: new named simple types for `currencyID`, date strings and `unitCode`.
     BASIC, EN 16931 and EXTENDED limit `unitCode` to 1 to 3 characters.
   - EXTENDED: `SpecifiedLineTradeSettlement` is optional; up to 3
     `GrossPriceProductTradePrice` and 3 `NetPriceProductTradePrice` with a new
     `TypeCode` (BT-X-617/618); new `EffectiveNetProductTradePrice`; line level
     `InvoiceReferencedDocument` unbounded; new `GrandTotalAmount` in `TradeTaxType`.
   - All FeRD 2.6 and 2.5.2 examples are valid against both XSD sets.
2. **Schematron changes.**
   - IGIC (L) and IPSI (M) rules: `BR-AF-*` and `BR-AG-*` are now `BR-IG-*` and
     `BR-IP-*` (EXTENDED: `BR-FXEXT-AF/AG-*` are now `BR-FXEXT-IG/IP-*`).
   - New: `BR-CO-25` (warning) in BASIC WL, BASIC, EN 16931. In EXTENDED: `BR-FXEXT-13`,
     `BR-FXEXT-14`, `BR-FXEXT-27`, `BR-FXEXT-CO-32`.
   - Removed: `CII-SR-464`, `CII-SR-471` (all profiles), `CII-SR-465`, `CII-SR-466`,
     `BR-FXEXT-04` (EXTENDED), `PEPPOL-EN16931-R008` (BASIC).
   - Changed: `CII-SR-472` (new text and test), many `BR-*` rules with a corrected
     XPath (`=false()` instead of `='false'`, `[upper-case(ram:TypeCode)='VAT']`).
3. **BR-IG and BR-IP have opposite meanings.** In the CEN Schematron 1.3.17, `BR-IG-*`
   is IPSI (code M) and `BR-IP-*` is IGIC (code L). In ZUGFeRD 2.6, `BR-IG-*` is IGIC (L)
   and `BR-IP-*` is IPSI (M). The messages name the correct category in both. Thus an
   IGIC error of a ZUGFeRD invoice can come as `BR-IG-01` (section 4) and as `BR-IP-01`
   (section 24) at the same time. Also: CEN `BR-IP-05` asks for an IGIC rate greater
   than 0, ZUGFeRD `BR-IG-05` for a rate of 0 or more. The catalog uses message patterns
   for these rules, thus the text follows the category in the message. Report the
   difference to FeRD or CEN?
4. **Flags (severity).** In 2.5.2, the rules had no `flag`. In 2.6, each assertion has
   `flag="fatal"` or `flag="warning"`; the 932 structure reports of the five profiles have `flag="warning"`.
5. **Profile URNs and XMP.** No change. `fx:Version` stays `1.0`.
6. **MINIMUM and BASIC WL.** FeRD marks the examples as "nicht mehr unterstützt"
   (historical). The schemas and stylesheets are still in the delivery and in Pacioli.
7. **Failure that was there before (corrected).** `Pacioli.CLI.Test`,
   `XmlSample_AllValuesAreVisible` of the FeRD sample X08 (2.5.2 and 2.6) failed already
   before the change to 2.6. For a customs tariff number (`listID="HS"`) the PDF showed
   the fixed label "Zolltarifnr." in place of `ClassName`, thus a real class name was
   lost. Now the class name is the label, for example "Zolltarifnummer: 23456789123";
   only without a class name the label is "Zolltarifnr." (`LineItemsSection`).

### Open

1. **Comparison with Mustang.** When Mustang has ZUGFeRD 2.6, make the golden files with
   Mustang again (`WriteGoldenFile`) and compare them with the files of Pacioli. Mustang
   will probably give the unused elements as warnings (Pacioli: notices).
2. **Texts of the rule catalog.** A tax expert should read the new texts (BR-IG/BR-IP,
   BR-FXEXT-27, BR-FXEXT-CO-32). `CII-SR-465`, `CII-SR-466` and `PEPPOL-EN16931-R008`
   stay in the catalog, because the CEN Schematron and other profiles still use them.
3. **Not tested in the GUI.** The notices for unused elements can be many (up to some
   dozens per invoice). Check that the validation view stays clear with "Hinweise
   zeigen".
4. **Release notes.** Not written. The released version is not visible in git.

## Layout of the position text

The description column of the line table showed all data of a position in one plain
text of 10 pt: the name, the numbers, the references and the address had the same weight,
and some data was repeated.

### Done

1. **Hierarchy.** `DescriptionCell` (in `ItemCell.cs`): the name of the article in bold,
   the description in normal text, the other data in 8.5 pt dark gray.
2. **No repetition.** The line "Unit" is removed (the column "Amount" shows the unit).
   The tax line is shown only if it holds more than the tax column (amount, basis,
   exemption reason, date, amount including VAT, or another rate or category).
3. **Shorter lines.** The name of an identifier scheme is short ("GTIN: 0000876543212"
   in place of "GTIN - Global Trade Item Number" on two lines). The classification has a
   colon ("UNSPSC: 98765432109"). The delivery address is one line. References and
   allowances have no double spaces (`CoreText.AppendReference`, `AppendAllowanceCharge`;
   also used in the header of the document).
4. **Order.** Numbers of the article, data of the article, dates, references and account,
   delivery address, notes, allowances, charges, taxes and prices.
5. **Column widths.** 7, 38, 8, 9, 9, 9, 8 and 12 % (before: automatic widths). The
   description holds a metering point ID of 33 digits without a break (X11). The headers
   of the price columns break into two or three lines.
6. **Position on one page.** `DescriptionCell` keeps its row together: a position moves to
   the next page and is not divided, if it is not longer than a page (X05_06).

7. **Title only once.** `HeaderSection` showed the title of the XML (`ExchangedDocument/Name`,
   for example "RECHNUNG") and below it the type of the document in the selected
   language ("Invoice"). Now a title that only repeats the type is left out: "RECHNUNG",
   "INVOICE", "FACTURE", or the German or English name of the type code (case and signs
   do not count). The type is the heading (14 pt bold). A title with more content, for
   example "KOSTENRECHNUNG" or "Nebenkostenabrechnung", stands below it as a smaller line
   (10 pt). Without a known type code, the title is the heading. The visibility test of
   `Pacioli.CLI.Test` excludes these titles (`XmlValueExclusions`, NotRendered). Renderer
   and test use the same rule (`Pacioli.Pdf.Invoice.DocumentTitle`).

### Open

1. **Sub-positions.** A sub-position (BT-X-304, parent line) is not indented, because the
   model does not hold the parent line. Add `ParentLineId` to the model to indent them.
2. **Resource `unitQuantity`.** Not used any more by the PDF; examine if other code uses it.
3. **Other tables.** The tables of the tax sums and of the allowances and charges have
   other font sizes and paddings than the line table.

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

## Recent files ("Zuletzt geöffnet")

The menu "Datei" and the start screen show the files that the user opened last.

### Done

1. **Storage.** New table `RecentFiles (User TEXT, Position INTEGER, Path TEXT)` in
   `pacioli.db`, made with `CREATE TABLE IF NOT EXISTS` at each read and save. A database
   of an earlier version gets the table, and `UserPreferences` stays as it is. The table
   is separate, thus `RepairAnOldTable` cannot drop the list.
2. **Rules.** `RecentFiles` keeps at most 10 full paths, the newest first, with no
   duplicates (no difference between upper and lower case). A save that fails keeps the
   list in memory and does not stop the program (`ConfigDb.TrySaveRecentFiles`).
3. **Two windows.** Each change reads the database first, and the menu and the start
   screen read it again when they open. Thus two windows of Pacioli do not delete the
   files of each other.
4. **Menu.** `Controls/RecentFilesMenu` puts the submenu below "Öffnen" at run time
   (`MainForm.Designer.cs` is not changed).
5. **Start screen.** `LogoPanel` paints the list below the logo and finds the entry below
   the mouse. Child controls would take the drag and drop away from the panel.
6. **Missing file.** A click on a file that is not there any more shows a message and
   removes the file from the list. `AddFile` does not run.

### Open

1. **Record of a file.** `AddFile` does not call `recentFiles.Add(fullPath)` yet. It must
   come after a successful load (after `await load`, after the check of `page.IsDisposed`).
2. **Not tested in the GUI.** Nobody ran the menu and the start screen. Check the layout
   with 10 long paths, a small window, 150 % and 200 % scaling, the dark and the high
   contrast theme, and the tool tips of the submenu entries.
3. **Keyboard on the start screen.** The entries of the start screen are painted, thus
   the user cannot select them with the Tab key. The menu (Alt, Datei, Zuletzt geöffnet,
   1 to 0) is the way for the keyboard. A screen reader does not see the entries.
4. **Network drives.** `File.Exists` can wait for some seconds for a drive that is not
   connected. The check runs on the UI thread.
5. **Removed file in a closed list.** A file that the user deleted stays in the list
   until the user clicks it. The list does not check the files when it opens, because
   that is slow on network drives.

## Keyboard shortcuts and search in the XML view

The main window had only Ctrl+W. Now it has Ctrl+O, Ctrl+S, F5 and Ctrl+F.

### Done

1. **Keys.** `MainForm.ProcessCmdKey` handles all keys. Ctrl+O opens files, Ctrl+S saves
   the PDF, F5 validates the document again, Ctrl+F opens the search in the XML view.
   Without an open document, Ctrl+S, F5 and Ctrl+F do nothing. F5 does nothing while a
   validation runs or the document loads (`RecordPanel.IsValidating`, `IsLoading`).
2. **No double action.** The menu items "Öffnen" and "PDF speichern…" show the key only
   as text (`ShortcutKeyDisplayString` from `Resources.shortcutOpen`/`shortcutSave`:
   "Strg+O" in German, "Ctrl+O" in English). They have no `ShortcutKeys`, thus only
   `ProcessCmdKey` starts the action.
3. **Keys from the browser.** The actions run after the key event (`BeginInvoke`), as for
   Ctrl+W, because a key from the PDF view comes in an event of WebView2.
4. **Search in the XML view.** The XML view is a tree view, thus the search looks at the
   text of each node. Ctrl+F opens the XML view and a search bar in its bottom row
   (`Controls/XmlViewPanel.Search.cs`). The search starts while the user types. Enter
   and ▼ go to the next match, Shift+Enter and ▲ to the previous match, Esc and × close
   the bar. The bar shows "3 von 12", or "Kein Treffer" and a red text box.
5. **Location of a finding.** `ValidationPanel.LocationRequested` (`EventHandler<string>`,
   the XPath) comes from a double-click or Enter on a finding. `RecordPanel` opens the XML
   view and selects the node. `Pacioli.Validation.FindingLocation` reads the location step
   by step, because the XPath of .NET (1.0) cannot read `*:name` or `Q{ns}name`. It knows
   `*:name[namespace-uri()='…'][n]`, `Q{ns}name[n]`, `prefix:name[n]`,
   `*[local-name()='…' and namespace-uri()='…']`, `@attribute`, `text()` and `/`. Tests:
   `FindingLocationTests` with locations from the validator reports of the samples. The
   tree has the same structure as the parsed document, thus the child numbers of the node
   lead to the tree node; the root tree node keeps the document (`DocumentTreeNode`).

### Open

1. **Not tested in the GUI.** Nobody pressed the keys in the application, also not with
   the focus in the PDF view. The code expects that WebView2 gives Ctrl+O, Ctrl+S, F5 and
   Ctrl+F to `ProcessCmdKey` as it does for Ctrl+W. Check also the layout of the search
   bar at 150 % and 200 % scaling, and that the selected node stays blue while the focus
   is in the search box (`HideSelection = false` with the owner-drawn tree).
2. **Ctrl+F and F5 in the PDF view.** The keys of the main window take the place of the
   keys of the browser: Ctrl+F in the PDF view opens the XML search, not the search of the
   PDF viewer, and F5 does not reload the PDF. If users want the search in the PDF, let
   the key go to the browser when the focus is in a `DocViewPanel`.
3. **Nodes without text.** An element without text content shows only its name in the
   tree, thus the search does not find its attributes. A leaf element hides its child
   elements in mixed content; a location below such a leaf selects the leaf.
4. **Location without XML node.** XSD errors, PDF findings and arithmetic findings have
   no location. A double-click on them gives a sound and a hint at the mouse.
5. **Menu texts.** The English menu text is "Save PDF..." with three dots; the German one
   is now "PDF speichern…".

## Explanations, grouping and search of the findings

The validation view shows rule IDs such as "BR-DE-15" or "BR-CO-10". Most users are
accountants, thus each finding now has a plain explanation, the findings are grouped by
the part of the invoice, and a search box filters the list.

### Done

1. **Rule catalog.** `src/Pacioli.Validation/Rules/RuleCatalog.json` (embedded resource)
   holds the explanations: rule ID, German text, optional English text, optional part of
   the invoice, optional link. `RuleCatalog` reads it. Each text is based on the assertion
   text of the rule in the bundled stylesheets (`Resources/xslt`: EN 16931 1.3.17,
   XRechnung 1.2 to 3.0, Factur-X). All 299 IDs of the catalog occur in these stylesheets.
2. **Coverage.** 299 rules with an own text: BR-01 to BR-65 (all 58 that the
   stylesheets contain), BR-CO-03 to BR-CO-26 (24), BR-DEC (21), BR-CL (23), the VAT
   categories BR-S, BR-Z, BR-E, BR-AE, BR-IC, BR-G, BR-O (76), BR-B (2), all BR-DE rules
   of XRechnung 1.2 to 3.0 (42, with BR-DE-13, BR-DE-18-a and BR-DE-29 of the older
   versions and the CVD rules), BR-TMP (7), BR-DEX (15), the 23 PEPPOL-EN16931 rules of the
   XRechnung stylesheets, and 8 CII-SR rules. The BR-DE, BR-TMP and German BR-DEX rules
   have an English text too, because their official message is German.
3. **Patterns.** Four message patterns give a text to the syntax rules CII-SR, CII-DT,
   UBL-SR, UBL-DT and UBL-CR whose message has the form "X should not be present",
   "X should exist maximum once", "X must exist exactly once" or "A UBL invoice should
   not include the X". The text contains X. This covers 1285 of 1346 syntax rules of the
   EN 16931 stylesheets. A message of another form gets no text.
4. **Links.** Each link was checked: EN 16931 rules go to
   `https://github.com/ConnectingEurope/eInvoicing-EN16931` (repository, no page for each
   rule), XRechnung rules to `https://xeinkauf.de/xrechnung/versionen-und-bundles/`
   (specification download of KoSIT, no page for each rule), PEPPOL rules to their own
   page `https://docs.peppol.eu/poacc/billing/3.0/rules/ubl-peppol/<ID>/` (checked for
   R008). The app opens only https links of the catalog, with the default browser.
5. **Part of the invoice.** `InvoiceAreaClassifier` (no UI, tests in
   `InvoiceAreaClassifierTests`) gives the part from the catalog, then from the first
   BT-n/BG-n in the message, then from the element names of the location, then from the
   BT-n/BG-n of the explanation, else "Sonstiges". The arithmetic check goes to
   "Beträge".
6. **UI.** `ValidationPanel` has new columns "Erklärung" and "Bereich", a check box
   "Nach Bereich gruppieren" (on at the start; ListView groups with the count in the
   header), a search box (filters while the user types, rule ID, message, explanation and
   part, no difference between upper and lower case, "x von y", Esc clears), and a box
   below the list with the full text of the selected finding and the link "Regeltext".
   The context menu has "Regeltext öffnen". The summary and the tab state still count all
   findings. `ValidationTextReport` writes the explanation, the part and the link.

### Open

1. **Not tested in the GUI.** Nobody ran the view. Check the layout of the six columns,
   the groups, the search row and the detail box at 100 %, 150 % and 200 % scaling and in
   a small window, and that Esc in the search box does not close something else.
2. **No text for these rules.** BR-IG-* and BR-IP-* have texts since ZUGFeRD 2.6 (message
   patterns, see the section ZUGFeRD 2.6, finding 3). Without a text: the BR-FXEXT-* rules
   other than BR-FXEXT-13, -14, -27, -CO-32, -IG-01 and -IP-01, and
   FX-SCH-A-* rules of Factur-X (the FX-SCH-A messages are generic, for example "Value of
   '@schemeID' is not allowed."), the rules BR-FR-* of the French CTC stylesheets, and 61
   syntax rules with a special message (for example UBL-CR-002, CII-SR-470).
3. **Rules that do not exist.** BR-34, BR-35, BR-39, BR-40, BR-58 to BR-60 and BR-66 are
   not in the bundled stylesheets, thus the catalog has no entry for them.
4. **Texts of the official messages with errors.** BR-51 names BT-97 for the card number
   (it is BT-87); the catalog gives the part "Zahlung" explicitly. BR-50 names BG-16 in
   one stylesheet and BG-17 in the other.
5. **Review of the texts.** A tax expert should read the German texts of the VAT
   categories (BR-AE-10, BR-IC-10, BR-G-10, BR-O-10: "Hinweis auf den Grund"), BR-DE-17
   (names of the invoice types 381 and 389) and BR-DE-21.
6. **Update of the rules.** After an update of the stylesheets (see `SOURCES.md`), run
   the extraction again and compare: a rule with a new meaning needs a new text. The
   catalog was made with a script that read the `svrl:text` of each `failed-assert`; the
   script is not in the repository.
7. **French user interface.** A language without own resources shows the German texts,
   thus also the German explanations.

## Resizable views of a document

The views of a document (rendered document, original PDF, XML, validation) had fixed
percent widths. Now the user drags the border between two views, and the program keeps
the widths.

### Done

1. **Layout.** `Controls/ViewSplitPanel` takes the place of the four view columns of
   `F_TablePanel` (`RecordPanel.InitializeViewArea` removes the columns of the original PDF
   and the XML; the designer file is not changed). The panel has one host panel per view
   and a 6 px splitter (scaled with the DPI) between each two visible views. It does its
   own layout and not nested `SplitContainer`s, because a `SplitContainer` keeps pixels and
   a hidden view in the middle of nested containers needs much code. The views never
   change their parent, which is important for WebView2.
2. **Hidden views.** A view that is not visible (no original PDF, XML off, validation off)
   has a hidden host and no splitter. The visible views divide the width in the ratio of
   their shares. Each view keeps its share also while it is hidden, thus it gets its width
   back, and the other views keep their ratio.
3. **Minimum width.** 150 px at 100 % (`LogicalToDeviceUnits`). A view below the minimum
   gets the minimum, and the other views divide the rest. If the area is too narrow for
   all minimums, the views get the same width. A drag stops at the minimum of the two
   views. Rules: `ViewWidthLayout` (in `Pacioli.Config.Persistence`, without Windows Forms,
   thus the tests can examine them).
4. **Shares.** `ViewWidths` keeps one share per view (`DocumentView`: Rendered, Original,
   Xml, Validation), with a sum of 1. Defaults: 0.25 each, which gives the old behaviour
   (equal widths). The views follow the mouse during the drag; the shares go to
   `ViewWidths.Set` only at the end of the drag (mouse up or loss of the mouse capture).
   `MainForm` has one `ViewWidths`; each `RecordPanel` gets it with `UseViewWidths` and
   follows `Changed`, thus a drag applies to all open tabs and to new tabs. The panel
   stops to follow the event in its `Disposed` handler.
5. **Storage.** New table `ViewWidths (User TEXT, View TEXT, Share REAL)` in `pacioli.db`,
   one row per user and view, made with `CREATE TABLE IF NOT EXISTS`, as `RecentFiles`.
   `UserPreferences` and `RepairAnOldTable` are not changed. A read error gives the
   defaults; a save error keeps the shares in memory (`LastSaveFailed`). Not valid: a
   missing, unknown or double view name (also a number in the place of the name), a value
   that is not a finite number larger than 0, and a sum that differs from 1 by more than
   0.01. Each of these gives the defaults.
6. **Reset.** The context menu of each splitter has "Standardbreiten" ("Default widths").
   It removes the rows of the user, thus all tabs get the defaults.
7. **Kept.** The loading label goes into the host of the rendered document; the PDF views
   go into their hosts only after the load (the `Disposed` handler still checks
   `Parent == null`). The validation host forwards `ControlAdded` to
   `TablePanel_ControlAdded`, thus `LocationRequested` stays connected. The new panel, its
   hosts and its splitters forward a drop of files to `RecordPanel.OnDragEnter` and
   `OnDragDrop`, as the loading label does.
8. **Tests.** `ViewWidthsTests` (39 tests): read and write, other user, old database
   without the table, repair of an old `UserPreferences` table, database that does not
   open, validation of the shares and the rows, layout and drag rules.
9. **Exception at the open of a document (corrected).** The constructor of
   `ViewSplitPanel` adds the hosts with `Controls.Add`, and each add started a layout.
   That layout used the splitters before the constructor made them, and gave a
   `NullReferenceException` in `ArrangeViews` at each new document. Now the constructor
   suspends the layout, and `ArrangeViews` does nothing before the constructor ends.
   A small test program made the panel and a `RecordPanel` outside the application:
   before the correction it gave the exception, after it the four views and three
   splitters fill the width.

### Open

1. **Not tested in the GUI.** Nobody ran the application. Check: drag of each splitter
   with 2, 3 and 4 views; hide and show the XML and the validation after a drag; the
   minimum in a small window; 150 % and 200 % scaling; a change on one tab and then a look
   at an other tab; the context menu; drop of a file on a splitter and during the load;
   the grip dots of the splitter in the dark and the high contrast theme.
2. **Live resize of WebView2.** The PDF views change their size at each move of the
   mouse. If that is slow or flickers, show only a line during the drag and apply the
   width at the end.
3. **Attachments column.** The view area and the attachments now have the fixed ratio
   60 : 10. Before, the attachments got 1/7 of the width with one or two views and less
   with three or four views.
4. **No keyboard.** The splitters cannot get the focus, thus the user cannot move them
   with the keyboard, and a screen reader does not see them.
5. **Two windows.** Each window reads the shares at its start. The last drag of either
   window wins in the database; the other window does not see the change until it starts
   again.
6. **Minimum of the content.** 150 px is the minimum of each view. The columns of the
   validation list and the title bar of a PDF view can need more; then they cut or scroll.
7. **Drop on the XML and the validation view.** These views do not take a drop of files.
   That was also so before; the new hosts do not change it.
8. **Resources.Designer.cs.** During the work, Visual Studio wrote the file again from the
   resx files (sorted, LF line endings, 619 changed lines). The change was set back to the
   old file with one new property (`Standardbreiten`), CRLF and BOM. If Visual Studio
   writes the file again, the result is the same API in an other order.

## UX review of the Windows app

Status of 2026-11-29. See `doc/UX-Review.md`: the open UX issues of the app on the
screen and in the code, and how to examine the app with screenshots.

## Conversion of the Windows app to WinUI 3 (assessment)

Status of 2026-12-17. Assessment only. Nothing is changed.

### Result

A conversion is possible. It is a new UI, not a conversion of the code: no tool
changes Windows Forms code and designer files into XAML. Only the project
`Pacioli.WindowsApp` changes (approximately 7,300 lines, with the designer files).
The libraries have no UI and stay as they are: `En16931`, `Pacioli.Pdf`,
`Pacioli.Validation`, `Pacioli.Preview`, `Pacioli.Language`,
`Pacioli.Config.Persistence`, `Pacioli.Updater`.

### Easy parts

- WebView2: WinUI 3 has its own WebView2 control.
- Tabs: `TabView` has close buttons. `TabCloseIcon.cs` is then not necessary.
- Rounded corners, Fluent style, dark mode: WinUI 3 has them. `RoundedCorners.cs`
  is then not necessary.
- Start screen (`LogoPanel.cs`): XAML layout and `SvgImageSource` replace the paint code.
- Tooltips, context menus, `Invoke`/`BeginInvoke`: `ToolTipService`, `MenuFlyout`,
  `DispatcherQueue`.

### Difficult parts

1. **List of findings** (`ValidationPanel.cs`). The list uses `ListView` with
   columns, groups and grid lines. WinUI 3 has no such control. Use a `ListView`
   with a template, or the DataGrid of the Community Toolkit 7.x. That DataGrid
   gets no new development.
2. **XML tree** (`XmlViewPanel*.cs`). The tree draws its nodes itself and
   measures the width of the text. In WinUI 3, a `TreeView` with templates
   replaces this. Make sure that the speed is satisfactory for large XML files.
3. **Splitters of the views** (`ViewSplitPanel.cs`). WinUI 3 has no splitter.
   Use the `GridSplitter` of the Community Toolkit, or a control of your own.
4. **Message boxes** (16 calls). `ContentDialog` replaces `MessageBox`. It is
   asynchronous, thus the flow changes, for example the decisions of the user in
   the check of attachments (`DefenderScanner.cs`, `AttachmentStore.cs`).
5. **Dialogs** (`AppSettingsForm`, `RatingForm`, file dialogs). Forms become
   `ContentDialog` or windows. File pickers in an unpackaged app need the window
   handle.
6. **Drag and drop** (62 places in 6 files). The API is different and asynchronous.
   The drop on the WebView2 needs a test.
7. **Texts of the forms** (`*.de.resx`, `*.en.resx`). Change them to `.resw` with
   `x:Uid`, or bind them to `Pacioli.Language`.

### Installation and update

- The app can stay unpackaged and self-contained
  (`WindowsAppSDKSelfContained`). Then `paciolisetup.exe` and the updater stay as
  they are. The installation becomes larger.
- WinUI 3 needs Windows 10 version 1809 or later.
- MSIX is possible, but it changes the update model. It is not necessary.

### Risks and effort

- Visual Studio has no visual designer for WinUI 3. The work is in XAML only.
- The app has no automatic UI tests. A manual test of all functions is necessary.
- Estimate: 4 to 8 weeks for one developer who knows WinUI 3.

### Alternatives

- **WPF with the Fluent theme (.NET 9 and later).** It has a mature `DataGrid`,
  `GridSplitter`, `TreeView` and WebView2. Less risk than WinUI 3, and also a
  Fluent look. It is also a new UI.
- **Keep Windows Forms and improve the look step by step.** This costs the least.
  Examples: rounded corners, flat buttons, more space. Dark mode in Windows Forms
  is experimental.

## Appearance: light, dark, blue, and the setting of Windows

Status of 2026-12-17. Done. The user selects the appearance in the settings
("Darstellung"). The value goes into the column `Theme` of `UserPreferences`. The
default is "Light", thus the program looks as before after an update.

### Findings

- Windows Forms (.NET 10) sets the color mode only at the start
  (`Application.SetColorMode` in `Program.Main`). Thus a new appearance needs a
  restart. The settings ask the user, and `Application.Restart` starts the program
  again. The open documents close.
- "Same as Windows" reads the setting of Windows at the start. A change in Windows
  while the program runs applies at the next start.
- The fixed colors are now in `Util/Theme.cs` (`ThemePalette`). The light palette has
  the colors of before.
- The dark mode of Windows Forms leaves some parts light. The program corrects them:
  - The tab control paints the free part of the header row and the frame light.
    `TabCloseIcon.FramePainter` paints over them.
  - A text box with a 3D border gets a light frame. In the dark mode it gets a
    single line.
  - The list view paints the names of the groups dark blue, and no visual style
    changes that. `Util/DarkGroupHeaders.cs` paints them itself. It uses the
    internal property `ListViewGroup.ID`. If a later version of Windows Forms
    removes it, the names are dark blue again, but nothing fails.
- The blue appearance is a light appearance with blue colors, a blue menu
  (`ToolStripProfessionalRenderer`) and a blue title bar (Windows 11 only).
- The PDF viewer (WebView2) follows the dark mode with its bar and its background.
  The pages stay white.

### Open

1. The thin lines of the logo on the start screen are black. On the dark background
   they are almost invisible. A light version of the logo would help.
2. The title bar in the dark mode shows the accent color of Windows if the user
   selected "Show accent color on title bars". This is the behavior of Windows.
3. The message boxes (`MessageBox.Show`) use the style of Windows, not the
   appearance of the program.
