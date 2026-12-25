namespace EdsDcfNet.Validation;

using System.Text;
using EdsDcfNet.Utilities;

/// <summary>
/// Severity overrides and path globs read from an <c>edsdcf-check.json</c> file, the same file the
/// <c>edsdcf-check</c> tool reads with <c>--config</c>. Use it to judge a file exactly like the tool.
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
/// <para>
/// Severity values are <c>error</c>, <c>warning</c> or <c>none</c> (case-insensitive; <c>none</c> turns
/// the rule off). Rule ids are checked against <see cref="CanOpenValidationRuleCatalog"/>.
/// Comments (<c>//</c> and <c>/* */</c>) and trailing commas are allowed.
/// </para>
/// <para>
/// Globs are matched case-insensitively against the path relative to <see cref="BaseDirectory"/>,
/// with <c>/</c> as separator, or against the full path when the file is not below that directory.
/// <c>*</c> matches within one path segment, <c>**</c> across segments, <c>**/</c> also matches no
/// directory at all, and <c>?</c> matches one character that is not <c>/</c>. A backslash in a glob
/// counts as <c>/</c>. Later entries win: <c>severity</c>, then each matching override in order.
/// </para>
/// An instance is immutable and safe to share between threads.
/// </remarks>
public sealed class CanOpenValidationConfiguration
{
    /// <summary>The file name <see cref="FindFile"/> looks for.</summary>
    public const string DefaultFileName = "edsdcf-check.json";

    private readonly Dictionary<string, IniValidationSeverity?> _severity;
    private readonly GlobSet _exclude;
    private readonly List<OverrideRule> _overrides;

    private CanOpenValidationConfiguration(
        string baseDirectory,
        Dictionary<string, IniValidationSeverity?> severity,
        GlobSet exclude,
        List<OverrideRule> overrides)
    {
        BaseDirectory = baseDirectory;
        _severity = severity;
        _exclude = exclude;
        _overrides = overrides;
    }

    /// <summary>Gets a configuration without rules. It excludes nothing and overrides nothing.</summary>
    public static CanOpenValidationConfiguration Empty { get; } = new(
        string.Empty,
        new Dictionary<string, IniValidationSeverity?>(StringComparer.OrdinalIgnoreCase),
        new GlobSet(new List<Glob>()),
        new List<OverrideRule>());

    /// <summary>Gets the full path of the directory that globs are relative to. Empty for <see cref="Empty"/>.</summary>
    public string BaseDirectory { get; }

    /// <summary>Reads a configuration from JSON text.</summary>
    /// <param name="json">The JSON text. A leading byte order mark is ignored.</param>
    /// <param name="baseDirectory">The directory that globs are relative to, usually the directory of the file.</param>
    /// <returns>The configuration.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> or <paramref name="baseDirectory"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The text is not valid JSON or does not follow the configuration format.</exception>
    public static CanOpenValidationConfiguration Parse(string json, string baseDirectory)
    {
        ThrowIfNull(json, nameof(json));
        ThrowIfNull(baseDirectory, nameof(baseDirectory));

        var root = JsonText.Parse(json);
        if (root is not JsonObject document)
            throw new FormatException("The config must be a JSON object.");

        var severity = new Dictionary<string, IniValidationSeverity?>(StringComparer.OrdinalIgnoreCase);
        var exclude = new List<Glob>();
        var overrides = new List<OverrideRule>();

        foreach (var property in document.Properties)
        {
            switch (property.Key)
            {
                case "severity":
                    ReadSeverity(property.Value, "severity", severity);
                    break;
                case "exclude":
                    exclude.AddRange(ReadGlobs(property.Value, "exclude"));
                    break;
                case "overrides":
                    ReadOverrides(property.Value, overrides);
                    break;
                default:
                    throw new FormatException("Unknown property '" + property.Key + "'.");
            }
        }

        return new CanOpenValidationConfiguration(
            Path.GetFullPath(baseDirectory), severity, new GlobSet(exclude), overrides);
    }

    /// <summary>Reads a configuration file. Its directory becomes <see cref="BaseDirectory"/>.</summary>
    /// <param name="path">The file to read, UTF-8 with or without a byte order mark.</param>
    /// <returns>The configuration.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The content is invalid.</exception>
    /// <exception cref="IOException">The file cannot be read; I/O exceptions such as <see cref="FileNotFoundException"/> are not caught.</exception>
    public static CanOpenValidationConfiguration LoadFile(string path)
    {
        ThrowIfNull(path, nameof(path));

        var full = Path.GetFullPath(path);
        var json = File.ReadAllText(full, new UTF8Encoding(false));
        return Parse(json, Path.GetDirectoryName(full)!);
    }

    /// <summary>
    /// Looks for <see cref="DefaultFileName"/> in the directory of <paramref name="deviceFilePath"/>,
    /// then in each parent directory up to the root.
    /// </summary>
    /// <param name="deviceFilePath">A file, or a directory to start in. The path need not exist.</param>
    /// <returns>The full path of the nearest configuration file, or <see langword="null"/> when there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="deviceFilePath"/> is <see langword="null"/>.</exception>
    public static string? FindFile(string deviceFilePath)
    {
        ThrowIfNull(deviceFilePath, nameof(deviceFilePath));

        var full = Path.GetFullPath(deviceFilePath);
        var directory = Directory.Exists(full) ? full : Path.GetDirectoryName(full);
        while (!string.IsNullOrEmpty(directory))
        {
            var candidate = Path.Combine(directory, DefaultFileName);
            if (File.Exists(candidate))
                return candidate;

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }

    /// <summary>Gets whether <paramref name="file"/> matches an <c>exclude</c> glob.</summary>
    /// <param name="file">The path of the device file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    public bool IsExcluded(string file)
    {
        ThrowIfNull(file, nameof(file));

        return _exclude.Count > 0 && _exclude.IsMatch(Candidate(file));
    }

    /// <summary>
    /// Gets the severity overrides for one file: the top-level <c>severity</c>, then each matching
    /// override in order. Keys are canonical rule ids and compare case-insensitively; a
    /// <see langword="null"/> value turns the rule off.
    /// </summary>
    /// <param name="file">The path of the device file.</param>
    /// <returns>A new dictionary that the caller may keep.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    public IReadOnlyDictionary<string, IniValidationSeverity?> GetSeverityOverrides(string file)
    {
        ThrowIfNull(file, nameof(file));

        var merged = new Dictionary<string, IniValidationSeverity?>(_severity, StringComparer.OrdinalIgnoreCase);
        if (_overrides.Count > 0)
        {
            var candidate = Candidate(file);
            foreach (var rule in _overrides)
            {
                if (!rule.Files.IsMatch(candidate))
                    continue;

                foreach (var pair in rule.Severity)
                    merged[pair.Key] = pair.Value;
            }
        }

        return merged;
    }

    /// <summary>
    /// Returns a copy of <paramref name="options"/> whose <see cref="CanOpenIniValidationOptions.SeverityOverrides"/>
    /// start with <see cref="GetSeverityOverrides"/> for <paramref name="file"/>; the overrides already in
    /// <paramref name="options"/> are applied on top and win. All other properties are unchanged.
    /// </summary>
    /// <param name="file">The path of the device file.</param>
    /// <param name="options">The options to start from; it is not modified.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    public CanOpenIniValidationOptions Apply(string file, CanOpenIniValidationOptions options)
    {
        ThrowIfNull(file, nameof(file));
        ThrowIfNull(options, nameof(options));

        var merged = new Dictionary<string, IniValidationSeverity?>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in GetSeverityOverrides(file))
            merged[pair.Key] = pair.Value;
        foreach (var pair in options.SeverityOverrides)
            merged[pair.Key] = pair.Value;

        // Keep this list in step with the properties of CanOpenIniValidationOptions.
        return new CanOpenIniValidationOptions
        {
            IncludeProfileValidation = options.IncludeProfileValidation,
            ProfileNumberOverride = options.ProfileNumberOverride,
            SeverityOverrides = merged,
            IncludeReaderDiagnostics = options.IncludeReaderDiagnostics,
            IncludeModelValidation = options.IncludeModelValidation,
            DataSheet = options.DataSheet,
            DataSheetName = options.DataSheetName,
        };
    }

    /// <summary>The path a glob is matched against: relative to the base directory with <c>/</c>, or the full path.</summary>
    private string Candidate(string file)
    {
        var full = Path.GetFullPath(file);
        return (RelativeBelow(BaseDirectory, full) ?? full).Replace('\\', '/');
    }

    /// <summary>The part of <paramref name="full"/> below <paramref name="baseDirectory"/>, or <see langword="null"/>.</summary>
    internal static string? RelativeBelow(string baseDirectory, string full)
    {
        var root = baseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return full.Length > root.Length && full.StartsWith(root, comparison) ? full.Substring(root.Length) : null;
    }

    private static void ThrowIfNull(object? value, string parameterName)
    {
        if (value == null)
            throw new ArgumentNullException(parameterName);
    }

    private static void ReadOverrides(object? value, List<OverrideRule> overrides)
    {
        if (value is not List<object?> entries)
            throw new FormatException("'overrides' must be an array.");

        foreach (var entry in entries)
        {
            if (entry is not JsonObject obj ||
                !obj.TryGetLast("files", out var files) ||
                !obj.TryGetLast("severity", out var severity))
            {
                throw new FormatException("Each override needs 'files' and 'severity'.");
            }

            foreach (var property in obj.Properties)
            {
                if (property.Key is not ("files" or "severity"))
                    throw new FormatException("Unknown override property '" + property.Key + "'.");
            }

            var map = new Dictionary<string, IniValidationSeverity?>(StringComparer.OrdinalIgnoreCase);
            ReadSeverity(severity, "overrides[].severity", map);
            overrides.Add(new OverrideRule(new GlobSet(ReadGlobs(files, "overrides[].files")), map));
        }
    }

    private static List<Glob> ReadGlobs(object? value, string name)
    {
        if (value is not List<object?> items)
            throw new FormatException("'" + name + "' must be an array of globs.");

        var globs = new List<Glob>();
        foreach (var item in items)
        {
            if (item is not string text || string.IsNullOrWhiteSpace(text))
                throw new FormatException("'" + name + "' must contain non-empty strings.");

            globs.Add(new Glob(text));
        }

        return globs;
    }

    private static void ReadSeverity(object? value, string name, Dictionary<string, IniValidationSeverity?> target)
    {
        if (value is not JsonObject map)
            throw new FormatException("'" + name + "' must map rule ids to error, warning or none.");

        foreach (var property in map.Properties)
        {
            if (property.Value is not string level)
                throw new FormatException("Severity of '" + property.Key + "' must be error, warning or none.");

            target[CheckRule(property.Key)] = ParseLevel(level, property.Key);
        }
    }

    private static string CheckRule(string id) =>
        CanOpenValidationRuleCatalog.TryGet(id, out var rule)
            ? rule.Id
            : throw new FormatException("Unknown rule '" + id + "'.");

    private static IniValidationSeverity? ParseLevel(string level, string id) =>
        level.ToLowerInvariant() switch
        {
            "error" => IniValidationSeverity.Error,
            "warning" => IniValidationSeverity.Warning,
            "none" => null,
            _ => throw new FormatException("Severity of '" + id + "' must be error, warning or none, got '" + level + "'."),
        };

    private sealed class OverrideRule
    {
        internal OverrideRule(GlobSet files, Dictionary<string, IniValidationSeverity?> severity)
        {
            Files = files;
            Severity = severity;
        }

        internal GlobSet Files { get; }

        internal Dictionary<string, IniValidationSeverity?> Severity { get; }
    }

    private sealed class GlobSet
    {
        private readonly List<Glob> _globs;

        internal GlobSet(List<Glob> globs) => _globs = globs;

        internal int Count => _globs.Count;

        internal bool IsMatch(string candidate)
        {
            foreach (var glob in _globs)
            {
                if (glob.IsMatch(candidate))
                    return true;
            }

            return false;
        }
    }
}
