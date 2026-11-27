namespace Pacioli.Validation;

/*
 * How serious a finding is. The order is the order of ESeverity in Mustang.
 *
 * An error, a fatal error, and an exception make the part invalid. A warning makes it
 * invalid only if InvoiceValidatorOptions.FailOnWarnings is true. A notice never does.
 * A fatal error and an exception also stop the check of the part.
 */
public enum Severity
{
    Notice,
    Warning,
    Error,
    Fatal,
    Exception
}

/* The part of the file in which a finding occurs. EPart in Mustang. */
public enum ValidationPart
{
    None,

    /* The PDF part of the file. */
    Pdf,

    /* The XML of a Factur-X, ZUGFeRD, XRechnung or UBL invoice. */
    FacturX,

    /* The XML of an Order-X document. */
    OrderX,

    /* The XRechnung rules. */
    XRechnung
}
