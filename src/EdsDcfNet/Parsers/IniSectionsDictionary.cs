namespace EdsDcfNet.Parsers;

using System.Globalization;

/// <summary>
/// Case-insensitive collection of the INI sections of a file that records the order of the
/// section headers. <see cref="Dictionary{TKey,TValue}"/> enumeration order is not a
/// guaranteed insertion order, so consumers that must keep the file order read
/// <see cref="NamesInOrder"/>. The parser inserts each new section through <see cref="Set"/> (the inherited indexer does not record the order).
/// </summary>
internal sealed class IniSectionsDictionary : Dictionary<string, Dictionary<string, string>>
{
    private const string SubSeparator = "sub";
    private static readonly HashSet<byte> NoSubIndexes = new();

    private readonly List<string> _order = new();
    private readonly Dictionary<ushort, HashSet<byte>> _subIndexes = new();

    internal IniSectionsDictionary()
        : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    internal IReadOnlyList<string> NamesInOrder => _order;

    internal void Set(string name, Dictionary<string, string> section)
    {
        Add(name, section);
        _order.Add(name);

        if (TryParseSubObjectName(name, out var index, out var subIndex))
        {
            if (!_subIndexes.TryGetValue(index, out var subIndexes))
            {
                subIndexes = new HashSet<byte>();
                _subIndexes.Add(index, subIndexes);
            }

            subIndexes.Add(subIndex);
        }
    }

    /// <summary>
    /// The sub-indexes of <paramref name="index"/> that have an <c>[xxxxsubN]</c> section, so that
    /// a reader does not have to ask for each of the 256 possible names.
    /// </summary>
    internal HashSet<byte> SubIndexesOf(ushort index)
        => _subIndexes.TryGetValue(index, out var subIndexes) ? subIndexes : NoSubIndexes;

    // Exactly the names the readers look up: both numbers in hexadecimal without leading zeros.
    // "[2000sub01]" is not the section of a sub-object.
    private static bool TryParseSubObjectName(string name, out ushort index, out byte subIndex)
    {
        subIndex = 0;
        index = 0;
        var separator = name.IndexOf(SubSeparator, StringComparison.OrdinalIgnoreCase);
        return separator > 0
            && TryParseHex(name[..separator], ushort.MaxValue, out index)
            && TryParseHex(name[(separator + SubSeparator.Length)..], byte.MaxValue, out var sub)
            && (subIndex = (byte)sub) == sub;
    }

    private static bool TryParseHex(string text, ushort max, out ushort value)
        => ushort.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)
            && value <= max
            && (text.Length == 1 || text[0] != '0');
}
