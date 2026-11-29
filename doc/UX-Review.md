# UX review of the Windows app

Status of 2026-11-29. Review of commit `911b73e` (version 1.39.0), updated for
the commits `7a16f8f` and `392d28f`.

This file is a hint for later work sessions. It lists the user experience (UX)
issues that the review found, and tells how to examine the app on the screen.

## Method

The review used two sources:

1. **App on the screen.** The Debug build ran with three samples. Screenshots
   showed the start screen, the documents, the XML view and the validation view.
   The UI language was English.
2. **Code review.** An agent read the changes `a1f4acb..911b73e` in
   `src/Pacioli.WindowsApp`. It did not run the app. The text marks each of its
   findings as "confirmed" (from the code) or "suspected".

Samples of the run:

- `FeRD Spezifikation\Version-2.5.2\Beispiele\3. EN16931\E03_AbweichenderZahlungsempf\E03_01_AbweichenderZahlungsempf_fx.pdf`
- `corpus\XML-Rechnung\CII\XRECHNUNG_Einfach.cii.xml`
- `corpus\ZUGFeRDv2\fail\FNFE-factur-x-examples\Avoir_FR_type380_BASIC.pdf`

All three are below `E:\_wrk\Projekte\E-Rechnungsdruck_AS400_PDF`.

## How to examine the app on the screen

1. Build: `dotnet build src/Pacioli.WindowsApp/Pacioli.WindowsApp.csproj -c Debug`.
2. Start `src/Pacioli.WindowsApp/bin/Debug/net10.0-windows7.0/Pacioli.exe` with
   the full paths of the files as arguments. Keep the process ID.
3. The installed version (`C:\Program Files (x86)\Pacioli\Pacioli.exe`) can also
   run. Do not stop it. Use only the process ID of the Debug build.
4. Make a screenshot with PowerShell: call `SetProcessDPIAware`, get the window
   rectangle with `GetWindowRect`, and copy it with `Graphics.CopyFromScreen`.
   The screen has a high DPI (approximately 3850 × 2100 px), thus make the image
   smaller before you read it.
5. Click buttons with UI Automation (`InvokePattern`), found by their name, for
   example "XML" or "Invalid, 15 errors".
6. UI Automation does not find the tabs. To select a tab, click its position
   with `SetCursorPos` and `mouse_event`.
7. The run writes to `pacioli.db` of the user: the opened files go into the list
   of recent files. A drag of a splitter changes the stored view widths. Tell
   the user about this.

## Done since the review

- Red solid circle for an invalid tab, in place of the black cross (`392d28f`).
- Button "Open file…" on the start screen (`392d28f`).
- Name of the profile (for example "Factur-X BASIC") in place of the URN (`392d28f`).
- Splitter between the list of findings and the explanation box (`7a16f8f`).
- `AddFile` records the recent files. Issues.md, "Recent files", Open 1.
- The English menu text is "Save PDF…". Issues.md, "Keyboard shortcuts", Open 5.

## Open: found on the screen

1. **Valid invoice data shows as "Invalid".** The FeRD sample `E03_01_…_fx.pdf`
   shows "Invalid, 8 errors" in red. All 8 errors are about the XMP metadata of
   the PDF. The XML has no error. Recommendation: show two results, for example
   "Invoice data: valid · PDF file: 8 errors". Put the PDF findings in an area
   "PDF file" and not in "Other". Compare the result with Mustang.
2. **Empty column "Explanation" in the English UI.** `RuleCatalog.json` has only
   German texts (`"de"`). Hide the column, or show the German text.
3. **Column "Message" is too narrow.** The list has 7 columns. "Message" shows
   only "[CII-DT-031] - curren…". The column "Part" is cut at the right edge, and
   a horizontal scroll bar appears.
4. **Repeated findings.** The rule CII-DT-031 is in the list 13 times. Show one
   line, for example "CII-DT-031 (13×)", that the user can expand.
5. **Text over other lines in the XML view.** A note with line breaks
   (`ram:IncludedNote`) paints into the lines below it. Show the first line and
   "…", or clip the text to the bounds of the node.
6. **Column of the attachments uses too much space.** "No attachments" and
   "Drag & Drop Here" use approximately 15 % of the width on each tab. The full
   window accepts a drop. Recommendation: a button with the number of
   attachments. With the XML and the validation view open, the PDF pages are cut
   at the right edge.
7. **Plural.** "Valid, 1 warnings" and "Invalid, 1 errors". Use one text for 1
   and one text for more than 1 (`validationValidWithWarnings`,
   `validationInvalid` in `Resources*.resx`).
8. **Selected XML node at the bottom edge.** After a double-click on a finding,
   the node is the last visible line. Put it in the middle of the view. The
   explanation box shows the raw XPath, which is hard to read.
9. **Other items:**
   - The window title "E-Invoice to PDF" does not tell about the validation and
     does not show the active document.
   - The feedback bar is always visible.
   - UI Automation does not find the tabs. A screen reader possibly does not
     find them too (suspected).

## Open: found in the code

1. **The save of the PDF can stop the app.** `File.WriteAllBytes` and
   `Process.Start` have no try/catch (`MainForm.cs`, `speichernToolStripMenuItem_Click`).
   `Program.cs` has no handler for unhandled exceptions. If a viewer holds the
   target PDF, the user sees the .NET error dialog. Confirmed.
2. **A failed validation is not visible.** If the validation view is closed,
   `SetFailed` writes only into the hidden panel. The button goes back to grey,
   and the tab has no sign (`RecordPanel.cs`, `ShowValidationResult`). Confirmed.
3. **Two update paths with different behavior.** "Check for new version" loads
   the setup without progress and keeps the window open while the setup runs
   (`UpdateCheck.cs`, `ExecuteGoAsync`). The update box shows the progress and
   closes the window. Confirmed.
4. **The setting of the attachment folder does not work.** `AttachmentStore`
   always writes to the download folder. The setting only gives the start folder
   of "Save PDF", and each save changes it. Confirmed.
5. **A typed folder path is lost.** `AppSettingsForm.saveBtn_Click` saves
   `folderBrowserDialog1.SelectedPath` and not `attDestTb.Text`. The text box is
   not read-only. Confirmed.
6. **Change of the language.** After `SetCulture`, the menus and the open tabs
   keep the old language. New texts use the new language. No message tells the
   user to start the app again. Confirmed.
7. **"About Pacioli" waits for the server** for up to 20 s, without a wait
   cursor. Each click starts one more request. Confirmed.
8. **"No findings." with hidden notices.** If all findings are notices and the
   notices are hidden, the list shows "No findings." Show "N notices hidden".
   Confirmed.
9. **Clipboard.** `Clipboard.SetText` has no try/catch. "Copy report" gives no
   feedback. Suspected.
10. **Ctrl+S during the load** shows "No document loaded". Show "The document
    loads". Confirmed.
11. **Ctrl+F in the validation view** opens the search of the XML view, not the
    search of the findings. Confirmed.
12. **High DPI and dark mode.** The validation button has a fixed
    `MinimumSize(112, 46)`. The XML tree has fixed colors. Suspected.
13. **Texts.** "Drag && Drop Here" is English in the German UI
    (`RecordPanel.Designer.cs`). "<Keine Auswahl>" is German in the English UI
    (`DocViewPanel.Designer.cs`). The German settings show "Als PDFspeichern".
    Confirmed.
14. **Message boxes** have no caption, no icon and mostly no owner window
    (`MainForm.cs`, `AppSettingsForm.cs`). Confirmed.
15. **Temporary PDFs.** At the close of the window, the PDFs of the open tabs
    stay in `%TEMP%`. Only `CloseDocument` deletes them. Confirmed.
16. **Feedback without confirmation.** `RatingForm` ignores all errors
    (`catch {}`). The user does not know if the feedback arrived. Confirmed.
17. **Load without a time limit.** If WebView2 does not start, the tab shows
    "⌛" for all time, and the XML and validation buttons stay disabled. Suspected.
18. **Splitter grip.** The splitter panels do not set `ResizeRedraw`. Old grip
    dots can stay on the screen. Suspected.

## Recommended order

1. Save of the PDF (code 1): the app can stop.
2. Two results for invoice data and PDF file (screen 1): a valid invoice shows
   as invalid in red.
3. Column of the attachments (screen 6): it costs space on each tab.
4. Then the small corrections: plural (screen 7), texts (code 13), failed
   validation (code 2), "No findings." (code 8).
