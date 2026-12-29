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
    internal readonly record struct Tag(int Close, int Content, int EndTag)
    {
        internal bool SelfClosing => Close == EndTag;
    }
    private static readonly char[] NameEnd = { ' ', '\t', '\r', '\n', '/', '>' };
    private static readonly char[] Quotes = { '"', '\'' };
    private readonly Dictionary<XNode, Span> _spans = new();
    private readonly Dictionary<XElement, Tag> _tags = new();
    private readonly string _text;

    internal XmlSourceSpans(string text, XDocument document)
    {
        _text = text;
        var start = document.Declaration is null ? 0 : After("?>", 0);
        Scan(document, start);
    }

    internal Span this[XNode node] => _spans[node];
    internal Tag TagOf(XElement element) => _tags[element];

    /// <summary>The name in the start tag, with its prefix.</summary>
    internal string NameOf(XElement element)
    {
        var start = _spans[element].Start + 1;
        return _text[start.._text.IndexOfAny(NameEnd, start)];
    }

    /// <summary>
    /// Includes the separator, for removing the attribute. Found on demand because a large
    /// document has many attributes and an update touches few.
    /// </summary>
    internal Span SpanOf(XAttribute attribute)
    {
        var position = _text.IndexOfAny(NameEnd, _spans[attribute.Parent!].Start + 1);
        for (var previous = attribute.Parent!.FirstAttribute; previous != attribute; previous = previous!.NextAttribute)
            position = AttributeEnd(position);
        return new(position, AttributeEnd(position));
    }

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
            // The updater never asks for the indentation between elements.
            if (node is not XText text || !string.IsNullOrWhiteSpace(text.Value) || !parent.Elements().Any())
                _spans.Add(node, new(start, position));
        }
        return position;
    }

    private int AttributeEnd(int position)
    {
        var quote = _text.IndexOfAny(Quotes, position);
        return _text.IndexOf(_text[quote], quote + 1) + 1;
    }

    private int ScanElement(XElement element, int start)
    {
        var position = _text.IndexOfAny(NameEnd, start + 1);
        foreach (var _ in element.Attributes())
            position = AttributeEnd(position);

        var content = _text.IndexOf('>', position) + 1;
        // Take the spelling from the source even for an element without children.
        var selfClosing = _text[content - 2] == '/';
        var close = content - (selfClosing ? 2 : 1);
        var endTag = selfClosing ? close : _text.IndexOf('<', Scan(element, content));
        _tags.Add(element, new(close, content, endTag));
        return selfClosing ? content : _text.IndexOf('>', endTag) + 1;
    }
}
