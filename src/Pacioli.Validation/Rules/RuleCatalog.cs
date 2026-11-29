using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pacioli.Validation.Rules;

/*
 * What the catalog knows about one rule: a plain explanation, the part of the invoice,
 * and a link to the official rule text. Each value can be null.
 *
 * German is the explanation for the German user interface. English is the explanation
 * for the English user interface; it is null for most EN 16931 rules, because their
 * official message is already in English.
 */
public sealed record RuleInfo(
    string RuleId,
    string? German,
    string? English,
    InvoiceArea? Area,
    string? Link,
    string? FamilyName)
{
    /* The explanation in the language of the user interface, or null if there is none. */
    public string? Explanation(bool english) => english ? English : German;
}

/* A group of rules with the same origin, for example all rules "BR-DE-n" of XRechnung. */
public sealed record RuleFamily(Regex Pattern, string Name, InvoiceArea? Area, string? Link);

/*
 * An explanation that applies to each rule of some families whose official message has
 * a given form, for example "[CII-SR-123] - BasisAmount should not be present". The
 * template gets the groups of the regular expression, for example "{name}".
 */
public sealed record MessagePattern(Regex RulePattern, Regex Message, string German);

/*
 * The catalog of the rule explanations. The data is in RuleCatalog.json (an embedded
 * resource), not in the code, because the texts change more often than the code.
 *
 * Each text in the catalog is based on the assertion text of the rule in the
 * Schematron stylesheets that the validator applies (Resources/xslt). A rule that is
 * not in the catalog gets no explanation; the user interface then shows the official
 * message only. The catalog must not contain a text that is not based on the rule.
 *
 * Order of the search for a rule:
 *   1. The entry of the rule ID in "rules".
 *   2. The first entry in "patterns" whose rule pattern and message pattern match.
 *   3. The first entry in "families" whose pattern matches the rule ID. It gives the
 *      link and the part of the invoice, but no text.
 */
public sealed class RuleCatalog
{
    public const string ResourceName = "Pacioli.Validation.Rules.RuleCatalog.json";

    private static readonly Lazy<RuleCatalog> DefaultCatalog = new(LoadEmbedded);

    /* "[BR-DE-15] text", "[BR-01]-text", "[CII-SR-001] - text". */
    private static readonly Regex RuleIdPrefix = new(@"^\s*\[[^\]]+\]\s*-?\s*", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, RuleInfo> rulesById = new(StringComparer.OrdinalIgnoreCase);

    private RuleCatalog(IReadOnlyList<RuleInfo> rules, IReadOnlyList<RuleFamily> families, IReadOnlyList<MessagePattern> patterns)
    {
        Rules = rules;
        Families = families;
        Patterns = patterns;

        foreach (RuleInfo rule in rules)
        {
            /* A double ID is an error of the data; the unit test finds it. The first entry wins. */
            rulesById.TryAdd(rule.RuleId, rule);
        }
    }

    /* The catalog of the embedded resource. */
    public static RuleCatalog Default => DefaultCatalog.Value;

    /* The entries of "rules", in the order of the file. */
    public IReadOnlyList<RuleInfo> Rules { get; }

    public IReadOnlyList<RuleFamily> Families { get; }

    public IReadOnlyList<MessagePattern> Patterns { get; }

    /*
     * Gives what the catalog knows about the rule of a finding, or null if it knows
     * nothing. The message is the official message of the finding; the patterns need it.
     */
    public RuleInfo? Find(string? ruleId, string? message)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
        {
            return null;
        }

        RuleFamily? family = FindFamily(ruleId);

        if (rulesById.TryGetValue(ruleId, out RuleInfo? rule))
        {
            return rule with
            {
                Area = rule.Area ?? family?.Area,
                Link = rule.Link ?? family?.Link,
                FamilyName = family?.Name
            };
        }

        string? fromPattern = message == null ? null : ExplainByPattern(ruleId, MessageWithoutRuleId(message));
        if (fromPattern != null || family != null)
        {
            return new RuleInfo(ruleId, fromPattern, null, family?.Area, family?.Link, family?.Name);
        }

        return null;
    }

    public RuleInfo? Find(ValidationFinding finding) => Find(finding.RuleId, finding.Message);

    public RuleFamily? FindFamily(string ruleId) =>
        Families.FirstOrDefault(family => family.Pattern.IsMatch(ruleId));

    /* Removes the rule ID at the start of a message: "[BR-01]-An Invoice ..." gives "An Invoice ...". */
    public static string MessageWithoutRuleId(string message)
    {
        string rest = RuleIdPrefix.Replace(message, string.Empty, 1);
        return rest.Length > 0 ? rest.Trim() : message.Trim();
    }

    private string? ExplainByPattern(string ruleId, string message)
    {
        foreach (MessagePattern pattern in Patterns)
        {
            if (!pattern.RulePattern.IsMatch(ruleId))
            {
                continue;
            }

            Match match = pattern.Message.Match(message);
            if (!match.Success)
            {
                continue;
            }

            string text = pattern.German;
            foreach (Group group in match.Groups)
            {
                if (!int.TryParse(group.Name, out _))
                {
                    text = text.Replace("{" + group.Name + "}", group.Value.Trim(), StringComparison.Ordinal);
                }
            }

            return text;
        }

        return null;
    }

    /*
     * Reads a catalog. Throws InvalidDataException if the data is not complete, for
     * example a rule without an ID or a part of the invoice that is not known.
     */
    public static RuleCatalog Load(Stream stream)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        CatalogData data = JsonSerializer.Deserialize<CatalogData>(stream, options)
            ?? throw new InvalidDataException("The rule catalog is empty.");

        var rules = (data.Rules ?? new List<RuleData>()).Select(rule =>
        {
            if (string.IsNullOrWhiteSpace(rule.Id))
            {
                throw new InvalidDataException("A rule of the rule catalog has no ID.");
            }

            return new RuleInfo(rule.Id.Trim(), Empty(rule.De), Empty(rule.En), ParseArea(rule.Part, rule.Id), Empty(rule.Link), null);
        }).ToList();

        var families = (data.Families ?? new List<FamilyData>()).Select(family => new RuleFamily(
            CreateRegex(family.Pattern, "family"),
            family.Name ?? string.Empty,
            ParseArea(family.Part, family.Pattern),
            Empty(family.Link))).ToList();

        var patterns = (data.Patterns ?? new List<PatternData>()).Select(pattern => new MessagePattern(
            CreateRegex(pattern.Pattern, "pattern"),
            CreateRegex(pattern.Message, "pattern message"),
            Empty(pattern.De) ?? throw new InvalidDataException($"The pattern {pattern.Message} has no text."))).ToList();

        return new RuleCatalog(rules, families, patterns);
    }

    private static RuleCatalog LoadEmbedded()
    {
        using Stream stream = typeof(RuleCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The resource {ResourceName} is missing.");
        return Load(stream);
    }

    private static Regex CreateRegex(string? pattern, string what)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            throw new InvalidDataException($"An entry of the rule catalog has no {what}.");
        }

        return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    private static InvoiceArea? ParseArea(string? value, string? owner)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Enum.TryParse(value, ignoreCase: false, out InvoiceArea area)
            ? area
            : throw new InvalidDataException($"The rule catalog gives the unknown part \"{value}\" for {owner}.");
    }

    private static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /* The form of RuleCatalog.json. */
    private sealed class CatalogData
    {
        public List<FamilyData>? Families { get; set; }
        public List<PatternData>? Patterns { get; set; }
        public List<RuleData>? Rules { get; set; }
    }

    private sealed class FamilyData
    {
        public string? Pattern { get; set; }
        public string? Name { get; set; }
        public string? Part { get; set; }
        public string? Link { get; set; }
    }

    private sealed class PatternData
    {
        public string? Pattern { get; set; }
        public string? Message { get; set; }
        public string? De { get; set; }
    }

    private sealed class RuleData
    {
        public string? Id { get; set; }
        public string? De { get; set; }
        public string? En { get; set; }
        public string? Part { get; set; }
        public string? Link { get; set; }
    }
}
