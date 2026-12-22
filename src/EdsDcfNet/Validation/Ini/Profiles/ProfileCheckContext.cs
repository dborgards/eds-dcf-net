namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>Source access and diagnostics shared by independent profile rule sets.</summary>
internal sealed class ProfileCheckContext
{
    private readonly string _file;
    private readonly List<IniValidationIssue> _issues;
    private readonly HashSet<uint> _optional = new();
    private readonly bool _isDcf;
    private readonly ProfileDescription? _description;

    internal ProfileCheckContext(string file, RawIniDocument document, bool isDcf, List<IniValidationIssue> issues, CancellationToken token,
        ProfileDescription? description = null)
    {
        _file = file;
        Document = document;
        _isDcf = isDcf;
        _issues = issues;
        _description = description;
        Token = token;
    }

    internal void ReadObjectLists()
    {
        if (Document.Get("OptionalObjects") is { } optional)
        {
            foreach (var entry in optional.Entries.Values)
            {
                Token.ThrowIfCancellationRequested();
                if (!entry.Key.Equals("SupportedObjects", StringComparison.OrdinalIgnoreCase) && Number(entry.Value) is { } index)
                    _optional.Add(index);
            }
        }
    }

    internal RawIniDocument Document { get; }
    internal CancellationToken Token { get; }
    internal bool IsDcf => _isDcf;

    internal IEnumerable<(int Index, RawSection Section)> Objects(int first, int last)
    {
        foreach (var section in Document.Sections.Values)
        {
            Token.ThrowIfCancellationRequested();
            if (section.Name.Length == 4 && int.TryParse(section.Name, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out var index) && index >= first && index <= last)
                yield return (index, section);
        }
    }

    internal void CheckReserved(IReadOnlyList<ushort> indices, int offset, string profile)
    {
        foreach (var index in indices)
        {
            Token.ThrowIfCancellationRequested();
            if (Document.Get(Hex(index + offset)) is { } section)
                Add("PRF002.reserved-index", section, null, profile + " reserves object index " + Hex(index) + "h in this logical device.");
        }
    }

    internal void CheckListing(int index, RawSection section)
    {
        if (!_optional.Contains((uint)index))
            Add("PRF002.optional-list-required", section, null, "Profile object " + Hex(index) + "h must be listed in [OptionalObjects] (including conditionally required profile objects).");
    }

    internal void CheckNumber(RawSection section, string key, uint expected, uint? absentDefault = null)
    {
        var value = section.GetValue(key);
        var actual = value is null ? absentDefault : Number(value);
        if (actual != expected)
            Add(key switch
            {
                "DataType" => "PRF002.data-type",
                "ObjectType" => "PRF002.object-type",
                "CompactSubObj" => "PRF002.compact-count",
                _ => "PRF002.default-value",
            }, section, key, string.Format(CultureInfo.InvariantCulture, "Profile expects {0}={1}.", key, expected));
    }

    /// <summary>
    /// Checks a PDO mapping flag with the boolean spellings the EDS/DCF reader accepts
    /// (0, 1, true, false, yes, no, 0x0, 0x1). An absent or empty entry uses
    /// <paramref name="absentDefault"/>; any other token is reported as a mismatch.
    /// </summary>
    internal void CheckBoolean(RawSection section, string key, bool expected, bool absentDefault = false)
    {
        var value = section.GetValue(key);
        bool? actual = value is null ? absentDefault : Boolean(value);
        if (actual != expected)
            Add(key == "PDOMapping" ? "PRF002.pdo-mapping" : "PRF002.srdo-mapping", section, key, string.Format(CultureInfo.InvariantCulture, "Profile expects {0}={1}.", key, expected ? 1 : 0));
    }

    internal static bool? Boolean(string value)
    {
        value = value.Trim();
        if (value == "1" ||
            value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("0x1", StringComparison.OrdinalIgnoreCase))
            return true;
        if (value == "0" ||
            value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("no", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("0x0", StringComparison.OrdinalIgnoreCase))
            return false;
        return null;
    }

    internal void CheckAccess(RawSection section, string expected)
    {
        if (!string.Equals(section.GetValue("AccessType"), expected, StringComparison.OrdinalIgnoreCase))
            Add("PRF002.access-type", section, "AccessType", "Profile expects AccessType=" + expected + ".");
    }

    internal string? Value(RawSection? section) => section?.GetValue(ValueKey(section));

    // Keep profile selection unchanged, but never let a DCF's configured function bits
    // override explicitly declared factory capabilities when checking PDO defaults.
    internal static uint? FactoryFunctions(RawSection type, uint? selectedFunctions)
        => type.Get("DefaultValue") is { } entry ? Number(entry.Value) >> 16 : selectedFunctions;

    internal string ValueKey(RawSection? section)
        => _isDcf && section?.GetValue("ParameterValue") is not null ? "ParameterValue" : "DefaultValue";

    /// <summary>Whether optional objects are asked for; collecting them is skipped otherwise.</summary>
    internal bool IsDescribing => _description is not null;

    /// <summary>States that the profile requires an object, and reports it when it is missing.</summary>
    internal void Require(ushort profile, int index, RawSection? source)
    {
        _description?.Require(profile, index);
        if (Document.Get(Hex(index)) is null)
            Add("PRF001.object-missing", source, null, "Required profile object " + Hex(index) + "h is missing.");
    }

    /// <summary>States that one of several indices has to exist; the caller reports it when none does.</summary>
    internal bool RequireOneOf(ushort profile, IReadOnlyList<ushort> indices)
    {
        var present = indices.Where(i => Document.Get(Hex(i)) is not null).ToList();
        if (present.Count == 0)
        {
            _description?.Require(profile, indices[0], indices.Skip(1).ToList().AsReadOnly());
            return false;
        }

        // Every representation the file has belongs to the requirement.
        foreach (var index in present)
            _description?.Require(profile, index);
        return true;
    }

    /// <summary>States that the profile defines an object for this device without requiring it.</summary>
    internal void Allow(ushort profile, int index) => _description?.Allow(profile, index);

    internal void Add(string cause, RawSection? section, string? key, string message)
    {
        var entry = key is null ? null : section?.Get(key);
        _issues.Add(IniValidationIssue.Create(IniValidationSeverity.Warning, cause, _file, entry?.Line ?? section?.Line,
            section?.Name, key, entry?.Value, message));
    }

    internal static (RawSection? List, Dictionary<byte, string>? Keys) ConfiguredValues(
        ProfileCheckContext context, RawSection parent)
    {
        if (!context.IsDcf || context.Document.Get(parent.Name + "Value") is not { } list)
            return default;

        // Like the DCF reader, take the last nonempty entry for each parsed sub-index.
        var keys = new Dictionary<byte, string>();
        foreach (var entry in list.Entries.Values)
        {
            context.Token.ThrowIfCancellationRequested();
            if (SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var sub)
                && !string.IsNullOrEmpty(entry.Value))
                keys[sub] = entry.Key;
        }

        return (list, keys);
    }

    internal (RawSection Section, string Key) EffectiveMember(
        (RawSection? List, Dictionary<byte, string>? Keys) configured, byte sub, RawSection member)
        => configured.Keys?.TryGetValue(sub, out var key) == true
            ? (configured.List!, key) : (member, ValueKey(member));

    internal static uint? CobId(string raw, out bool formula)
    {
        formula = ValueSupport.TrySplitFormula(raw, out var terms, out _);
        if (!formula)
            return Number(raw);
        long value = 0;
        foreach (var (sign, operand) in terms)
        {
            if (Number(operand) is not { } number)
                return null;
            value += sign * (long)number;
        }
        return value is >= 0 and <= uint.MaxValue ? (uint)value : null;
    }

    internal static string Hex(int number) => number.ToString("X", CultureInfo.InvariantCulture);

    internal static uint? Number(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try { return ValueConverter.ParseInteger(value!); }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException) { return null; }
    }

    internal static ulong? LiteralBits(string value, bool signedWord)
    {
        try
        {
            // Some profiles encode signed quantities in an UNSIGNED16 object.
            // Normalize negative decimal values to the same bits as their hex spelling.
            if (signedWord && value.StartsWith('-'))
                return unchecked((ushort)(short)CanOpenValueConverter.Parse(value, CanOpenDataType.Integer16));
            return ValueSupport.ParseOperand(value);
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    internal static bool SameValue(string actual, string expected, ushort type)
    {
        if (string.IsNullOrWhiteSpace(actual))
            return false;
        try
        {
            return ValueSupport.ParseLiteral(actual, type) is { } a && ValueSupport.ParseLiteral(expected, type) is { } e
                && a.CompareTo(e) == 0;
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }
}
