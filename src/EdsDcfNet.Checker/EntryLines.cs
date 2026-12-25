namespace EdsDcfNet.Checker;

using System.Globalization;
using EdsDcfNet.Compatibility;

/// <summary>The lines of the sections and keys of an EDS or DCF.</summary>
internal sealed class EntryLines
{
    private const byte MaxListedSubIndex = 254;

    private readonly Dictionary<string, int> _lines = new(StringComparer.OrdinalIgnoreCase);

    // The keys of each section in the order the reader goes through them: a repeated key keeps its first place.
    private readonly Dictionary<string, OrderedDictionary<string, (int Line, bool HasValue)>> _entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Notes where each section starts and each key stands; of a key that is there twice the last one counts, as for the reader.</summary>
    public static EntryLines Of(IEnumerable<string> text)
    {
        var lines = new EntryLines();
        var section = string.Empty;
        var number = 0;
        foreach (var raw in text)
        {
            number++;
            var line = raw.Trim();
            var separator = line.IndexOf('=', StringComparison.Ordinal);
            var end = line.IndexOf(']', StringComparison.Ordinal);
            if (line.StartsWith('[') && end > 0)
            {
                // A comment may follow the name.
                section = line[1..end].Trim();
                lines._lines.TryAdd(Key(section, string.Empty), number);
            }
            else if (separator > 0 && line[0] != ';')
            {
                var key = line[..separator].Trim();
                lines._lines[Key(section, key)] = number;
                if (!lines._entries.TryGetValue(section, out var entries))
                {
                    lines._entries[section] = entries = new(StringComparer.OrdinalIgnoreCase);
                }

                entries[key] = (number, separator < line.Length - 1);
            }
        }

        return lines;
    }

    /// <summary>
    /// The line of the attribute, or of the closest thing around it the file has: the sub-object,
    /// the object. <see langword="null"/> for an object that is gone.
    /// </summary>
    public int? Find(CompatibilityFinding finding)
    {
        return finding.Index is { } index ? Find(index, finding.SubIndex, finding.Attribute) : Find(finding.Name, finding.Attribute);
    }

    /// <summary>
    /// The line of an attribute of an object or sub-object, or of the closest thing around it the file
    /// has; <see langword="null"/> when it has no such object.
    /// </summary>
    public int? Find(int index, byte? subIndex, string? attribute)
    {
        var section = index.ToString("X", CultureInfo.InvariantCulture);
        return (subIndex is { } listed && ListOf(section, attribute) is { } list ? FindListed(section + list, listed) : null)
            ?? (subIndex is { } sub ? Find(section + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), attribute) : null)
            ?? Find(section, subIndex is null ? attribute : null);
    }

    // The list whose entries replace what the sections of the sub-objects say, as for the reader.
    private string? ListOf(string section, string? attribute) => attribute switch
    {
        "ParameterValue" => "Value",
        "Denotation" => "Denotation",
        "ParameterName" when _lines.ContainsKey(Key(section, "CompactSubObj")) => "Name",
        _ => null,
    };

    // As for the reader, 2 and 02 are the same sub-index, an entry without a value is none, and the last one counts.
    private int? FindListed(string section, byte subIndex)
    {
        int? found = null;
        if (subIndex is > 0 and <= MaxListedSubIndex && _entries.TryGetValue(section, out var entries))
        {
            foreach (var (key, (line, hasValue)) in entries)
            {
                if (hasValue && byte.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number == subIndex)
                {
                    found = line;
                }
            }
        }

        return found;
    }

    private int? Find(string section, string? key)
        => _lines.TryGetValue(Key(section, key ?? string.Empty), out var line) || _lines.TryGetValue(Key(section, string.Empty), out line) ? line : null;

    private static string Key(string section, string key) => section + "]" + key;
}
