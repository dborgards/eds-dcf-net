namespace EdsDcfNet.Validation;

/// <summary>Requirement for an individual index under the selected static profile rules.</summary>
public enum CanOpenProfileRequirement
{
    /// <summary>The profile recognises this index without requiring it individually.</summary>
    Optional,

    /// <summary>The profile checker reports PRF001.object-missing when this object is absent.</summary>
    Required,
}

/// <summary>One object recognised by a device profile in the supplied EDS or DCF.</summary>
public sealed class CanOpenProfileObject
{
    internal CanOpenProfileObject(ushort index, ushort profile, CanOpenProfileRequirement requirement, bool isPresent)
    {
        Index = index;
        Profile = profile;
        Requirement = requirement;
        IsPresent = isPresent;
    }

    /// <summary>Actual object index including any logical-device offset.</summary>
    public ushort Index { get; }

    /// <summary>Decimal profile number of the rule set that describes this object.</summary>
    public ushort Profile { get; }

    /// <summary>Requirement evaluated for the supplied document.</summary>
    public CanOpenProfileRequirement Requirement { get; }

    /// <summary>Whether the object section exists, independently of its validity or object-list entry.</summary>
    public bool IsPresent { get; }
}

/// <summary>Describes the object requirements evaluated by the static EDS and DCF profile checker.</summary>
public static class CanOpenDeviceProfiles
{
    /// <summary>Decimal profile numbers with an implemented rule set.</summary>
    public static IReadOnlyList<ushort> Supported { get; } = Array.AsReadOnly<ushort>([401, 402, 404, 406, 408]);

    /// <summary>Describes known profile objects in EDS or DCF text, ordered by index and profile.</summary>
    /// <param name="content">Complete INI source text.</param>
    /// <param name="format">EDS or DCF. DCF also uses configured parameter values.</param>
    /// <param name="profileNumberOverride">Optional profile number to apply to every logical device.</param>
    /// <param name="cancellationToken">Token observed during parsing and profile checks.</param>
    /// <returns>A read-only snapshot. An unsupported profile contributes no objects.</returns>
    /// <remarks>
    /// Absent required objects correspond to PRF001.object-missing before severity overrides.
    /// Optional entries include alternatives that cannot individually be required. Run
    /// <see cref="CanOpenIniValidator"/> with profile validation for unresolved conditions,
    /// invalid values, required sub-indices and constraints on groups of alternatives.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is unknown.</exception>
    public static IReadOnlyList<CanOpenProfileObject> DescribeString(string content, CanOpenIniFormat format,
        ushort? profileNumberOverride = null, CancellationToken cancellationToken = default)
    {
        CanOpenIniValidator.ThrowIfNull(content);
        if (format is not (CanOpenIniFormat.Eds or CanOpenIniFormat.Dcf))
            throw new ArgumentOutOfRangeException(nameof(format));

        const string file = "<memory>";
        using var reader = new StringReader(content);
        var issues = new List<IniValidationIssue>();
        var document = RawIniDocument.Parse(reader, file, issues, cancellationToken);
        var objects = new ProfileObjectSet();
        new ProfileChecker(file, document, format == CanOpenIniFormat.Dcf, issues, cancellationToken, objects)
            .Run(profileNumberOverride);
        return objects.Snapshot(document);
    }

    /// <summary>Describes profile objects using a DCF flag. See the format overload for the evaluation rules.</summary>
    /// <param name="content">Complete INI source text.</param>
    /// <param name="isDcf">True for DCF, false for EDS.</param>
    /// <param name="profileNumberOverride">Optional profile number to apply to every logical device.</param>
    /// <param name="cancellationToken">Token observed during parsing and profile checks.</param>
    /// <returns>A read-only snapshot ordered by index and profile.</returns>
    public static IReadOnlyList<CanOpenProfileObject> DescribeString(string content, bool isDcf,
        ushort? profileNumberOverride = null, CancellationToken cancellationToken = default)
        => DescribeString(content, isDcf ? CanOpenIniFormat.Dcf : CanOpenIniFormat.Eds, profileNumberOverride, cancellationToken);
}

// A node-wide object may be seen by several devices. A requirement always wins over a table entry.
internal sealed class ProfileObjectSet
{
    private readonly Dictionary<(ushort Index, ushort Profile), CanOpenProfileRequirement> _entries = new();

    internal void Record(ushort profile, int index, bool required)
    {
        var key = (checked((ushort)index), profile);
        if (required || !_entries.ContainsKey(key))
            _entries[key] = required ? CanOpenProfileRequirement.Required : CanOpenProfileRequirement.Optional;
    }

    internal IReadOnlyList<CanOpenProfileObject> Snapshot(RawIniDocument document) =>
        _entries.OrderBy(pair => pair.Key.Index).ThenBy(pair => pair.Key.Profile)
            .Select(pair => new CanOpenProfileObject(pair.Key.Index, pair.Key.Profile, pair.Value,
                document.Get(ProfileCheckContext.Hex(pair.Key.Index)) is not null))
            .ToList().AsReadOnly();
}
