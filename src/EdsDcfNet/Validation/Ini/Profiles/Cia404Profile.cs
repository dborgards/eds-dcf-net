namespace EdsDcfNet.Validation;

/// <summary>CiA 404-1 v2.1.0 §9 and CiA 404-2 v2.0.0 §4. A null mapping flag means optional.</summary>
internal static class Cia404Profile
{
    // Alarm 1..16 repeat at steps of 10h. Only x-prefixed parameters repeat in the four type banks.
    internal static int Canonical(int index) => (index & 0xF00) == 0x500 ? index & ~0xF0 : index;

    internal static ProfileEntry? Entry(int index)
    {
        ushort type = (index >> 12) switch { 6 => 8, 7 => 3, 8 => 0x10, _ => 4 };
        var canonical = Canonical(index);
        return (canonical & 0xFFF) switch
        {
            0x100 or 0x130 or 0x140 or 0x401 => new(type, "ro", null),
            0x120 or 0x121 or 0x320 or 0x321 or 0x50B => new(type, "rw", false, "1"),
            0x122 or 0x123 or 0x322 or 0x323 => new(type, "rw", false, "2"),
            0x148 or 0x149 or 0x60A => new(type, "rw"),
            0x60B => new(type, "ro"),
            0x300 or 0x330 or 0x400 or 0x402 or 0x403 or 0x500 or 0xF50 or 0xF51
                => new(type, "rw", null, "0"),
            0x103 or 0x124 or >= 0x133 and <= 0x136 or 0x138 or >= 0x143 and <= 0x146
                or 0x324 or 0x341 or 0x342 or 0x404 or 0x405 or >= 0x430 and <= 0x433
                or >= 0x440 and <= 0x445 or >= 0x450 and <= 0x457 or 0x504 or 0x50A
                => new(type, "rw", false, "0"),
            _ => FixedEntry(canonical)
        };
    }

    private static ProfileEntry? FixedEntry(int index) => index switch
    {
        0x6000 or 0x6150 or 0x6600 or 0x6601 or 0x6603 or 0x6F20 or 0x6F31 => new(5, "ro", null),
        0x6002 or 0x6112 or 0x6161 or 0x61A0 or 0x6202 or 0x6207 or 0x6302 or 0x6312
            or 0x6332 or 0x6426 or 0x6508 or 0x6509 or 0x650C => new(5, "rw", false, "0"),
        0x6020 => new(1, "ro|const", null),
        0x6030 or 0x6240 or 0x6260 or 0x6507 or 0x6F60 => new(1, "rw", false, "0"),
        0x6101 or 0x6131 or 0x6210 or 0x6280 or 0x6303 or 0x6503 => new(7, "rw"),
        0x6102 or 0x6132 or 0x6407 or 0x6435 => new(5, "rw"),
        0x6110 or 0x6310 or 0x6413 or 0x6414 => new(6, "rw", false, "0"),
        0x6111 or 0x6125 or 0x6139 or 0x6325 => new(7, "wo"),
        0x6114 => new(7, "rw|ro"),
        >= 0x6115 and <= 0x6118 => new(9, "ro"),
        0x6119 => new(11, "ro"),
        0x611A => new(12, "ro"),
        0x611B => new(13, "ro"),
        0x611C => new(5, "rw", null),
        0x611D => new(10, "ro"),
        0x6126 => new(8, "rw", false, "1"),
        0x6127 => new(8, "rw", false, "0"),
        0x6160 or 0x6611 or 0x6612 or 0x6F30 => new(5, "wo", null),
        0x61A1 => new(6, "rw", false, "1"),
        0x61A2 => new(8, "rw"),
        0x61B0 or 0x61B1 => new(9, "rw"),
        0x6200 or 0x6425 or 0x6F52 or 0x6F53 => new(5, "rw", null, "0"),
        0x6206 => new(5, "rw", false, "255"),
        0x6220 or 0x6420 or 0x6421 or 0x6422 or 0x6424 => new(1, "rw", null, "0"),
        0x6250 => new(1, "rw", false, "1"),
        0x6301 or 0x6331 or 0x6406 or 0x6415 or 0x6505 => new(7, "rw", false, "0"),
        0x6340 or 0x6506 => new(5, "rw", false, "1"),
        0x6410 or 0x6411 or 0x6427 => new(6, "ro", null),
        0x6412 => new(6, "rw", null, "0"),
        0x6423 => new(5, "rw", null, "255"),
        0x6434 or 0x6458 => new(7, "rw", false, "0x00030000"),
        0x6459 => new(5, "rw|ro"),
        0x650D or 0x6602 => new(1, "ro", null),
        0x650E => new(1, "wo"),
        0x6610 => new(1, "wo", null),

        // Part 2. x60A and x60B are handled in the typed banks above.
        0x611E or 0x61E1 => new(7, "const"),
        0x6152 or 0x6162 => new(6, "ro", null),
        0x61E0 => new(5, "rw|const", false, "0"),
        0x61E2 => new(5, "ro"),
        0x61E3 => new(5, "rw", false, "1"),
        0x61E4 => new(15, "ro", null),
        0x660C => new(5, "rw", false, "0"),
        0x6622 => new(1, "ro", null),
        0x6623 => new(5, "ro", null),
        0x6630 => new(1, "wo", null),
        0x6E00 => new(7, "ro", false, "0x0100014B"),
        _ => null
    };

    internal static ProfileProblem? Problem(int index, ulong value) => Canonical(index) switch
    {
        0x6101 or 0x6131 or 0x6301 or 0x6331 or 0x6406 or 0x6415 or 0x6434 or 0x6458
            when (value & 255) != 0 => new("PRF003.cia404-si-unit", "reserves the low byte of an SI unit."),
        0x6102 or 0x6132 or 0x6302 or 0x6332 or 0x6407 or 0x6435 or 0x6459 when value > 9
            => new("PRF003.cia404-decimal-digits", "allows 0 to 9 decimal digits."),
        0x6112 or 0x6312 when value is >= 2 and <= 9 => new("PRF003.cia404-operating-mode", "reserves operating modes 2 to 9."),
        0x611C when value is 1 or > 3 => new("PRF003.cia404-teds-command", "reserves this TEDS command."),
        0x61A0 when value is >= 5 and <= 99 => new("PRF003.cia404-filter-type", "reserves filter types 5 to 99."),
        0x6340 or 0x6506 when value > 1 => new("PRF003.cia404-fault-mode", "allows fault modes 0 and 1."),
        >= 0x6410 and <= 0x6414 when value is > 1000 and < 0xFC18 => new("PRF003.cia404-controller-output", "limits controller output to ±1000."),
        0x6423 when value is >= 4 and <= 127 => new("PRF003.cia404-controller-mode", "reserves controller modes 4 to 127."),
        0x6160 or 0x6425 or 0x6509 when value > 15 => new("PRF003.cia404-reserved-bits", "reserves bits 4 to 7."),
        0x6508 when value is >= 8 and <= 0x11 or > 0x17 => new("PRF003.cia404-alarm-type", "reserves this alarm type."),
        0x660C when value > 8 => new("PRF003.cia404-and-group", "allows AND groups 0 to 8."),
        0x6E00 when (value & 255) != 0x4B || ((value >> 8) & 255) is not (1 or 2) || value >> 24 == 0
            => new("PRF003.cia404-euromap-code", "requires EUROMAP 75 code 4Bh, profile code 1 or 2 and a nonzero version."),
        _ => null
    };
}
