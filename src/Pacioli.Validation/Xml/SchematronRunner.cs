using System.Collections.Concurrent;
using System.Xml;
using Saxon.Api;

namespace Pacioli.Validation.Xml;

/* One finding in the SVRL output of a stylesheet. */
internal sealed record SvrlFinding(
    bool IsSuccessfulReport,
    string? Flag,
    string Id,
    string Text,
    string Location,
    string Test);

/* The findings of one stylesheet and the number of its fired rules. */
internal sealed record SchematronOutcome(IReadOnlyList<SvrlFinding> Findings, int FiredRules);

/*
 * Applies a Schematron stylesheet (a Schematron file that was compiled to XSLT) to a
 * document, and reads the SVRL output.
 *
 * All stylesheets of Mustang are XSLT 2.0. SaxonCS-HE runs them. Mustang uses SaxonJ-HE
 * through ph-schematron, thus the two programs use the same XSLT engine.
 *
 * THE CACHE. The compilation of a stylesheet takes 0.4 s to 3 s, the application of a
 * compiled stylesheet takes milliseconds. Thus the class compiles each stylesheet one
 * time and keeps it. A compiled stylesheet (XsltExecutable) is thread-safe; each
 * application gets a transformer of its own.
 */
internal static class SchematronRunner
{
    private static readonly Processor Processor = CreateProcessor();

    private static readonly ConcurrentDictionary<string, Lazy<XsltExecutable>> Cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly XPathExecutable FindingsPath;
    private static readonly XPathExecutable FiredRulesPath;
    private static readonly XPathExecutable TextPath;

    static SchematronRunner()
    {
        XPathCompiler compiler = Processor.NewXPathCompiler();

        /*
         * Mustang uses local-name(), thus the namespace of the SVRL output does not
         * matter. Older stylesheets write SVRL without the standard namespace.
         */
        FindingsPath = compiler.Compile("//*[local-name() = 'failed-assert' or local-name() = 'successful-report']");
        FiredRulesPath = compiler.Compile("count(//*[local-name() = 'fired-rule'])");
        TextPath = compiler.Compile("string((*[local-name() = 'text'])[last()])");
    }

    private static Processor CreateProcessor()
    {
        var processor = new Processor();

        /*
         * Saxon writes the warnings of a stylesheet to the console, for example
         * "XPDY0002 An error occurred matching pattern". The warnings are not findings.
         * The command line of Pacioli must not show them.
         */
        processor.ErrorWriter = TextWriter.Null;

        return processor;
    }

    /*
     * Reads the document into the tree of Saxon. The caller applies more than one
     * stylesheet to it. The text form ignores the attribute "encoding", as in Mustang.
     */
    public static XdmNode Load(string xml)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        using var reader = XmlReader.Create(new StringReader(xml), settings, "urn:pacioli:invoice");

        DocumentBuilder builder = Processor.NewDocumentBuilder();
        return builder.Build(reader);
    }

    /* Compiles the stylesheet now, if it is not in the cache. For the start of the application. */
    public static void Prepare(string relativeXsltPath) => Executable(relativeXsltPath);

    public static SchematronOutcome Apply(XdmNode document, string relativeXsltPath)
    {
        XsltExecutable executable = Executable(relativeXsltPath);

        Xslt30Transformer transformer = executable.Load30();

        /*
         * The global variables of a compiled Schematron read the document, for example
         * the currency code of XRechnung 3. The API of XSLT 3.0 does not set the global
         * context item by itself.
         */
        transformer.GlobalContextItem = document;
        transformer.MessageListener = _ => { };

        var destination = new XdmDestination();
        transformer.ApplyTemplates(document, destination);

        XdmNode svrl = destination.XdmNode;

        var findings = new List<SvrlFinding>();

        XPathSelector selector = FindingsPath.Load();
        selector.ContextItem = svrl;

        foreach (XdmItem item in selector.Evaluate())
        {
            if (item is not XdmNode node)
            {
                continue;
            }

            XPathSelector text = TextPath.Load();
            text.ContextItem = node;

            findings.Add(new SvrlFinding(
                IsSuccessfulReport: node.NodeName.LocalName == "successful-report",
                Flag: node.GetAttributeValue(new QName("flag")),
                Id: node.GetAttributeValue(new QName("id")) ?? string.Empty,
                Text: text.EvaluateSingle()?.ToString() ?? string.Empty,
                Location: node.GetAttributeValue(new QName("location")) ?? string.Empty,
                Test: node.GetAttributeValue(new QName("test")) ?? string.Empty));
        }

        XPathSelector fired = FiredRulesPath.Load();
        fired.ContextItem = svrl;
        int firedRules = int.Parse(fired.EvaluateSingle().ToString()!, System.Globalization.CultureInfo.InvariantCulture);

        return new SchematronOutcome(findings, firedRules);
    }

    private static XsltExecutable Executable(string relativeXsltPath)
    {
        string path = ValidationResources.XsltPath(relativeXsltPath);

        return Cache.GetOrAdd(path, key => new Lazy<XsltExecutable>(() => Compile(key))).Value;
    }

    private static XsltExecutable Compile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The stylesheet is not in the folder Validation.", path);
        }

        /* An XsltCompiler is not thread-safe, thus each compilation gets one. */
        XsltCompiler compiler = Processor.NewXsltCompiler();
        return compiler.Compile(new Uri(path));
    }
}
