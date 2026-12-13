namespace EdsDcfNet.Validation;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using static ProfileCheckContext;

/// <summary>Static CiA 408 v2.2.0 core and process-value checks; no device behaviour claims.</summary>
internal sealed class Cia408ProfileChecker
{
    private readonly ProfileCheckContext _context;
    private bool _nodeChecked;

    internal Cia408ProfileChecker(ProfileCheckContext context) => _context = context;

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        _context.Token.ThrowIfCancellationRequested();
        if (!_nodeChecked)
        {
            CheckNode(source);
            _nodeChecked = true;
        }

        var flags = functions.GetValueOrDefault();
        var resolution = (flags >> 13) & 3;
        var modeSection = _context.Document.Get(Hex(0x6043 + offset));
        CheckSelection(flags, resolution, source);
        var required = CheckControlModes(flags, resolution, source, modeSection);

        // Table 53: selectors 01b and 11b support 16-bit valves. The DCF may select
        // another operating mode without changing the mapping supplied by the factory.
        if (source is not null && FactoryFunctions(source, functions) is { } factory
            && (factory & (1u << 9)) != 0 && ((factory >> 13) & 3) is 1 or 3
            && Number(modeSection?.GetValue("DefaultValue")) == 5)
            CheckPqMappings(offset, multipleDevices: source.Name != "1000");

        foreach (var definition in Cia408Profile.Scalars)
        {
            _context.Token.ThrowIfCancellationRequested();
            if (Find(definition.Index, offset, required, source) is not { } section) continue;
            var value = definition.Value;
            if (definition.Index == 0x6042 && section.GetValue("AccessType")?.Equals("rw", StringComparison.OrdinalIgnoreCase) == true)
                value = value with { Default = "1" }; // §9.3.4, Table 81: ro has no fixed default.
            if (definition.Index == 0x604F)
                value = value with { Default = LocalDefault(flags, resolution) };
            CheckValue(section, value);
            if (definition.Index == 0x6042) CheckModeRange(section, resolution == 1 || LocalDefault(flags, resolution) == "0" ? 2 : 6);
            if (definition.Index == 0x604F) CheckModeRange(section, 1);
        }

        foreach (var definition in Cia408Profile.Records)
        {
            _context.Token.ThrowIfCancellationRequested();
            if (Find(definition.Index, offset, required, source) is { } section)
                CheckRecord(section, definition);
        }
    }

    private void CheckPqMappings(int offset, bool multipleDevices)
    {
        // §§8.4.1 and 8.5.1 leave the PDO number to the manufacturer. A single
        // logical device may use all 512 PDOs. Modular TPDOs have a custom layout.
        var start = FactoryPdoMapping.PdoOffset(offset);
        var slots = multipleDevices ? 0x40 : 0x200;
        for (var slot = start; slot < start + slots; slot++)
        {
            CheckPqMapping(0x1600 + slot, offset, transmit: false);
            if (!multipleDevices)
                CheckPqMapping(0x1A00 + slot, offset, transmit: true);
        }
    }

    private void CheckPqMapping(int index, int offset, bool transmit)
    {
        if (FactoryPdoMapping.Find(_context, index) is not { Count: 3 } mapping)
            return;

        // Identify mapping 4 by its three object families, independently of order,
        // direction, sub-index and width. A pFlow mapping also has three entries.
        var targets = new HashSet<uint>();
        for (var sub = 1; sub <= 3; sub++)
        {
            if (mapping.Word(sub) is not { } word)
                return;
            targets.Add((word >> 16) & 0xFFFEu);
        }

        var control = (uint)(0x6040 + offset);
        var spool = (uint)(0x6300 + offset);
        var pressure = (uint)(0x6380 + offset);
        if (!targets.Contains(control) || !targets.Contains(spool) || !targets.Contains(pressure))
            return;

        // Tables 21 and 40. Status and actual values follow the corresponding
        // control word and setpoints at the next object index.
        var direction = transmit ? 1u : 0u;
        const string profile = "CiA 408 pQ mapping 4";
        mapping.CheckWord(1, ((control + direction) << 16) | 0x0010, profile);
        mapping.CheckWord(2, ((spool + direction) << 16) | 0x0110, profile);
        mapping.CheckWord(3, ((pressure + direction) << 16) | 0x0110, profile);
    }

    private void CheckSelection(uint flags, uint resolution, RawSection? source)
    {
        // §8.6.2, Figure 3/Table 53. At dtprs=01b the drive capability bits are don't-care.
        if ((flags & 0x8000) != 0)
            Conflict(source, "CiA 408 reserves bit 31 of the device type.");
        if (resolution == 0)
            Gap(source, "CiA 408 parameter resolution cannot be determined (Table 53 reserves dtprs=00b).");
        if (resolution == 2 && (flags & (1u << 9)) != 0)
            Gap(source, "CiA 408 32-bit pQ requirements conflict between chapter 9 and the PDO tables; no additional pQ objects were inferred.");
    }

    private HashSet<ushort> CheckControlModes(uint flags, uint resolution, RawSection? source, RawSection? section)
    {
        const string unknownMode = "CiA 408 control mode is unknown or manufacturer-specific; mode-dependent conditions were not fully checked.";
        var required = RequiredObjects(flags, resolution, null);
        var values = DeclaredValues(section).ToArray();
        if (values.Length == 0) Gap(section ?? source, unknownMode);
        foreach (var entry in values)
        {
            var mode = Mode(entry.Value);
            required.UnionWith(RequiredObjects(flags, resolution, mode));
            if (mode is null or <= 0)
                _context.Add("PRF004", section, entry.Key, unknownMode);
            else if (mode > 15)
                _context.Add("PRF003", section, entry.Key, "CiA 408 reserves control modes 16..127 (Table 82).");
            else if (resolution > 0)
            {
                var selectedMode = mode.Value;
                var bit = selectedMode switch { 1 or 2 => 7, 3 or 4 => 8, 5 => 9, >= 6 and <= 12 => selectedMode - 6, _ => selectedMode - 3 };
                if ((resolution == 1 && selectedMode is >= 6 and <= 12) || (flags & (1u << bit)) == 0)
                    _context.Add("PRF003", section, entry.Key, "CiA 408 control mode disagrees with the device type capabilities/resolution.");
            }
        }
        return required;
    }

    private static HashSet<ushort> RequiredObjects(uint flags, uint resolution, int? mode)
    {
        var result = new HashSet<ushort> { 0x6040, 0x6041, 0x6042 };
        // Tables 86/89 say mandatory; Table 53 NOTE 2 ties words to the resolution.
        // Keep the 16-bit pair and require the additional pair for dtprs=10b/11b.
        if (resolution is 2 or 3) result.UnionWith(new ushort[] { 0x6044, 0x6045 });
        if (resolution == 0) return result;
        var wide = resolution == 2;
        if ((flags & (1u << 7)) != 0)
        {
            result.Add(wide ? (ushort)0x6308 : (ushort)0x6300);
            if (mode == 2) result.Add(wide ? (ushort)0x6309 : (ushort)0x6301);
        }
        if ((flags & (1u << 8)) != 0)
        {
            result.Add(wide ? (ushort)0x6388 : (ushort)0x6380);
            if (wide || mode == 4) result.Add(wide ? (ushort)0x6389 : (ushort)0x6381);
        }
        if ((flags & (1u << 9)) != 0 && !wide) result.UnionWith(new ushort[] { 0x640D, 0x640E });
        if ((flags & 0x1C00) != 0) result.UnionWith(wide ? new ushort[] { 0x6708, 0x6709 } : new ushort[] { 0x6700, 0x6701 });
        if ((flags & (1u << 12)) != 0) result.UnionWith(new ushort[] { 0x6780, 0x6781 });
        if (resolution != 1)
        {
            if ((flags & 1) != 0) result.Add(0x6480);
            if ((flags & 2) != 0) result.Add(0x6500);
            if ((flags & 4) != 0) result.Add(0x6580);
            if ((flags & 8) != 0) result.Add(0x6600);
        }
        return result;
    }

    private static string? LocalDefault(uint flags, uint resolution)
    {
        if (resolution == 0) return null;
        var valve = (flags & 0x1F80) != 0;
        var drive = resolution != 1 && (flags & 0x7F) != 0;
        return (valve, drive) switch { (true, false) => "0", (false, true) => "1", _ => null };
    }

    private RawSection? Find(ushort index, int offset, HashSet<ushort> required, RawSection? source)
    {
        var section = _context.Document.Get(Hex(index + offset));
        if (section is null)
        {
            if (required.Contains(index)) _context.Missing(index + offset, source);
        }
        else _context.CheckListing(index + offset, section);
        return section;
    }

    private void CheckNode(RawSection? source)
    {
        // §8.6.7 requires product code and revision. Communication objects are node-wide.
        var identity = _context.Document.Get("1018");
        if (identity is null) _context.Missing(0x1018, source);
        else
        {
            var identityCount = Number(identity.GetValue("CompactSubObj")) ?? 0;
            CheckMember(identity, 2, new(7, "ro", 0), true, identityCount >= 2);
            CheckMember(identity, 3, new(7, "ro", 0), true, identityCount >= 3);
        }
        // §8.6.8/Table 56: optional object, mandatory members if present.
        if (_context.Document.Get("1029") is not { } error) return;
        _context.CheckListing(0x1029, error);
        _context.CheckNumber(error, "ObjectType", 8, 7);
        var compact = Number(error.GetValue("CompactSubObj")) ?? 0;
        var generatedCount = compact > 0 && _context.Document.Get("1029sub0") is null;
        // An explicit sub0 overrides the count value, not the synthesized member range.
        if (generatedCount || compact > 2)
            _context.CheckNumber(error, "CompactSubObj", 2);
        if (!generatedCount)
        {
            var count = CheckMember(error, 0, new(5, "ro", 0, "2"), true);
            CheckCount(count, 2, 2, "CiA 408 error behaviour highest sub-index must be 2.");
        }
        for (var sub = 1; sub <= 2; sub++)
        {
            var member = CheckMember(error, sub, new(5, "rw", 0, "1"), true, sub <= compact);
            if (member is not null) CheckErrorValue(member, sub);
        }
    }

    private void CheckErrorValue(RawSection member, int subIndex)
    {
        var source = member;
        var key = _context.ValueKey(member);
        var value = _context.Value(member);
        // DCF value lists override expanded entries as well as generated ones (CiA 306).
        if (_context.IsDcf && _context.Document.Get("1029Value") is { } values)
        {
            foreach (var entry in values.Entries.Values)
            {
                _context.Token.ThrowIfCancellationRequested();
                if (!SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var sub) || sub != subIndex || entry.Value.Length == 0) continue;
                source = values;
                key = entry.Key;
                value = entry.Value;
            }
        }
        if (Number(value) is > 2)
            _context.Add("PRF003", source, key, "CiA 408 error behaviour must be in 0..2.");
    }

    private void CheckRecord(RawSection section, Cia408Record definition)
    {
        _context.CheckNumber(section, "ObjectType", 9, 7);
        // Chapter-9 object entries permit 1..3, unlike the type definitions' fixed 3 in §8.7.1.
        var compact = Number(section.GetValue("CompactSubObj")) ?? 0;
        if (compact > 3)
            _context.Add("PRF003", section, "CompactSubObj", "CiA 408 process record highest sub-index must be in 1..3.");
        if (compact == 0 || _context.Document.Get(section.Name + "sub0") is not null)
        {
            var count = CheckMember(section, 0, new(5, "ro", 0), true);
            CheckCount(count, 1, 3, "CiA 408 process record highest sub-index must be in 1..3.");
        }
        CheckMember(section, 1, definition.Value, true, compact >= 1);
        CheckMember(section, 2, new(5, "rw|ro", definition.UnitMappable ? null : 0, definition.Unit), false, compact >= 2);
        CheckMember(section, 3, new(2, "rw|ro", 0, definition.Prefix), false, compact >= 3);
    }

    private RawSection? CheckMember(RawSection parent, int subIndex, Cia408Value value, bool required, bool generated = false)
    {
        _context.Token.ThrowIfCancellationRequested();
        var member = _context.Document.Get(parent.Name + "sub" + Hex(subIndex));
        if (member is not null) CheckValue(member, value);
        else if (generated)
        {
            member = parent;
            CheckValue(member, value, generated: true);
        }
        else if (required)
            _context.Add("PRF001", parent, null, "CiA 408 object " + parent.Name + "h requires sub-index " + Hex(subIndex) + ".");
        return member;
    }

    private void CheckValue(RawSection section, Cia408Value value, bool generated = false)
    {
        if (!generated) _context.CheckNumber(section, "ObjectType", 7, 7);
        _context.CheckNumber(section, "DataType", value.DataType);
        if (!value.Access.Split('|').Contains(section.GetValue("AccessType"), StringComparer.OrdinalIgnoreCase))
            _context.Add("PRF002", section, "AccessType", "CiA 408 permits AccessType=" + value.Access + ".");
        if (value.Mapping is { } mapping && !SameValue(section.GetValue("PDOMapping") ?? "0", mapping == 0 ? "0" : "1", 1))
            _context.Add("PRF002", section, "PDOMapping", "CiA 408 fixes this entry's PDO mapping permission.");
        if (!SameValue(section.GetValue("SRDOMapping") ?? "0", "0", 1))
            _context.Add("PRF002", section, "SRDOMapping", "CiA 408 forbids SRDO mapping for this entry.");
        if (value.Default is { } expected && section.Get("DefaultValue") is { } entry && !SameValue(entry.Value, expected, value.DataType))
            _context.Add("PRF002", section, "DefaultValue", "CiA 408 fixes DefaultValue to " + expected + "; ParameterValue is separate.");
    }

    private void CheckCount(RawSection? section, uint minimum, uint maximum, string message)
    {
        foreach (var entry in DeclaredValues(section))
            if (Number(entry.Value) is { } count && (count < minimum || count > maximum))
                _context.Add("PRF003", section, entry.Key, message);
    }

    private IEnumerable<RawEntry> DeclaredValues(RawSection? section)
    {
        if (section?.Get("DefaultValue") is { } factory) yield return factory;
        if (_context.IsDcf && section?.Get("ParameterValue") is { } configured) yield return configured;
    }

    private static int? Mode(string value)
    {
        try { return (sbyte)CanOpenValueConverter.Parse(value, 2); }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException or ArgumentException) { return null; }
    }

    private void CheckModeRange(RawSection section, int maximum)
    {
        foreach (var entry in DeclaredValues(section))
            if (Mode(entry.Value) is { } value && value > maximum)
                _context.Add("PRF003", section, entry.Key, "CiA 408 reserves this mode/source value.");
    }

    private void Conflict(RawSection? section, string message) => _context.Add("PRF003", section, _context.ValueKey(section), message);
    private void Gap(RawSection? section, string message) => _context.Add("PRF004", section, _context.ValueKey(section), message);
}
