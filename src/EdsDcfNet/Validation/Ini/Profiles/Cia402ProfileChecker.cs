namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Static drive object checks. Profile selection does not imply a particular operating mode.</summary>
internal sealed class Cia402ProfileChecker(ProfileCheckContext context)
{
    // CiA 402-2 drive control, mode selection and selected process variables.
    // An EDS may narrow an rw command to RPDO use (rww).
    private static readonly (ushort Index, ushort Type, string Access)[] Objects =
    {
        (0x603F, CanOpenDataType.Unsigned16, "ro"),
        (0x6040, CanOpenDataType.Unsigned16, "rw"),
        (0x6041, CanOpenDataType.Unsigned16, "ro"),
        (0x6042, CanOpenDataType.Integer16, "rw"),
        (0x6043, CanOpenDataType.Integer16, "ro"),
        (0x6044, CanOpenDataType.Integer16, "ro"),
        (0x6060, CanOpenDataType.Integer8, "rw"),
        (0x6061, CanOpenDataType.Integer8, "ro"),
        (0x6064, CanOpenDataType.Integer32, "ro"),
        (0x606C, CanOpenDataType.Integer32, "ro"),
        (0x6071, CanOpenDataType.Integer16, "rw"),
        (0x6077, CanOpenDataType.Integer16, "ro"),
        (0x607A, CanOpenDataType.Integer32, "rw"),
        (0x6081, CanOpenDataType.Unsigned32, "rw"),
        (0x6083, CanOpenDataType.Unsigned32, "rw"),
        (0x6084, CanOpenDataType.Unsigned32, "rw"),
        (0x6098, CanOpenDataType.Integer8, "rw"),
        (0x60FF, CanOpenDataType.Integer32, "rw"),
        (0x6502, CanOpenDataType.Unsigned32, "ro"),
    };

    internal void Check(int offset, RawSection? source)
    {
        foreach (var (index, type, access) in Objects)
        {
            context.Token.ThrowIfCancellationRequested();
            var actualIndex = index + offset;
            if (context.Document.Get(Hex(actualIndex)) is not { } section)
            {
                if (index is 0x6040 or 0x6041)
                    context.Missing(actualIndex, source);
                continue;
            }

            context.CheckListing(actualIndex, section);
            context.CheckNumber(section, "ObjectType", 7, 7);
            // Some drives expose wide position values. Do not infer the edition from 1000h.
            if (index is not (0x6064 or 0x607A) || Number(section.GetValue("DataType")) != CanOpenDataType.Integer64)
                context.CheckNumber(section, "DataType", type);
            var declared = section.GetValue("AccessType");
            if (!(access == "rw" && string.Equals(declared, "rww", StringComparison.OrdinalIgnoreCase))
                && !(index == 0x6502 && string.Equals(declared, "const", StringComparison.OrdinalIgnoreCase)))
                context.CheckAccess(section, access);
        }

        if (context.Document.Get(Hex(0x6060 + offset)) is not { } mode ||
            context.Document.Get(Hex(0x6502 + offset)) is not { } supported)
            return;

        // Compare factory and configured values separately. The read-only mask is often
        // given only as DefaultValue even in a DCF.
        var factory = supported.GetValue("DefaultValue");
        CheckMode(mode, "DefaultValue", factory, offset);
        if (context.IsDcf)
            CheckMode(mode, "ParameterValue", supported.GetValue("ParameterValue") ?? factory, offset);
    }

    private void CheckMode(RawSection section, string key, string? mask, int offset)
    {
        // Positive standard mode n corresponds to bit n-1. Zero and manufacturer
        // modes are not evidence of an inconsistent drive description.
        if (Number(section.GetValue(key)) is not { } mode || mode is < 1 or > 15 || Number(mask) is not { } modes)
            return;
        if ((modes & (1u << ((int)mode - 1))) == 0)
            context.Add("PRF003", section, key, "CiA 402 selected mode is absent from the supported drive modes in "
                + Hex(0x6502 + offset) + "h.");
    }
}
