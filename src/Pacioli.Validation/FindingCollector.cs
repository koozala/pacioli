namespace Pacioli.Validation;

/*
 * Thrown when a finding stops the check of a part: a fatal error or an exception.
 * IrrecoverableValidationError in Mustang.
 */
internal sealed class IrrecoverableValidationException : Exception
{
    public IrrecoverableValidationException(string message) : base(message) { }
}

/*
 * Collects the findings of one part (PDF or XML) and keeps the validity of the part.
 * ValidationContext in Mustang.
 */
internal sealed class FindingCollector
{
    private readonly List<ValidationFinding> findings = new();

    public FindingCollector(bool failOnWarnings)
    {
        FailOnWarnings = failOnWarnings;
    }

    public bool FailOnWarnings { get; }

    public IReadOnlyList<ValidationFinding> Findings => findings;

    public bool IsValid { get; private set; } = true;

    /*
     * Adds a finding. An error makes the part invalid. A fatal error and an exception
     * also stop the check: the method then throws IrrecoverableValidationException.
     */
    public void Add(ValidationFinding finding)
    {
        findings.Add(finding);

        if (finding.Severity is Severity.Error or Severity.Fatal or Severity.Exception)
        {
            IsValid = false;
        }

        if (FailOnWarnings && finding.Severity == Severity.Warning)
        {
            IsValid = false;
        }

        if (finding.Severity is Severity.Fatal or Severity.Exception)
        {
            throw new IrrecoverableValidationException(finding.Message);
        }
    }

    /* Adds a finding that does not stop the check, also if it is an exception. */
    public void AddWithoutStop(ValidationFinding finding)
    {
        try
        {
            Add(finding);
        }
        catch (IrrecoverableValidationException)
        {
            /* The caller goes on. */
        }
    }

    public void SetInvalid() => IsValid = false;
}
