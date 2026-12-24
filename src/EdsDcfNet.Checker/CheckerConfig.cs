namespace EdsDcfNet.Checker;

using EdsDcfNet.Validation;

/// <summary>
/// Severity overrides and path globs for <c>edsdcf-check</c>: the <c>--config</c> file, read by
/// <see cref="CanOpenValidationConfiguration"/>, plus the <c>--severity</c> options.
/// </summary>
/// <remarks>
/// <code>
/// {
///   "severity": { "VAL005": "none", "INI003": "error" },
///   "exclude": [ "vendor/**" ],
///   "overrides": [
///     { "files": [ "legacy/*.eds" ], "severity": { "OBJ010": "warning" } }
///   ]
/// }
/// </code>
/// Globs are matched case-insensitively against the path relative to the config file directory,
/// with <c>/</c> as separator: <c>*</c> matches within one path segment, <c>**</c> across segments,
/// <c>?</c> one character. Later entries win: <c>severity</c>, then each matching override in order,
/// then <c>--severity</c> on the command line.
/// </remarks>
public sealed class CheckerConfig
{
    private readonly Dictionary<string, IniValidationSeverity?> _commandLine = new(StringComparer.OrdinalIgnoreCase);
    private CanOpenValidationConfiguration _configuration = CanOpenValidationConfiguration.Empty;

    /// <summary>Loads a config file. Throws <see cref="FormatException"/> for invalid content.</summary>
    public static CheckerConfig Load(string path, string json)
    {
        try
        {
            return new CheckerConfig
            {
                _configuration = CanOpenValidationConfiguration.Parse(json, Path.GetDirectoryName(Path.GetFullPath(path))!),
            };
        }
        catch (FormatException ex) when (ex.Message.StartsWith("Unknown rule '", StringComparison.Ordinal))
        {
            throw new FormatException(ex.Message + RuleListHint, ex);
        }
    }

    /// <summary>Adds a <c>--severity ID=level</c> override. Throws <see cref="FormatException"/> when invalid.</summary>
    public void AddCommandLineOverride(string value)
    {
        var separator = value.IndexOf('=', StringComparison.Ordinal);
        if (separator <= 0)
        {
            throw new FormatException("Expected ID=error|warning|none, got '" + value + "'.");
        }

        var id = value[..separator].Trim();
        _commandLine[CheckRule(id)] = ParseLevel(value[(separator + 1)..].Trim(), id);
    }

    /// <summary>Whether <paramref name="file"/> matches an <c>exclude</c> glob.</summary>
    public bool IsExcluded(string file) => _configuration.IsExcluded(file);

    /// <summary>The validation options for one file, with every override that applies to it.</summary>
    public CanOpenIniValidationOptions OptionsFor(string file, bool runLibrary)
        => OptionsFor(file, runLibrary, false, null);

    /// <summary>Builds file-specific options, including the explicitly selected profile pass.</summary>
    public CanOpenIniValidationOptions OptionsFor(string file, bool runLibrary, bool profiles, ushort? profileNumber)
        => OptionsFor(file, runLibrary, profiles, profileNumber, null);

    /// <summary>Builds file-specific options, including the EDS a DCF is checked against.</summary>
    internal CanOpenIniValidationOptions OptionsFor(string file, bool runLibrary, bool profiles, ushort? profileNumber, DataSheet? dataSheet)
    {
        // The command-line overrides are the options' own, so they win over the config file.
        var commandLine = new CanOpenIniValidationOptions
        {
            SeverityOverrides = _commandLine,
            IncludeReaderDiagnostics = runLibrary,
            IncludeModelValidation = runLibrary,
            IncludeProfileValidation = profiles,
            ProfileNumberOverride = profileNumber,
            DataSheet = dataSheet?.Model,
            DataSheetName = dataSheet?.Name,
        };
        return _configuration.Apply(file, commandLine);
    }

    private const string RuleListHint = " Use --list-rules to see all rules.";

    private static string CheckRule(string id) =>
        CanOpenValidationRuleCatalog.TryGet(id, out var rule)
            ? rule.Id
            : throw new FormatException("Unknown rule '" + id + "'." + RuleListHint);

    private static IniValidationSeverity? ParseLevel(string level, string id) =>
        level.ToLowerInvariant() switch
        {
            "error" => IniValidationSeverity.Error,
            "warning" => IniValidationSeverity.Warning,
            "none" => null,
            _ => throw new FormatException("Severity of '" + id + "' must be error, warning or none, got '" + level + "'."),
        };
}
