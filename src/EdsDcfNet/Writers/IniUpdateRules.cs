namespace EdsDcfNet.Writers;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;

/// <summary>Model-dependent EDS and DCF rules for updating existing INI text.</summary>
internal static class IniUpdateRules
{
    internal static void CheckCompactRemovals(ICanOpenFileModel updated,
        Func<string, Exception?, WriteException> failure)
    {
        foreach (var pair in updated.ObjectDictionary.Objects)
        {
            var limit = Math.Min(pair.Value.ExpandedCompactLimit, IniWriterBase.GetCompactMaxSubIndex(pair.Value));
            if (limit == 0)
                continue;

            for (var subIndex = 0; subIndex <= limit; subIndex++)
            {
                if (!pair.Value.SubObjects.ContainsKey((byte)subIndex))
                {
                    throw failure(FormattableString.Invariant(
                        $"CompactSubObj would recreate removed sub-object 0x{pair.Key:X4}:{subIndex:X2}. Reduce or clear CompactSubObj before updating."), null);
                }
            }
        }
    }

    // A compact-list key is consumed only if its source member actually exists and,
    // for Name, the source object uses compact storage. The desired value comes
    // from the edited model, regardless of whether the writer emits a list or section.
    internal static CompactListChange? GetCompactListChange(ICanOpenFileModel before, ICanOpenFileModel after,
        ushort index, byte subIndex, string suffix)
    {
        if (!before.ObjectDictionary.Objects.TryGetValue(index, out var source)
            || !source.SubObjects.TryGetValue(subIndex, out var original)
            || (suffix == "Name" && source.CompactSubObj.GetValueOrDefault() == 0))
            return null;

        var oldValue = Select(original, suffix);
        if (!after.ObjectDictionary.Objects.TryGetValue(index, out var target)
            || !target.SubObjects.TryGetValue(subIndex, out var updated)
            || (suffix == "Name" && IniWriterBase.GetCompactMaxSubIndex(target) == 0))
            return new CompactListChange(oldValue, null, false);

        return new CompactListChange(oldValue, Select(updated, suffix), true);
    }

    private static string? Select(CanOpenSubObject member, string suffix) => suffix switch
    {
        "Name" => member.ParameterName,
        "Value" => member.ParameterValue,
        _ => member.Denotation
    };

    private static readonly HashSet<string> CommissioningNumbers = new(StringComparer.OrdinalIgnoreCase)
    {
        "NodeID", "Baudrate", "NetNumber", "LSS_SerialNumber"
    };

    internal static bool IsNumber(ICanOpenFileModel model, string section, string key)
    {
        if (model is DeviceConfigurationFile &&
            section.Equals(DcfReader.NormativeCommissioningSection, StringComparison.OrdinalIgnoreCase))
            return CommissioningNumbers.Contains(key);

        const string suffix = "ObjectLinks";
        if (!section.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return false;

        // A look-alike vendor section or an entry above the count carries arbitrary text.
        var prefix = section[..^suffix.Length];
        if (!ushort.TryParse(prefix, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var index)
            || !prefix.Equals(index.ToString("X", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            || !model.ObjectDictionary.Objects.TryGetValue(index, out var obj))
            return false;

        return key.Equals(SectionEntryKeys.ObjectLinksCountKey, StringComparison.OrdinalIgnoreCase)
            || (SectionEntryKeys.TryParseEntryNumber(key, out var position) && position <= obj.ObjectLinks.Count);
    }

    internal static string FormatNumber(string original, string canonical)
    {
        var value = ValueConverter.ParseInteger(canonical);
        if (original.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var digits = original[2..];
            var format = digits.Any(c => c is >= 'a' and <= 'f') ? "x" : "X";
            return original[..2] + value.ToString(format, CultureInfo.InvariantCulture).PadLeft(digits.Length, '0');
        }

        // Leading zero followed by a digit denotes octal, including on overflow
        // of the old field width. Always keep an extra leading zero in that case.
        if (original.Length > 1 && original[0] == '0' && char.IsDigit(original[1]))
            return ("0" + Convert.ToString((long)value, 8)).PadLeft(original.Length, '0');

        if (uint.TryParse(original, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            return (original.StartsWith('+') ? "+" : "") + value.ToString(CultureInfo.InvariantCulture);
        return canonical;
    }
}

/// <summary>Effective member values of a consumed source list entry, independent of storage format.</summary>
internal readonly record struct CompactListChange(string? Before, string? After, bool TargetApplies);
