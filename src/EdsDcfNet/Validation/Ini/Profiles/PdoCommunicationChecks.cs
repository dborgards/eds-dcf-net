namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Causes a profile reports for its predefined PDO communication records.</summary>
internal sealed record PdoCauses(string Highest, string CobId, string Reserved);

/// <summary>The predefined PDO communication record that several sensor and actuator profiles share.</summary>
internal static class PdoCommunicationChecks
{
    internal static void Check(ProfileCheckContext context, ProfileObjectChecks checks, RawSection record, uint cobBase,
        bool firstDevice, string profile, PdoCauses causes, ProfileEntry transmissionType, ProfileEntry? syncStart)
    {
        // Only TPDOs have a SYNC start value at sub-index 6 (CiA 301 v4.2.0, Tables 65 and 70).
        var direction = syncStart is null ? "RPDO" : "TPDO";
        var highest = syncStart is null ? 5u : 6u;
        context.CheckNumber(record, "ObjectType", 9);
        var count = checks.Member(record, 0, new(5, "ro|const", Srdo: false), true);
        if (count is not null)
            checks.Values(count, n => n < 2 || n > highest
                ? new(causes.Highest, direction + " highest sub-index must be in 2.." + Hex((int)highest) + ".") : null);
        var id = checks.Member(record, 1, new(7, "ro|rw|const", Srdo: false), true);
        if (firstDevice && id?.GetValue("DefaultValue") is { } raw && CobId(raw, out var formula) is { } cob)
        {
            var baseId = cob & ~0x40000000u;
            if (formula ? baseId != cobBase : baseId <= cobBase || baseId > cobBase + 127)
                context.Add(causes.CobId, id, "DefaultValue", profile + " expects COB-ID 0x" + Hex((int)cobBase) + " + node-ID.");
        }
        checks.Member(record, 2, transmissionType, true);
        checks.Member(record, 3, new(6, "rw", false, "0", false), false);
        if (context.Document.Get(record.Name + "sub4") is { } reserved)
            context.Add(causes.Reserved, reserved, null, profile + " reserves " + direction + " communication sub-index 4.");
        checks.Member(record, 5, new(6, "rw", false, "0", false), false);
        if (syncStart is not null)
            checks.Member(record, 6, syncStart, false);
    }
}
