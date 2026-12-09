# Pacioli

_For the English version, see [here](README_en.md)._

## Einsatz

Ein Windows-Tool zum Lesen, Prüfen und Konvertieren von elektronischen Rechnungen.

**Zum Download der neuesten Version: [www.epacioli.de](https://www.epacioli.de/).**

Die E-Rechnung ist im Wesentlichen eine XML-Datei, die sich nur schwer direkt lesen lässt. Mit Pacioli lassen sich aus diesen XML-Dateien lesbare PDF-Dateien erzeugen. Diese stellen **keinen Ersatz** für die XML-Dateien dar! 
Massgeblich für die Verarbeitung und Archivierung von Rechnungen ist die XML-Datei. Eine zugehörige PDF-Datei dient lediglich zur leichteren Überprüfung der Angaben in der XML-Datei.

Neben den "einfachen" XML-Dateien verarbeitet Pacioli auch die sogenannten ZUGFeRD-Dateien. Das sind PDFs, die die XML-Datei als Anhang mitbringen. Mit Pacioli lässt sich eine unabhängige PDF-Datei erstellen, so dass man die 
Angaben in der ZUGFeRD-PDF überprüfen kann.

Außerdem prüft Pacioli jede Rechnung beim Öffnen auf Gültigkeit: gegen das XML-Schema und die Regeln von EN 16931, ZUGFeRD/Factur-X und XRechnung. ZUGFeRD-Rechnungen prüft Pacioli nach **ZUGFeRD 2.6** (Factur-X 1.10.0). Gefundene Fehler und Warnungen werden mit einer verständlichen Erklärung angezeigt (siehe [Prüfung](#prüfung-validierung)).

Feedback, Ideen, Anfragen an [pacioli@silent-pulse.com](mailto:pacioli@silent-pulse.com).

## Benutzung

Die neueste Version von Pacioli kann hier heruntergeladen werden: [Aktuelle Pacioli-Version](https://www.epacioli.de/FileDownload/Download?filename=paciolisetup.exe). Pacioli ist kostenlos und kann frei verwendet werden.

Nach der Installation lässt sich das Programm über das Windows-Startmenü starten.

E-Rechnungen (XML oder ZUGFeRD-PDF) lassen sich über „Datei öffnen…“ oder per Drag & Drop öffnen. Jede Rechnung erhält einen eigenen Reiter. Die Dateien werden im Hintergrund geladen, das Programm bleibt also auch bei großen PDFs bedienbar. Eine bereits geöffnete Datei wird nicht doppelt geöffnet; Pacioli wechselt stattdessen zu ihrem Reiter.

Die zehn zuletzt geöffneten Dateien stehen im Menü „Datei“ unter „Zuletzt geöffnet“ und auf dem Startbildschirm.

<img src="https://github.com/koozala/pacioli/blob/main/doc/Pacioli_Screenshot_1.png" width="450">


## Werkzeug für die Kommandozeile

Ein separates Tool findet sich im Programmverzeichnis: `pacioli-cmd.exe`. Dieses lässt sich nutzen, um mehrere E-Rechnungen automatisch zu verarbeiten.

 
#### Beispiel: Lies eine XML-Datei ein und erzeuge ein PDF-Dokument dazu

`pacioli-cmd.exe -in erech.xml -pdfname erech.pdf`


#### Beispiel: XML-Anhang einer Zugferd-Datei extrahieren und abspeichern

Liest eine Zugferd-Datei mit dem Namen "zugferdfile.pdf" ein und speichert die darin integrierte XML-Datei unter dem Namen "erech.xml" in den Ordner "c:\tmp".

`pacioli-cmd.exe -in zugferdfile.pdf -output-folder c:\tmp -xmlname erech.xml`

#### Beispiel: E-Rechnung prüfen

Prüft die Datei gegen XSD und Schematron (EN 16931, ZUGFeRD/Factur-X, XRechnung) und schreibt einen Prüfbericht im Format des Mustang-Validators. Der Exit-Code ist 0 (gültig), 1 (ungültig) oder 2 (Datei nicht lesbar).

`pacioli-cmd.exe -in zugferdfile.pdf -validate -output-folder c:\tmp -report bericht.xml`

#### Alle Optionen anzeigen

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

## Prüfung (Validierung)

> **Hinweis:** Pacioli prüft nach **ZUGFeRD 2.6** (Factur-X 1.10.0). Die Schemata und Prüfregeln stammen aus der Spezifikation des FeRD; ZUGFeRD 2.6 gilt ab dem 4. Januar 2027. ZUGFeRD 2.6 ist abwärtskompatibel: eine gültige Rechnung nach ZUGFeRD 2.x bleibt gültig. Neu sind Hinweise zu Angaben, die das Profil der Rechnung nicht vorsieht (Option `-no-notices` bzw. „Hinweise zeigen“), sowie einige Warnungen, zum Beispiel BR-CO-25 (Fälligkeitsdatum oder Zahlungsbedingungen fehlen).

Pacioli prüft jede E-Rechnung beim Öffnen. Die Schaltfläche neben "XML" zeigt das Ergebnis (grün: gültig, orange: Warnungen, rot: ungültig) und öffnet die Liste der Meldungen. Die automatische Prüfung lässt sich in den Einstellungen abschalten; die Schaltfläche prüft dann auf Anforderung.

Zu jeder Meldung zeigt Pacioli eine kurze Erklärung der Prüfregel in verständlichem Deutsch und, wo eine offizielle Quelle existiert, einen Link zum Regeltext. Die Meldungen lassen sich nach Bereich der Rechnung gruppieren (Verkäufer, Käufer, Zahlung, Summen, Steuer, Positionen usw.) und über ein Suchfeld filtern. Ein Doppelklick auf eine Meldung markiert die betroffene Stelle in der XML-Ansicht.

Die Schaltfläche „Bericht kopieren“ kopiert das Ergebnis als gegliederten Text in die Zwischenablage, zum Beispiel für einen Texteditor oder eine E-Mail. Der Bericht enthält die Hinweise nur, wenn „Hinweise zeigen“ gewählt ist. Strg+C kopiert die gewählten Meldungen; ohne Auswahl kopiert Strg+C den ganzen Bericht.

Die Prüfung ist eine Portierung des Validators des [Mustang-Projekts](https://github.com/ZUGFeRD/mustangproject) und verwendet dessen Prüfregeln; die Regeln für ZUGFeRD/Factur-X kommen direkt aus der Spezifikation ZUGFeRD 2.6 des FeRD. Die PDF/A-Konformität selbst prüft Pacioli nicht (Mustang nutzt dafür veraPDF); geprüft werden die XMP-Metadaten und die PDF/A-Kennung. Details: [doc/Validation-Migration.md](doc/Validation-Migration.md).


## Plattform

Das Programm ist für Windows gedacht. Es basiert auf .NET 10; die Benutzeroberfläche ist mit Windows Forms umgesetzt.

## Abhängigkeiten

* Pacioli liest E-Rechnungen mit der eigenen Bibliothek `En16931` (Ordner `src/En16931`). Sie liest beide zulässigen XML-Syntaxen der EN 16931: UN/CEFACT CII (ZUGFeRD/Factur-X) und OASIS UBL 2.1.
* PDF-Dateien erzeugt Pacioli mit [iText](https://itextpdf.com/).
* Die Vorschau nutzt [PDFtoimage](https://github.com/sungaila/PDFtoImage).
* Die PDF-Dokumente zeigt Pacioli mit [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) an.
* Die Einstellungen und die Liste der zuletzt geöffneten Dateien speichert Pacioli mit [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/).
* Die Prüfung wendet die Schematron-Stylesheets des [Mustang-Projekts](https://github.com/ZUGFeRD/mustangproject) (Apache 2.0) und von ZUGFeRD 2.6 ([FeRD](https://www.ferd-net.de/)) mit [SaxonCS-HE](https://www.saxonica.com/) (MPL 2.0) an. Siehe `src/Pacioli.Validation/Resources/SOURCES.md`.

## Mehrsprachigkeit

Ziel ist es, viele Sprachen für die erzeugten Dokumente und eventuell auch für die Benutzeroberfläche zu unterstützen. Die Grundlage dafür ist vorhanden. Derzeit erzeugt Pacioli Dokumente auf Deutsch und Englisch.

