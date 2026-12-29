namespace EdsDcfNet.Writers;

using System.Text;

/// <summary>
/// Shortens two writer outputs before they are parsed and compared. An object that is
/// the same in both cannot cause an edit, so only its index is kept.
/// </summary>
internal static class XmlUnchangedObjects
{
    private const string ObjectStart = "<CANopenObject index=\"";
    private const string ObjectEnd = "</CANopenObject>";

    // The writer qualifies the list with the prefix of the CANopen namespace.
    private static readonly string[] ListStarts = { "<co:CANopenObjectList", "<CANopenObjectList" };

    // Text that is not markup, where an object must not be recognized.
    private static readonly (string Open, string Close)[] Opaque =
        { ("<!--", "-->"), ("<![CDATA[", "]]>"), ("<?", "?>") };

    private readonly record struct Block(string Index, int Start, int End);

    /// <summary>Returns false, and the texts as they are, when there is nothing to shorten.</summary>
    internal static bool Shorten(ref string before, ref string after)
    {
        var old = new Dictionary<string, Block>(StringComparer.Ordinal);
        foreach (var block in Objects(before))
        {
            // Preserved vendor content can repeat an index. Then objects cannot be paired by it.
            if (old.ContainsKey(block.Index))
                return false;
            old.Add(block.Index, block);
        }

        var sameBefore = new List<Block>();
        var sameAfter = new List<Block>();
        foreach (var block in Objects(after))
        {
            var length = block.End - block.Start;
            if (old.TryGetValue(block.Index, out var previous) && previous.End - previous.Start == length
                && string.CompareOrdinal(before, previous.Start, after, block.Start, length) == 0)
            {
                old.Remove(block.Index);
                sameBefore.Add(previous);
                sameAfter.Add(block);
            }
        }

        if (sameAfter.Count == 0)
            return false;

        sameBefore.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        before = Replace(before, sameBefore);
        after = Replace(after, sameAfter);
        return true;
    }

    private static string Replace(string text, List<Block> blocks)
    {
        var result = new StringBuilder();
        var position = 0;
        foreach (var block in blocks)
        {
            result.Append(text, position, block.Start - position);
            result.Append(ObjectStart).Append(block.Index).Append("\" />");
            position = block.End;
        }

        return result.Append(text, position, text.Length - position).ToString();
    }

    /// <summary>
    /// The leading objects of the list. Ends at the first content that is not a plain object.
    /// The writer escapes &lt; and &gt; in values, so both always delimit markup here.
    /// </summary>
    private static IEnumerable<Block> Objects(string text)
    {
        var list = ListStarts.Select(start => text.IndexOf(start, StringComparison.Ordinal)).Max();
        if (list < 0 || IsOpaque(text, list))
            yield break;

        var position = text.IndexOf('>', list) + 1;
        while (true)
        {
            while (char.IsWhiteSpace(text[position])) position++;
            if (!StartsAt(text, position, ObjectStart))
                yield break;

            var start = position;
            var tagEnd = text.IndexOf('>', start) + 1;
            position = tagEnd;
            if (text[tagEnd - 2] != '/')
            {
                position = text.IndexOf(ObjectEnd, tagEnd, StringComparison.Ordinal) + ObjectEnd.Length;
                // Preserved vendor content can hold objects, comments or CDATA of its own.
                var length = position - tagEnd;
                if (Contains(text, "<CANopenObject ", tagEnd, length) || Contains(text, "<!", tagEnd, length)
                    || Contains(text, "<?", tagEnd, length))
                    yield break;
            }

            var index = start + ObjectStart.Length;
            yield return new(text[index..text.IndexOf('"', index)], start, position);
        }
    }

    private static bool StartsAt(string text, int position, string value)
        => string.CompareOrdinal(text, position, value, 0, value.Length) == 0;

    private static bool Contains(string text, string value, int start, int length)
        => text.IndexOf(value, start, length, StringComparison.Ordinal) >= 0;

    private static bool IsOpaque(string text, int position)
        => Opaque.Any(kind => text.LastIndexOf(kind.Open, position, StringComparison.Ordinal) is >= 0 and var open
            && text.IndexOf(kind.Close, open, StringComparison.Ordinal) > position);
}
