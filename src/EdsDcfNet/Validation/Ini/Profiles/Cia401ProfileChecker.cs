namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>CiA 312-2 v1.0.0 static I/O rules; not shared with other profiles.</summary>
internal sealed class Cia401ProfileChecker
{
    private static readonly ushort[] PrimaryObjects = { 0x6000, 0x6200, 0x6401, 0x6411 };
    private readonly ProfileCheckContext _context;

    internal Cia401ProfileChecker(ProfileCheckContext context) => _context = context;

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        if (functions is { } flags && (flags & 15) == 0)
            _context.Add("PRF003", source, _context.ValueKey(source), "CiA 401 declares no digital or analogue I/O function.");

        for (var function = 0; function < PrimaryObjects.Length; function++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var index = PrimaryObjects[function] + offset;
            var primary = _context.Document.Get(Hex(index));
            var declared = functions.HasValue && (functions.Value & (1u << function)) != 0;
            if (declared && primary is null)
                _context.Missing(index, source);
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
                && _context.Document.Get(Hex(PrimaryObjects[definition.Function] + offset)) is null)
                _context.Missing(PrimaryObjects[definition.Function] + offset, section);
            CheckObject(definition, index, section);
            CheckCountCoherence(definition, offset, section);
        }

        // CiA 401-1 v3.1.0 Table 2: bit 23 selects a manufacturer-specific layout.
        if (FactoryFunctions(source, functions) is { } capabilities && (capabilities & 0x80) == 0)
            CheckGenericMappings(capabilities, offset);
    }

    private void CheckGenericMappings(uint functions, int offset)
    {
        // CiA 312-2 Tables 14/17/19 and CiA 401-1 Tables 8, 12, 16, 20, 24, 28, 32, 36.
        foreach (var layout in Cia401Profile.Mappings)
        {
            if ((functions & (1u << layout.Function)) == 0)
                continue;
            var index = layout.Index + FactoryPdoMapping.PdoOffset(offset);
            var mapping = FactoryPdoMapping.Find(_context, index);
            if (mapping?.Count is not { } count)
                continue;

            var maximum = 64 / layout.Width;
            mapping.CheckCount(maximum, "CiA 401");
            var target = (uint)(PrimaryObjects[layout.Function] + offset);
            for (var sub = 1; sub <= count && sub <= maximum; sub++)
            {
                var channel = (uint)(layout.FirstChannel + sub - 1);
                mapping.CheckWord(sub, (target << 16) | (channel << 8) | layout.Width, "CiA 401");
            }
        }
    }

    private void CheckObject(ProfileObject definition, int index, RawSection section)
    {
        _context.CheckNumber(section, "ObjectType", definition.IsArray ? 8u : 7u, 7);
        if (!definition.IsArray)
        {
            CheckValue(definition, section, 0, false);
            return;
        }

        var compact = Number(section.GetValue("CompactSubObj")) ?? 0;
        var countSection = _context.Document.Get(Hex(index) + "sub0");
        var count = countSection is null ? (compact > 0 ? compact : (uint?)null) : Number(_context.Value(countSection));
        if (countSection is null && compact == 0)
            _context.Add("PRF001", section, null, "Profile array " + Hex(index) + "h requires sub-index 0.");
        if (countSection is not null)
        {
            _context.CheckNumber(countSection, "ObjectType", 7, 7);
            _context.CheckNumber(countSection, "DataType", 5);
            _context.CheckAccess(countSection, "ro");
            _context.CheckBoolean(countSection, "PDOMapping", false);
        }

        if (count is { } actualCount && (actualCount == 0 || actualCount > definition.MaximumCount))
            _context.Add("PRF003", countSection ?? section, countSection is null ? "CompactSubObj" : _context.ValueKey(countSection),
                "Profile array count is outside its supported channel range.");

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

            CheckValue(definition, child ?? section, sub, generated);
        }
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
