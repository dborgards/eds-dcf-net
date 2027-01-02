namespace EdsDcfNet.Validation;

/// <summary>Generic object dictionary rules for CiA 1301, independent of the selected device profile.</summary>
internal static class FdDictionary
{
    // Table 63. BOOLEAN has its own diagnostic and compatibility policy.
    internal static bool Reserved(ushort type) =>
        type is 0x0E or 0x17 or >= 0x1C and <= 0x1F or 0x22 or >= 0x27 and <= 0x3F;

    // 463-B Tables 42–43 use ARRAY for a heterogeneous mailbox. Only the
    // matching per-slot address and mailbox type have this exception.
    internal static bool Mailbox(ushort index, ushort type, Dictionary<ushort, Models.CanOpenObject> objects)
    {
        if (index is < 0x6000 or >= 0xA000 || (index & 0x070F) != 0x0100)
            return false;
        var slot = (index - 0x6000) / 0x800;
        if (type != 0x83 + slot * 0x40 || !objects.TryGetValue(0x1000, out var devices) ||
            !devices.SubObjects.TryGetValue((byte)(slot + 1), out var device))
            return false;
        return Gateway(device.DefaultValue) || Gateway(device.ParameterValue);

        static bool Gateway(string? value) => PdoTesting.CanOpenFdPdoLayout.Number(value) is uint word && (word & 0xFFF) == 463;
    }
}
