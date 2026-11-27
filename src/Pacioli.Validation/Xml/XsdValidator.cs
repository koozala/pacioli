using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Schema;

namespace Pacioli.Validation.Xml;

/*
 * Validates XML against an XSD file of the folder "Validation/schema".
 * Validator.validateSchema in Mustang.
 *
 * XSD 1.0 is sufficient for all schemas of Mustang, thus the XSD processor of .NET does
 * the work. The class loads each schema set one time and keeps it: a schema set is
 * thread-safe for the validation after it is compiled.
 */
internal static class XsdValidator
{
    /* More errors than this give no new information to the user. */
    private const int MaximumErrors = 20;

    private static readonly ConcurrentDictionary<string, Lazy<XmlSchemaSet>> Cache = new(StringComparer.OrdinalIgnoreCase);

    /* The errors of the document, or an empty list if it is valid. */
    public static IReadOnlyList<string> Validate(byte[] xml, string relativeSchemaPath)
    {
        XmlSchemaSet schemas = Load(relativeSchemaPath);

        var errors = new List<string>();

        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            Schemas = schemas,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints
        };

        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error && errors.Count < MaximumErrors)
            {
                errors.Add(Describe(e.Exception, e.Message));
            }
        };

        try
        {
            using var stream = new MemoryStream(xml, writable: false);
            using var reader = XmlReader.Create(stream, settings);

            bool atRoot = true;

            while (reader.Read())
            {
                /*
                 * The validator of Java reports a root element without a declaration as
                 * an error (cvc-elt.1). The validator of .NET then validates nothing and
                 * reports nothing. Thus this check looks at the root element itself.
                 */
                if (atRoot && reader.NodeType == XmlNodeType.Element)
                {
                    atRoot = false;

                    if (reader.SchemaInfo?.SchemaElement == null)
                    {
                        errors.Add($"line {((IXmlLineInfo)reader).LineNumber}, column {((IXmlLineInfo)reader).LinePosition}: "
                                   + $"cvc-elt.1: Cannot find the declaration of element '{reader.Name}' ({reader.NamespaceURI}).");
                        break;
                    }
                }

                if (errors.Count >= MaximumErrors)
                {
                    break;
                }
            }
        }
        catch (XmlException e)
        {
            /* The document is not well-formed. The XSD check also fails in Mustang. */
            errors.Add(Describe(e, e.Message));
        }

        return errors;
    }

    private static string Describe(Exception? exception, string message)
    {
        if (exception is XmlSchemaException schemaException && schemaException.LineNumber > 0)
        {
            return $"line {schemaException.LineNumber}, column {schemaException.LinePosition}: {message}";
        }

        if (exception is XmlException xmlException && xmlException.LineNumber > 0)
        {
            return $"line {xmlException.LineNumber}, column {xmlException.LinePosition}: {message}";
        }

        return message;
    }

    private static XmlSchemaSet Load(string relativeSchemaPath)
    {
        string path = ValidationResources.SchemaPath(relativeSchemaPath);

        return Cache.GetOrAdd(path, key => new Lazy<XmlSchemaSet>(() => Compile(key))).Value;
    }

    private static XmlSchemaSet Compile(string path)
    {
        /* The schemas include and import each other with relative paths. */
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = new XmlUrlResolver() };

        using (var reader = XmlReader.Create(path, settings))
        {
            schemas.Add(null, reader);
        }

        schemas.Compile();

        return schemas;
    }
}
