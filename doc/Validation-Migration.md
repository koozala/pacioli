# Migration of the Mustang validator

This document tells how Pacioli got the validation of the Mustang project
(`E:\_wrk\code\foreign\mustangproject\validator`), and how the port works.

- Made on: 2026-11-20
- Branch: `feature/validation`
- Source: Mustang `2.26.1-SNAPSHOT`, commit `b04466af` (2026-11-06)
- State: **done**. The Windows app validates each document when it opens, and the
  command line has the option `-validate`. Of 422 sample files, 420 give the same
  findings as Mustang. The other 2 are known differences (see [Differences](#differences-to-mustang)).

## Contents

- [The decisions](#the-decisions)
- [What the Mustang validator does](#what-the-mustang-validator-does)
- [The XSLT engine](#the-xslt-engine)
- [The design in Pacioli](#the-design-in-pacioli)
- [The decision table of the XML part](#the-decision-table-of-the-xml-part)
- [The Windows app and the command line](#the-windows-app-and-the-command-line)
- [The tests](#the-tests)
- [Differences to Mustang](#differences-to-mustang)
- [Costs](#costs)
- [The files that changed](#the-files-that-changed)

## The decisions

| Question | Decision |
|---|---|
| Formats | All stylesheets of the Mustang validator: ZUGFeRD 1.0, ZUGFeRD 2.x / Factur-X, XRechnung 1.2 to 3.x, EN 16931 (CII and UBL), Order-X, French EXTENDED-CTC-FR. |
| PDF part | Only the checks of Mustang that do not need veraPDF. No external veraPDF. |
| When to validate | Automatically when a document opens. A setting switches it off; the button then validates on request. |
| XSLT engine | SaxonCS-HE 13.1.0 (see below). |

## What the Mustang validator does

The validator has 9 Java classes with approximately 2,050 lines. Most of the work is in
the stylesheets (24 MB XSLT and 2 MB XSD).

| Java class | Task | C# class in Pacioli |
|---|---|---|
| `ZUGFeRDValidator` | Reads the file, finds PDF or XML, calls the parts. | `InvoiceValidator` |
| `PDFValidator` | veraPDF, XMP metadata, producer signature, XSD of additional data, extracts the XML. | `Pdf/PdfInvoiceValidator` |
| `XMLValidator` | Syntax and profile, XSD, Schematron, arithmetic check. | `Xml/XmlInvoiceValidator`, `Xml/ArithmeticCheck` |
| `Validator.validateSchema` | XSD check. | `Xml/XsdValidator` |
| `ph-schematron` | Applies a compiled Schematron and gives the SVRL. | `Xml/SchematronRunner` |
| `ValidationContext` | Collects the findings, keeps the validity. | `FindingCollector`, `ValidationResult` |
| `ValidationResultItem` | One finding. | `ValidationFinding` |
| `ESeverity`, `EPart` | Enumerations. | `Severity`, `ValidationPart` |
| report XML | `<validation>` with `<pdf>`, `<xml>`, `<summary>`. | `Report/XmlReportWriter` |

The section codes (the attribute `type` of the report) are the same as in Mustang. See
`SectionCodes.cs`.

## The XSLT engine

All Schematron stylesheets of Mustang are XSLT 2.0. They use XPath 2.0 functions, for
example `matches()`, `tokenize()` and `xs:decimal()`. The class `XslCompiledTransform`
of .NET supports XSLT 1.0 only. Thus Pacioli needs an XSLT 2.0 processor.

| Option | Result |
|---|---|
| **SaxonCS-HE 13.1.0** (NuGet `SaxonCS-HE`) | **Used.** The open-source edition of Saxon for .NET, from Saxonica. MPL 2.0, compatible with the GPL 3 of Pacioli. Native .NET 10, no Java, 4.4 MB. Saxonica makes it from the same source code as SaxonJ-HE, which Mustang uses. |
| Saxon-HE 12 (Java) through IKVM | Not used. It works (Martin Honnen's `SaxonHE12s9apiExtensions`), but it needs the IKVM runtime (a Java VM for .NET), and it is larger. |
| SaxonCS (Enterprise Edition) | Not necessary. It needs a paid license. |
| Mustang as a Java process | Not used. Each computer would need a Java runtime. |

The first plan named IKVM, because the SaxonCS of that time was commercial only. Since
version 13, Saxonica also publishes SaxonCS-HE as open source.

Two details of the API:

- The compiled Schematron of XRechnung 3 reads the document in global variables. With
  the XSLT 3.0 API, `Xslt30Transformer.GlobalContextItem` must be the document.
- Saxon writes the warnings of a stylesheet to the console. `Processor.ErrorWriter` is
  `TextWriter.Null`, thus the command line does not show them.

Times on the development computer: the compilation of a stylesheet takes 0.4 s (XRechnung 3)
to 3 s (ZUGFeRD 1.0). The application of a compiled stylesheet takes milliseconds.
`SchematronRunner` compiles each stylesheet one time and keeps it.

## The design in Pacioli

```
src/Pacioli.Validation/                  net10.0, SaxonCS-HE, iText
    InvoiceValidator.cs                  the facade: Validate(path), Validate(bytes, name), Prepare()
    ValidationResult.cs                  result of the file, of the PDF part, of the XML part
    ValidationFinding.cs, Severity.cs, SectionCodes.cs, FindingCollector.cs
    ValidationResources.cs               the folder "Validation" beside the program
    Xml/XmlInvoiceValidator.cs           the decision table
    Xml/SchematronRunner.cs              Saxon, cache, SVRL
    Xml/XsdValidator.cs                  System.Xml.Schema
    Xml/ArithmeticCheck.cs               recalculation of the payable amount, sub-invoice lines
    Pdf/PdfInvoiceValidator.cs           XMP, PDF/A identification, attachments, signature
    Report/XmlReportWriter.cs            report in the form of Mustang
    Resources/xslt, Resources/schema     copy of Mustang; see Resources/SOURCES.md
src/Pacioli.Validation.Test/             NUnit, golden files of Mustang
```

The project does not use `En16931` or `Pacioli.Pdf`. It reads the XML and the PDF itself,
because the validation must also read a document that the parser does not accept (for
example ZUGFeRD 1.0 or Order-X).

The resources are files in the output folder (`Validation\xslt`, `Validation\schema`), and
not embedded resources. The Factur-X stylesheets open their code lists with `document()`,
and the XSD files include each other with relative paths.

## The decision table of the XML part

The port of `XMLValidator.validate()`. "Section" is the code in the report.

| Syntax | Profile (BT-24 contains) | XSD | Main stylesheet (section 4) | EN 16931 (section 24) | XRechnung (section 27) |
|---|---|---|---|---|---|
| CII | `minimum` | `ZF_260/MINIMUM` | `FACTUR-X_MINIMUM` | no | no |
| CII | `basicwl` | `ZF_260/BASIC-WL` | `FACTUR-X_BASIC-WL` | no | no |
| CII | `basic` | `ZF_260/BASIC` | `FACTUR-X_BASIC` | CII | as notice |
| CII | `urn:cen.eu:en16931:2017` exactly | `ZF_260/EN16931` | `FACTUR-X_EN16931` | CII | as notice |
| CII | `xrechnung` | `ZF_260/EN16931` | none | CII | as error |
| CII | `extended` | `ZF_260/EXTENDED` | `FACTUR-X_EXTENDED` | no | no |
| CII | `extended-ctc-fr` | `ZF_260/EXTENDED` | `EXTENDED-CTC-FR` (+ `BR-FR-Flux2` if seller and buyer are in FR) | no | no |
| UBL | any | `UBL_21` | `EN16931-UBL` (section 24) | — | no |
| UBL | `xrechnung` | `UBL_21` | `XR_<version>` UBL (section 27) | UBL | — |
| ZUGFeRD 1.0 (`CrossIndustryDocument`) | any | `ZF_10` | `ZUGFeRD_1p0` | no | no |
| Order-X | any | `OX_10/comfort` (section 99) | `OX_10` COMFORT | no | no |

Since 2026-12-09 the folders `ZF_260` hold the XSD and the rules of ZUGFeRD 2.6 =
Factur-X 1.10.0 from the specification of FeRD. Mustang had `ZF_250` (ZUGFeRD 2.5.2).
ZUGFeRD 2.6 reports each element and attribute that the profile does not use
(`successful-report`, flag `warning`, rule IDs `FX-SCH-R-...`). Pacioli gives these
findings as notices; `-no-notices` and "Show notices" hide them.

The XRechnung version of a CII document comes from the text (`:xrechnung_1.`,
`:xrechnung_2.0` … `:xrechnung_2.3`, else 3.x). The "as notice" mode makes each
XRechnung finding a notice: the user sees if the invoice is also a valid XRechnung.

Other rules: a profile ID matches if it is equal, or if it starts with the ID and `#`. A
UBL invoice in a PDF file is an error (section 17). If no rule of a stylesheet fires, the
result is an error (section 26). Severity from the SVRL: `warning` gives warning,
`information` gives notice, all other flags give error.

## The Windows app and the command line

**Windows app.**

- `RecordPanel` has a new button beside "XML". It shows the state: grey (not validated or
  running), green "Gültig", orange "Gültig, n Warnungen", red "Ungültig, n Fehler".
- A click opens a new column with `ValidationPanel`: a summary (state, counts, profile,
  PDF/A identification) and the list of findings. The notices are hidden at the start.
  Ctrl+C or the context menu copies the selected findings.
- The tab of the document gets a sign: ✔, ⚠ or ✖.
- The validation runs in the background (`Task.Run`); the window stays usable.
- At the start of the program, `InvoiceValidator.Prepare()` compiles the usual
  stylesheets in the background.
- The settings have a new line "E-Rechnung prüfen / Beim Öffnen automatisch prüfen"
  (`UserPreferences.ValidateOnOpen`, default on). `ConfigDb` adds the column to the table
  of an older version with `ALTER TABLE`, thus the settings of the user stay.

**Command line.**

```
pacioli-cmd.exe -in <file> -validate [-report <file>] [-no-notices]
```

Exit code: 0 = valid, 1 = invalid, 2 = the file cannot be read. `-report` writes the
report in the form of Mustang.

## The tests

`Pacioli.Validation.Test` compares the findings with golden files. A finding is
`severity|section|rule ID`; the test compares sets. See the README of the project.
The golden files came from Mustang. Since ZUGFeRD 2.6 (2026-12-09) they hold the
examined result of Pacioli, because Mustang does not have ZUGFeRD 2.6 yet.

| Samples | Count | Equal | Known difference to Mustang |
|---|---|---|---|
| Mustang test files (in the repository) | 52 | 51 | 1 |
| FeRD 2.5.2 examples (outside, optional) | 131 | 131 | 0 |
| FeRD 2.6 examples (outside, optional) | 140 | 140 | not compared |
| ZUGFeRD corpus (outside, optional) | 239 | 238 | 1 |

Also 21 unit tests of single rules, and 2 new tests of `ConfigDb`.

## Differences to Mustang

1. **No veraPDF.** Pacioli does not check the PDF/A conformance. It reads the PDF/A
   identification of the XMP metadata (`pdfaid:part`, `pdfaid:conformance`) and gives
   "Not a PDF/A-3" (section 23) if it is not 3A, 3B or 3U. veraPDF selects its profile from
   the same values. A file that is not conformant but has the identification "3B" is
   valid in Pacioli and invalid in Mustang. The UI and the command line say that the
   conformance is not checked.
2. **A damaged PDF file.** iText repairs a damaged cross-reference table, veraPDF does
   not (`corruptedV2PDF.pdf`).
3. **A wrong attachment name.** Mustang stops with "XML could not be extracted". Pacioli
   gives an error for the name (section 17, PDF part) and validates the XML of the
   attachment (`wrongFilename.pdf`).
4. **XSD errors.** Mustang reports the first XSD error, Pacioli up to 20.
5. **Arithmetic check.** Mustang calculates with its importer and calculator classes.
   Pacioli does the same calculation directly on the XML (`ArithmeticCheck`). The results
   are equal for all 422 samples. Special cases can differ, for example a percentage
   allowance without an amount.
6. **A document without a guideline ID.** Mustang ends with a NullPointerException in the
   XML part (section 22). Pacioli gives an exception with a clear text in the same
   section.
7. **Duplicate.** Mustang reports "Unsupported profile type" two times for ZUGFeRD 1.0.
   Pacioli reports it one time.
8. **ZUGFeRD 2.6.** Pacioli validates with the rules of ZUGFeRD 2.6. Mustang (2026-12)
   validates with the rules of ZUGFeRD 2.5.2. The elements that the profile does not use
   are notices in Pacioli, and warnings in a Mustang with ZUGFeRD 2.6.

## Costs

| Item | Value |
|---|---|
| Folder `Validation` (stylesheets, XSD) | 25 MB |
| SaxonCS-HE and its dependencies | up to 11 MB of DLLs |
| First validation of an XRechnung (CLI, cold) | 2.3 s, 107 MB |
| First validation of a ZUGFeRD 1.0 invoice (6 MB stylesheet) | 5.7 s, 364 MB |
| Next validation of the same profile | milliseconds |

The compiled stylesheets stay in memory until the program ends.

## The files that changed

| File | Change |
|---|---|
| `src/Pacioli.Validation/**` | new |
| `src/Pacioli.Validation.Test/**` | new |
| `src/Pacioli.sln` | 2 new projects |
| `src/Pacioli.CLI/Headless/Arguments.cs`, `Worker.cs`, `Program.cs`, `.csproj` | `-validate`, `-report`, `-no-notices`, exit code |
| `src/Pacioli.WindowsApp/Controls/ValidationPanel.cs` | new |
| `src/Pacioli.WindowsApp/Controls/RecordPanel.cs` | button, column, background validation |
| `src/Pacioli.WindowsApp/MainForm.cs` | automatic start, sign on the tab, Prepare |
| `src/Pacioli.WindowsApp/AppSettingsForm.cs` | the setting |
| `src/Pacioli.WindowsApp/Pacioli.WindowsApp.csproj` | reference |
| `src/Pacioli.Config.Persistence/*` | `ValidateOnOpen`, column migration |
| `src/Pacioli.Config.Persistence.Test/ConfigDbTests.cs` | 2 tests |
| `src/Pacioli.Language/Resources/*` | 30 texts, German and English |
| `README.md`, `README_en.md`, `ReleaseNotes.md`, `Issues.md` | documentation |
