namespace Pacioli.Validation;

/*
 * The folder with the stylesheets and the XSD files.
 *
 * The build copies the folder Resources of this project to the folder "Validation"
 * beside the program. A test or a program with an other layout can set RootDirectory.
 */
public static class ValidationResources
{
    private static string rootDirectory = Path.Combine(AppContext.BaseDirectory, "Validation");

    public static string RootDirectory
    {
        get => rootDirectory;
        set => rootDirectory = value;
    }

    /* The full path of a stylesheet, for example "XR_30/XRechnung-CII-validation.xsl". */
    internal static string XsltPath(string relativePath) =>
        Path.Combine(RootDirectory, "xslt", relativePath.Replace('/', Path.DirectorySeparatorChar));

    /* The full path of an XSD file, for example "ZF_260/EN16931/FACTUR-X_EN16931.xsd". */
    internal static string SchemaPath(string relativePath) =>
        Path.Combine(RootDirectory, "schema", relativePath.Replace('/', Path.DirectorySeparatorChar));

    /* True if the folder is there. */
    public static bool Exist => Directory.Exists(Path.Combine(RootDirectory, "xslt"));
}
