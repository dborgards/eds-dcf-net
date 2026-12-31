namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Pump requirements from CiA 450 v1.0.1.</summary>
internal sealed class Cia450ProfileChecker(ProfileCheckContext context)
{
    private const ushort Profile = 450;
    private readonly ProfileObjectChecks _checks = new(context, "CiA 450");
    private bool _communicationChecked;

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        context.Token.ThrowIfCancellationRequested();
        if (source is not null && offset == 0 && source.Name == "1000")
            _checks.Value(source, new(7, "ro|const"));
        // Tables 2 and 3: the low byte is the profile version, the high byte the pump type.
        var type = functions >> 8;
        if (functions is { } flags && ((flags & 255) > 1 || type is not (0 or 3 or >= 0x80)))
            context.Add("PRF003.cia450-device-type", source, context.ValueKey(source), "CiA 450 device type uses a reserved pump type or profile version.");

        foreach (var index in Cia450Profile.Required)
            context.Require(Profile, index + offset, source);
        if (context.IsDescribing)
            foreach (var index in Cia450Profile.Indices)
                // The objects from 6300h on describe rotodynamic pumps.
                if (index < 0x6300 || type != 0 || context.Document.Get(Hex(index + offset)) is not null)
                    context.Allow(Profile, index + offset);
        foreach (var (index, section) in context.Objects(0x6000 + offset, 0x67FF + offset))
            CheckObject(index - offset, offset, section, type == 3);

        CheckUnits(offset);
        CheckCommunication(source);
        if (source is not null && FactoryFunctions(source, functions) is { } factory)
            Cia450PdoMappings.Check(context, offset, source, factory);
    }

    private void CheckObject(int index, int offset, RawSection section, bool rotodynamic)
    {
        if (Cia450Profile.Find(index) is not { } expected)
            return;
        context.CheckListing(index + offset, section);
        if (expected.ObjectType == 7)
        {
            _checks.Value(section, expected.Members[0].Entry);
            return;
        }
        if (expected.IsList)
        {
            _checks.Array(section, expected.Members[0].Entry, expected.Maximum, expected.Minimum);
            return;
        }

        context.CheckNumber(section, "ObjectType", expected.ObjectType);
        var count = _checks.Member(section, 0, new(5, "ro|const"), true);
        // Without an explicit sub-index 0, CompactSubObj is the highest sub-index of the generated array.
        var compact = Number(section.GetValue("CompactSubObj")) ?? 0;
        if (count is not null)
            _checks.Values(count, CheckCount);
        else if (compact > 0 && CheckCount(compact) is { } finding)
            context.Add(finding.Cause, section, "CompactSubObj", "CiA 450 " + finding.Message);
        for (var sub = 1; sub <= expected.Members.Count; sub++)
        {
            var (entry, mandatory) = expected.Members[sub - 1];
            var member = _checks.Member(section, sub, entry, mandatory);
            if (member is null && sub > compact)
                continue;
            var number = sub;
            // A generated member takes its default from the template and its configured value from the value list.
            _checks.MemberValues(section, (byte)sub, member ?? section, value => Cia450Profile.Problem(index, number, value, rotodynamic));
        }
        for (var sub = expected.Maximum + 1; sub <= 0xFE; sub++)
            if (context.Document.Get(section.Name + "sub" + Hex(sub)) is { } excess)
                context.Add("PRF003.sub-index-excess", excess, null, "CiA 450 sub-index exceeds " + Hex(expected.Maximum) + "h.");

        ProfileProblem? CheckCount(ulong n) => n < (ulong)expected.Minimum || n > (ulong)expected.Maximum
            ? new("PRF003.highest-sub-index", "highest sub-index must be in " + Hex(expected.Minimum) + "h.." + Hex(expected.Maximum) + "h.") : null;
    }

    // Table 56: a physical unit is mandatory when the process data that uses it is implemented.
    private void CheckUnits(int offset)
    {
        if (context.Document.Get(Hex(0x6003 + offset)) is not { } units)
            return;
        var used = new SortedSet<int>(context.Objects(0x6320 + offset, 0x6379 + offset)
            .Select(o => Cia450Profile.Unit(o.Index - offset)).Where(unit => unit > 1));
        foreach (var unit in used)
            if (context.Document.Get(units.Name + "sub" + Hex(unit)) is null && !(unit <= Number(units.GetValue("CompactSubObj"))))
                context.Add("PRF001.sub-index-missing", units, null, "CiA 450 object " + units.Name + "h requires sub-index " + Hex(unit)
                    + " for the physical unit of a measurement in this file.");
    }

    // Clauses 4.2, 6, 9.1 and 10.2.
    private void CheckCommunication(RawSection? source)
    {
        if (_communicationChecked) return;
        _communicationChecked = true;
        if (context.Document.Get("DeviceInfo") is { } info && info.GetValue("BaudRate_125") is { } rate && Boolean(rate) == false)
            context.Add("PRF003.cia450-baud-rate", info, "BaudRate_125", "CiA 450 requires support for 125 kbit/s.");
        foreach (var index in new[] { 0x1014, 0x1016, 0x1017 })
        {
            context.Require(Profile, index, source);
            if (context.Document.Get(Hex(index)) is { } section)
                context.CheckListing(index, section);
        }
        if (context.Document.Get("1016") is { } consumer)
            _checks.Member(consumer, 1, new(7, "rw"), true);
        if (context.Document.Get("1017") is { } producer)
            _checks.Value(producer, new(6, "rw"));
    }

    internal void CheckNode()
    {
        if (context.Document.Get("1001") is { } errors)
            _checks.Values(errors, value => (value & 0x20) != 0 ? new("PRF003.cia450-error-register", "reserves error register bit 5.") : null);
        context.Allow(Profile, 0x1029);
        if (context.Document.Get("1029") is not { } behaviour) return;
        context.CheckListing(0x1029, behaviour);
        _checks.Array(behaviour, new(5, "rw", false, "0"), 2,
            problem: v => v is > 2 and < 0x80 ? new("PRF003.cia450-error-behaviour", "reserves error behaviour 3..7Fh.") : null);
    }
}
