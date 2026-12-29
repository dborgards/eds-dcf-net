namespace EdsDcfNet.Writers;

using System.Diagnostics.CodeAnalysis;
using EdsDcfNet.Parsers;

/// <summary>
/// The sections of a text that an INI writer generated, for the comparison of two such texts.
/// </summary>
/// <remarks>
/// Reads the text as <see cref="IniParser"/> does (duplicate sections are merged, the keys below a
/// malformed header are dropped), but parses the keys of a section only on request. After an edit
/// of a large file nearly every section has the same text on both sides
/// (<see cref="HasSameText"/>), and its keys are not needed.
/// </remarks>
internal sealed class CanonicalIniText
{
    private readonly string _text;
    private readonly List<string> _names = new();
    private readonly Dictionary<string, Section> _sections = new(StringComparer.OrdinalIgnoreCase);

    internal CanonicalIniText(string text)
    {
        _text = text;

        Section? current = null;
        var bodyStart = 0;
        var firstHeader = true;
        for (var start = 0; IniParser.TryGetLine(text, start, text.Length, out var end, out var next); start = next)
        {
            var lineStart = start;
            IniParser.Trim(text, ref start, ref end);
            if (start == end || text[start] != '[')
                continue;

            EndBody(current, bodyStart, lineStart, firstHeader);
            firstHeader = false;
            bodyStart = next;

            var name = IniTextUpdater.HeaderName(text.Substring(start, end - start));
            if (name == null)
            {
                current = null;
            }
            else if (!_sections.TryGetValue(name, out current))
            {
                current = new Section();
                _sections.Add(name, current);
                _names.Add(name);
            }
        }

        EndBody(current, bodyStart, text.Length, firstHeader);
    }

    /// <summary>The section names in the order of their first header.</summary>
    internal IReadOnlyList<string> NamesInOrder => _names;

    /// <summary>The keys of the section <paramref name="name"/>.</summary>
    internal IniSectionDictionary this[string name] => Keys(name, _sections[name]);

    internal bool ContainsKey(string name) => _sections.ContainsKey(name);

    internal bool TryGetValue(string name, [NotNullWhen(true)] out IniSectionDictionary? keys)
    {
        keys = _sections.TryGetValue(name, out var section) ? Keys(name, section) : null;
        return keys != null;
    }

    /// <summary>
    /// <see langword="true"/> when both texts have the section <paramref name="name"/> with the same
    /// characters below its header, and so with the same keys and values. <see langword="false"/>
    /// does not mean that the keys differ.
    /// </summary>
    internal bool HasSameText(CanonicalIniText other, string name)
    {
        if (!_sections.TryGetValue(name, out var mine) || !other._sections.TryGetValue(name, out var theirs)
            || mine.Bodies.Count != 1 || theirs.Bodies.Count != 1)
            return false;

        var (start, end) = mine.Bodies[0];
        var (otherStart, otherEnd) = theirs.Bodies[0];
        return end - start == otherEnd - otherStart
            && string.CompareOrdinal(_text, start, other._text, otherStart, end - start) == 0;
    }

    private void EndBody(Section? section, int start, int end, bool beforeFirstHeader)
    {
        section?.Bodies.Add((start, end));

        // Keys in front of the first header are an error of the text; the parser reports it.
        if (beforeFirstHeader)
            IniParser.ParseSectionBody(_text, name: null, new[] { (start, end) });
    }

    private IniSectionDictionary Keys(string name, Section section)
        => section.Keys ??= IniParser.ParseSectionBody(_text, name, section.Bodies);

    private sealed class Section
    {
        /// <summary>The lines [start, end) below each header of the section.</summary>
        internal List<(int Start, int End)> Bodies { get; } = new(1);

        internal IniSectionDictionary? Keys { get; set; }
    }
}
