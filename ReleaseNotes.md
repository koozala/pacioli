# Pacioli RELEASE NOTES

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
