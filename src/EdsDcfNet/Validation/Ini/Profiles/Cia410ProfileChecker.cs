namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Inclinometer requirements from CiA 410-B v1.1.0, Annex A, and the 410-C and 410-F mappings.</summary>
internal sealed class Cia410ProfileChecker(ProfileCheckContext context)
{
    private const ushort Profile = 410;
    private readonly ProfileObjectChecks _checks = new(context, "CiA 410");
    private bool _communicationChecked;

    internal void Check(uint? functions, int offset, RawSection? source,
        (RawSection Section, string Key)? fdDeclaration = null)
    {
        context.Token.ThrowIfCancellationRequested();
        var fd = fdDeclaration.HasValue;
        if (source is not null && offset == 0 && source.Name == "1000")
            _checks.Value(source, new(7, "ro|const", Srdo: false));
        if (functions is { } flags && !Cia410Requirements.ValidDeviceType(flags, fd))
            context.Add("PRF003.cia410-device-type", fdDeclaration?.Section ?? source, fdDeclaration?.Key ?? context.ValueKey(source),
                "CiA 410 device type uses a reserved inclinometer class, PDO, SRDO or compatibility bits.");

        foreach (var index in Cia410Requirements.RequiredObjects(functions, fd,
            index => context.Document.Get(Hex(index + offset)) is not null))
        {
            context.Token.ThrowIfCancellationRequested();
            context.Require(Profile, index + offset, source);
        }
        if (context.IsDescribing)
            for (var index = 0x6000; index <= 0x67FF; index++)
                if (Cia410Profile.IsKnown(index) && !(fd && Cia410Profile.IsSafety(index)))
                    context.Allow(Profile, index + offset);
        foreach (var (index, section) in context.Objects(0x6000 + offset, 0x67FF + offset))
            CheckObject(index - offset, offset, section, functions & 255, fd);

        CheckCommunication(source, fd);
        if (source is not null && FactoryFunctions(source, functions) is { } factory)
            Cia410PdoMappings.Check(context, offset, source, factory, fd);
    }

    private void CheckObject(int index, int offset, RawSection section, uint? type, bool fd)
    {
        if (!Cia410Profile.IsKnown(index))
            return;
        if (fd && Cia410Profile.IsSafety(index))
        {
            context.Add("PRF002.cia410-fd-safety-object", section, null, "CiA 410-F does not support CANopen Safety objects.");
            return;
        }

        if (Cia410Profile.Scalar(index, fd) is { } entry)
        {
            _checks.Value(section, entry);
            _checks.Values(section, value => Cia410Profile.Problem(index, value));
        }
        else if (Cia410Profile.Channel(index) is { } channel)
        {
            var (minimum, maximum) = Cia410Profile.Bounds(index);
            _checks.Array(section, channel, maximum, minimum, first: index == 0x63FF ? channel with { Default = "0" } : null);
        }
        else
        {
            CheckSafetyParameters(section, type);
        }
        context.CheckListing(index + offset, section);
    }

    // Table 51 marks all eight members as mandatory, but permits a highest sub-index from 1.
    // Tables 70 to 73 name the members each class needs for its signature.
    private void CheckSafetyParameters(RawSection record, uint? type)
    {
        context.CheckNumber(record, "ObjectType", 9);
        var count = _checks.Member(record, 0, new(5, "ro|const", Srdo: false), true);
        if (count is not null)
            _checks.Values(count, n => n is < 1 or > 8 ? new("PRF003.cia410-safety-count", "safety configuration count must be in 1..8.") : null);
        for (var sub = 1; sub <= 8; sub++)
        {
            var lateral = sub % 2 == 0;
            var wide = sub is 3 or 4 or 7 or 8;
            _checks.Member(record, sub, Cia410Profile.SafetyParameter(sub),
                type is >= 1 and <= 4 && wide == type >= 3 && (!lateral || type is 2 or 4));
        }
    }

    // CiA 410-C and 410-F, clause 6.2.
    private void CheckCommunication(RawSection? source, bool fd)
    {
        if (_communicationChecked) return;
        _communicationChecked = true;
        foreach (var index in fd ? new[] { 0x1005, 0x1010, 0x1014 } : new[] { 0x1005, 0x1010 })
        {
            context.Require(Profile, index, source);
            if (context.Document.Get(Hex(index)) is { } section)
                context.CheckListing(index, section);
        }
        if (context.Document.Get("1010") is { } store)
        {
            context.CheckNumber(store, "ObjectType", 8);
            _checks.Member(store, 1, new(7, "rw", Srdo: false), true);
        }
        context.Require(Profile, 0x1018, source);
        if (context.Document.Get("1018") is { } identity)
            for (var sub = 1; sub <= 4; sub++)
                _checks.Member(identity, sub, new(7, "ro|const", Srdo: false), true);
    }

    internal void CheckNode()
    {
        context.Allow(Profile, 0x1029);
        if (context.Document.Get("1029") is not { } errors) return;
        context.CheckListing(0x1029, errors);
        _checks.Array(errors, new(5, "rw", false, "0", false), 3,
            first: new(5, "rw", false, "1", false), problem: v => v > 2 ? new("PRF003.cia410-error-behaviour", "error behaviour must be in 0..2.") : null);
    }
}
