namespace Pacioli.Validation;

/*
 * One finding of the validation: an error, a warning, or a notice.
 * ValidationResultItem in Mustang.
 */
public sealed class ValidationFinding
{
    public ValidationFinding(Severity severity, string message)
    {
        Severity = severity;
        Message = message;
    }

    public Severity Severity { get; init; }

    /* The text of the finding. For a Schematron rule, the text of the rule. */
    public string Message { get; init; }

    /* The numeric code of the finding, see SectionCodes. -1 if the finding has none. */
    public int Section { get; init; } = -1;

    /* The ID of the rule, for example "BR-DE-15" or "FX-SCH-A-000556". Empty if none. */
    public string RuleId { get; init; } = string.Empty;

    /* The XPath of the node that the finding is about, from the SVRL. */
    public string? Location { get; init; }

    /* The XPath test of the rule, from the SVRL. */
    public string? Criterion { get; init; }

    public ValidationPart Part { get; init; } = ValidationPart.None;

    /* The stylesheet that gave the finding, for example "XR_30/XRechnung-CII-validation.xsl". */
    public string? Source { get; init; }

    /* The details of an exception, for a finding of the severity Exception. */
    public string? StackTrace { get; init; }

    public override string ToString() =>
        RuleId.Length > 0 ? $"{Severity} [{RuleId}] {Message}" : $"{Severity} ({Section}) {Message}";
}
