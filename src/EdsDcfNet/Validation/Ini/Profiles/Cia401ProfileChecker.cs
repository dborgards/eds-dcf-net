namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Models;
using static ProfileCheckContext;

/// <summary>CiA 312-2 v1.0.0 static I/O rules; not shared with other profiles.</summary>
internal sealed class Cia401ProfileChecker
{
    private static readonly ushort[] PrimaryObjects = { 0x6000, 0x6200, 0x6401, 0x6411 };
    private static readonly HashSet<int> KnownObjects = new(Cia401Profile.Objects.Select(o => (int)o.Index));
    private readonly ProfileCheckContext _context;

    internal Cia401ProfileChecker(ProfileCheckContext context) => _context = context;

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        // CiA 401-1 Tables 2 and 3. Other parts of CiA 401 can assign additional indices.
        if (functions is { } flags)
        {
            if ((flags & 15) == 0)
                _context.Add("PRF003", source, _context.ValueKey(source), "CiA 401 declares no digital or analogue I/O function.");
            if ((flags & 0x70) != 0 || flags >> 8 is >= 8 and <= 128)
                _context.Add("PRF003", source, _context.ValueKey(source), "CiA 401 device type uses reserved function bits.");
            if (flags >> 8 == 0)
                CheckReservedIndices(offset);
            else if (flags >> 8 is < 8 or > 128)
                _context.Add("PRF004", source, _context.ValueKey(source), "Only the generic CiA 401-1 functions of this module are checked.");
        }

        var missing = new HashSet<int>();
        for (var function = 0; function < PrimaryObjects.Length; function++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var index = PrimaryObjects[function] + offset;
            var primary = _context.Document.Get(Hex(index));
            var declared = functions.HasValue && (functions.Value & (1u << function)) != 0;
            if (declared && primary is null)
            {
                missing.Add(function);
                _context.Missing(index, source);
            }
            if (primary is not null && functions.HasValue && !declared)
                _context.Add("PRF003", primary, null, Hex(index) + "h is present but its I/O function bit is clear.");
        }

        if (_context.Document.Get(Hex(0x6401 + offset)) is { } analogue && _context.Document.Get(Hex(0x6423 + offset)) is null)
            _context.Missing(0x6423 + offset, analogue);

        foreach (var definition in Cia401Profile.Objects)
        {
            _context.Token.ThrowIfCancellationRequested();
            var index = definition.Index + offset;
            var section = _context.Document.Get(Hex(index));
            if (section is null)
                continue;
            _context.CheckListing(index, section);
            if (definition.Function >= 0 && definition.Index != PrimaryObjects[definition.Function]
                && _context.Document.Get(Hex(PrimaryObjects[definition.Function] + offset)) is null && missing.Add(definition.Function))
                _context.Missing(PrimaryObjects[definition.Function] + offset, section);
            CheckObject(definition, index, section);
            CheckCountCoherence(definition, offset, section);
        }

        if (source is not null && FactoryFunctions(source, functions) is { } capabilities)
            new Cia401Communication(_context).CheckPdos(capabilities, offset, source.Name != "1000", PrimaryObjects);
    }

    // CiA 312-2 Tables 3, 6, 9 and 12. 67FEh and 67FFh are outside the reserved ranges.
    private void CheckReservedIndices(int offset)
    {
        foreach (var section in _context.Document.Sections.Values)
        {
            _context.Token.ThrowIfCancellationRequested();
            if (section.Name.Length == 4 && int.TryParse(section.Name, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out var index) && index - offset is >= 0x6000 and <= 0x67FD
                && !KnownObjects.Contains(index - offset))
                _context.Add("PRF002", section, null, "CiA 401-1 reserves object index " + section.Name + "h in this logical device.");
        }
    }

    internal void CheckNode() => new Cia401Communication(_context).CheckNode();

    private void CheckObject(ProfileObject definition, int index, RawSection section)
    {
        if (!definition.IsArray)
        {
            CheckValue(definition, section, 0, false);
            return;
        }

        _context.CheckNumber(section, "ObjectType", 8, 7);
        var compact = Number(section.GetValue("CompactSubObj")) ?? 0;
        var countSection = _context.Document.Get(Hex(index) + "sub0");
        if (compact > definition.MaximumCount)
            _context.Add("PRF003", section, "CompactSubObj", "Profile array exceeds its supported channel range.");
        if (countSection is null && compact == 0)
            _context.Add("PRF001", section, null, "Profile array " + Hex(index) + "h requires sub-index 0.");
        if (countSection is not null)
        {
            _context.CheckNumber(countSection, "ObjectType", 7, 7);
            _context.CheckNumber(countSection, "DataType", 5);
            _context.CheckAccess(countSection, "ro");
            _context.CheckBoolean(countSection, "PDOMapping", false);
            CheckCount(countSection, "DefaultValue", definition.MaximumCount);
            if (_context.IsDcf)
                CheckCount(countSection, "ParameterValue", definition.MaximumCount);
        }

        var checkChannel = definition.Index is 0x6421 or 0x6443 or 0x6430 or 0x6450;
        var configured = checkChannel ? ConfiguredValues(_context, section) : default;

        var templateChecked = false;
        for (var sub = 1; sub <= 254; sub++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var child = _context.Document.Get(Hex(index) + "sub" + Hex(sub));
            var generated = child is null && sub <= compact;
            if (child is null && !generated)
            {
                if (sub == 1)
                    _context.Add("PRF001", section, null, "Profile array " + Hex(index) + "h requires sub-index 1.");
                continue;
            }

            if (!generated || !templateChecked)
            {
                CheckValue(definition, child ?? section, sub, generated);
                templateChecked |= generated;
                if (definition.Index is 0x6430 or 0x6450)
                    CheckChannelValue(_context, child ?? section, "DefaultValue", definition.Index);
            }
            if (checkChannel)
                CheckConfiguredValue(_context, configured, child, (byte)sub, definition.Index);
        }
    }

    private void CheckCount(RawSection section, string key, int maximum)
    {
        if (Number(section.GetValue(key)) is { } count && (count == 0 || count > maximum))
            _context.Add("PRF003", section, key, "Profile array count is outside its supported channel range.");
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

    internal static void CheckConfiguredValue(
        ProfileCheckContext context,
        (RawSection? List, Dictionary<byte, string>? Keys) configured,
        RawSection? explicitMember,
        byte sub,
        int index)
    {
        if (!context.IsDcf)
            return;

        if (configured.Keys?.TryGetValue(sub, out var key) == true)
            CheckChannelValue(context, configured.List!, key, index);
        else if (explicitMember is not null)
            CheckChannelValue(context, explicitMember, "ParameterValue", index);
    }

    internal static void CheckChannelValue(ProfileCheckContext context, RawSection section, string key, int index)
    {
        if (Number(section.GetValue(key)) is not { } value)
            return;
        var problem = index switch
        {
            0x1029 when value > 2 => "Error behaviour must be 0, 1 or 2.",
            0x6421 when value > 31 => "Analog interrupt trigger bits 5 to 7 are reserved.",
            0x6443 when value > 1 => "Analog output error mode must be 0 or 1.",
            0x6430 or 0x6450 when (value & 0xFF) != 0 => "The low byte of a CiA 401 SI unit is reserved.",
            _ => null
        };
        if (problem is not null)
            context.Add("PRF003", section, key, problem);
    }

    private void CheckValue(ProfileObject definition, RawSection section, int subIndex, bool generated)
    {
        if (!generated)
            _context.CheckNumber(section, "ObjectType", 7, 7);
        if (definition.DataType is { } dataType)
            _context.CheckNumber(section, "DataType", dataType);
        _context.CheckAccess(section, definition.Access);
        if (definition.Mapping is { } mapping)
            _context.CheckBoolean(section, "PDOMapping", mapping != 0);
        else if (subIndex > 0 && subIndex <= definition.RequiredMappingThrough)
            _context.CheckBoolean(section, "PDOMapping", true);
        var defaultEntry = section.Get("DefaultValue");
        if (defaultEntry is not null && definition.Default is not null && definition.DataType is { } type
            && !SameValue(defaultEntry.Value, definition.Default, type))
            _context.Add("PRF002", section, "DefaultValue", "Profile fixes DefaultValue to " + definition.Default + ". Configured ParameterValue is checked separately.");
    }

    private void CheckCountCoherence(ProfileObject definition, int offset, RawSection section)
    {
        if (definition.CountPeer is not { } peer)
            return;
        var primary = _context.Document.Get(Hex(peer + offset));
        if (primary is null)
            return;
        var count = Count(section);
        var primaryCount = Count(primary);
        if (count.HasValue && primaryCount.HasValue && count != primaryCount)
            _context.Add("PRF003", section, null, "Channel count differs from related object " + Hex(peer + offset) + "h; check the device's channel description.");
    }

    private uint? Count(RawSection section)
        => _context.Document.Get(section.Name + "sub0") is { } sub ? Number(_context.Value(sub)) : Number(section.GetValue("CompactSubObj"));

}
