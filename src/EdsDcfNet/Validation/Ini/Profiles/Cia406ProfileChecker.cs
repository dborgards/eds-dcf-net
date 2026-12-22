namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Encoder requirements from CiA 406-B v1.1.0, Annex A, Tables A.1 to A.4.</summary>
internal sealed class Cia406ProfileChecker(ProfileCheckContext context)
{
    private const ushort Profile = 406;
    private readonly ProfileObjectChecks _checks = new(context, "CiA 406");
    private bool _storeChecked;
    private bool _classThreeChecked;

    internal void Check(uint? functions, int offset, RawSection? source,
        (RawSection Section, string Key)? fdDeclaration = null)
    {
        context.Token.ThrowIfCancellationRequested();
        var fd = fdDeclaration.HasValue;
        var type = functions & 255;
        var capability = context.Document.Get(Hex(0x650E + offset));
        var capabilities = Number(context.Value(capability));
        if (source is not null && offset == 0 && source.Name == "1000")
            _checks.Value(source, new(7, "ro|const", Srdo: false));
        if (functions is { } flags)
            CheckDeviceType(flags, source, fdDeclaration, capability, capabilities);

        var required = RequiredObjects(type, capabilities, offset, fd);
        foreach (var index in required)
        {
            context.Token.ThrowIfCancellationRequested();
            context.Require(Profile, index + offset, source);
        }
        if (context.IsDescribing)
            Allow(type, offset, fd);
        foreach (var (index, section) in context.Objects(0x6000 + offset, 0x67FF + offset))
            CheckObject(index - offset, offset, section, type, fd);

        CheckCommunication(source, (capabilities & 7) == 3);
        CheckRelated(0x6503, 0x6504, offset, mask: true);
        CheckRelated(0x6505, 0x6506, offset, mask: true);
        CheckRelated(0x650B, 0x1018, offset, mask: false);
        if (source is not null && FactoryFunctions(source, functions) is { } factory)
            Cia406PdoMappings.Check(context, offset, source, factory, fd);
    }

    private void CheckDeviceType(uint flags, RawSection? source, (RawSection Section, string Key)? fdDeclaration,
        RawSection? capability, uint? capabilities)
    {
        var encoder = flags & 255;
        var srdo = (flags >> 11) & 7;
        if (encoder is < 1 or > 11 || ((flags >> 8) & 7) is not (0 or 7)
            || (fdDeclaration.HasValue ? srdo != 0 : srdo is not (0 or 6 or 7)) || (flags & 0xC000) != 0)
        {
            context.Add("PRF003.cia406-device-type", fdDeclaration?.Section ?? source, fdDeclaration?.Key ?? context.ValueKey(source),
                "CiA 406 device type uses reserved encoder, PDO, SRDO or compatibility bits.");
        }
        if (capabilities is not { } caps)
            return;
        if (encoder == 11 && (caps & 8) == 0)
            context.Add("PRF003.cia406-high-resolution-required", capability, context.ValueKey(capability), "CiA 406 encoder type 0Bh requires high resolution in 650Eh.");
        if (fdDeclaration.HasValue && (caps & 32) != 0)
            context.Add("PRF003.cia406-fd-safety", capability, context.ValueKey(capability), "CiA 406-F reserves CANopen Safety support.");
        else if (srdo is 0 or 6 or 7 && (srdo != 0) != ((caps & 32) != 0))
            context.Add("PRF003.cia406-srdo-capability", capability, context.ValueKey(capability), "CiA 406 SRDO selection and safety capability disagree.");
    }

    private HashSet<int> RequiredObjects(uint? type, uint? capabilities, int offset, bool fd)
    {
        var required = new HashSet<int> { 0x6000, 0x6004, 0x6500, 0x6501, 0x6502 };
        // CiA 406-B §1 and Table A.1 include multi-sensor interfaces (type 0Ah)
        // among linear encoders. They need both measuring steps and positions.
        var linear = type is >= 6 and <= 10;
        var rotary = type is >= 1 and <= 5 or 11;
        if (linear) required.Add(0x6005);
        if (type == 10) required.Add(0x6020);
        if (type == 11) required.Add(0x6008);
        if (rotary && Read(0x6502) == 0) required.Add(0x6510);

        // 650Eh is optional for C1 and C2. Never infer a class from optional objects.
        if (capabilities is not { } caps || (caps & 7) is not (2 or 3))
            return required;
        required.UnionWith([0x6002, 0x6003, 0x6504, 0x6506, 0x6507, 0x6508, 0x6509, 0x650A, 0x650B]);
        // CiA 406 v4.1 Tables A.1 and A.3. The FD access table reserves 6200h.
        if (!fd && (linear || rotary)) required.Add(0x6200);
        if (rotary) required.Add(0x6001);
        if (type == 10) required.UnionWith([0x6010, 0x6030, 0x6040, 0x6050]);
        if (Read(0x6504) > 0) required.Add(0x6503);
        if (Read(0x6506) > 0) required.Add(0x6505);
        if ((caps & 7) == 3)
        {
            required.UnionWith([0x600C, 0x6503, 0x6505, 0x650D]);
            if (linear) required.Add(0x6030);
            if (rotary) required.Add(0x6510);
            if (type == 10) required.Add(0x650C);
            if (type == 11) required.Add(0x650F);
            var highResolution = (caps & 8) != 0;
            if (highResolution)
                required.UnionWith([0x6008, 0x6009, 0x600A, 0x600B, 0x6410, 0x6411, 0x6412]);
            if (!fd && (caps & 32) != 0)
            {
                required.UnionWith([0x61FE, 0x61FF]);
                if (Has(0x6120) || Has(0x6121) || Has(0x6100) && !highResolution)
                    required.UnionWith([0x6100, 0x6120, 0x6121]);
                if (Has(0x6122) || Has(0x6123) || Has(0x6100) && highResolution)
                    required.UnionWith([0x6100, 0x6122, 0x6123]);
                if (Has(0x6101) || Has(0x6124) || Has(0x6125)) required.UnionWith([0x6101, 0x6124, 0x6125]);
                if (type == 10) required.UnionWith([0x6102, 0x6126, 0x6127, 0x6128, 0x6129, 0x612A, 0x612B, 0x612C, 0x612D]);
            }
        }
        for (var index = 0x6030; index <= 0x6050; index += 0x10)
            if (Has(index) || required.Contains(index))
                required.Add(index + 1);
        return required;

        bool Has(int index) => context.Document.Get(Hex(index + offset)) is not null;
        uint? Read(int index) => Number(context.Value(context.Document.Get(Hex(index + offset))));
    }

    // An object the file has is described even when it belongs to another encoder type.
    private void Allow(uint? type, int offset, bool fd)
    {
        for (var index = 0x6000; index <= 0x67FF; index++)
        {
            context.Token.ThrowIfCancellationRequested();
            if (Cia406Profile.IsKnown(index) && !(fd && (index == 0x6200 || IsSafety(index)))
                && (!IsOtherEncoderType(index, type) || context.Document.Get(Hex(index + offset)) is not null))
                context.Allow(Profile, index + offset);
        }
    }

    // CiA 406-B Annex A: objects of only one of the tables for linear (A.1, A.2) and rotary
    // (A.3, A.4) encoders, and those for multi-sensor devices. 612Ah..612Dh are in both.
    // Reserved encoder types rule nothing out.
    private static bool IsOtherEncoderType(int index, uint? type) => index switch
    {
        0x6005 => type is >= 1 and <= 5 or 11,
        0x6010 or 0x6020 or 0x6102 or >= 0x6126 and <= 0x6129 or 0x650C => type is >= 1 and <= 9 or 11,
        0x6001 or 0x650F or 0x6510 => type is >= 6 and <= 10,
        _ => false,
    };

    private static bool IsSafety(int index)
        => index is (>= 0x6100 and <= 0x6102 or >= 0x6120 and <= 0x612D or 0x61FE or 0x61FF);

    private void CheckObject(int index, int offset, RawSection section, uint? type, bool fd)
    {
        if (fd && IsSafety(index))
        {
            context.Add("PRF002.cia406-fd-safety-object", section, null, "CiA 406-F does not support CANopen Safety objects.");
            return;
        }

        if (Cia406Profile.Scalar(index, type is >= 6 and <= 10, Number(section.GetValue("DataType")), fd) is { } entry)
        {
            _checks.Value(section, entry);
            if (index is 0x6504 or 0x6506 && Number(section.GetValue("DefaultValue")) == 0)
            {
                if (index == 0x6504)
                    context.Add("PRF003.cia406-no-alarms", section, "DefaultValue", "CiA 406 requires support for at least one alarm.");
                else
                    context.Add("PRF003.cia406-no-warnings", section, "DefaultValue", "CiA 406 requires support for at least one warning.");
            }
            _checks.Values(section, value => Cia406Profile.Problem(index, value, type is >= 1 and <= 5 or 11));
        }
        else if (Cia406Profile.Channel(index) is { } channel)
        {
            var (minimum, maximum) = Cia406Profile.Bounds(index);
            _checks.Array(section, channel, maximum, minimum, requireFirst: index != 0x61FF);
        }
        else if (Cia406Profile.IsParameterRecord(index))
            CheckParameters(section, index);
        else
            return;
        context.CheckListing(index + offset, section);
    }

    private void CheckParameters(RawSection record, int index)
    {
        context.CheckNumber(record, "ObjectType", 9);
        var safety = index >= 0x6100;
        var maximum = index switch { 0x6100 => 3, 0x6101 => 7, _ => 4 };
        var count = _checks.Member(record, 0, new(5, "ro|const", false, safety ? null : "2", false), true);
        if (count is not null)
            _checks.Values(count, n => n < (safety ? 1u : 2u) || n > (ulong)maximum ? new("PRF003.cia406-parameter-count", "parameter count is outside its supported range.") : null);

        if (safety)
        {
            var direction = _checks.Member(record, 1, new(6, "ro|rw", Srdo: false), true);
            if (direction is not null)
                _checks.MemberValues(record, 1, direction, n => (n & ~9UL) != 0 ? new("PRF003.cia406-direction-bits", "reserves these direction bits.") : null);
            _checks.Member(record, 2, new(7, "ro|rw", Srdo: false), false);
            _checks.Member(record, 3, new(0x1B, "ro|rw", Srdo: false), false);
            if (index == 0x6100) return;
        }
        var first = safety ? 4 : 1;
        var access = safety ? "ro|rw" : "rw";
        var selector = _checks.Member(record, first, new(5, access, Srdo: false), true);
        if (selector is not null)
            _checks.MemberValues(record, (byte)first, selector, n => n is < 1 or > 5 ? new("PRF003.cia406-position-source", "position source must be in 1..5.") : null);
        for (var sub = first + 1; sub <= maximum; sub++)
            _checks.Member(record, sub, new(6, access, !safety, sub == first + 1 ? "100" : "1", false), false);
    }

    private void CheckRelated(int index, int peer, int offset, bool mask)
    {
        var section = context.Document.Get(Hex(index + offset));
        var related = context.Document.Get(mask ? Hex(peer + offset) : "1018sub4");
        if (section is null || related is null) return;
        Compare("DefaultValue", related, "DefaultValue");
        if (!context.IsDcf) return;
        var (peerSection, peerKey) = !mask && context.Document.Get("1018") is { } identity
            ? context.EffectiveMember(ConfiguredValues(context, identity), 4, related) : (related, context.ValueKey(related));
        if (context.ValueKey(section) == "ParameterValue" || peerKey != "DefaultValue")
            Compare(context.ValueKey(section), peerSection, peerKey);

        void Compare(string key, RawSection otherSection, string otherKey)
        {
            if (Number(section.GetValue(key)) is { } value && Number(otherSection.GetValue(otherKey)) is { } other
                && (mask ? (value & ~other) != 0 : value != other))
                context.Add(mask ? "PRF003.cia406-unsupported-bits" : "PRF003.cia406-serial-mismatch", section, key, "CiA 406 value disagrees with " + related.Name + ".");
        }
    }

    private void CheckCommunication(RawSection? source, bool classThree)
    {
        if (!_storeChecked)
        {
            _storeChecked = true;
            context.Require(Profile, 0x1010, source);
            if (context.Document.Get("1010") is { } store)
            {
                context.CheckListing(0x1010, store);
                context.CheckNumber(store, "ObjectType", 8);
                _checks.Member(store, 1, new(7, "rw", Srdo: false), true);
            }
        }
        if (!classThree || _classThreeChecked) return;
        _classThreeChecked = true;
        context.Require(Profile, 0x1017, source);
        context.Require(Profile, 0x1018, source);
        if (context.Document.Get("1017") is { } heartbeat)
        {
            context.CheckListing(0x1017, heartbeat);
            _checks.Value(heartbeat, new(6, "rw", Srdo: false));
        }
        if (context.Document.Get("1018") is { } identity)
            for (var sub = 1; sub <= 4; sub++)
                _checks.Member(identity, sub, new(7, "ro|const", Srdo: false), true);
    }

    internal void CheckNode()
    {
        context.Allow(Profile, 0x1029);
        if (context.Document.Get("1029") is not { } errors) return;
        context.CheckListing(0x1029, errors);
        _checks.Array(errors, new(5, "rw", false, "0", false), 2,
            first: new(5, "rw", false, "1", false), problem: v => v > 2 ? new("PRF003.cia406-error-behaviour", "error behaviour must be in 0..2.") : null);
    }
}
