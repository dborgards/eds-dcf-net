namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Causes a profile reports for its predefined TPDO communication records.</summary>
internal sealed record TpdoCauses(string Highest, string CobId, string Reserved);

/// <summary>The predefined TPDO communication record that the sensor profiles CiA 406 and 410 share.</summary>
internal static class TpdoCommunicationChecks
{
    internal static void Check(ProfileCheckContext context, ProfileObjectChecks checks, RawSection record, int ordinal,
        bool firstDevice, string profile, TpdoCauses causes, ProfileEntry transmissionType, ProfileEntry syncStart)
    {
        context.CheckNumber(record, "ObjectType", 9);
        var count = checks.Member(record, 0, new(5, "ro|const", Srdo: false), true);
        if (count is not null)
            checks.Values(count, n => n is < 2 or > 6 ? new(causes.Highest, "TPDO highest sub-index must be in 2..6.") : null);
        var id = checks.Member(record, 1, new(7, "ro|rw|const", Srdo: false), true);
        if (firstDevice && id?.GetValue("DefaultValue") is { } raw && CobId(raw, out var formula) is { } cob)
        {
            var expected = 0x180u + ((uint)ordinal << 8);
            var baseId = cob & ~0x40000000u;
            if (formula ? baseId != expected : baseId <= expected || baseId > expected + 127)
                context.Add(causes.CobId, id, "DefaultValue", profile + " expects COB-ID 0x" + Hex((int)expected) + " + node-ID.");
        }
        checks.Member(record, 2, transmissionType, true);
        checks.Member(record, 3, new(6, "rw", false, "0", false), false);
        if (context.Document.Get(record.Name + "sub4") is { } reserved)
            context.Add(causes.Reserved, reserved, null, profile + " reserves TPDO communication sub-index 4.");
        checks.Member(record, 5, new(6, "rw", false, "0", false), false);
        checks.Member(record, 6, syncStart, false);
    }
}
