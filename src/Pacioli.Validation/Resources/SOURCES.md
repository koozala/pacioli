# Sources of the validation rules

The folders `xslt` and `schema` are copies of the folders
`validator/src/main/resources/xslt` and `validator/src/main/resources/schema` of the
[Mustang project](https://github.com/ZUGFeRD/mustangproject). Only the rules of
ZUGFeRD 2.x / Factur-X (`ZF_260`) come directly from the specification of FeRD.

- Mustang version: 2.26.1-SNAPSHOT
- Mustang commit: `b04466afd9035b2925d33b286954b270109a01d9` (2026-11-06)
- Copied on: 2026-11-20

## ZUGFeRD 2.6 (`ZF_260`)

The folders `xslt/ZF_260` and `schema/ZF_260` come from the specification
ZUGFeRD 2.6 = Factur-X 1.10.0 of FeRD (release 2026-12-08, valid from 2027-01-04),
folder `Schema`. They replace the folders `ZF_250` of Mustang (ZUGFeRD 2.5.2). On
2026-12-09 Mustang did not have ZUGFeRD 2.6.

- Copied on: 2026-12-09
- `xslt/ZF_260/FACTUR-X_<profile>.xslt` and `..._codedb.xml`: from
  `<n>_Factur-X_1.10.0_<profile>/_XSLT_<profile>`. The file name of BASIC WL is
  `FACTUR-X_BASIC-WL.xslt`, as in the specification.
- `schema/ZF_260/<profile>/FACTUR-X_<profile>*.xsd`: from
  `<n>_Factur-X_1.10.0_<profile>/Factur-X_1.10.0_<profile>*.xsd`. The files have the
  names of Mustang (`FACTUR-X_` instead of `Factur-X_1.10.0_`); the `schemaLocation`
  attributes have the new names.
- The XSD files are the CII D25A-1 subsets of the profiles. All examples of
  ZUGFeRD 2.5.2 are valid against them.

ZUGFeRD 2.6 reports each element and attribute that the profile does not use
(`successful-report` with the flag `warning`, rule IDs `FX-SCH-R-...`). Pacioli gives
these findings as notices (see `Xml/XmlInvoiceValidator.cs`).

The build copies both folders to the folder `Validation` beside the program
(see `Pacioli.Validation.csproj`). Do not put them into the assembly: the Factur-X
stylesheets open their code lists (`*_codedb.xml`) with `document()`, and the XSD files
include each other with relative paths.

## Content

| Folder | Rules | Origin | License |
|---|---|---|---|
| `xslt/en16931schematron` | CEN EN 16931, CII and UBL, version 1.3.17 (2026-10-09) | [ConnectingEurope/eInvoicing-EN16931](https://github.com/ConnectingEurope/eInvoicing-EN16931) | EUPL 1.2 |
| `xslt/XR_30` | XRechnung 3.x, CII and UBL (the published XSLT, SchXslt 1.10.1) | [itplr-kosit/xrechnung-schematron](https://github.com/itplr-kosit/xrechnung-schematron) | Apache 2.0 |
| `xslt/XR_12` to `xslt/XR_23` | XRechnung 1.2 to 2.3, CII and UBL (compiled from the Schematron by Mustang) | KoSIT | Apache 2.0 |
| `xslt/ZF_260` | ZUGFeRD 2.6 / Factur-X 1.10.0: MINIMUM, BASIC WL, BASIC, EN 16931, EXTENDED, with code lists | FeRD / FNFE-MPE | see the specification |
| `xslt/zugferd2p0_*.xslt` | ZUGFeRD 2.0 (Mustang applies them in its tests only) | FeRD | see the specification |
| `xslt/ZUGFeRD_1p0.xslt` | ZUGFeRD 1.0 | FeRD | see the specification |
| `xslt/OX_10` | Order-X 1.0 BASIC, COMFORT, EXTENDED (the validator applies COMFORT) | FeRD / FNFE-MPE | see the specification |
| `xslt/XP_Z12_014` | French EXTENDED-CTC-FR and BR-FR rules, version 1.4.04 | AFNOR XP Z12-014 | see the specification |
| `schema/ZF_260`, `schema/ZF_10`, `schema/OX_10` | XSD of ZUGFeRD 2.6, ZUGFeRD 1.0, Order-X | FeRD / FNFE-MPE | see the specification |
| `schema/UBL_21` | XSD of OASIS UBL 2.1 | OASIS | OASIS IPR policy |
| `schema/ad` | XSD of the additional data attachments | Mustang | Apache 2.0 |

The Mustang project itself is under the Apache License 2.0. The XSLT engine
[SaxonCS-HE](https://www.saxonica.com/) is under the Mozilla Public License 2.0.

## Not copied

These files of the Mustang project are not in the copy, because no code applies them:

- `validator/src/main/resources/ZUGFeRDSchematronStylesheetXSLT1.xsl` and `...XSLT2.xsl`
  (old compiled ZUGFeRD Schematron, 15 MB).
- `validator/src/main/resources/iso_*.xsl` (ISO Schematron tools that compile a `.sch`
  file to XSLT; build tools).
- `validator/src/main/resources/schematron/**` and `*.sch` (the Schematron sources of the
  stylesheets).
- `library/src/main/resources/stylesheets/**` (the HTML and PDF view of Mustang; Pacioli
  makes its own PDF).

## Update

1. Copy the folders `xslt` and `schema` of a newer Mustang version over these folders.
   Keep `ZF_260` if Mustang does not have a newer ZUGFeRD version. A new ZUGFeRD version
   gets a new folder; change `CurrentZfVersionDir` in `Xml/XmlInvoiceValidator.cs` and the
   stylesheet names in `InvoiceValidator.cs`.
2. Update the version and the commit at the top of this file.
3. Make the golden files of the tests again (see `src/Pacioli.Validation.Test/README.md`).
4. Look at each change of a finding in the golden files.
5. If Mustang changed the logic of `XMLValidator.java` or `PDFValidator.java`, port the
   change to `Xml/XmlInvoiceValidator.cs` or `Pdf/PdfInvoiceValidator.cs`.
