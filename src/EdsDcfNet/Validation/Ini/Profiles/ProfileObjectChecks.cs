namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>A scalar or a single array/record member. Null means the profile leaves the attribute open.</summary>
internal sealed record ProfileEntry(ushort Type, string Access, bool? Mapping = false, string? Default = null,
    bool? Srdo = null);

internal readonly record struct ProfileProblem(string Cause, string Message);

/// <summary>Source-aware checks for profile entries, including compact arrays and DCF overrides.</summary>
internal sealed class ProfileObjectChecks(ProfileCheckContext context, string profile)
{
    internal void Value(RawSection section, ProfileEntry entry, bool generated = false)
    {
        if (!generated)
            context.CheckNumber(section, "ObjectType", 7, 7);
        context.CheckNumber(section, "DataType", entry.Type);
        if (!entry.Access.Split('|').Contains(section.GetValue("AccessType"), StringComparer.OrdinalIgnoreCase))
            context.Add("PRF002.access-type", section, "AccessType", profile + " permits AccessType=" + entry.Access + ".");
        if (entry.Mapping is { } mapping)
            context.CheckBoolean(section, "PDOMapping", mapping);
        if (entry.Srdo is { } srdo)
            context.CheckBoolean(section, "SRDOMapping", srdo);
        if (entry.Default is { } expected && section.Get("DefaultValue") is { } actual
            && !SameValue(actual.Value, expected, entry.Type))
            context.Add("PRF002.default-value", section, actual.Key, profile + " expects DefaultValue=" + expected + ".");
    }

    internal RawSection? Member(RawSection parent, int sub, ProfileEntry entry, bool required)
    {
        context.Token.ThrowIfCancellationRequested();
        var member = context.Document.Get(parent.Name + "sub" + Hex(sub));
        if (member is not null)
            Value(member, entry);
        else if (sub > 0 && sub <= Number(parent.GetValue("CompactSubObj")))
            Value(parent, entry, generated: true);
        else if (required && (sub != 0 || !(Number(parent.GetValue("CompactSubObj")) > 0)))
            MissingMember(parent, sub);
        return member;
    }

    private void MissingMember(RawSection parent, int sub)
        => context.Add("PRF001.sub-index-missing", parent, null, profile + " object " + parent.Name + "h requires sub-index " + Hex(sub) + ".");

    internal void Values(RawSection section, Func<ulong, ProfileProblem?> problem)
    {
        CheckRange(section, "DefaultValue", problem);
        if (context.IsDcf)
            CheckRange(section, "ParameterValue", problem);
    }

    internal void MemberValues(RawSection parent, byte sub, RawSection member, Func<ulong, ProfileProblem?> problem)
    {
        CheckRange(member, "DefaultValue", problem);
        var (section, key) = context.EffectiveMember(ConfiguredValues(context, parent), sub, member);
        if (key != "DefaultValue")
            CheckRange(section, key, problem);
    }

    private void CheckRange(RawSection section, string key, Func<ulong, ProfileProblem?> problem, bool signedWord = false)
    {
        if (section.GetValue(key) is { } raw && LiteralBits(raw, signedWord) is { } value && problem(value) is { } finding)
            context.Add(finding.Cause, section, key, profile + " " + finding.Message);
    }

    internal void Array(RawSection parent, ProfileEntry channel, int maximum, int minimum = 1,
        Func<ulong, ProfileProblem?>? problem = null, ProfileEntry? first = null, bool requireFirst = true,
        bool allowCountMapping = false, bool signedWord = false)
    {
        context.CheckNumber(parent, "ObjectType", 8, 7);
        var compact = Number(parent.GetValue("CompactSubObj")) ?? 0;
        var count = context.Document.Get(parent.Name + "sub0");
        ProfileProblem? CheckCount(ulong n) => n < (ulong)minimum || n > (ulong)maximum
            ? new("PRF003.highest-sub-index", "highest sub-index must be in " + Hex(minimum) + "h.." + Hex(maximum) + "h.") : null;

        if (compact > maximum || (count is null && compact > 0 && compact < minimum))
            CheckRange(parent, "CompactSubObj", CheckCount);
        var requiredMembers = minimum;
        if (count is not null)
        {
            Value(count, new(5, "ro|const", allowCountMapping ? null : false, Srdo: channel.Srdo.HasValue ? false : null));
            Values(count, CheckCount);
            // A zero minimum permits an empty array. A positive factory or DCF
            // count still requires the first channel, even if the other count is zero.
            if (minimum == 0 && (Number(count.GetValue("DefaultValue")) > 0 || Number(context.Value(count)) > 0))
                requiredMembers = 1;
        }
        else if (compact == 0)
            MissingMember(parent, 0);

        var configured = problem is null ? default : ConfiguredValues(context, parent);
        var templateChecked = false;
        // FFh is reserved for type information. Never iterate to an untrusted count.
        for (var sub = 1; sub <= 0xFE; sub++)
        {
            context.Token.ThrowIfCancellationRequested();
            var member = context.Document.Get(parent.Name + "sub" + Hex(sub));
            if (member is null && sub > compact)
            {
                if (requireFirst && sub <= requiredMembers)
                    MissingMember(parent, sub);
                continue;
            }
            if (sub > maximum)
            {
                if (member is not null)
                    context.Add("PRF003.sub-index-excess", member, null, profile + " sub-index exceeds " + Hex(maximum) + "h.");
                continue;
            }
            var special = sub == 1 && first is not null;
            if (member is not null || !templateChecked)
            {
                Value(member ?? parent, special ? first! : channel, member is null);
                if (problem is not null)
                    CheckRange(member ?? parent, "DefaultValue", problem, signedWord);
                templateChecked |= member is null && !special;
            }
            if (problem is null || !context.IsDcf)
                continue;
            if (configured.Keys?.TryGetValue((byte)sub, out var key) == true)
                CheckRange(configured.List!, key, problem, signedWord);
            else if (member is not null)
                CheckRange(member, "ParameterValue", problem, signedWord);
        }
    }
}
