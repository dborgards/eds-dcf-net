namespace EdsDcfNet.Parsers;

/// <summary>
/// Source line numbers for INI keys of the sections produced by <see cref="IniParser"/>.
/// Readers use this to attribute lenient numeric coercions without changing the public
/// <c>Dictionary&lt;string, Dictionary&lt;string, string&gt;&gt;</c> parse result.
/// </summary>
internal static class IniKeyLines
{
    /// <summary>
    /// Returns the source line of <paramref name="key"/> (of its last occurrence, matching the
    /// stored value), or <see langword="null"/> when the section was not produced by
    /// <see cref="IniParser"/> or does not have the key.
    /// </summary>
    internal static int? TryGetLine(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        string key)
        => sections.TryGetValue(sectionName, out var section) && section is IniSectionDictionary parsed
            ? parsed.LineOf(key)
            : null;
}
