namespace EdsDcfNet.Checker;

using System.Globalization;
using EdsDcfNet.Compatibility;

/// <summary>The lines of the sections and keys of an EDS or DCF.</summary>
internal sealed class EntryLines
{
    private readonly Dictionary<string, int> _lines = new(StringComparer.OrdinalIgnoreCase);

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
                var key = Key(section, line[..separator].Trim());
                if (separator == line.Length - 1 && char.IsAsciiDigit(line[0]))
                {
                    // An entry of a list without a value is none for the reader.
                    lines._lines.Remove(key);
                }
                else
                {
                    lines._lines[key] = number;
                }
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
        if (finding.Index is not { } index)
        {
            return Find(finding.Name, finding.Attribute);
        }

        var section = index.ToString("X", CultureInfo.InvariantCulture);
        if (finding.SubIndex is { } listed && ListOf(section, finding.Attribute) is { } list
            && _lines.TryGetValue(Key(section + list, listed.ToString(CultureInfo.InvariantCulture)), out var entry))
        {
            return entry;
        }

        return (finding.SubIndex is { } sub ? Find(section + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), finding.Attribute) : null)
            ?? Find(section, finding.SubIndex is null ? finding.Attribute : null);
    }

    // The list whose entries replace what the sections of the sub-objects say, as for the reader.
    private string? ListOf(string section, string? attribute) => attribute switch
    {
        "ParameterValue" => "Value",
        "Denotation" => "Denotation",
        "ParameterName" when _lines.ContainsKey(Key(section, "CompactSubObj")) => "Name",
        _ => null,
    };

    private int? Find(string section, string? key)
        => _lines.TryGetValue(Key(section, key ?? string.Empty), out var line) || _lines.TryGetValue(Key(section, string.Empty), out line) ? line : null;

    private static string Key(string section, string key) => section + "]" + key;
}
