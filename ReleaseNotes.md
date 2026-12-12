# Pacioli RELEASE NOTES

## 1.42.0 (12.12.2026)
- Attachments: Microsoft Defender examines each attachment before the program opens it. If Defender finds a threat or cannot examine the file, the program asks you before it opens the file. If Defender removes the file, the program tells you
- Attachments: EN 16931 permits six file types only (PDF, PNG, JPEG, CSV, XLSX, ODS). For an attachment of a different type, or without a type, the program shows a warning and asks you before it opens the file. Such a file can be a program
- Attachments: if the file name has an ending that does not agree with a permitted type, the program adds the correct ending, for example "Rechnung.exe.pdf". Thus Windows opens the file as the type that the invoice gives
- The program always saves the attachment in the download folder, also if you do not open it

## 1.41.0 (10.12.2026)
- Validation according to ZUGFeRD 2.6 (Factur-X 1.10.0). The rules and XSD files of version 2.6 replace those of version 2.5. Elements that the profile does not use give notices
- EXTENDED profile: the program reads and shows more data, for example the applied price without price type, the old and new prices, the effective net price, the amounts including VAT, more than one preceding invoice per line, the payer, the role of a party and the reference of the invoice issuer
- Code lists of version 18, with the new list of price types
- The findings show explanations also for the rules BR-IG, BR-IP, the new EXTENDED rules and the notices for elements that are not used
- PDF: the article name is bold. Its details are in a smaller grey font below the name, in a fixed order and without repetitions
- PDF: the description column is wider, and each position stays on one page
- PDF: the heading shows the document type in the selected language. A specific document title shows as a smaller line below it. A title that only repeats the type does not show
- PDF: a line without tax does not show a single "%". The class name is the label of a customs tariff number
- XML view: a text with line breaks stays on one line. A grey mark shows each line break. Before, the text covered the nodes below it

## 1.40.0 (29.11.2026)
- The start screen has a button "Open file…"
- Tab of an invalid document: a red solid circle before the name, not a cross
- Validation: the summary shows the name of the profile, for example "Factur-X BASIC" or "XRechnung 3.0", not its URN. The copied report shows the name and the URN
- Validation: a splitter is between the list of findings and the explanation. Drag it to make the explanation higher

## 1.39.0 (29.11.2026)
- The program starts at once: the check for a new version runs in the background. If a new version is available, a small box in the top right corner shows it, with one button to start the update and one button to close the box
- Documents load in the background. The tab opens at once and shows "Loading …", and the window stays responsive, also when you drop many files at the same time
- A file that is open already does not open a second time: the program selects its tab
- The open dialog shows e-invoices (*.xml, *.pdf) by default
- Recent files: the menu "File" and the start screen show the last 10 files that you opened
- Keyboard shortcuts: Ctrl+O opens files, Ctrl+S saves the PDF, F5 validates again, Ctrl+F searches in the XML view
- Search in the XML view, with "next", "previous" and the number of matches
- A double-click on a finding selects its node in the XML view
- The findings show a short explanation of each rule in plain German (for example BR-DE-15), with a link to the rule text where an official source is available
- The findings can be grouped by the part of the invoice (seller, buyer, payment, amounts, tax, lines and others), and a search box filters them
- The widths of the views (PDF, original PDF, XML, validation) can be changed with splitters. The program keeps the widths. The context menu of a splitter resets them ("Default widths")
- The XML view scrolls horizontally to the end of long values
- Corrections: a file dropped on the original PDF view now opens; menu texts "PDF speichern…", "Save PDF…" and "Anwendung bewerten"

## 1.38.0 (20.11.2026)
- Validation of electronic invoices, a port of the Mustang validator: XSD, Schematron of EN 16931, ZUGFeRD/Factur-X (1.0, 2.x), XRechnung (1.2 to 3.x), Order-X and the French EXTENDED-CTC-FR, XMP metadata of the PDF, arithmetic check
- Each document is validated when it opens; the button beside "XML" shows the result and opens the list of findings. The automatic validation can be switched off in the settings
- Command line: new options `-validate`, `-report <file>` and `-no-notices`
- The validation result can be copied to the clipboard as a structured text report (button "Copy report")

## 14.08.2026
- New XML styling for better readability

## 09.08.2026
- New column layout for improved aesthetics
- Single tabs can now be closed
- More data points from the XML file are now visualized
- Type codes are shown in plain text
- Logo is shown at startup
- Attachments can now be displayed with a mouseclick
- Coding has now largely switched from manual to AI (Claude Code)

## Open issues

- The layout of the rendered PDFs needs improvement (not clearly structured)
- The UI is still sketchy and should be more "serious"
- The validation does not check the PDF/A conformance itself (Mustang uses veraPDF for this)
