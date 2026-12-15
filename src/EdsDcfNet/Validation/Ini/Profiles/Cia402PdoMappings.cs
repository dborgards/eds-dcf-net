namespace EdsDcfNet.Validation;

/// <summary>Generic drive PDO defaults, CiA 402-3 v5.0.0 §6.2.2–6.2.17.</summary>
internal static class Cia402PdoMappings
{
    // The first seven PDOs start with controlword/statusword. RPDO 8 is a
    // broadcast command, TPDO 8 carries only the wide actual position.
    private static readonly uint[] Receive = { 0, 0x60600008, 0x607A0020, 0x60FF0020, 0x60710010, 0x60420010, 0x60FE0120, 0x60600008 };
    private static readonly uint[] Transmit = { 0, 0x60610008, 0x60640020, 0x606C0020, 0x60770010, 0x60440010, 0x60FD0020, 0 };

    internal static void Check(ProfileCheckContext context, int offset, RawSection source)
    {
        var slot = FactoryPdoMapping.PdoOffset(offset);
        var shift = (uint)offset << 16;
        var info = context.Document.Get("DeviceInfo");
        if (info is not null && !(ProfileCheckContext.Number(info.GetValue("CompactPDO")) > 0))
        {
            CheckFirst(info, 0x1400 + slot, "NrOfRXPDO");
            CheckFirst(info, 0x1800 + slot, "NrOfTXPDO");
        }
        for (var pdo = 0; pdo < Receive.Length; pdo++)
        {
            Compare(0x1600 + slot + pdo, 0x60400010, Receive[pdo]);
            Compare(0x1A00 + slot + pdo, pdo == 7 ? 0x61120040u : 0x60410010u, Transmit[pdo]);
        }

        void CheckFirst(RawSection deviceInfo, int index, string countKey)
        {
            if (context.Document.Get(ProfileCheckContext.Hex(index)) is not { } record)
            {
                if (deviceInfo.GetValue(countKey) is not null)
                    context.Missing(index, source);
            }
            else if (context.Document.Get(ProfileCheckContext.Hex(index + 0x200)) is null)
                context.Missing(index + 0x200, record);
        }

        void Compare(int index, uint first, uint second)
        {
            var mapping = FactoryPdoMapping.Find(context, index);
            if (mapping?.Count is not { } count)
                return;
            mapping.CheckFixedCount(second == 0 ? 1 : 2, "CiA 402");
            if (count > 0)
                mapping.CheckWord(1, first + shift, "CiA 402");
            if (count > 1 && second != 0)
                mapping.CheckWord(2, second + shift, "CiA 402");
        }
    }
}
