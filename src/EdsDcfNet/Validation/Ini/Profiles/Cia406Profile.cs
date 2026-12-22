namespace EdsDcfNet.Validation;

/// <summary>CiA 406-B v1.1.0 §6 types, 406-C and 406-F Annex A access attributes.</summary>
internal static class Cia406Profile
{
    internal static bool IsKnown(int index)
        => Scalar(index, false, null) is not null || Channel(index) is not null || IsParameterRecord(index);

    internal static bool IsParameterRecord(int index) => index is 0x6031 or 0x6041 or 0x6051 or 0x6100 or 0x6101;

    internal static ProfileEntry? Scalar(int index, bool linear, uint? declaredType, bool fd = false)
    {
        // §5.4 gives signed linear positions. The individual tables also list unsigned types.
        var position = linear && declaredType == 4 ? CanOpenDataType.Integer32 : CanOpenDataType.Unsigned32;
        var wide = linear && declaredType == 0x15 ? CanOpenDataType.Integer64 : CanOpenDataType.Unsigned64;
        return index switch
        {
            0x6000 or 0x6200 => new(6, "rw", Srdo: false),
            0x6001 or 0x6002 or 0x6003 => new(7, "rw", Srdo: false),
            0x6004 or 0x600C => new(position, "ro", true, Srdo: false),
            0x6008 => new(wide, "ro", true, Srdo: false),
            0x6009 or 0x600A => new(0x1B, "rw", Srdo: false),
            0x600B => new(linear ? CanOpenDataType.Integer64 : CanOpenDataType.Unsigned64, "ro", true, Srdo: false),
            0x61FE => new(5, "rw", false, "0", false),
            0x6500 => new(6, "ro", Srdo: false),
            0x6501 or 0x6502 or 0x6507 or 0x6508 or 0x650B or 0x67FF => new(7, "ro|const", Srdo: false),
            // CiA 406 v4.1 Tables 163 and 169 leave PDO mapping optional.
            // CANopen FD uses the transmit mapping in 406-F Table A.1.
            0x6503 or 0x6505 => new(6, "ro", fd ? true : null, Srdo: false),
            0x6504 or 0x6506 or 0x650E => new(6, "ro|const", Srdo: false),
            0x6509 => new(4, "ro", Srdo: false),
            0x650D => new(5, "ro|const", Srdo: false),
            0x6510 => new(0x18, "ro|const", Srdo: false),
            _ => null
        };
    }

    internal static ProfileEntry? Channel(int index) => index switch
    {
        0x6005 => new(7, "rw", Srdo: false),
        0x6010 => new(4, "rw", Srdo: false),
        0x6020 => new(4, "ro", true, Srdo: false),
        0x6030 or 0x6040 or 0x6050 => new(3, "ro", true, Srdo: false),
        0x6102 => new(4, "ro|rw", Srdo: false),
        >= 0x6120 and <= 0x6123 => new(5, "ro", Srdo: true),
        0x6124 or 0x6125 or >= 0x612A and <= 0x612D => new(2, "ro", Srdo: true),
        0x6126 or 0x6127 => new(3, "ro", Srdo: true),
        0x6128 or 0x6129 => new(4, "ro", Srdo: true),
        0x61FF => new(6, "rw", false, "0", false),
        0x6300 or 0x6400 or 0x6410 => new(5, "ro", true, Srdo: false),
        0x6301 or 0x6302 => new(5, "rw|rwr|rww", true, Srdo: false),
        >= 0x6310 and <= 0x6317 or >= 0x6320 and <= 0x6327 => new(4, "rw", Srdo: false),
        >= 0x6330 and <= 0x6337 or >= 0x6360 and <= 0x6367 => new(6, "rw", Srdo: false),
        >= 0x6340 and <= 0x6347 or >= 0x6350 and <= 0x6357 => new(0x15, "rw", Srdo: false),
        0x6401 or 0x6402 => new(4, "ro|rw", Srdo: false),
        0x6411 or 0x6412 => new(0x15, "ro|rw", Srdo: false),
        0x650A or 0x650C => new(4, "ro|const", Srdo: false),
        0x650F => new(0x15, "ro", Srdo: false),
        _ => null
    };

    internal static (int Minimum, int Maximum) Bounds(int index) => index switch
    {
        0x6005 => (1, 4),
        0x6120 or 0x6121 => (4, 4),
        0x6122 or 0x6123 => (8, 8),
        0x6124 or 0x6125 => (2, 2),
        0x612A or 0x612B => (2, 254),
        0x612C or 0x612D => (4, 254),
        0x61FF => (1, 2),
        0x650A => (1, 3),
        _ => (1, 254)
    };

    internal static ProfileProblem? Problem(int index, ulong value, bool rotary) => index switch
    {
        0x6004 when rotary && value > int.MaxValue => new("PRF003.cia406-rotary-position", "rotary position must fit in 31 bits."),
        0x6008 when rotary && value > long.MaxValue => new("PRF003.cia406-high-resolution-position", "high-resolution rotary position must fit in 63 bits."),
        0x6000 or 0x6500 when (value & 0xFE0) != 0 => new("PRF003.cia406-operating-bits", "reserves operating bits 5 to 11."),
        0x6503 or 0x6504 when (value & 0xFFC) != 0 => new("PRF003.cia406-alarm-bits", "reserves alarm bits 2 to 11."),
        0x6505 or 0x6506 when (value & 0xE00) != 0 => new("PRF003.cia406-warning-bits", "reserves warning bits 9 to 11."),
        0x650E when (value & 7) is < 1 or > 3 => new("PRF003.cia406-encoder-class", "encoder class must be C1, C2 or C3."),
        0x650E when (value & 0xF10) != 0 || (value & 0x20) != 0 && (value & 0xC0) != 0
            => new("PRF003.cia406-capability-bits", "device capability uses reserved bits or a reserved safety type."),
        0x6510 when value == 0 => new("PRF003.cia406-revolution-count", "high-resolution revolution count must be positive."),
        _ => null
    };
}
