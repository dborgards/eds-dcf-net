namespace EdsDcfNet.Writers;

using System.Xml.Linq;

/// <summary>
/// Maps a securely parsed XML tree back to UTF-16 offsets in the original string.
/// Walk the tree and the source together. The parser already checked well-formedness,
/// prohibited DTDs and limited nesting. No offsets depend on decoded text lengths
/// (entities, CRLF and surrogate pairs can all occur before an edit).
/// </summary>
internal sealed class XmlSourceSpans
{
    internal readonly record struct Span(int Start, int End);
    internal readonly record struct Tag(string Name, int Close, int Content, int EndTag)
    {
        internal bool SelfClosing => Close == EndTag;
    }
    private static readonly char[] NameEnd = { ' ', '\t', '\r', '\n', '/', '>' };
    private static readonly char[] Quotes = { '"', '\'' };
    private readonly Dictionary<XObject, Span> _spans = new();
    private readonly Dictionary<XElement, Tag> _tags = new();
    private readonly string _text;

    internal XmlSourceSpans(string text, XDocument document)
    {
        _text = text;
        var start = document.Declaration is null ? 0 : After("?>", 0);
        Scan(document, start);
    }

    internal Span this[XObject node] => _spans[node];
    internal Tag this[XElement element] => _tags[element];

    private int After(string token, int start) => _text.IndexOf(token, start, StringComparison.Ordinal) + token.Length;

    private int Scan(XContainer parent, int position)
    {
        foreach (var node in parent.Nodes())
        {
            // LoadOptions.None discards insignificant whitespace between tags.
            var start = node is XText and not XCData ? position : _text.IndexOf('<', position);
            position = node switch
            {
                XElement child => ScanElement(child, start),
                XComment => After("-->", start),
                XProcessingInstruction => After("?>", start),
                XCData => After("]]>", start),
                _ => _text.IndexOf('<', start),
            };
            _spans.Add(node, new(start, position));
        }
        return position;
    }

    private int ScanElement(XElement element, int start)
    {
        var position = _text.IndexOfAny(NameEnd, start + 1);
        var name = _text[(start + 1)..position];
        foreach (var attribute in element.Attributes())
        {
            var quote = _text.IndexOfAny(Quotes, position);
            var end = _text.IndexOf(_text[quote], quote + 1) + 1;
            // Include the separator when removing an attribute. Keep the quotes
            // and every character up to them when changing only its value.
            _spans.Add(attribute, new(position, end));
            position = end;
        }

        var content = _text.IndexOf('>', position) + 1;
        // Take the spelling from the source even for an element without children.
        var selfClosing = _text[content - 2] == '/';
        var close = content - (selfClosing ? 2 : 1);
        var endTag = selfClosing ? close : _text.IndexOf('<', Scan(element, content));
        _tags.Add(element, new(name, close, content, endTag));
        return selfClosing ? content : _text.IndexOf('>', endTag) + 1;
    }
}
