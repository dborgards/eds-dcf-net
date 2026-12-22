namespace EdsDcfNet.Validation;

using System.Globalization;
using static ProfileCheckContext;

/// <summary>Factory mapping only. The generic PDO checks independently validate the configured DCF layout.</summary>
internal sealed class FactoryPdoMapping
{
    private readonly ProfileCheckContext _context;
    private readonly RawSection _record;
    private readonly RawSection? _subZero;
    private readonly uint _compact;

    private FactoryPdoMapping(ProfileCheckContext context, RawSection record)
    {
        _context = context;
        _record = record;
        _subZero = context.Document.Get(record.Name + "sub0");
        _compact = Number(record.GetValue("CompactSubObj")) ?? 0;
        // An explicit member replaces its template, even if it omits DefaultValue.
        Count = _subZero is null ? (_compact == 0 ? null : _compact) : Number(_subZero.GetValue("DefaultValue"));
    }

    internal uint? Count { get; }

    internal static FactoryPdoMapping? Find(ProfileCheckContext context, int index)
    {
        context.Token.ThrowIfCancellationRequested();
        return context.Document.Get(Hex(index)) is { } record ? new(context, record) : null;
    }

    // CiA 301 §7.2.2.1 and CiA 312-2 Table 1: the two address spaces have different strides.
    internal static int PdoOffset(int profileOffset) => profileOffset / 0x800 * 0x40;

    internal static void CheckDisabled(ProfileCheckContext context, int slot, bool multiple, int exempt, string profile)
    {
        foreach (var (index, _) in context.Objects(0x1400, 0x19FF))
        {
            var ordinal = index - (index >= 0x1800 ? 0x1800 : 0x1400) - slot;
            if (ordinal < exempt || ordinal >= (multiple ? 64 : 512))
                continue;
            if (context.Document.Get(Hex(index) + "sub1") is { } id && id.GetValue("DefaultValue") is { } raw
                && CobId(raw, out _) < 0x80000000u)
                context.Add("PRF002.pdo-enabled", id, "DefaultValue", profile + " requires these PDOs to be disabled by default.");
        }
    }

    /// <summary>Report invalid counts and limit comparisons to slots that fit in this PDO.</summary>
    internal int ActiveCount(int maximum, string profile)
    {
        if (Count is not { } count)
            return 0;
        if (count == 0 || count > maximum)
            _context.Add("PRF002.mapping-count-range", _subZero ?? _record, _subZero is null ? "CompactSubObj" : "DefaultValue",
                string.Format(CultureInfo.InvariantCulture, "{0} expects 1 to {1} entries in the default mapping of {2}h.",
                    profile, maximum, _record.Name));
        return (int)Math.Min(count, (uint)maximum);
    }

    internal void CheckFixedCount(int expected, string profile)
    {
        if (Count is { } count && count != expected)
            _context.Add("PRF002.mapping-count-fixed", _subZero ?? _record, _subZero is null ? "CompactSubObj" : "DefaultValue",
                string.Format(CultureInfo.InvariantCulture, "{0} expects a default mapping count of {1} in {2}h.",
                    profile, expected, _record.Name));
    }

    private RawSection? Member(int sub)
        => _context.Document.Get(_record.Name + "sub" + Hex(sub)) ?? (sub <= _compact ? _record : null);

    internal uint? Word(int sub) => Number(Member(sub)?.GetValue("DefaultValue"));

    internal void CheckWord(int sub, uint expected, string profile)
    {
        var section = Member(sub);
        if (section?.Get("DefaultValue") is { } entry && Number(entry.Value) != expected)
            _context.Add("PRF002.mapping-word", section, "DefaultValue", string.Format(CultureInfo.InvariantCulture,
                "{0} expects DefaultValue=0x{1:X8} at {2}h:{3:X2}h.", profile, expected, _record.Name, sub));
    }
}
