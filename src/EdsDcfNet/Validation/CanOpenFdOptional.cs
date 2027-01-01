namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using static EdsDcfNet.Models.UsdoAccess;

/// <summary>File-level declarations for optional CiA 1301 v1.1.0 communication objects.</summary>
internal static class CanOpenFdOptional
{
    internal static readonly Dictionary<ushort, ushort> Variables = new()
    {
        [0x1002] = 7, [0x1008] = 9, [0x1009] = 9, [0x100A] = 9,
        [0x1013] = 7, [0x1015] = 6, [0x1024] = 5
    };

    internal static readonly Dictionary<ushort, (ushort Type, byte Maximum)> Arrays = new()
    {
        [0x1010] = (7, 127), [0x1011] = (7, 127), [0x1020] = (7, 2),
        [0x1026] = (5, 3), [0x1027] = (6, 254), [0x1028] = (7, 127),
        [0x1029] = (5, 254), [0x1040] = (7, 127), [0x1041] = (7, 127)
    };

    // DEFSTRUCT definitions in §§9.5.3.5–7, including sub-index zero.
    internal static readonly Dictionary<ushort, (ushort Type, ushort[] Members)> Records = new()
    {
        [0x1023] = (0x25, new ushort[] { 5, 10, 5, 10 }),
        [0x1025] = (0x24, new ushort[] { 5, 10, 5, 10 }),
        [0x1031] = (0x26, new ushort[] { 5, 7, 6, 6, 15, 7 })
    };

    internal static (UsdoAccess? Required, bool? Variable)? Access(ushort index, byte? key)
    {
        if (key == 0 && (Arrays.ContainsKey(index) || Records.ContainsKey(index)))
            return (ReadOnly, false);
        var slot = key.GetValueOrDefault();
        return index switch
        {
            0x1002 => (ReadOnly, true),
            0x1008 or 0x1009 or 0x100A or 0x1027 => (ReadOnly, false),
            0x1013 => (null, true),
            0x1015 or 0x1011 or 0x1020 => (ReadWrite, true),
            0x1024 => (WriteOnly, true),
            0x1010 or 0x1028 or 0x1029 => (null, null),
            0x1023 or 0x1025 when slot == 1 => (null, true),
            0x1025 => (ReadOnly, false),
            0x1026 when slot == 1 => (WriteOnly, true),
            0x1031 when slot is 2 or 3 => (ReadWrite, true),
            0x1031 when slot == 5 => (ReadWrite, null), // Table 201 permits variable or constant processing.
            0x1023 or 0x1026 or 0x1031 or 0x1040 or 0x1041 => (ReadOnly, true),
            _ => null
        };
    }

    internal static string? ValueProblem(ushort index, byte key, uint value, bool configured)
    {
        switch (index)
        {
            // Tables 144–145 and 148–149. Only a configured value can be a write signature.
            case 0x1010 when value > 7 && !(configured && value == 0x65766173):
            case 0x1011 when value > 1 && !(configured && value == 0x64616F6C):
                return "Reserved capability bits or invalid parameter command signature.";
            case 0x1028:
                if ((value & 0x40000000) != 0)
                    return "EMCY consumer bit 30 is reserved.";
                break;
            case 0x1029 when value is >= 3 and <= 127:
                return "Error behavior 03h to 7Fh is reserved.";
            case 0x1031 when key == 1 && (value & 0xFFFF) > (value >> 16):
                return "Recorded errors exceed the capacity of the history.";
            case 0x1031 when key == 2 && value > 10:
                return "Reserved history command or nonzero reserved command byte.";
            case 0x1031 when key == 5 && (value & 0x1F000000) != 0:
                return "History processing bits 24 to 28 are reserved.";
            case 0x1040 or 0x1041:
                // Figures 67 and 68 exchange the positions of port and network.
                var network = (byte)(value >> (index == 0x1040 ? 8 : 16));
                if (value > 0xFFFFFF || !ValidId(network) || !ValidId((byte)value))
                    return "Expected high byte zero and network/node IDs in 1 to 127 or FFh.";
                break;
        }
        return null;

        static bool ValidId(byte id) => id is >= 1 and <= 127 or 255;
    }
}
