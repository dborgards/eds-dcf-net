namespace EdsDcfNet.Writers;

using System.Globalization;
using System.Text;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;
using Key = (string Kind, string Id, int Occurrence);

/// <summary>
/// A three-way edit. Compare the two writer outputs, but take positions and
/// spelling only from the input. All offsets refer to the unmodified source.
/// </summary>
internal sealed class XmlTextUpdater
{
    private readonly record struct Edit(int Start, int End, string Replacement);
    private static readonly char[] LineBreaks = { '\r', '\n' };
    private static readonly string[] ObjectCounts = { "mandatoryObjects", "optionalObjects", "manufacturerObjects" };
    private readonly List<Edit> _edits = new();
    private bool _preservedCounts;
    private readonly XmlSourceSpans _spans;
    private readonly string _text;
    private readonly string _newLine;

    private XmlTextUpdater(string text, XmlSourceSpans spans, string fallback)
    {
        _text = text;
        _spans = spans;
        var first = text.IndexOfAny(LineBreaks);
        _newLine = first < 0 ? fallback : text[first] == '\n' ? "\n"
            : first + 1 < text.Length && text[first + 1] == '\n' ? "\r\n" : "\r";
    }

    internal static string UpdateAndVerify(
        string text, string before, string after, string fallback,
        Func<string, string> canonicalize, Func<string, Exception?, WriteException> failure,
        XDocument? parsedText = null, bool compatibleFd = false,
        CanOpenFdMetadata.TranslationPositions? translations = null)
    {
        if (before == after)
            return text;

        var message = compatibleFd
            ? "Cannot verify the compatible CANopen FD edit. Check the requested changes against the original XML."
            : "Cannot apply the XML changes in place. Use WriteToString to regenerate the document.";
        try
        {
            var source = parsedText ?? Parse(text);
            var spans = new XmlSourceSpans(text, source);
            if (UpdateChangedObjects(text, source, spans, before, after, fallback, canonicalize) is { } quick)
                return quick;

            var updater = new XmlTextUpdater(text, spans, fallback);
            var target = Parse(after);
            CanOpenFdMetadata.MarkTranslations(translations, target);
            var result = updater.Update(source, Parse(before), target);
            var verified = canonicalize(result);
            if (updater._preservedCounts ? !XNode.DeepEquals(Parse(verified), target) : verified != after)
                throw failure(message, null);
            return result;
        }
        catch (EdsParseException ex)
        {
            throw failure(message, ex);
        }
    }

    // Most edits touch few objects of a large dictionary. Leave the equal ones out of the
    // comparison, but verify the whole text. Anything unexpected is left to the full comparison.
    private static string? UpdateChangedObjects(
        string text, XDocument source, XmlSourceSpans spans, string before, string after, string fallback,
        Func<string, string> canonicalize)
    {
        var (shortBefore, shortAfter) = (before, after);
        if (!XmlUnchangedObjects.Shorten(ref shortBefore, ref shortAfter))
            return null;

        try
        {
            var updater = new XmlTextUpdater(text, spans, fallback);
            var result = updater.Update(source, Parse(shortBefore), Parse(shortAfter));
            return !updater._preservedCounts && canonicalize(result) == after ? result : null;
        }
        catch (EdsParseException)
        {
            return null;
        }
    }

    private string Update(XDocument source, XDocument before, XDocument after)
    {
        UpdateChildren(source, before, after);
        return _edits.Count == 0 ? _text : Apply(0, _text.Length, 0);
    }

    private static XDocument Parse(string xml)
        => SecureXmlParser.ParseDocument(xml, "XDD/XDC", "Invalid XML during update.");

    private string Apply(int start, int end, int firstEdit)
    {
        var result = new StringBuilder(end - start);
        var position = start;
        // Inserts at the same offset keep writer order and precede replacements.
        foreach (var edit in _edits.Skip(firstEdit).OrderBy(e => e.Start).ThenBy(e => e.End))
        {
            if (edit.Start < position)
                throw new EdsParseException("Overlapping edits in mixed XML content.");
            result.Append(_text, position, edit.Start - position);
            result.Append(edit.Replacement);
            position = edit.End;
        }
        return result.Append(_text, position, end - position).ToString();
    }

    private void Replace(XNode item, string value) => Replace(_spans[item], value);

    private void Replace(XmlSourceSpans.Span span, string value)
    {
        _edits.Add(new(span.Start, span.End, value));
    }

    private void UpdateElement(XElement source, XElement before, XElement after)
    {
        // XML stores only group sizes. Its reader reconstructs membership by index,
        // which can differ from the original EDS/DCF lists. If the export already
        // has the requested counts and the object set is unchanged, leave the text
        // alone and expect the reader's counts when verifying the other edits.
        if (after.Name.LocalName == "CANopenObjectList"
            && ObjectCounts.Any(key => (string?)after.Attribute(key) != (string?)before.Attribute(key))
            && ObjectCounts.All(key => (string?)source.Attribute(key) == (string?)after.Attribute(key))
            && before.Elements().Select(Identity).SequenceEqual(after.Elements().Select(Identity)))
        {
            foreach (var key in ObjectCounts)
                after.SetAttributeValue(key, (string?)before.Attribute(key));
            _preservedCounts = true;
        }

        foreach (var attribute in before.Attributes())
        {
            if (!attribute.IsNamespaceDeclaration && after.Attribute(attribute.Name) is null
                && source.Attribute(attribute.Name) is { } removed)
                Replace(_spans.SpanOf(removed), string.Empty);
        }

        foreach (var attribute in after.Attributes())
        {
            if (attribute.IsNamespaceDeclaration || before.Attribute(attribute.Name)?.Value == attribute.Value)
                continue;

            if (source.Attribute(attribute.Name) is { } original)
            {
                var span = _spans.SpanOf(original);
                var quote = _text[span.End - 1];
                var start = _text.IndexOf(quote, span.Start) + 1;
                // XAttribute escapes tabs, CR and LF as character references.
                var encoded = new XAttribute("v", attribute.Value).ToString()[3..^1];
                if (quote == '\'')
                    encoded = encoded.Replace("'", "&apos;");
                _edits.Add(new(start, span.End - 1, encoded));
            }
            else
            {
                var tag = _spans.TagOf(source);
                var at = tag.Close;
                while (char.IsWhiteSpace(_text[at - 1])) at--;
                _edits.Add(new(at, at, " " + attribute.ToString()));
            }
        }

        UpdateChildren(source, before, after);
        var value = Text(after);
        if (Text(before) == value)
            return;

        // Legacy FD device names project their first label as the canonical text value.
        // Keep translations and label attributes outside the edit.
        if (source.Name == CanOpenFdReader.Ns + "deviceName" && source.Element(CanOpenFdReader.Ns + "label") is { } label)
            source = label;
        var parts = Content(source).ToList();
        var encodedText = new XText(value).ToString(SaveOptions.DisableFormatting);
        if (parts.Count == 0)
        {
            Insert(source, encodedText);
            return;
        }

        // Text may be split by an unmodelled comment, PI or CDATA boundary.
        // Leave those comments and PIs exactly where they were.
        Replace(parts[0], parts[0] is XCData
            ? "<![CDATA[" + value.Replace("]]>", "]]]]><![CDATA[>") + "]]>"
            : encodedText);
        foreach (var part in parts.Skip(1))
            Replace(part, string.Empty);
    }

    private static IEnumerable<XText> Content(XElement element)
        => element.Nodes().OfType<XText>().Where(t => !element.HasElements || !string.IsNullOrWhiteSpace(t.Value));

    private static string Text(XElement element)
        => string.Concat(Content(element).Select(t => t.Value));

    private void UpdateChildren(XContainer source, XContainer before, XContainer after)
    {
        var positions = CanOpenFdMetadata.TranslationSlots(source, after);
        var byPosition = positions != null;
        var actual = new Dictionary<Key, XNode>();
        foreach (var (key, node) in Children(source, byPosition))
        {
            // The object dictionary reader assigns by index. The last duplicate
            // supplies the value even if an earlier spelling has different padding.
            var lookup = key.Kind is "CANopenObject" or "CANopenSubObject"
                ? (key.Kind, key.Id, 0) : key;
            actual[lookup] = node;
        }
        var original = Children(before, byPosition).ToList();
        var old = original.ToDictionary(pair => pair.Key, pair => pair.Node);
        var wanted = Children(after, byPosition, positions).ToList();
        var retained = new HashSet<Key>(wanted.Select(pair => pair.Key));
        // Compare writer order only. Source order can differ from both writer
        // outputs, for example when a dictionary is sorted during serialization.
        var slots = new Queue<XNode>();
        foreach (var (key, _) in original)
        {
            if (!actual.TryGetValue(key, out var child))
                continue;
            if (retained.Contains(key))
                slots.Enqueue(child);
            else
                Replace(child, string.Empty);
        }

        var pending = new List<XNode>();
        foreach (var (key, node) in wanted)
        {
            old.TryGetValue(key, out var previous);
            var changed = !XNode.DeepEquals(previous, node);
            if (!actual.TryGetValue(key, out var current) || previous is null)
            {
                // A missing writer default stays absent until it changes.
                if (changed)
                    pending.Add(CanOpenFdLegacy.ForInsertion(source, node));
                continue;
            }

            var slot = slots.Dequeue();
            if (pending.Count > 0)
            {
                var at = _spans[slot].Start;
                var separator = Separator(at);
                _edits.Add(new(at, at, Join(pending, separator) + separator));
                pending.Clear();
            }
            var firstEdit = _edits.Count;
            if (changed)
            {
                if (current is XElement element)
                    UpdateElement(element, (XElement)previous, (XElement)node);
                else
                    Replace(current, Fragment(node));
            }
            if (current != slot)
            {
                // Render just this subtree, including concurrent edits, then
                // move it as one replacement. Keep spacing between siblings.
                var span = _spans[current];
                var moved = Apply(span.Start, span.End, firstEdit);
                _edits.RemoveRange(firstEdit, _edits.Count - firstEdit);
                Replace(slot, moved);
            }
        }

        if (pending.Count == 0)
            return;
        if (source is XElement parent)
        {
            var last = parent.Nodes().LastOrDefault(n => n is not XText);
            var separator = last is null ? string.Empty : Separator(_spans[last].Start);
            Insert(parent, separator + Join(pending, separator));
        }
        else
        {
            var end = _spans[(XNode)((XDocument)source).Root!].End;
            _edits.Add(new(end, end, Join(pending, _newLine)));
        }
    }

    private string Separator(int at)
    {
        var start = at;
        while (start > 0 && _text[start - 1] is ' ' or '\t') start--;
        return start > 0 && _text[start - 1] is '\r' or '\n' ? _newLine + _text[start..at] : string.Empty;
    }

    private void Insert(XElement parent, string content)
    {
        var tag = _spans.TagOf(parent);
        if (tag.SelfClosing)
            _edits.Add(new(tag.Close, tag.Content, ">" + content + "</" + _spans.NameOf(parent) + ">"));
        else
        {
            var at = tag.EndTag;
            while (at > tag.Content && char.IsWhiteSpace(_text[at - 1])) at--;
            _edits.Add(new(at, at, content));
        }
    }

    private string Fragment(XNode node)
        => node.ToString(SaveOptions.DisableFormatting).Replace("\r\n", "\n").Replace("\n", _newLine);

    private string Join(List<XNode> nodes, string separator)
    {
        if (separator.EndsWith('\t'))
        {
            foreach (var element in nodes.OfType<XElement>())
                Indent(element, separator);
        }
        return string.Join(separator, nodes.Select(Fragment));

        // Change indentation in the newly inserted writer subtree only. Leave
        // text values and mixed content alone, including embedded line breaks.
        static void Indent(XElement element, string prefix)
        {
            if (!element.HasElements)
                return;
            var childPrefix = prefix + "\t";
            var text = element.Nodes().OfType<XText>().ToList();
            if (text.All(t => string.IsNullOrWhiteSpace(t.Value)))
            {
                foreach (var whitespace in text)
                    whitespace.Value = whitespace.NextNode is null ? prefix : childPrefix;
            }
            foreach (var child in element.Elements())
                Indent(child, childPrefix);
        }
    }

    // Names in legacy documents can be unqualified or use different prefixes.
    // Key repeated objects by their parsed hex index, never their file position.
    private static IEnumerable<(Key Key, XNode Node)> Children(XContainer parent, bool byPosition, int[]? positions = null)
    {
        var counts = new Dictionary<(string, string), int>();
        var ordinal = 0;
        foreach (var node in parent.Nodes())
        {
            if (node is XText)
                continue;

            var (kind, id) = node switch
            {
                // FD elements must not share occurrence counters with vendor extensions
                // whose uniqueID happens to match a normalized index or sub-index.
                XElement element when byPosition && element.Name.Namespace == CanOpenFdReader.Ns
                    && element.Name.LocalName is "label" or "description" => (element.Name.ToString(),
                        (positions == null ? ordinal++ : ordinal < positions.Length ? positions[ordinal++] : -1).ToString(CultureInfo.InvariantCulture)),
                XElement element when element.Name.Namespace == CanOpenFdReader.Ns => (element.Name.ToString(), Identity(element)),
                XElement element => (element.Name.LocalName, Identity(element)),
                XComment comment => ("#comment", XddRootComments.IsMarked(comment.Value) ? "marked" : ""),
                _ => ("#pi", ((XProcessingInstruction)node).Target),
            };
            counts.TryGetValue((kind, id), out var occurrence);
            counts[(kind, id)] = occurrence + 1;
            yield return ((kind, id, occurrence), node);
        }
    }

    private static string Identity(XElement element)
    {
        switch (element.Name.LocalName)
        {
            case "ISO15745Profile":
                var body = element.Elements().FirstOrDefault(e => e.Name.LocalName == "ProfileBody");
                if (body?.Name.Namespace == CanOpenFdReader.Ns)
                    return CanOpenFdReader.IsType(body, CanOpenFdReader.Device) ? CanOpenFdReader.Device : CanOpenFdReader.Network;
                return body is null ? string.Empty : XddParsingPrimitives.ProfileBodyType(body);
            case "CANopenFDDataObject" when element.Name.Namespace == CanOpenFdReader.Ns:
            case "CANopenObject":
                return XddParsingPrimitives.ParseHexIndex((string?)element.Attribute("index") ?? "0")
                    .ToString("X", CultureInfo.InvariantCulture);
            case "CANopenFDDataElement" when element.Name.Namespace == CanOpenFdReader.Ns:
            case "CANopenSubObject":
                return XddParsingPrimitives.ParseHexSubIndex((string?)element.Attribute("subIndex") ?? "0")
                    .ToString("X", CultureInfo.InvariantCulture);
            case "supportedBitrates" when element.Name.Namespace == CanOpenFdReader.Ns:
                return CanOpenFdReader.Hex(element, "bitratesIndex", 2).ToString("X2", CultureInfo.InvariantCulture)
                    + "/" + CanOpenFdReader.Number(element, "baseClock", 255).ToString(CultureInfo.InvariantCulture);
            case "networkVariableChannel" when element.Name.Namespace == CanOpenFdReader.Ns:
                return CanOpenFdReader.Hex(element, "startIndex", 4).ToString("X4", CultureInfo.InvariantCulture);
            case "dummy" when element.Name.Namespace == CanOpenFdReader.Ns:
                return CanOpenFdReader.Attr(element, "entry").Split('=')[0];
            case "supportedBaudRate":
                // The reader trims both numeric rates and auto-baudRate and
                // compares them case-insensitively. Keep unknown tokens distinct.
                return ((string?)element.Attribute("value") ?? string.Empty).Trim().ToUpperInvariant();
            default:
                return (string?)element.Attribute("uniqueID") ?? (string?)element.Attribute("lang") ?? string.Empty;
        }
    }
}
