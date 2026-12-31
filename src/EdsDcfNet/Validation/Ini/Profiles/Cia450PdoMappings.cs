namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Default PDOs of generic and rotodynamic pumps, CiA 450 v1.0.1 clause 14.4.</summary>
internal static class Cia450PdoMappings
{
    private const ushort Profile = 450;
    private const string Name = "CiA 450";
    private static readonly PdoCauses Causes = new("PRF003.cia450-pdo-highest", "PRF002.cia450-cob-id", "PRF002.cia450-pdo-reserved");
    private static readonly uint[] GenericReceive = [0x60050108];
    private static readonly uint[] RotodynamicReceive = [0x60050108, 0x600D0110, 0x63030208, 0x63030108];
    private static readonly uint[] RotodynamicTransmit = [0x600E0310, 0x60300008, 0x63040108, 0x63B00008];

    internal static void Check(ProfileCheckContext context, int offset, RawSection source, uint factory)
    {
        var type = factory >> 8;
        if (type is not (0 or 3))
            return;
        var slot = FactoryPdoMapping.PdoOffset(offset);
        CheckPdo(0x1400, type == 3 ? RotodynamicReceive : GenericReceive, "NrOfRXPDO");
        // Clause 14.4.2 defines no TPDO for a generic pump.
        if (type == 3)
            CheckPdo(0x1800, RotodynamicTransmit, "NrOfTXPDO");
        foreach (var index in type == 3 ? new[] { 0x1401, 0x1801 } : new[] { 0x1401 })
            if ((context.Document.Get(Hex(index + slot)) ?? context.Document.Get(Hex(index + slot + 0x200))) is { } reserved)
                context.Add("PRF002.reserved-index", reserved, null, Name + " reserves " + (index < 0x1800 ? "RPDO" : "TPDO") + " 2.");

        void CheckPdo(int index, uint[] words, string countKey)
        {
            index += slot;
            var transmit = index >= 0x1800;
            var checks = new ProfileObjectChecks(context, Name);
            var communication = context.Document.Get(Hex(index));
            if (communication is not null)
            {
                context.CheckListing(index, communication);
                PdoCommunicationChecks.Check(context, checks, communication, transmit ? 0x180u : 0x200u, offset == 0, Name, Causes,
                    new(5, "ro|rw|const", false, "255", false), transmit ? new(5, "rw", false, "0", false) : null);
            }

            // An omitted count marks a partial description, and CompactPDO supplies records implicitly.
            var info = context.Document.Get("DeviceInfo");
            if (info?.GetValue(countKey) is not null && Number(info.GetValue("CompactPDO")).GetValueOrDefault() == 0)
            {
                context.Require(Profile, index, source);
                if (communication is not null)
                    context.Require(Profile, index + 0x200, communication);
            }

            if (context.Document.Get(Hex(index + 0x200)) is not { } record || FactoryPdoMapping.Find(context, index + 0x200) is not { } mapping)
                return;
            context.CheckListing(index + 0x200, record);
            context.CheckNumber(record, "ObjectType", 9);
            checks.Member(record, 0, new(5, "ro|rw|const", Srdo: false), true);
            mapping.CheckFixedCount(words.Length, Name);
            // CheckWord requires every active entry. The first one is mandatory even without a readable count.
            var active = (int)Math.Min(mapping.Count ?? 0, (uint)words.Length);
            for (var sub = 1; sub <= Math.Max(active, 1); sub++)
                checks.Member(record, sub, new(7, "ro|rw|const", Srdo: false), required: active == 0);
            for (var sub = 1; sub <= active; sub++)
                mapping.CheckWord(sub, words[sub - 1] + ((uint)offset << 16), Name);
        }
    }
}
