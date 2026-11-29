using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Pacioli.Validation;

/*
 * Finds the node of a finding in the XML of the invoice. ValidationFinding.Location
 * holds an absolute XPath from the SVRL.
 *
 * The stylesheets write the path in different forms:
 *   /*:Invoice[namespace-uri()='urn:...'][1]/*:AccountingSupplierParty[namespace-uri()='urn:...'][1]
 *   /Q{urn:...}CrossIndustryInvoice[1]/Q{urn:...}ExchangedDocumentContext[1]
 *   /rsm:CrossIndustryInvoice[1]/rsm:SupplyChainTradeTransaction[1]
 *   /*[local-name()='Invoice' and namespace-uri()='urn:...']
 * The XPath of .NET is XPath 1.0. It cannot read "*:name" and "Q{...}name", thus
 * the class walks the path step by step: each step gives a name, a namespace (if
 * known), and a position. A step can also be an attribute (@name) or text().
 *
 * The class has no connection to the user interface. If it cannot read a path, or
 * the node is not in the document, the result is null and not an exception.
 */
public static class FindingLocation
{
    /*
     * The usual prefixes of the invoice formats. A path with a prefix uses the prefixes
     * of the stylesheet; they are usually the same as in the document, but not always.
     */
    private static readonly Dictionary<string, string> KnownPrefixes = new()
    {
        ["rsm"] = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100",
        ["ram"] = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100",
        ["udt"] = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100",
        ["qdt"] = "urn:un:unece:uncefact:data:standard:QualifiedDataType:100",
        ["cac"] = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2",
        ["cbc"] = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2",
        ["ext"] = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2",
    };

    private static readonly Regex PositionPredicate = new(@"^\s*(\d+)\s*$", RegexOptions.CultureInvariant);

    private static readonly Regex NamePredicate = new(
        @"(local-name|namespace-uri)\(\)\s*=\s*(?:'([^']*)'|""([^""]*)"")",
        RegexOptions.CultureInvariant);

    /* The name test of one step. A null namespace matches each namespace. */
    private sealed record NameTest(string LocalName, string? Namespace);

    /*
     * Gives the node that the location names: an element, an attribute, or a text
     * node. The location "/" gives the root element. The result is null if the
     * location is empty, if the class cannot read it, or if the node does not exist.
     */
    public static XmlNode? Resolve(XmlDocument document, string? location)
    {
        if (string.IsNullOrWhiteSpace(location) || document.DocumentElement == null)
        {
            return null;
        }

        string path = location.Trim();
        if (!path.StartsWith('/'))
        {
            /* A relative path needs a context node, and the finding does not give one. */
            return null;
        }

        List<string>? steps = SplitSteps(path);
        if (steps == null)
        {
            return null;
        }

        XmlNode current = document;
        foreach (string step in steps)
        {
            XmlNode? next = step.Length == 0 ? null : ResolveStep(current, step);
            if (next == null)
            {
                /* An empty step comes from "//". The class does not search descendants. */
                return null;
            }
            current = next;
        }

        return current == document ? document.DocumentElement : current;
    }

    /*
     * Splits the path at each "/" that is not in a predicate, in a Q{...} namespace,
     * or in a string. A namespace URI can contain "/", thus a plain Split is wrong.
     * The result is null if a bracket or a string has no end.
     */
    private static List<string>? SplitSteps(string path)
    {
        var steps = new List<string>();
        var step = new StringBuilder();
        int brackets = 0;
        int braces = 0;
        char quote = '\0';

        /* The first character is the "/" of the root. */
        for (int i = 1; i < path.Length; i++)
        {
            char c = path[i];

            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '\'' || c == '"')
            {
                quote = c;
            }
            else if (c == '[')
            {
                brackets++;
            }
            else if (c == ']')
            {
                brackets--;
            }
            else if (c == '{')
            {
                braces++;
            }
            else if (c == '}')
            {
                braces--;
            }
            else if (c == '/' && brackets == 0 && braces == 0)
            {
                steps.Add(step.ToString().Trim());
                step.Clear();
                continue;
            }

            step.Append(c);
        }

        if (quote != '\0' || brackets != 0 || braces != 0)
        {
            return null;
        }

        /* The path "/" has no step. */
        if (step.Length > 0 || steps.Count > 0)
        {
            steps.Add(step.ToString().Trim());
        }

        return steps;
    }

    private static XmlNode? ResolveStep(XmlNode current, string step)
    {
        SplitPredicates(step, out string nameTest, out List<string> predicates);

        int position = 1;
        string? localName = null;
        string? namespaceUri = null;
        foreach (string predicate in predicates)
        {
            Match number = PositionPredicate.Match(predicate);
            if (number.Success)
            {
                position = int.Parse(number.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                continue;
            }

            /* Other predicates do not change the node of a location, thus the class ignores them. */
            foreach (Match term in NamePredicate.Matches(predicate))
            {
                string value = term.Groups[2].Success ? term.Groups[2].Value : term.Groups[3].Value;
                if (term.Groups[1].Value == "local-name")
                {
                    localName = value;
                }
                else
                {
                    namespaceUri = value;
                }
            }
        }

        if (nameTest.StartsWith('@'))
        {
            return ResolveAttribute(current, ReadNameTest(current, nameTest[1..], localName, namespaceUri));
        }

        if (nameTest.EndsWith("()", StringComparison.Ordinal))
        {
            return ResolveKindTest(current, nameTest, position);
        }

        NameTest name = ReadNameTest(current, nameTest, localName, namespaceUri);
        int count = 0;
        foreach (XmlNode child in current.ChildNodes)
        {
            if (child is XmlElement element && Matches(element.LocalName, element.NamespaceURI, name))
            {
                count++;
                if (count == position)
                {
                    return element;
                }
            }
        }

        return null;
    }

    /* Splits "name[p1][p2]" into the name test and the text of each predicate. */
    private static void SplitPredicates(string step, out string nameTest, out List<string> predicates)
    {
        predicates = new List<string>();
        int start = -1;
        int depth = 0;
        int braces = 0;
        char quote = '\0';
        int nameEnd = step.Length;

        for (int i = 0; i < step.Length; i++)
        {
            char c = step[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '\'' || c == '"')
            {
                quote = c;
            }
            else if (c == '{')
            {
                braces++;
            }
            else if (c == '}')
            {
                braces--;
            }
            else if (c == '[' && braces == 0)
            {
                if (depth == 0)
                {
                    start = i + 1;
                    nameEnd = Math.Min(nameEnd, i);
                }
                depth++;
            }
            else if (c == ']' && braces == 0)
            {
                depth--;
                if (depth == 0 && start >= 0)
                {
                    predicates.Add(step[start..i]);
                }
            }
        }

        nameTest = step[..nameEnd].Trim();
    }

    /*
     * Reads "Q{ns}name", "*:name", "prefix:name", "name" or "*". The predicates
     * local-name() and namespace-uri() give the name or the namespace if the name test
     * does not give them.
     */
    private static NameTest ReadNameTest(XmlNode current, string text, string? localName, string? namespaceUri)
    {
        string name = text;
        string? ns = null;

        if (text.StartsWith("Q{", StringComparison.Ordinal))
        {
            int end = text.IndexOf('}');
            ns = text[2..end];
            name = text[(end + 1)..];
        }
        else if (text.StartsWith("*:", StringComparison.Ordinal))
        {
            name = text[2..];
        }
        else
        {
            int colon = text.IndexOf(':');
            if (colon > 0)
            {
                string prefix = text[..colon];
                name = text[(colon + 1)..];
                ns = LookupPrefix(current, prefix);
            }
        }

        if (name == "*" && localName != null)
        {
            name = localName;
        }

        return new NameTest(name, namespaceUri ?? ns);
    }

    /*
     * Gives the namespace of a prefix: first from the document, then from the list of
     * the usual prefixes. An unknown prefix gives null, thus the step matches only
     * by the local name.
     */
    private static string? LookupPrefix(XmlNode current, string prefix)
    {
        XmlNode? scope = current is XmlDocument document ? document.DocumentElement : current;
        string? ns = scope?.GetNamespaceOfPrefix(prefix);
        if (!string.IsNullOrEmpty(ns))
        {
            return ns;
        }

        return KnownPrefixes.TryGetValue(prefix, out string? known) ? known : null;
    }

    private static bool Matches(string localName, string namespaceUri, NameTest test)
    {
        return (test.LocalName == "*" || test.LocalName == localName)
            && (test.Namespace == null || test.Namespace == namespaceUri);
    }

    private static XmlNode? ResolveAttribute(XmlNode current, NameTest name)
    {
        if (current is not XmlElement element)
        {
            return null;
        }

        foreach (XmlAttribute attribute in element.Attributes)
        {
            if (Matches(attribute.LocalName, attribute.NamespaceURI, name))
            {
                return attribute;
            }
        }

        return null;
    }

    /*
     * text(), comment(), node(): the n-th child of that kind. If that child does not
     * exist, the step gives the element itself, because the element is near enough.
     */
    private static XmlNode? ResolveKindTest(XmlNode current, string kind, int position)
    {
        int count = 0;
        foreach (XmlNode child in current.ChildNodes)
        {
            bool matches = kind switch
            {
                "text()" => child is XmlText or XmlCDataSection or XmlSignificantWhitespace,
                "comment()" => child is XmlComment,
                "node()" => true,
                _ => false
            };

            if (matches)
            {
                count++;
                if (count == position)
                {
                    return child;
                }
            }
        }

        return current;
    }
}
