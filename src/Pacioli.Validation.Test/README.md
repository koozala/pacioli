# Pacioli.Validation.Test

This project compares the validation of Pacioli with golden files, and tests single rules.
The golden files came from the validator of the
[Mustang project](https://github.com/ZUGFeRD/mustangproject). Pacioli validates with the
rules of ZUGFeRD 2.6 (Factur-X 1.10.0). Mustang did not have these rules on 2026-12-09.
Thus the golden files of 2026-12-09 hold the result of Pacioli, and each change against
the result of Mustang was examined (see `Issues.md` in the root folder of the repository).
When Mustang has the rules of ZUGFeRD 2.6, make the golden files with Mustang again and
compare them.

## The tests

| Test | What it does |
|---|---|
| `MustangComparisonTests.TheMustangSampleGivesTheFindingsOfMustang` | Validates each of the 52 samples in `Samples/Mustang` and compares the result with `Golden/mustang.tsv`. |
| `MustangComparisonTests.TheCorpusSampleGivesTheFindingsOfMustang` | The same for the corpora outside the repository (category `Corpus`). See `testsettings.json`. A corpus that is not on the computer is skipped. |
| `InvoiceValidatorTests` | Single rules: the stylesheets of a profile, the options, files that cannot be read, the form of the report, parallel validations. |
| `GoldenFileWriter` | Explicit. Makes a golden file from the reports of Mustang (`WriteGoldenFile`) or from the results of Pacioli (`WriteGoldenFileFromPacioli`). |

Run all tests except the corpora:

```
dotnet test Pacioli.Validation.Test --filter "TestCategory!=Corpus"
```

## The comparison

For each sample, the golden file has the expected result:

- the status of the XML part (`valid` or `invalid`),
- the set of findings of the XML part, of the PDF part, and of the file.

A finding is `severity|section|rule ID`, for example `error|27|BR-DE-15`. The test
compares sets. The texts and the count of equal findings do not matter: for example,
Mustang reports only the first XSD error, and Pacioli reports up to 20.

`MustangComparisonTests.KnownDifferences` lists the samples with an accepted difference,
and the reason.

## Status of 2026-12-09

| Samples | Count | Golden file | Known difference to Mustang |
|---|---|---|---|
| Mustang test files | 52 | `mustang.tsv` | 1 (`corruptedV2PDF.pdf`) |
| FeRD 2.5.2 examples | 131 | `ferd-2.5.2.tsv` | 0 |
| FeRD 2.6 examples | 140 | `ferd-2.6.tsv` | not compared: Mustang does not have ZUGFeRD 2.6 |
| ZUGFeRD corpus | 239 | `zugferd-corpus.tsv` | 1 (`wrongFilename.pdf`) |

The change from ZUGFeRD 2.5 to 2.6 changed these findings (the status of each sample
stays the same):

- ZUGFeRD 2.6 reports each element that the profile does not use. Pacioli gives these
  findings as notices (`notice|4|FX-SCH-R-...`). Mustang gives them as warnings.
- BR-CO-25 is a warning now, also in BASIC and EN 16931. In EXTENDED it was an error.
- BR-FXEXT-CO-32 is a new warning of EXTENDED (the line net amount agrees with the price).
- PEPPOL-EN16931-R008 (empty elements) is not in BASIC any more.

The 10 FeRD 2.6 samples in the folders `attachments` are no invoices. They are invalid.

## Make the golden files with Pacioli

Use this when Mustang does not have the rules of Pacioli. Examine each change.

```
set PACIOLI_GOLDEN_SAMPLES=<the sample folder>
set PACIOLI_GOLDEN_OUTPUT=<full path>\Golden\mustang.tsv
set PACIOLI_GOLDEN_LIST=<full path>\Golden\mustang.tsv
set PACIOLI_GOLDEN_NOTE=Generated from the results of Pacioli with the rules of ZUGFeRD 2.6, <date>.
dotnet test Pacioli.Validation.Test --filter "Name=WriteGoldenFileFromPacioli"
```

Without `PACIOLI_GOLDEN_LIST` the test takes each `.xml` and `.pdf` file of the folder.
Keep the lines of the known differences from the former file.

## Make the golden files with Mustang

Do this after an update of the stylesheets (see `src/Pacioli.Validation/Resources/SOURCES.md`).
You need Java 17 or later and the shaded jar of the Mustang validator
(`mvn package` in the Mustang project gives `validator/target/validator-<version>-shaded.jar`).

1. Compile the batch program:

   ```
   cd Tools
   javac -cp <path>\validator-<version>-shaded.jar MustangBatch.java
   ```

2. Validate each sample folder with Mustang. The reports go to a temporary folder:

   ```
   java -cp "<path>\validator-<version>-shaded.jar;." MustangBatch ..\Samples\Mustang C:\tmp\reports\mustang
   ```

   The large PEPPOL samples of the ZUGFeRD corpus take some minutes each.

3. Write the golden file:

   ```
   set PACIOLI_GOLDEN_SAMPLES=<the sample folder>
   set PACIOLI_GOLDEN_REPORTS=C:\tmp\reports\mustang
   set PACIOLI_GOLDEN_OUTPUT=<full path>\Golden\mustang.tsv
   set PACIOLI_GOLDEN_MUSTANG=2.26.1-SNAPSHOT (commit b04466af)
   dotnet test Pacioli.Validation.Test --filter "Name=WriteGoldenFile"
   ```

4. Look at the changes of the golden file with `git diff`, and run the tests.

## Licenses of the samples

The files in `Samples/Mustang` are the test files of the Mustang validator
(`validator/src/test/resources`), Apache License 2.0.
