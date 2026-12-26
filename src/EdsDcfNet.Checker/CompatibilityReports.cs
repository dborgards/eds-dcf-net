namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Text;
using System.Text.Json;
using EdsDcfNet.Compatibility;

/// <summary>The rated changes between two files.</summary>
/// <param name="Baseline">Path of the baseline as given on the command line.</param>
/// <param name="Candidate">Path of the candidate as given on the command line.</param>
/// <param name="Findings">All changes.</param>
/// <param name="Configurations">What the changes mean for the given configurations.</param>
public sealed record CompatibilityResult(
    string Baseline,
    string Candidate,
    IReadOnlyList<CompatibilityFinding> Findings,
    IReadOnlyList<RatedConfiguration> Configurations);

/// <summary>What the changes mean for one configuration of the device.</summary>
/// <param name="File">Path of the configuration as given on the command line.</param>
/// <param name="Findings">All changes, rated for the configuration.</param>
public sealed record RatedConfiguration(string File, IReadOnlyList<CompatibilityFinding> Findings);

/// <summary>Writes the text, JSON and SARIF reports of <c>edsdcf-check compatibility</c> and its rule list.</summary>
public static class CompatibilityReports
{
    /// <summary>
    /// Writes one line for each change, the most severe first, and a summary; then the same for each
    /// configuration, with the changes that matter for it.
    /// </summary>
    public static void WriteText(TextWriter writer, CompatibilityResult result, CompatibilityImpact minimum)
    {
        WriteText(writer, result.Baseline + " -> " + result.Candidate, result.Findings, minimum);
        foreach (var configuration in result.Configurations)
        {
            writer.WriteLine();
            WriteText(writer, configuration.File, configuration.Findings, CompatibilityImpact.Review);
        }
    }

    private static void WriteText(TextWriter writer, string what, IReadOnlyList<CompatibilityFinding> findings, CompatibilityImpact minimum)
    {
        writer.WriteLine(what + ": " + Verdict(findings));
        CompatibilityFinding[] listed = [.. findings.Where(f => f.Impact >= minimum).OrderByDescending(f => f.Impact)];
        foreach (var finding in listed)
        {
            writer.WriteLine("  " + finding.ToDisplayString());
        }

        writer.WriteLine();
        writer.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0} change(s): {1} breaking, {2} to review, {3} extension(s), {4} editorial.",
            findings.Count,
            Count(findings, CompatibilityImpact.Breaking),
            Count(findings, CompatibilityImpact.Review),
            Count(findings, CompatibilityImpact.Extension),
            Count(findings, CompatibilityImpact.Editorial)));
    }

    /// <summary>Writes the JSON report: both files, the counts and the listed changes.</summary>
    public static void WriteJson(TextWriter writer, CompatibilityResult result, CompatibilityImpact minimum)
    {
        var payload = new
        {
            baseline = result.Baseline,
            candidate = result.Candidate,
            compatible = Count(result.Findings, CompatibilityImpact.Breaking) == 0,
            breaking = Count(result.Findings, CompatibilityImpact.Breaking),
            review = Count(result.Findings, CompatibilityImpact.Review),
            extension = Count(result.Findings, CompatibilityImpact.Extension),
            editorial = Count(result.Findings, CompatibilityImpact.Editorial),
            findings = Listed(result.Findings),
            configurations = result.Configurations.Count == 0 ? null : result.Configurations.Select(c => new
            {
                file = c.File,
                compatible = Count(c.Findings, CompatibilityImpact.Breaking) == 0,
                breaking = Count(c.Findings, CompatibilityImpact.Breaking),
                review = Count(c.Findings, CompatibilityImpact.Review),
                extension = Count(c.Findings, CompatibilityImpact.Extension),
                editorial = Count(c.Findings, CompatibilityImpact.Editorial),
                findings = Listed(c.Findings),
            }),
        };

        writer.WriteLine(JsonSerializer.Serialize(payload, Reports.JsonOptions));

        IEnumerable<object> Listed(IReadOnlyList<CompatibilityFinding> findings) => findings.Where(f => f.Impact >= minimum).Select(f => new
        {
            code = f.Rule.Id,
            impact = f.Impact,
            address = f.Address.Length > 0 ? f.Address : null,
            name = f.Name,
            attribute = f.Attribute,
            baseline = f.Attribute is null ? null : f.Baseline,
            candidate = f.Attribute is null ? null : f.Candidate,
            title = f.Rule.Title,
            reason = f.Rule.Reason,
            affected = Affected(f.Rule),
        });
    }

    /// <summary>
    /// Writes a SARIF 2.1.0 log with one run. Every result lies in the candidate, the file a pull
    /// request changes; in an EDS or DCF at the line of the entry, or of the object that lost a sub-object.
    /// With configurations, the results are the changes that matter for them, and each names its configuration.
    /// </summary>
    /// <param name="writer">Target.</param>
    /// <param name="result">The changes.</param>
    /// <param name="minimum">Lowest impact to report.</param>
    /// <param name="baseDirectory">Paths below this directory are written as relative URIs.</param>
    public static void WriteSarif(TextWriter writer, CompatibilityResult result, CompatibilityImpact minimum, string baseDirectory)
    {
        var rules = CompatibilityRules.All;
        var index = rules.Select((r, i) => (r.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        var uri = Reports.ToArtifactUri(result.Candidate, baseDirectory);
        var lines = CompatibilityCommand.IsXml(result.Candidate) ? null : EntryLines.Of(File.ReadLines(result.Candidate));

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, Reports.WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("$schema", Reports.SarifSchema);
            json.WriteString("version", "2.1.0");
            json.WriteStartArray("runs");
            json.WriteStartObject();
            json.WriteStartObject("tool");
            json.WriteStartObject("driver");
            json.WriteString("name", "edsdcf-check");
            json.WriteString("version", Reports.ToolVersion);
            json.WriteString("informationUri", Reports.InformationUri);
            json.WriteStartArray("rules");
            foreach (var rule in rules)
            {
                WriteRule(json, rule);
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndObject();
            json.WriteStartArray("results");
            var results = result.Configurations.Count == 0
                ? result.Findings.Where(f => f.Impact >= minimum).Select(f => (File: (string?)null, Finding: f))
                : result.Configurations.SelectMany(c => c.Findings.Where(f => f.Impact >= CompatibilityImpact.Review).Select(f => (File: (string?)c.File, Finding: f)));
            foreach (var (file, finding) in results)
            {
                WriteResult(json, finding, file, uri, index[finding.Rule.Id], lines?.Find(finding));
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndArray();
            json.WriteEndObject();
        }

        writer.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }

    /// <summary>Writes the rules as a text table or, with <paramref name="json"/>, as a JSON array.</summary>
    public static void WriteRules(TextWriter writer, bool json)
    {
        if (json)
        {
            var payload = CompatibilityRules.All.Select(r => new
            {
                id = r.Id,
                impact = r.Impact,
                title = r.Title,
                reason = r.Reason,
                affected = Affected(r),
            });
            writer.WriteLine(JsonSerializer.Serialize(payload, Reports.JsonOptions));
            return;
        }

        foreach (var rule in CompatibilityRules.All)
        {
            writer.WriteLine(rule.Id + "  " + Text(rule.Impact).PadRight(9) + "  " + rule.Title + ". " + rule.Reason);
        }
    }

    private static void WriteRule(Utf8JsonWriter json, CompatibilityRule rule)
    {
        json.WriteStartObject();
        json.WriteString("id", rule.Id);
        json.WriteStartObject("shortDescription");
        json.WriteString("text", rule.Title);
        json.WriteEndObject();
        json.WriteStartObject("fullDescription");
        json.WriteString("text", rule.Reason);
        json.WriteEndObject();
        json.WriteStartObject("defaultConfiguration");
        json.WriteString("level", Level(rule.Impact));
        json.WriteEndObject();
        json.WriteStartObject("properties");
        json.WriteString("impact", Text(rule.Impact));
        json.WriteStartArray("affected");
        foreach (var audience in Affected(rule))
        {
            json.WriteStringValue(audience);
        }

        json.WriteEndArray();
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteResult(Utf8JsonWriter json, CompatibilityFinding finding, string? configuration, string uri, int ruleIndex, int? line)
    {
        var place = finding.Address.Length > 0 ? finding.Address : finding.Name;
        json.WriteStartObject();
        json.WriteString("ruleId", finding.Rule.Id);
        json.WriteNumber("ruleIndex", ruleIndex);
        json.WriteString("level", Level(finding.Impact));
        json.WriteStartObject("message");
        json.WriteString("text", (configuration is null ? string.Empty : configuration + ": ") + place + (finding.Index is null ? string.Empty : " " + finding.Name) + ": " + finding.Change + ". " + finding.Rule.Reason);
        json.WriteEndObject();
        json.WriteStartArray("locations");
        json.WriteStartObject();
        json.WriteStartObject("physicalLocation");
        json.WriteStartObject("artifactLocation");
        json.WriteString("uri", uri);
        json.WriteEndObject();
        if (line is { } number)
        {
            json.WriteStartObject("region");
            json.WriteNumber("startLine", number);
            json.WriteEndObject();
        }

        json.WriteEndObject();
        json.WriteStartArray("logicalLocations");
        json.WriteStartObject();
        json.WriteString("name", finding.Attribute ?? place);
        json.WriteString("fullyQualifiedName", finding.Attribute is null ? place : place + "/" + finding.Attribute);
        json.WriteString("kind", finding.Attribute is null ? "object" : "member");
        json.WriteEndObject();
        json.WriteEndArray();
        json.WriteEndObject();
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static string Verdict(IReadOnlyList<CompatibilityFinding> findings)
        => Count(findings, CompatibilityImpact.Breaking) > 0 ? "NOT COMPATIBLE"
            : Count(findings, CompatibilityImpact.Review) > 0 ? "REVIEW NEEDED"
            : "COMPATIBLE";

    private static int Count(IReadOnlyList<CompatibilityFinding> findings, CompatibilityImpact impact) => findings.Count(f => f.Impact == impact);

    private static string Text(CompatibilityImpact impact) => impact.ToString().ToLowerInvariant();

    private static string Level(CompatibilityImpact impact) => impact switch
    {
        CompatibilityImpact.Breaking => "error",
        CompatibilityImpact.Review => "warning",
        _ => "note",
    };

    private static string[] Affected(CompatibilityRule rule)
        => [.. Enum.GetValues<CompatibilityAudience>()
            .Where(a => a != CompatibilityAudience.None && rule.Affected.HasFlag(a))
            .Select(a => JsonNamingPolicy.CamelCase.ConvertName(a.ToString()))];
}
