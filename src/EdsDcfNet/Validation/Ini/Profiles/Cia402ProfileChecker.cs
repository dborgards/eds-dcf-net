namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Static drive declarations from CiA 402-2 and CiA 402-3 v5.0.0.</summary>
internal sealed class Cia402ProfileChecker(ProfileCheckContext context)
{
    private const ushort Profile = 402;

    // CiA 402-2 Table 59. These are capability bits, not values of 6060h.
    private const uint ProfilePosition = 1u << 0;
    private const uint Velocity = 1u << 1;
    private const uint ProfileVelocity = 1u << 2;
    private const uint Torque = 1u << 3;
    private const uint Homing = 1u << 5;
    private const uint InterpolatedPosition = 1u << 6;
    private const uint SyncPosition = 1u << 7;
    private const uint SyncVelocity = 1u << 8;
    private const uint SyncTorque = 1u << 9;
    private const uint CommutationAngle = 1u << 10;
    private const uint PositionFeedback = ProfilePosition | InterpolatedPosition | SyncPosition;

    private static readonly (ushort Index, ushort Type, string Access, uint RequiredFor)[] Objects =
    {
        (0x603F, CanOpenDataType.Unsigned16, "ro", 0),
        (0x6040, CanOpenDataType.Unsigned16, "rw", 0),
        (0x6041, CanOpenDataType.Unsigned16, "ro", 0),
        (0x6042, CanOpenDataType.Integer16, "rw", Velocity),
        (0x6043, CanOpenDataType.Integer16, "ro", Velocity),
        (0x6044, CanOpenDataType.Integer16, "ro", Velocity),
        (0x6060, CanOpenDataType.Integer8, "rw", 0),
        (0x6061, CanOpenDataType.Integer8, "ro", 0),
        (0x6064, CanOpenDataType.Integer32, "ro", PositionFeedback),
        (0x606C, CanOpenDataType.Integer32, "ro", ProfileVelocity | SyncVelocity),
        (0x6071, CanOpenDataType.Integer16, "rw", Torque | SyncTorque),
        (0x6077, CanOpenDataType.Integer16, "ro", SyncTorque),
        (0x607A, CanOpenDataType.Integer32, "rw", ProfilePosition | SyncPosition),
        (0x6081, CanOpenDataType.Unsigned32, "rw", ProfilePosition),
        (0x6083, CanOpenDataType.Unsigned32, "rw", ProfilePosition | ProfileVelocity),
        (0x6084, CanOpenDataType.Unsigned32, "rw", 0),
        (0x6087, CanOpenDataType.Unsigned32, "rw", Torque),
        (0x6098, CanOpenDataType.Integer8, "rw", Homing),
        (0x60EA, CanOpenDataType.Unsigned16, "rw", CommutationAngle),
        (0x60FF, CanOpenDataType.Integer32, "rw", ProfileVelocity | SyncVelocity),
        (0x6112, CanOpenDataType.Integer64, "ro", 0),
        (0x6502, CanOpenDataType.Unsigned32, "ro", 0),
        (0x67FE, CanOpenDataType.Unsigned32, "const", 0),
        (0x67FF, CanOpenDataType.Unsigned32, "const", 0),
    };

    // The following arrays and records each have two mandatory value members.
    private static readonly (ushort Index, ushort First, ushort Second, uint RequiredFor)[] Pairs =
    {
        (0x6046, CanOpenDataType.Unsigned32, CanOpenDataType.Unsigned32, Velocity),
        (0x6048, CanOpenDataType.Unsigned32, CanOpenDataType.Integer16, Velocity),
        (0x6099, CanOpenDataType.Unsigned32, CanOpenDataType.Unsigned32, Homing),
        (0x60C2, CanOpenDataType.Unsigned8, CanOpenDataType.Integer8,
            InterpolatedPosition | SyncPosition | SyncVelocity | SyncTorque),
    };

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        if (functions is { } flags && (flags & 0xFF) is not (1 or 2 or 4 or 0x41 or 0x42 or 0x44))
            context.Add("PRF003.cia402-drive-type", source, context.ValueKey(source), "Unknown CiA 402 drive type or reserved mapping flags.");

        var supported = context.Document.Get(Hex(0x6502 + offset));
        var factory = Number(supported?.GetValue("DefaultValue"));
        var configured = context.IsDcf ? Number(supported?.GetValue("ParameterValue")) : null;
        if (supported is not null)
        {
            if ((factory & 0x8000) == 0x8000)
                context.Add("PRF003.cia402-reserved-mode-bit", supported, "DefaultValue", "CiA 402 reserves bit 15 of the supported drive modes.");
            if ((configured & 0x8000) == 0x8000)
                context.Add("PRF003.cia402-reserved-mode-bit", supported, "ParameterValue", "CiA 402 reserves bit 15 of the supported drive modes.");
        }

        // A DCF selection cannot remove hardware requirements of the factory declaration.
        var modes = (factory ?? configured ?? 0) & ~0x8000u;
        var multiple = modes != 0 && (modes & (modes - 1)) != 0;
        foreach (var (index, type, access, requiredFor) in Objects)
        {
            context.Token.ThrowIfCancellationRequested();
            var actualIndex = index + offset;
            if (index is 0x6040 or 0x6041 or 0x6502)
                context.Require(Profile, actualIndex, source);
            else if ((requiredFor & modes) != 0 || (multiple && index is 0x6060 or 0x6061))
                context.Require(Profile, actualIndex, supported);
            else
                context.Allow(Profile, actualIndex);
            if (context.Document.Get(Hex(actualIndex)) is not { } section)
                continue;

            context.CheckListing(actualIndex, section);
            CheckVariable(section, type, access, allowConstant: index == 0x6502);
            if (index is 0x6060 or 0x6061)
            {
                CheckMode(section, "DefaultValue", factory, offset);
                if (context.IsDcf)
                    CheckMode(section, "ParameterValue", configured ?? factory, offset);
            }
            if (index is 0x67FE or 0x67FF)
                context.CheckBoolean(section, "PDOMapping", false);
            if (index == 0x67FE && Number(context.Value(section)) > 0x00FFFFFF)
                context.Add("PRF003.cia402-version", section, context.ValueKey(section), "The high byte of the CiA 402 version is reserved.");
        }

        foreach (var (index, first, second, requiredFor) in Pairs)
        {
            context.Token.ThrowIfCancellationRequested();
            var actualIndex = index + offset;
            if ((modes & requiredFor) != 0)
                context.Require(Profile, actualIndex, supported);
            else
                context.Allow(Profile, actualIndex);
            if (context.Document.Get(Hex(actualIndex)) is { } parent)
            {
                context.CheckListing(actualIndex, parent);
                CheckPair(parent, index, first, second);
            }
        }

        if (source is not null && FactoryFunctions(source, functions) is { } declared && (declared & 0xFF) is 1 or 2 or 4)
            Cia402PdoMappings.Check(context, offset, source);
    }

    private void CheckPair(RawSection parent, int index, ushort first, ushort second)
    {
        context.CheckNumber(parent, "ObjectType", index is 0x6046 or 0x6099 ? 8u : 9u);
        var compact = Number(parent.GetValue("CompactSubObj")) ?? 0;
        if (compact > 0 && compact != 2)
            context.CheckNumber(parent, "CompactSubObj", 2);
        for (var sub = 0; sub <= 2; sub++)
        {
            var member = context.Document.Get(parent.Name + "sub" + Hex(sub));
            if (member is null && (compact == 0 || sub > compact))
            {
                context.Add("PRF001.cia402-sub-index-missing", parent, null, "CiA 402 object " + parent.Name + "h requires sub-index " + Hex(sub) + ".");
                continue;
            }
            if (sub == 0)
            {
                if (member is null)
                    continue;
                CheckVariable(member, CanOpenDataType.Unsigned8, "const");
                if (member.Get("DefaultValue") is not null)
                    context.CheckNumber(member, "DefaultValue", 2);
                continue;
            }
            // 402-2 Table 5 gives INTEGER16 for delta time. Legacy drives also use UNSIGNED16.
            var type = sub == 1 ? first : second;
            if (index == 0x6048 && sub == 2 && Number(member?.GetValue("DataType")) == CanOpenDataType.Unsigned16)
                type = CanOpenDataType.Unsigned16;
            CheckVariable(member ?? parent, type, "rw", member is null);
        }
    }

    private void CheckVariable(RawSection section, ushort type, string access, bool generated = false, bool allowConstant = false)
    {
        if (!generated)
            context.CheckNumber(section, "ObjectType", 7, 7);
        context.CheckNumber(section, "DataType", type);
        var declared = section.GetValue("AccessType")?.ToLowerInvariant();
        if ((access == "rw" && declared == "rww") || (access == "const" && declared == "ro")
            || (allowConstant && declared == "const"))
            return;
        context.CheckAccess(section, access);
    }

    private void CheckMode(RawSection section, string key, uint? mask, int offset)
    {
        // Tables 54 and 59. Zero and negative INTEGER8 values (including 0x80..FF)
        // cannot be matched to a particular standard capability bit.
        if (Number(section.GetValue(key)) is not { } mode || mode is 0 or > 127)
            return;
        var bit = mode switch
        {
            >= 1 and <= 4 or >= 6 and <= 13 => (int)mode - 1,
            14 => 4,
            15 => 13,
            16 => 14,
            _ => -1,
        };
        if (bit < 0)
            context.Add("PRF003.cia402-reserved-mode", section, key, "CiA 402 reserves this mode of operation.");
        else if ((mask & (1u << bit)) == 0)
            context.Add("PRF003.cia402-unsupported-mode", section, key, "CiA 402 selected mode is absent from the supported drive modes in "
                + Hex(0x6502 + offset) + "h.");
    }
}
