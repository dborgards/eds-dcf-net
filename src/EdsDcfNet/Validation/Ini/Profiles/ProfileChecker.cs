namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Utilities;

/// <summary>Optional source-level profile checks. No transport, model mutation or device claims.</summary>
internal sealed class ProfileChecker
{
    private static readonly ushort[] PrimaryObjects = { 0x6000, 0x6200, 0x6401, 0x6411 };
    private readonly string _file;
    private readonly RawIniDocument _document;
    private readonly bool _isDcf;
    private readonly List<IniValidationIssue> _issues;
    private readonly CancellationToken _token;
    private readonly HashSet<uint> _optional = new();

    internal ProfileChecker(string file, RawIniDocument document, bool isDcf, List<IniValidationIssue> issues, CancellationToken token)
    {
        _file = file;
        _document = document;
        _isDcf = isDcf;
        _issues = issues;
        _token = token;
    }

    internal void Run(ushort? profileOverride)
    {
        _token.ThrowIfCancellationRequested();
        if (_document.Get("OptionalObjects") is { } optional)
        {
            foreach (var entry in optional.Entries.Values)
            {
                _token.ThrowIfCancellationRequested();
                if (!entry.Key.Equals("SupportedObjects", StringComparison.OrdinalIgnoreCase) && Number(entry.Value) is { } index)
                    _optional.Add(index);
            }
        }

        var root = _document.Get("1000");
        var type = Number(Value(root));
        if (type is null)
        {
            Add("PRF004", root, ValueKey(root), "Cannot determine the device profile/function bits from 1000h.");
            if (profileOverride is { } forced)
                CheckDevice(forced, null, 0, root);
            return;
        }

        if (type.Value >> 16 != 0xFFFF)
        {
            Select(type.Value, profileOverride, 0, root);
            return;
        }

        var found = 0;
        var gap = false;
        for (var slot = 0; slot < 8; slot++)
        {
            _token.ThrowIfCancellationRequested();
            var section = _document.Get(Hex(0x67FF + slot * 0x800));
            if (section is null)
            {
                if (slot == 0)
                    Add("PRF001", root, ValueKey(root), "Multiple-device declaration requires 67FFh.");
                gap = true;
                continue;
            }

            if (gap)
                Add("PRF003", section, null, "Logical-device descriptions are not contiguous.");
            var logicalType = Number(Value(section));
            if (logicalType is null || logicalType.Value >> 16 == 0xFFFF)
            {
                Add("PRF004", section, ValueKey(section), "Cannot determine this logical device's function bits.");
                continue;
            }

            found++;
            if (slot == 0 && (logicalType.Value & 0xFFFF) != (type.Value & 0xFFFF))
                Add("PRF003", section, ValueKey(section), "The first logical device disagrees with the profile number in 1000h.");
            Select(logicalType.Value, profileOverride, slot * 0x800, section);
        }

        if (found == 0)
            Add("PRF004", root, ValueKey(root), "No usable logical-device profile description was found.");
        else if (found == 1)
            Add("PRF003", root, ValueKey(root), "Multiple-device declaration describes only one usable logical device.");
    }

    private void Select(uint type, ushort? profileOverride, int offset, RawSection? source)
    {
        var declared = (ushort)(type & 0xFFFF);
        if (profileOverride.HasValue && profileOverride != declared)
            Add("PRF003", source, ValueKey(source), "The explicit profile override differs from the declared profile number.");
        CheckDevice(profileOverride ?? declared, type >> 16, offset, source);
    }

    private void CheckDevice(ushort profile, uint? functions, int offset, RawSection? source)
    {
        if (profile != 401)
        {
            Add("PRF004", source, ValueKey(source), string.Format(CultureInfo.InvariantCulture,
                "Profile {0} has no implemented static rule set; it was not checked.", profile));
            return;
        }

        if (functions is { } flags && (flags & 15) == 0)
            Add("PRF003", source, ValueKey(source), "CiA 401 declares no digital or analogue I/O function.");

        for (var function = 0; function < PrimaryObjects.Length; function++)
        {
            _token.ThrowIfCancellationRequested();
            var index = PrimaryObjects[function] + offset;
            var primary = _document.Get(Hex(index));
            var declared = functions.HasValue && (functions.Value & (1u << function)) != 0;
            if (declared && primary is null)
                Missing(index, source);
            if (primary is not null && functions.HasValue && !declared)
                Add("PRF003", primary, null, Hex(index) + "h is present but its I/O function bit is clear.");
        }

        if (_document.Get(Hex(0x6401 + offset)) is { } analogue && _document.Get(Hex(0x6423 + offset)) is null)
            Missing(0x6423 + offset, analogue);

        foreach (var definition in Cia401Profile.Objects)
        {
            _token.ThrowIfCancellationRequested();
            var index = definition.Index + offset;
            var section = _document.Get(Hex(index));
            if (section is null)
                continue;
            if (!_optional.Contains((uint)index))
                Add("PRF002", section, null, "Profile object " + Hex(index) + "h must be listed in [OptionalObjects] (including conditionally required profile objects).");
            if (definition.Function >= 0 && definition.Index != PrimaryObjects[definition.Function]
                && _document.Get(Hex(PrimaryObjects[definition.Function] + offset)) is null)
                Missing(PrimaryObjects[definition.Function] + offset, section);
            CheckObject(definition, index, section);
            CheckCountCoherence(definition, offset, section);
        }
    }

    private void CheckObject(ProfileObject definition, int index, RawSection section)
    {
        CheckNumber(section, "ObjectType", definition.IsArray ? 8u : 7u, 7);
        if (!definition.IsArray)
        {
            CheckValue(definition, section, 0, false);
            return;
        }

        var compact = Number(section.GetValue("CompactSubObj")) ?? 0;
        var countSection = _document.Get(Hex(index) + "sub0");
        var count = countSection is null ? (compact > 0 ? compact : (uint?)null) : Number(Value(countSection));
        if (countSection is null && compact == 0)
            Add("PRF001", section, null, "Profile array " + Hex(index) + "h requires sub-index 0.");
        if (countSection is not null)
        {
            CheckNumber(countSection, "ObjectType", 7, 7);
            CheckNumber(countSection, "DataType", 5);
            CheckAccess(countSection, "ro");
            CheckNumber(countSection, "PDOMapping", 0, 0);
        }

        if (count.HasValue && (count == 0 || count > definition.MaximumCount))
            Add("PRF003", countSection ?? section, countSection is null ? "CompactSubObj" : ValueKey(countSection),
                "Profile array count is outside its supported channel range.");

        for (var sub = 1; sub <= 254; sub++)
        {
            _token.ThrowIfCancellationRequested();
            var child = _document.Get(Hex(index) + "sub" + Hex(sub));
            var generated = child is null && sub <= compact;
            if (child is null && !generated)
            {
                if (sub == 1)
                    Add("PRF001", section, null, "Profile array " + Hex(index) + "h requires sub-index 1.");
                continue;
            }

            CheckValue(definition, child ?? section, sub, generated);
        }
    }

    private void CheckValue(ProfileObject definition, RawSection section, int subIndex, bool generated)
    {
        if (!generated)
            CheckNumber(section, "ObjectType", 7, 7);
        if (definition.DataType is { } dataType)
            CheckNumber(section, "DataType", dataType);
        CheckAccess(section, definition.Access);
        if (definition.Mapping is { } mapping)
            CheckNumber(section, "PDOMapping", (uint)mapping, 0);
        else if (subIndex > 0 && subIndex <= definition.RequiredMappingThrough)
            CheckNumber(section, "PDOMapping", 1, 0);
        var defaultEntry = section.Get("DefaultValue");
        if (defaultEntry is not null && definition.Default is not null && definition.DataType is { } type
            && !SameValue(defaultEntry.Value, definition.Default, type))
            Add("PRF002", section, "DefaultValue", "Profile fixes DefaultValue to " + definition.Default + ". Configured ParameterValue is checked separately.");
    }

    private void CheckCountCoherence(ProfileObject definition, int offset, RawSection section)
    {
        if (definition.CountPeer is not { } peer)
            return;
        var primary = _document.Get(Hex(peer + offset));
        if (primary is null)
            return;
        var count = Count(section);
        var primaryCount = Count(primary);
        if (count.HasValue && primaryCount.HasValue && count != primaryCount)
            Add("PRF003", section, null, "Channel count differs from related object " + Hex(peer + offset) + "h; check the device's channel description.");
    }

    private uint? Count(RawSection section)
        => _document.Get(section.Name + "sub0") is { } sub ? Number(Value(sub)) : Number(section.GetValue("CompactSubObj"));

    private void CheckNumber(RawSection section, string key, uint expected, uint? absentDefault = null)
    {
        var value = section.GetValue(key);
        var actual = value is null ? absentDefault : Number(value);
        if (actual != expected)
            Add("PRF002", section, key, string.Format(CultureInfo.InvariantCulture, "Profile expects {0}={1}.", key, expected));
    }

    private void CheckAccess(RawSection section, string expected)
    {
        if (!string.Equals(section.GetValue("AccessType"), expected, StringComparison.OrdinalIgnoreCase))
            Add("PRF002", section, "AccessType", "Profile expects AccessType=" + expected + ".");
    }

    private string? Value(RawSection? section) => section?.GetValue(ValueKey(section));

    private string ValueKey(RawSection? section)
        => _isDcf && section?.GetValue("ParameterValue") is not null ? "ParameterValue" : "DefaultValue";

    private void Missing(int index, RawSection? source)
        => Add("PRF001", source, null, "Required profile object " + Hex(index) + "h is missing.");

    private void Add(string code, RawSection? section, string? key, string message)
    {
        var entry = key is null ? null : section?.Get(key);
        _issues.Add(new(IniValidationSeverity.Warning, code, _file, entry?.Line ?? section?.Line,
            section?.Name, key, entry?.Value, message));
    }

    private static string Hex(int number) => number.ToString("X", CultureInfo.InvariantCulture);

    private static uint? Number(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try { return ValueConverter.ParseInteger(value!); }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException) { return null; }
    }

    private static bool SameValue(string actual, string expected, ushort type)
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
