using System.Diagnostics;
using System.Text;
using System.Xml;
using Saxon.Api;

namespace Pacioli.Validation.Xml;

/*
 * Validates the XML of an invoice. XMLValidator in Mustang.
 *
 * The root element gives the syntax, the guideline ID (BT-24) gives the profile. The
 * profile selects the XSD and the Schematron stylesheets. See the decision table in
 * doc/Validation-Migration.md. The order of the steps, the section codes and the
 * severities are the same as in Mustang, thus the two programs give the same findings.
 */
internal sealed class XmlInvoiceValidator
{
    private const string Zugferd1Xslt = "ZUGFeRD_1p0.xslt";
    private const string En16931UblXslt = "en16931schematron/EN16931-UBL-validation.xslt";
    private const string En16931CiiXslt = "en16931schematron/EN16931-CII-validation.xslt";
    private const string OrderX10ComfortXslt = "OX_10/comfort/SCRDMCCBDACIOMessageStructure_100pD20B_COMFORT.xslt";
    private const string CurrentZfVersionDir = "ZF_260";
    private const string CurrentXpZ12VersionDir = "XP_Z12_014";

    private static readonly string[] ValidZf1Profiles =
    {
        "urn:ferd:CrossIndustryDocument:invoice:1p0:basic",
        "urn:ferd:CrossIndustryDocument:invoice:1p0:comfort",
        "urn:ferd:CrossIndustryDocument:invoice:1p0:extended"
    };

    private static readonly string[] ValidZf2Profiles =
    {
        "urn:factur-x.eu:1p0:minimum",
        "urn:zugferd.de:2p0:minimum",
        "urn:factur-x.eu:1p0:basicwl",
        "urn:zugferd.de:2p0:basicwl",
        "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic",
        "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic",
        "urn:cen.eu:en16931:2017",
        "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended",
        "urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended"
    };

    private static readonly string[] ValidOrderXProfiles =
    {
        "urn:order-x.eu:1p0:basic",
        "urn:order-x.eu:1p0:comfort",
        "urn:order-x.eu:1p0:extended"
    };

    private static readonly string[] SupportedXRechnungVersions = { "12", "20", "21", "22", "23", "30" };

    private readonly InvoiceValidatorOptions options;
    private readonly FindingCollector collector;
    private readonly List<string> applied = new();

    private byte[] xml = Array.Empty<byte>();
    private string xmlText = string.Empty;
    private XdmNode? saxonDocument;

    private string format = "CII";
    private string? generation;
    private string? profile;
    private int firedRules;
    private int failedRules;

    public XmlInvoiceValidator(InvoiceValidatorOptions options)
    {
        this.options = options;
        collector = new FindingCollector(options.FailOnWarnings);
    }

    /*
     * Validates the XML. hasPdf is true if the XML comes from a PDF file: a UBL invoice
     * in a PDF file is an error.
     */
    public XmlPartResult Validate(byte[] content, bool hasPdf)
    {
        var watch = Stopwatch.StartNew();

        try
        {
            Run(RemoveByteOrderMark(content), hasPdf);
        }
        catch (IrrecoverableValidationException)
        {
            /* The finding is in the list. The check of this part ends here. */
        }

        return new XmlPartResult
        {
            Findings = collector.Findings,
            IsValid = collector.IsValid,
            Format = format,
            Generation = generation,
            Profile = profile,
            FiredRules = firedRules,
            FailedRules = failedRules,
            AppliedStylesheets = applied,
            Duration = watch.Elapsed
        };
    }

    private void Run(byte[] content, bool hasPdf)
    {
        xml = content;

        if (xml.Length == 0)
        {
            collector.Add(new ValidationFinding(Severity.Exception,
                "XML data not found: did you specify a pdf or xml file and does the xml file contain an embedded XML file?")
            {
                Section = SectionCodes.UnsupportedRootElement
            });
            return;
        }

        try
        {
            ValidateContent(hasPdf);
        }
        catch (IrrecoverableValidationException)
        {
            throw;
        }
        catch (Exception e)
        {
            collector.Add(new ValidationFinding(Severity.Exception, e.Message)
            {
                Section = SectionCodes.XmlException,
                Part = ValidationPart.FacturX,
                StackTrace = e.ToString()
            });
        }
    }

    private void ValidateContent(bool hasPdf)
    {
        /* Mustang reads the XML as UTF-8. The tests for the XRechnung version look at this text. */
        xmlText = Encoding.UTF8.GetString(xml);

        XmlDocument document = Parse(xmlText);
        XmlElement root = document.DocumentElement!;

        profile = ReadProfile(document);

        var severityOfXRechnung = Severity.Notice;

        bool isOrderX = false;
        bool isBasic = false;
        bool isEn16931 = false;
        bool isExtendedFr = false;
        bool isXRechnung = false;
        bool runFrenchCiiSchematron = false;
        int mainSection = SectionCodes.MainSchematron;
        string? mainXslt = null;

        string rootName = root.LocalName;

        if (rootName.Equals("SCRDMCCBDACIOMessageStructure", StringComparison.OrdinalIgnoreCase))
        {
            generation = "1";
            format = "CII";
            isOrderX = true;
            isBasic = RequireProfile().Contains("basic");
            isEn16931 = RequireProfile().Contains("comfort");
            ValidateSchema("OX_10/comfort/SCRDMCCBDACIOMessageStructure_100pD20B.xsd", SectionCodes.OrderXSchema, ValidationPart.OrderX);
            mainXslt = OrderX10ComfortXslt;
        }
        else if (rootName.Equals("CrossIndustryInvoice", StringComparison.OrdinalIgnoreCase))
        {
            /* ZUGFeRD 2, Factur-X, XRechnung in CII */
            generation = "2";
            format = "CII";

            string sellerCountry = XPathString(document,
                "//*[local-name() = 'CrossIndustryInvoice']//*[local-name() = 'SupplyChainTradeTransaction']//*[local-name() = 'ApplicableHeaderTradeAgreement']//*[local-name() = 'SellerTradeParty']//*[local-name() = 'PostalTradeAddress']/*[local-name() = 'CountryID']/text()");
            string buyerCountry = XPathString(document,
                "//*[local-name() = 'CrossIndustryInvoice']//*[local-name() = 'SupplyChainTradeTransaction']//*[local-name() = 'ApplicableHeaderTradeAgreement']//*[local-name() = 'BuyerTradeParty']//*[local-name() = 'PostalTradeAddress']/*[local-name() = 'CountryID']/text()");
            runFrenchCiiSchematron = sellerCountry.Equals("FR", StringComparison.OrdinalIgnoreCase)
                                     && buyerCountry.Equals("FR", StringComparison.OrdinalIgnoreCase);

            string contextProfile = RequireProfile();

            bool isMinimum = contextProfile.Contains("minimum");
            isBasic = contextProfile.Contains("basic");
            bool isBasicWithoutLines = contextProfile.Contains("basicwl");
            if (isBasicWithoutLines)
            {
                /* "basicwl" also contains "basic". */
                isBasic = false;
            }

            isEn16931 = MatchesUri(contextProfile, "urn:cen.eu:en16931:2017:compliant:factur-x.eu:1p0:en16931")
                        || MatchesUri(contextProfile, "urn:cen.eu:en16931:2017");

            bool isExtended = contextProfile.Contains("extended");
            isExtendedFr = contextProfile.Contains("extended-ctc-fr");
            isXRechnung = contextProfile.Contains("xrechnung");

            if (isExtended || isXRechnung)
            {
                /* The URI of EXTENDED is urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended. */
                isEn16931 = false;
            }

            if (isMinimum)
            {
                ValidateSchema($"{CurrentZfVersionDir}/MINIMUM/FACTUR-X_MINIMUM.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                mainXslt = $"{CurrentZfVersionDir}/FACTUR-X_MINIMUM.xslt";
            }
            else if (isBasicWithoutLines)
            {
                ValidateSchema($"{CurrentZfVersionDir}/BASIC-WL/FACTUR-X_BASICWL.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                mainXslt = $"{CurrentZfVersionDir}/FACTUR-X_BASIC-WL.xslt";
            }
            else if (isBasic)
            {
                ValidateSchema($"{CurrentZfVersionDir}/BASIC/FACTUR-X_BASIC.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                mainXslt = $"{CurrentZfVersionDir}/FACTUR-X_BASIC.xslt";
            }
            else if (isEn16931)
            {
                ValidateSchema($"{CurrentZfVersionDir}/EN16931/FACTUR-X_EN16931.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                mainXslt = $"{CurrentZfVersionDir}/FACTUR-X_EN16931.xslt";
            }
            else if (isXRechnung)
            {
                /*
                 * The XRechnung Schematron runs below. An XRechnung is a subset of
                 * EN 16931, thus the EN 16931 XSD and the CEN Schematron also apply.
                 */
                ValidateSchema($"{CurrentZfVersionDir}/EN16931/FACTUR-X_EN16931.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                severityOfXRechnung = Severity.Error;
            }
            else if (isExtended)
            {
                ValidateSchema($"{CurrentZfVersionDir}/EXTENDED/FACTUR-X_EXTENDED.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
                mainXslt = isExtendedFr
                    ? $"{CurrentXpZ12VersionDir}/EXTENDED-CTC-FR-CII_V1.4.04.xslt"
                    : $"{CurrentZfVersionDir}/FACTUR-X_EXTENDED.xslt";
            }
        }
        else if (rootName.Equals("Invoice", StringComparison.OrdinalIgnoreCase)
                 || rootName.Equals("CreditNote", StringComparison.OrdinalIgnoreCase))
        {
            generation = "2";
            format = "UBL";

            string contextProfile = RequireProfile();
            isXRechnung = contextProfile.Contains("xrechnung");

            ValidateSchema($"UBL_21/maindoc/UBL-{rootName}-2.1.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
            mainXslt = En16931UblXslt;
            mainSection = SectionCodes.En16931Schematron;

            if (isXRechnung)
            {
                /* An XRechnung must also pass the CEN Schematron. */
                ValidateSchematron(En16931UblXslt, SectionCodes.En16931Schematron, Severity.Error);

                string xrVersion = contextProfile.Length >= 3
                    ? contextProfile.Substring(contextProfile.Length - 3).Replace(".", string.Empty)
                    : contextProfile;

                if (!SupportedXRechnungVersions.Contains(xrVersion))
                {
                    throw new InvalidOperationException("Unsupported XR version");
                }

                /* From XRechnung 3 on, the published XSLT (.xsl) applies. Older versions are compiled from the Schematron (.xslt). */
                mainXslt = xrVersion == "30"
                    ? "XR_30/XRechnung-UBL-validation.xsl"
                    : $"XR_{xrVersion}/XRechnung-UBL-validation.xslt";
                severityOfXRechnung = Severity.Error;
                mainSection = SectionCodes.XRechnungSchematron;
            }
        }
        else if (rootName.Equals("CrossIndustryDocument", StringComparison.OrdinalIgnoreCase))
        {
            /* ZUGFeRD 1.0. The check of the profile below covers ZUGFeRD 1.0 too. */
            generation = "1";
            format = "CII";
            ValidateSchema("ZF_10/ZUGFeRD1p0.xsd", SectionCodes.XmlSchema, ValidationPart.FacturX);
            mainXslt = Zugferd1Xslt;
        }
        else
        {
            collector.Add(new ValidationFinding(Severity.Fatal, "Unsupported root element")
            {
                Section = SectionCodes.UnsupportedRootElement,
                Part = ValidationPart.FacturX
            });
        }

        if (format == "CII")
        {
            string[] permitted = generation == "2"
                ? ValidZf2Profiles
                : isOrderX ? ValidOrderXProfiles : ValidZf1Profiles;

            if (!permitted.Any(candidate => MatchesUri(profile, candidate)))
            {
                AddUnsupportedProfile();
            }
        }
        else if (hasPdf)
        {
            /* No CII, thus UBL. */
            collector.Add(new ValidationFinding(Severity.Error,
                "Factur-X/ZUGFeRD and Order-X are always strictly CII only, no UBL allowed.")
            {
                Section = SectionCodes.PdfStructure,
                Part = ValidationPart.FacturX
            });
        }

        if (mainXslt != null)
        {
            ValidateSchematron(mainXslt, mainSection, Severity.Error);

            if (isExtendedFr && runFrenchCiiSchematron)
            {
                ValidateSchematron($"{CurrentXpZ12VersionDir}/BR-FR-Flux2-Schematron-CII_V1.4.04.xslt", mainSection, Severity.Error);
            }
        }

        if (format == "CII" && generation == "2" && (isXRechnung || isBasic || isEn16931))
        {
            ValidateSchematron(En16931CiiXslt, SectionCodes.En16931Schematron, Severity.Error);

            /*
             * A BASIC or EN 16931 invoice gets the XRechnung findings as notices: the user
             * sees if the invoice is also a valid XRechnung. For an XRechnung, the
             * findings are errors.
             */
            if (!options.DisableNotices || severityOfXRechnung != Severity.Notice)
            {
                ValidateXRechnung(severityOfXRechnung);
            }
        }

        if (!options.DisableArithmeticCheck)
        {
            ArithmeticCheck.Run(document, collector);
        }
    }

    private void ValidateXRechnung(Severity severity)
    {
        /* Guideline ID: urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2 and so on. */
        string stylesheet;

        if (xmlText.Contains(":xrechnung_1."))
        {
            stylesheet = "XR_12/XRechnung-CII-validation.xslt";
        }
        else if (xmlText.Contains(":xrechnung_2.0"))
        {
            stylesheet = "XR_20/XRechnung-CII-validation.xslt";
        }
        else if (xmlText.Contains(":xrechnung_2.1"))
        {
            stylesheet = "XR_21/XRechnung-CII-validation.xslt";
        }
        else if (xmlText.Contains(":xrechnung_2.2"))
        {
            stylesheet = "XR_22/XRechnung-CII-validation.xslt";
        }
        else if (xmlText.Contains(":xrechnung_2.3"))
        {
            stylesheet = "XR_23/XRechnung-CII-validation.xslt";
        }
        else
        {
            /* The default. It also gives the notices for an EN 16931 invoice. */
            stylesheet = "XR_30/XRechnung-CII-validation.xsl";
        }

        ValidateSchematron(stylesheet, SectionCodes.XRechnungSchematron, severity);
    }

    /*
     * Applies one Schematron stylesheet. validateSchematron in Mustang.
     *
     * A failed assertion and a successful report are both findings. The flag of the SVRL
     * gives the severity, thus a flagged warning or information never makes the document
     * invalid. defaultSeverity Notice makes each finding a notice.
     */
    private void ValidateSchematron(string stylesheet, int section, Severity defaultSeverity)
    {
        applied.Add(stylesheet);

        SchematronOutcome outcome;

        try
        {
            saxonDocument ??= SchematronRunner.Load(xmlText);
            outcome = SchematronRunner.Apply(saxonDocument, stylesheet);
        }
        catch (Exception e)
        {
            /* Report it, else the XML would still count as valid. */
            collector.Add(new ValidationFinding(Severity.Exception, e.Message)
            {
                Section = section,
                Part = ValidationPart.FacturX,
                Source = stylesheet,
                StackTrace = e.ToString()
            });
            return;
        }

        foreach (SvrlFinding finding in outcome.Findings)
        {
            if (finding.IsSuccessfulReport && finding.Flag == null)
            {
                /*
                 * Older stylesheets (for example ZUGFeRD 1.0 and 2.0) give reports
                 * without a flag for the parts that a profile does not use. They were
                 * never findings.
                 */
                continue;
            }

            /*
             * From ZUGFeRD 2.6 (Factur-X 1.10.0) on, the Factur-X stylesheets give a report
             * with the flag "warning" for each element and attribute that the profile does
             * not use ("... is marked as not used in the given context"). The XSD permits
             * these parts, and the specification permits them in a document of a lower
             * profile. Thus they are notices and not warnings. Only these reports of
             * the bundled stylesheets have a flag.
             */
            bool isUnusedPart = finding.IsSuccessfulReport && finding.Flag == "warning";

            if (isUnusedPart && options.DisableNotices)
            {
                continue;
            }

            Severity severity = defaultSeverity == Severity.Notice || isUnusedPart
                ? Severity.Notice
                : finding.Flag switch
                {
                    "warning" => Severity.Warning,
                    "information" => Severity.Notice,
                    /* fatal, error and a missing flag make the document invalid. */
                    _ => Severity.Error
                };

            collector.Add(new ValidationFinding(severity, NormalizeSpace(finding.Text))
            {
                Section = section,
                RuleId = finding.Id,
                Location = finding.Location,
                Criterion = finding.Test,
                Part = section == SectionCodes.XRechnungSchematron ? ValidationPart.XRechnung : ValidationPart.FacturX,
                Source = stylesheet
            });

            failedRules++;
        }

        firedRules = outcome.FiredRules;

        if (firedRules == 0)
        {
            collector.Add(new ValidationFinding(Severity.Error, "No rules matched, XML too minimal?")
            {
                Section = SectionCodes.NoRulesFired,
                Part = ValidationPart.FacturX,
                Source = stylesheet
            });
        }
    }

    private void ValidateSchema(string schema, int section, ValidationPart part)
    {
        IReadOnlyList<string> errors = XsdValidator.Validate(xml, schema);

        foreach (string error in errors)
        {
            collector.Add(new ValidationFinding(Severity.Error, "schema validation fails: " + error)
            {
                Section = section,
                Part = part,
                Source = schema
            });
        }
    }

    private void AddUnsupportedProfile()
    {
        collector.Add(new ValidationFinding(Severity.Error, "Unsupported profile type " + profile)
        {
            Section = SectionCodes.UnsupportedProfile,
            Part = ValidationPart.FacturX
        });
    }

    /*
     * Mustang reads the profile without a check for null. A document without a guideline
     * ID then ends with an exception in the XML part. Pacioli gives the same result, with
     * a clear text.
     */
    private string RequireProfile() =>
        profile ?? throw new InvalidOperationException("The document has no guideline ID (BT-24, GuidelineSpecifiedDocumentContextParameter or CustomizationID).");

    /* The ID of a profile matches if it is equal, or if it starts with the ID and "#". */
    internal static bool MatchesUri(string? uri1, string? uri2) =>
        uri1 != null && uri2 != null && (uri1 == uri2 || uri1.StartsWith(uri2 + "#", StringComparison.Ordinal));

    private static string? ReadProfile(XmlDocument document)
    {
        XmlNodeList? nodes = document.SelectNodes(
            "(//*[local-name()='GuidelineSpecifiedDocumentContextParameter']/*[local-name()='ID'])/text()|//*[local-name()='CustomizationID']/text()");

        string? result = null;

        if (nodes != null)
        {
            /* The last node wins, as in Mustang. */
            foreach (XmlNode node in nodes)
            {
                result = node.Value?.Trim();
            }
        }

        return result;
    }

    private static string XPathString(XmlDocument document, string expression)
    {
        XmlNode? node = document.SelectSingleNode(expression);
        return node?.Value?.Trim() ?? string.Empty;
    }

    /*
     * Mustang reads the XML as a text in UTF-8, thus the parser does not look at the
     * attribute "encoding" of the XML declaration. A wrong attribute then gives an XSD
     * error only (the XSD check reads the bytes), and the Schematron checks still run.
     */
    internal static XmlDocument Parse(string text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        var document = new XmlDocument { XmlResolver = null };

        using var reader = XmlReader.Create(new StringReader(text), settings);
        document.Load(reader);

        return document;
    }

    internal static byte[] RemoveByteOrderMark(byte[] content)
    {
        if (content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF)
        {
            return content.AsSpan(3).ToArray();
        }

        return content;
    }

    private static string NormalizeSpace(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
