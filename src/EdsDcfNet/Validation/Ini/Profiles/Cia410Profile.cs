namespace EdsDcfNet.Validation;

/// <summary>CiA 410-B v1.1.0 clause 6 types, 410-C and 410-F Annex A access attributes.</summary>
internal static class Cia410Profile
{
    internal static bool IsKnown(int index)
        => Scalar(index, false) is not null || Channel(index) is not null || index == 0x6200;

    internal static bool IsSafety(int index) => index is >= 0x6200 and <= 0x63FF && IsKnown(index);

    // CiA 410 v1.3.0 leaves the PDO mapping of the 32-bit slopes and of 6121h, 6123h and 6124h
    // open. 410-C narrows it, so classic files may use either. CANopen FD only has 410-F.
    // 410-B prints ARRAY for 6110h, 6121h and 63FEh, but defines them at sub-index 0 only.
    internal static ProfileEntry? Scalar(int index, bool fd) => index switch
    {
        0x6000 => new(6, "rw|rwr|rww|ro|const", null, Srdo: false),
        0x6010 or 0x6020 or 0x6511 => new(3, "ro", true, Srdo: false),
        0x6110 or 0x6120 => new(4, "ro", fd ? true : null, Srdo: false),
        0x6011 or 0x6021 or 0x6111 => new(5, "rw", false, "0", false),
        0x6121 => new(5, "rw", fd ? false : null, "0", false),
        0x6012 or 0x6022 => new(3, "rw", Srdo: false),
        0x6013 or 0x6014 or 0x6023 or 0x6024 => new(3, "rw", false, "0", false),
        0x6112 or 0x6122 => new(4, "rw", Srdo: false),
        0x6113 or 0x6114 => new(4, "rw", false, "0", false),
        0x6123 or 0x6124 => new(4, "rw", fd ? false : null, "0", false),
        0x63FE => new(5, "ro|rw", false, "0", false),
        0x67FF => new(7, "ro|const", Srdo: false),
        _ => null
    };

    internal static ProfileEntry? Channel(int index) => index switch
    {
        0x6210 or 0x6211 or 0x6220 or 0x6221 or 0x6310 or 0x6311 or 0x6320 or 0x6321 => new(2, "ro", Srdo: true),
        0x63FF => new(6, "ro|rw", Srdo: false),
        _ => null
    };

    internal static (int Minimum, int Maximum) Bounds(int index) => index switch
    {
        0x63FF => (1, 254),
        >= 0x6310 => (4, 4),
        _ => (2, 2)
    };

    /// <summary>Member of the safety configuration record 6200h (410-B, Table 51).</summary>
    internal static ProfileEntry SafetyParameter(int sub)
        => new(sub switch { 1 or 2 => 3, 3 or 4 => 4, _ => 5 }, "ro|rw", Srdo: false);

    internal static ProfileProblem? Problem(int index, ulong value) => index switch
    {
        0x6000 when value is not (1 or 10 or 100 or 1000)
            => new("PRF003.cia410-resolution", "resolution must be 1, 10, 100 or 1000."),
        0x6011 or 0x6021 or 0x6111 or 0x6121 when (value & 0x1C) != 0
            => new("PRF003.cia410-operating-bits", "reserves operating parameter bits 2 to 4."),
        _ => null
    };
}
