namespace EdsDcfNet.Parsers;

/// <summary>
/// Case-insensitive INI section that records key insertion order.
/// </summary>
/// <remarks>
/// <see cref="Dictionary{TKey,TValue}"/> enumeration is not insertion order on .NET Framework.
/// Object and sub-object sections copy unknown keys from this order list so round-trips match the file.
/// Callers must insert through <see cref="Set"/>; the inherited indexer does not update the order list.
/// </remarks>
internal sealed class IniSectionDictionary : Dictionary<string, string>
{
    // An object section has up to about ten keys; growing in steps is what costs most in a large file.
    private const int UsualKeyCount = 10;

    private readonly List<string> _order = new(UsualKeyCount);

    // The source line of each key in _order; 0 when it is not known.
    private readonly List<int> _lines = new(UsualKeyCount);

    // The lines by key. Only findings ask for lines, so it is made on the first request, or for
    // the first duplicate key, whose line replaces the one in _lines.
    private Dictionary<string, int>? _lineOf;

    internal IniSectionDictionary()
        : base(UsualKeyCount, StringComparer.OrdinalIgnoreCase)
    {
    }

    internal void Set(string key, string value, int line = 0)
    {
        if (ContainsKey(key))
        {
            this[key] = value;
            _lineOf ??= IndexLines();
            _lineOf[key] = line;
            return;
        }

        Add(key, value);
        _order.Add(key);
        _lines.Add(line);
        if (_lineOf != null)
            _lineOf[key] = line;
    }

    /// <summary>
    /// The source line of the last occurrence of <paramref name="key"/>, or
    /// <see langword="null"/> when the section does not have it or was not read from a text.
    /// </summary>
    internal int? LineOf(string key)
    {
        _lineOf ??= IndexLines();
        return _lineOf.TryGetValue(key, out var line) && line > 0 ? line : null;
    }

    private Dictionary<string, int> IndexLines()
    {
        var lines = new Dictionary<string, int>(_order.Count, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _order.Count; i++)
            lines[_order[i]] = _lines[i];

        return lines;
    }

    internal IEnumerable<KeyValuePair<string, string>> EntriesInOrder()
    {
        foreach (var key in _order)
            yield return new KeyValuePair<string, string>(key, this[key]);
    }
}
