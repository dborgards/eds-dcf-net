namespace EdsDcfNet.Validation;

/// <summary>Device type and presence rules shared by the INI checker and FD logical devices.</summary>
internal static class Cia410Requirements
{
    /// <summary>CiA 410-C and 410-F v1.1.0, Table 2. The flags are the upper word of the device type.</summary>
    internal static bool ValidDeviceType(uint flags, bool fd)
        => (flags & 255) is >= 1 and <= 4 && PdoSelection(flags) is 0 or 1 or 2 or 7
            && (fd ? SrdoSelection(flags) == 0 : SrdoSelection(flags) is 0 or 6 or 7) && (flags & 0xC000) == 0;

    internal static uint PdoSelection(uint flags) => (flags >> 8) & 7;

    internal static uint SrdoSelection(uint flags) => (flags >> 11) & 7;

    /// <summary>CiA 410-B v1.1.0, Table A.1. Reserved classes only share the resolution.</summary>
    internal static HashSet<int> RequiredObjects(uint? flags, bool fd, Func<int, bool> has)
    {
        var required = new HashSet<int> { 0x6000 };
        if (flags is not { } value || (value & 255) is < 1 or > 4)
            return required;
        var type = value & 255;
        // Table A.1 marks the safety sequences as mandatory per class, but clause 5.1 makes
        // CANopen Safety itself optional. Only a declared SRDO selection requires them.
        var safety = !fd && SrdoSelection(value) is 6 or 7;
        if (safety)
            required.UnionWith([0x6200, 0x63FE, 0x63FF]);

        // Table A.1 ties the offsets only to the presets in the resolution of the class.
        var axis = type >= 3 ? 0x6110 : 0x6010;
        var sequence = type >= 3 ? 0x6310 : 0x6210;
        Axis(axis, sequence, supported: true);
        Axis(axis + 0x10, sequence + 0x10, supported: type is 2 or 4);
        return required;

        void Axis(int slope, int safe, bool supported)
        {
            if (supported)
                required.UnionWith([slope, slope + 1]);
            if (supported && safety)
                required.UnionWith([safe, safe + 1]);
            if (has(slope + 2))
                required.Add(slope + 3);
        }
    }
}
