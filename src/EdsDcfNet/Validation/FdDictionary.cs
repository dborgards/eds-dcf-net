namespace EdsDcfNet.Validation;

/// <summary>Generic object dictionary rules for CiA 1301, independent of the selected device profile.</summary>
internal static class FdDictionary
{
    // Table 63. BOOLEAN has its own diagnostic and compatibility policy.
    internal static bool Reserved(ushort type) =>
        type is 0x0E or 0x17 or >= 0x1C and <= 0x1F or 0x22 or >= 0x27 and <= 0x3F;
}
