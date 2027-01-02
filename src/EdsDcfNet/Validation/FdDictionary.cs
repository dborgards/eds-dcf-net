namespace EdsDcfNet.Validation;

/// <summary>Generic object dictionary rules for CiA 1301, independent of the selected device profile.</summary>
internal static class FdDictionary
{
    // Communication objects have dedicated member and count rules.
    internal static bool UsesGenericRules(ushort index) => index is < 0x1000 or >= 0x2000;

    // Table 63. BOOLEAN has its own diagnostic and compatibility policy.
    internal static bool Reserved(ushort type) =>
        type is 0x0E or 0x17 or >= 0x1C and <= 0x1F or 0x22 or >= 0x27 and <= 0x3F;

    // 463-B Tables 42–43 use ARRAY for a heterogeneous mailbox. Only the
    // matching per-slot address and mailbox type have this exception.
    internal static bool Mailbox(ushort index, ushort type, Func<byte, bool> isGateway)
    {
        if (index is < 0x6000 or >= 0xA000 || (index & 0x070F) != 0x0100)
            return false;
        var slot = (index - 0x6000) / 0x800;
        return type == 0x83 + slot * 0x40 && isGateway((byte)(slot + 1));
    }

    // Table 53 allocates 20h simple and then 20h complex types per logical device.
    internal static bool Simple(ushort type) =>
        type is > 0 and < 0x20 || type is >= 0x60 and <= 0x25F && ((type - 0x60) & 0x20) == 0;

    internal static bool Complex(ushort type) =>
        type is >= 0x20 and <= 0x25F && !Simple(type);

    internal static bool Matches(ushort index, byte code, ushort type, bool mailbox)
    {
        if (index is >= 2 and <= 0x25F && !Reserved(index) &&
            code != (Simple(index) ? CanOpenObjectType.DefType : CanOpenObjectType.DefStruct))
            return false;
        return code switch
        {
            CanOpenObjectType.Domain => type == CanOpenDataType.Domain,
            CanOpenObjectType.Var => Simple(type),
            CanOpenObjectType.Array => Simple(type) || mailbox,
            CanOpenObjectType.Record => Complex(type),
            CanOpenObjectType.DefType => type == CanOpenDataType.Unsigned32 && index < 0x260,
            CanOpenObjectType.DefStruct => type is CanOpenDataType.Unsigned16 or CanOpenDataType.Unsigned32 && index < 0x260,
            _ => true // Invalid object codes already have a separate diagnostic.
        };
    }
}
