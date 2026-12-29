namespace EdsDcfNet.Writers;

using System.Globalization;
using System.Text;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;

/// <summary>
/// Applies the semantic difference between two canonical INI texts to an existing text, line
/// by line, so that everything the difference does not touch stays byte for byte.
/// </summary>
/// <remarks>
/// <para>
/// The engine knows nothing about models. It takes the <b>original text</b> (as read from a
/// file), the <b>canonical text of the original</b> (what the writer generates for the model
/// read from the original) and the <b>canonical text of the updated model</b>. Both canonical
/// texts are read as <see cref="IniParser"/> reads them (<see cref="CanonicalIniText"/>); the delta between them (sections removed or
/// added, keys removed, added or changed) is then applied to the lines of the original.
/// Section names and keys are compared case-insensitively and values ordinally, as the INI
/// parser does. A different order of sections or keys is not a difference.
/// </para>
/// <para>Line classification follows <see cref="IniParser"/> exactly: a line is trimmed first; an
/// empty line or one starting with <c>;</c> is ignored; a line starting with <c>[</c> is a
/// header; any other line with a <c>=</c> after at least one character is a key line.</para>
/// <para>Rules:</para>
/// <list type="bullet">
/// <item><description><b>Changed value:</b> only the value part of the key line is replaced
/// (leading white space, key spelling, white space around <c>=</c> and trailing white space stay).
/// A key that the original text does not contain is inserted as an added key.</description></item>
/// <item><description><b>Removed key:</b> the key line is deleted (all occurrences, if the key is duplicated).</description></item>
/// <item><description><b>Added key:</b> <c>Key=Value</c> is inserted after the line of the nearest
/// preceding key (in the order of the updated text) that the original section contains, otherwise
/// directly after the section header.</description></item>
/// <item><description><b>Removed section:</b> the directly preceding comment block, header and lines up to the next
/// header are deleted (key lines, comments and blank lines inside the section and the blank lines
/// that follow it). Comment lines <i>directly</i> in front of the next header (no blank line
/// in between) are not deleted: they describe that next section. A comment block at the very end
/// of the text belongs to the last section.</description></item>
/// <item><description><b>Added section:</b> inserted after the last non-blank line of the
/// nearest preceding section (in the order of the updated text) that the original contains;
/// without such a section at the end of the text. It is preceded by one blank line when the
/// original separates sections by blank lines anywhere, otherwise it follows directly.</description></item>
/// <item><description><b>Duplicates:</b> the reader merges duplicate sections and lets the last
/// duplicate key win. A changed value is therefore written to the <i>last</i> occurrence of the
/// key; earlier shadowed occurrences stay. Insertions anchor to the last occurrence of the
/// preceding key, or after the first header of the section.</description></item>
/// <item><description><b>Line terminators:</b> inserted lines end with the terminator of the line
/// they are inserted after. When that line is the last one and has no terminator, it gets the
/// terminator of the line before it (the <c>newLine</c> argument, else
/// <see cref="Environment.NewLine"/>, when no line has one), and the last inserted line gets none:
/// a text without final terminator stays that way. Deleting the last lines leaves the terminator
/// of the new last line as it is.</description></item>
/// </list>
/// <para>Spellings that the reader accepts and the writer renames (<see cref="IniNameAliases"/>) are matched to
/// the canonical name; existing lines keep their own spelling, inserted lines use the canonical one. When several
/// spellings of one key occur in a section, the one the reader reads last (order of first occurrence) is edited,
/// and a removal deletes all of them.</para>
/// <para>When the delta is empty, the original text instance itself is returned. <see cref="UpdateAndVerify"/>
/// additionally checks that the result carries the updated model.</para>
/// </remarks>
internal static class IniTextUpdater
{
    /// <summary>
    /// Returns <paramref name="originalText"/> with the difference between
    /// <paramref name="canonicalOriginal"/> and <paramref name="canonicalUpdated"/> applied.
    /// </summary>
    /// <param name="originalText">The text to update.</param>
    /// <param name="canonicalOriginal">Canonical text of the model read from <paramref name="originalText"/>.</param>
    /// <param name="canonicalUpdated">Canonical text of the updated model.</param>
    /// <param name="newLine">Terminator for a text that has none, or <see langword="null"/> for <see cref="Environment.NewLine"/>.</param>
    /// <param name="aliases">
    /// The spellings the reader accepts and the writer renames, or <see langword="null"/> for none. A name in the
    /// original text that the canonical original does not contain is looked up under its canonical spelling.
    /// </param>
    /// <param name="numericKey">Identifies typed numeric keys whose original notation can be reused.</param>
    internal static string Update(
        string originalText,
        string canonicalOriginal,
        string canonicalUpdated,
        string? newLine,
        IniNameAliases? aliases = null,
        Func<string, string, bool>? numericKey = null)
        => UpdateParsed(originalText, new CanonicalIniText(canonicalOriginal), new CanonicalIniText(canonicalUpdated), newLine, aliases, numericKey);

    private static string UpdateParsed(
        string originalText,
        CanonicalIniText a,
        CanonicalIniText b,
        string? newLine,
        IniNameAliases? aliases,
        Func<string, string, bool>? numericKey,
        IReadOnlyCollection<ushort>? listOwners = null,
        Func<ushort, byte, string, CompactListChange?>? compactListChange = null)
    {
        aliases ??= IniNameAliases.None;
        var lines = Scan(originalText, a, b, aliases);
        var edits = new Edits(numericKey);

        // Sections of the original (A) that the update (B) no longer has.
        foreach (var name in a.NamesInOrder)
        {
            if (!b.ContainsKey(name) && lines.Sections.TryGetValue(name, out var gone))
                edits.DeleteSection(gone);
        }

        // Key-level delta first, so that key insertions precede section insertions at the same anchor.
        var added = new List<(string Name, IniSectionDictionary Keys)>();
        foreach (var name in b.NamesInOrder)
        {
            var unchanged = a.HasSameText(b, name);
            if (!lines.Sections.TryGetValue(name, out var textSection))
            {
                if ((!unchanged && (!a.TryGetValue(name, out var old) || HasDelta(old, b[name])))
                    || NeedsExplicitCompactMember(name, a, b))
                {
                    added.Add((name, b[name]));
                }

                continue;
            }

            // Most sections of a file have no change.
            if (unchanged)
                continue;

            ApplyKeyDelta(name, textSection, a.TryGetValue(name, out var aKeys) ? aKeys : null, b[name], lines, edits);
        }

        foreach (var (name, keys) in added)
        {
            var anchor = FindSectionAnchor(b, lines, name);
            edits.InsertSection(anchor, lines.SectionBlock(name, keys));
        }

        // Avoid rescanning files with no original applicable list sections.
        var updated = edits.IsEmpty ? originalText : edits.Apply(lines, newLine);
        listOwners ??= Array.Empty<ushort>();
        if (compactListChange != null && listOwners.Count > 0)
        {
            var ownersWithLists = listOwners.Where(index =>
            {
                var parent = index.ToString("X", CultureInfo.InvariantCulture);
                return lines.Sections.ContainsKey(parent + "Name")
                    || (ReferenceEquals(aliases, IniNameAliases.Dcf)
                        && (lines.Sections.ContainsKey(parent + "Value") || lines.Sections.ContainsKey(parent + "Denotation")));
            }).ToArray();
            if (ownersWithLists.Length > 0)
                updated = ReconcileCompactLists(updated, a, b, aliases, newLine, ownersWithLists, compactListChange);
        }

        // An edit that rewrites a value with the spelling it already has changes nothing.
        return string.Equals(updated, originalText, StringComparison.Ordinal) ? originalText : updated;
    }

    /// <summary>
    /// <see cref="Update"/>, then a check that the result carries the model: the updated text, read with
    /// the format's reader and written in canonical form (<paramref name="canonicalize"/>), equals
    /// <paramref name="canonicalUpdated"/> semantically (<see cref="FirstDifference"/>), even when no line could be changed. An empty delta
    /// returns the original instance without the check.
    /// </summary>
    /// <param name="originalText">The text to update.</param>
    /// <param name="canonicalOriginal">Canonical text of the model read from <paramref name="originalText"/>.</param>
    /// <param name="canonicalUpdated">Canonical text of the updated model.</param>
    /// <param name="newLine">Terminator for a text that has none, or <see langword="null"/> for <see cref="Environment.NewLine"/>.</param>
    /// <param name="aliases">The spellings the reader accepts and the writer renames.</param>
    /// <param name="canonicalize">Reads a text with the format's reader and writes it canonically.</param>
    /// <param name="createWriteException">Creates the format's write exception from a message and an optional inner exception.</param>
    /// <param name="numericKey">Identifies typed numeric keys whose original notation can be reused.</param>
    /// <param name="listOwners">Indexes of objects in the original model whose sub-objects can consume compact lists.</param>
    /// <param name="compactListChange">Effective source and target values of a list entry, or null if not consumed.</param>
    /// <exception cref="WriteException">The updated text does not carry the model.</exception>
    internal static string UpdateAndVerify(
        string originalText,
        string canonicalOriginal,
        string canonicalUpdated,
        string? newLine,
        IniNameAliases aliases,
        Func<string, string> canonicalize,
        Func<string, Exception?, WriteException> createWriteException,
        Func<string, string, bool>? numericKey = null,
        IReadOnlyCollection<ushort>? listOwners = null,
        Func<ushort, byte, string, CompactListChange?>? compactListChange = null)
    {
        // The fast path: the model carries no difference to the text, nothing to apply or verify. A difference
        // that no line can express still leaves the text as it is, and the check below catches that.
        if (string.Equals(canonicalOriginal, canonicalUpdated, StringComparison.Ordinal))
            return originalText;

        // A section is parsed only where the texts differ: a large file has tens of thousands of lines.
        var a = new CanonicalIniText(canonicalOriginal);
        var b = new CanonicalIniText(canonicalUpdated);
        if (FirstParsedDifference(a, b) == null)
            return originalText;

        var updated = UpdateParsed(originalText, a, b, newLine, aliases, numericKey, listOwners, compactListChange);

        const string Tail = "The change could not be applied to the text in place; "
            + "WriteToString writes the model in canonical form.";

        string? difference;
        try
        {
            var canonicalResult = canonicalize(updated);
            difference = string.Equals(canonicalUpdated, canonicalResult, StringComparison.Ordinal)
                ? null
                : FirstParsedDifference(b, new CanonicalIniText(canonicalResult));
        }
        catch (EdsParseException ex)
        {
            throw createWriteException(
                "The updated text is rejected by the reader (" + ex.Message + "). " + Tail,
                ex);
        }

        if (difference != null)
        {
            throw createWriteException(
                "The updated text does not carry the model: " + difference + ". " + Tail,
                null);
        }

        return updated;
    }

    // Explicit members may still have raw list overrides, including after retyping
    // a malformed compact DOMAIN. Those overrides can be absent from both canonical
    // texts because the writer materializes the members; a normal delta cannot notice them.
    // The same applies to alternate spellings of a generated list key. Remove only consumed
    // entries that conflict with the new member (or whose member/object no longer exists).
    // Adjacent entries, comments and vendor keys stay in their original spelling and order.
    private static string ReconcileCompactLists(string text, CanonicalIniText a, CanonicalIniText b,
        IniNameAliases aliases, string? newLine, IReadOnlyCollection<ushort> listOwners,
        Func<ushort, byte, string, CompactListChange?> compactListChange)
    {
        var lines = Scan(text, a, b, aliases);
        var edits = new Edits(numericKey: null);
        var lists = ReferenceEquals(aliases, IniNameAliases.Dcf)
            ? new[] { "Name", "Value", "Denotation" }
            : new[] { "Name" };
        foreach (var index in listOwners)
        {
            var parent = index.ToString("X", CultureInfo.InvariantCulture);
            foreach (var suffix in lists)
            {
                var listName = parent + suffix;
                if (!lines.Sections.TryGetValue(listName, out var list))
                    continue;

                b.TryGetValue(listName, out var expectedList);
                var retained = new HashSet<byte>();
                int removed = 0;
                bool otherKeys = false;
                foreach (var entry in list.Keys)
                {
                    if (!Models.SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var subIndex))
                    {
                        if (!entry.Key.Equals("NrOfEntries", StringComparison.OrdinalIgnoreCase))
                            otherKeys = true;
                        continue;
                    }

                    var line = lines.Content(entry.Value.ValueLine);
                    var value = line[(line.IndexOf('=') + 1)..].Trim();
                    var member = parent + "sub" + subIndex.ToString("X", CultureInfo.InvariantCulture);
                    // Canonical keys themselves and formerly orphaned entries belong to
                    // the regular delta. Compare consumed aliases with the actual member,
                    // not the presence of its canonical explicit section.
                    bool stale = false;
                    if (expectedList?.ContainsKey(entry.Key) != true
                        && compactListChange(index, subIndex, suffix) is { } change)
                    {
                        if (!change.TargetApplies)
                        {
                            stale = true;
                        }
                        else
                        {
                            string? listedValue = expectedList?.EntriesInOrder()
                                .Where(e => Models.SectionEntryKeys.TryParseCompactListSubIndex(e.Key, out var wanted)
                                    && wanted == subIndex && !string.IsNullOrEmpty(e.Value))
                                .Select(e => e.Value).LastOrDefault();
                            bool changed = !string.Equals(change.Before, change.After, StringComparison.Ordinal);
                            if (listedValue != null && (changed || a.ContainsKey(member)))
                            {
                                stale = !string.Equals(value, listedValue, StringComparison.Ordinal);
                            }
                            else
                            {
                                stale = value.Length > 0 && changed
                                    && !string.Equals(value, change.After, StringComparison.Ordinal);
                            }
                        }
                    }

                    if (stale)
                    {
                        foreach (var row in entry.Value.Lines)
                            edits.DeleteLine(row);
                        removed++;
                    }
                    else if (value.Length > 0)
                        retained.Add(subIndex);
                    else
                        otherKeys = true;
                }

                if (removed == 0)
                    continue;
                if (retained.Count == 0 && !otherKeys && expectedList == null)
                    edits.DeleteSection(list);
                else if (list.Keys.TryGetValue("NrOfEntries", out var count))
                    edits.ReplaceValue(count.ValueLine, listName, "NrOfEntries", retained.Count.ToString(CultureInfo.InvariantCulture));
            }
        }
        return edits.IsEmpty ? text : edits.Apply(lines, newLine);
    }

    /// <summary>
    /// Compares two canonical texts semantically: same sections and same keys with the same values;
    /// order is ignored, names are case-insensitive, values ordinal.
    /// </summary>
    /// <returns>A description of the first difference, or <see langword="null"/> when there is none.</returns>
    internal static string? FirstDifference(string canonicalExpected, string canonicalActual)
        => FirstParsedDifference(new CanonicalIniText(canonicalExpected), new CanonicalIniText(canonicalActual));

    private static string? FirstParsedDifference(CanonicalIniText expected, CanonicalIniText actual)
    {
        foreach (var name in expected.NamesInOrder)
        {
            if (expected.HasSameText(actual, name))
                continue;

            if (!actual.TryGetValue(name, out var actualKeys))
                return "section [" + name + "] is missing";

            var expectedKeys = expected[name];
            foreach (var entry in expectedKeys.EntriesInOrder())
            {
                if (!actualKeys.TryGetValue(entry.Key, out var actualValue))
                    return "key " + entry.Key + " of section [" + name + "] is missing";

                if (!string.Equals(entry.Value, actualValue, StringComparison.Ordinal))
                {
                    return "key " + entry.Key + " of section [" + name + "] is '" + actualValue
                        + "' instead of '" + entry.Value + "'";
                }
            }

            foreach (var entry in actualKeys.EntriesInOrder())
            {
                if (!expectedKeys.ContainsKey(entry.Key))
                    return "key " + entry.Key + " of section [" + name + "] is unexpected";
            }
        }

        foreach (var name in actual.NamesInOrder)
        {
            if (!expected.ContainsKey(name))
                return "section [" + name + "] is unexpected";
        }

        return null;
    }

    private static bool HasDelta(IniSectionDictionary a, IniSectionDictionary b)
    {
        foreach (var entry in b.EntriesInOrder())
        {
            if (!a.TryGetValue(entry.Key, out var old) || !string.Equals(old, entry.Value, StringComparison.Ordinal))
                return true;
        }

        foreach (var entry in a.EntriesInOrder())
        {
            if (!b.ContainsKey(entry.Key))
                return true;
        }

        return false;
    }

    // A compact member can be implicit in the source yet expanded in both canonical
    // texts (for example a malformed DOMAIN whose suppressed parent fields have to be
    // kept on the member). A change to its parent template can alter that implicit
    // member even when its own canonical section is unchanged. Materialize that section,
    // but do not expand members on unrelated changes such as an object flag edit.
    private static readonly string[] CompactTemplateKeys =
    {
        "ParameterName", "ObjectType", "CompactSubObj", "DataType", "AccessType",
        "DefaultValue", "PDOMapping", "SRDOMapping", "LowLimit", "HighLimit"
    };

    private static bool NeedsExplicitCompactMember(string name, CanonicalIniText a, CanonicalIniText b)
    {
        int sub = name.IndexOf("sub", StringComparison.OrdinalIgnoreCase);
        if (sub <= 0 || !ushort.TryParse(name[..sub], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _)
            || !byte.TryParse(name[(sub + 3)..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
            return false;

        string parent = name[..sub];
        if (!a.TryGetValue(parent, out var before) || !before.ContainsKey("CompactSubObj")
            || !b.TryGetValue(parent, out var after))
            return false;

        return CompactTemplateKeys.Any(key =>
        {
            before.TryGetValue(key, out var old);
            after.TryGetValue(key, out var value);
            return !string.Equals(old, value, StringComparison.Ordinal);
        });
    }

    // Optional values whose lines can be present in the input but absent
    // from both writer outputs. An old unsupported value becomes visible
    // on re-read if its replacement object now supports the key.
    private static bool BecomesWritable(string name, IniSectionDictionary a, IniSectionDictionary b, string key)
    {
        var extension = CanOpenSectionParsers.TryClassifyModuleSection(name, out _, out var kind)
            && kind == ModuleSectionKind.SubExtension;
        if (!extension && name.IndexOf("sub", StringComparison.OrdinalIgnoreCase) > 0
            && !Models.SectionEntryKeys.IsEdsSubObjectKey(key))
            return false; // SubNumber and CompactSubObj never apply to a sub-index.

        return ObjectType(a, extension) is byte before
            && ObjectTypeKeyMatrix.IsNotSupported(before, a.ContainsKey("CompactSubObj"), key)
            && ObjectType(b, extension) is byte after
            && !ObjectTypeKeyMatrix.IsNotSupported(after, b.ContainsKey("CompactSubObj"), key);
    }

    // Only canonical writer values participate. Vendor sections can contain
    // arbitrary strings under the same name.
    private static byte? ObjectType(IniSectionDictionary keys, bool extension)
    {
        if (!keys.TryGetValue("ObjectType", out var value))
            return extension ? CanOpenObjectType.Var : null;

        return value.StartsWith("0x", StringComparison.Ordinal)
            && byte.TryParse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var type)
            ? type : null;
    }

    private static void ApplyKeyDelta(
        string name,
        TextSection section,
        IniSectionDictionary? a,
        IniSectionDictionary b,
        ScannedText lines,
        Edits edits)
    {
        if (a != null && !HasDelta(a, b))
            return;

        var bOrder = new List<KeyValuePair<string, string>>(b.EntriesInOrder());

        if (a != null)
        {
            foreach (var entry in section.Keys)
            {
                if (!b.ContainsKey(entry.Key) && (a.ContainsKey(entry.Key) || BecomesWritable(name, a, b, entry.Key)))
                {
                    foreach (var line in entry.Value.Lines)
                        edits.DeleteLine(line);
                }
            }
        }

        for (var i = 0; i < bOrder.Count; i++)
        {
            var key = bOrder[i].Key;
            var value = bOrder[i].Value;
            section.Keys.TryGetValue(key, out var existingGroup);
            if (a != null && a.TryGetValue(key, out var old) && string.Equals(old, value, StringComparison.Ordinal)
                && !NeedsExplicitDomainDefault(name, a, b, key, existingGroup, lines))
                continue;

            if (existingGroup != null)
            {
                // The reader keeps the last occurrence; edit that one.
                edits.ReplaceValue(existingGroup.ValueLine, name, key, value);
                continue;
            }

            var anchor = section.FirstHeaderLine;
            for (var j = i - 1; j >= 0; j--)
            {
                if (section.Keys.TryGetValue(bOrder[j].Key, out var previous))
                {
                    anchor = previous.LastLine;
                    break;
                }
            }

            edits.InsertAfter(anchor, key + "=" + value);
        }
    }

    // An unchanged canonical value may have been supplied by the reader rather than
    // written in the source. Crossing the DOMAIN boundary changes the implicit DataType
    // and AccessType, so the value must become explicit when the original key is absent
    // or empty. Do not rewrite an explicit value or a vendor section.
    private static bool NeedsExplicitDomainDefault(string name, IniSectionDictionary a, IniSectionDictionary b,
        string key, KeyGroup? group, ScannedText lines)
    {
        if (!key.Equals("AccessType", StringComparison.OrdinalIgnoreCase)
            && !key.Equals("DataType", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!ushort.TryParse(name, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _)
            || ObjectType(a, extension: false) is not byte before
            || ObjectType(b, extension: false) is not byte after
            || (before == CanOpenObjectType.Domain) == (after == CanOpenObjectType.Domain))
            return false;

        if (group == null)
            return true;
        var line = lines.Content(group.ValueLine);
        return line[(line.IndexOf('=') + 1)..].Trim().Length == 0;
    }

    // Nearest preceding section of the update that the original text contains; -1: end of text.
    private static int FindSectionAnchor(CanonicalIniText b, ScannedText lines, string name)
    {
        var names = b.NamesInOrder;
        var index = -1;
        for (var i = 0; i < names.Count; i++)
        {
            if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        for (var i = index - 1; i >= 0; i--)
        {
            if (lines.Sections.TryGetValue(names[i], out var section))
                return section.LastNonBlankLine;
        }

        return lines.LastNonBlankLine;
    }

    // ------------------------------------------------------------------ scanning

    private sealed class TextSection
    {
        private readonly Func<TextSection, Dictionary<string, KeyGroup>> _readKeys;
        private Dictionary<string, KeyGroup>? _keys;

        internal TextSection(string name, int firstHeaderLine, Func<TextSection, Dictionary<string, KeyGroup>> readKeys)
        {
            Name = name;
            FirstHeaderLine = firstHeaderLine;
            _readKeys = readKeys;
        }

        internal string Name { get; }

        internal int FirstHeaderLine { get; }

        /// <summary>Last non-blank line of the last occurrence (before the comments of the next header).</summary>
        internal int LastNonBlankLine { get; set; } = -1;

        /// <summary>Line ranges [start, end) of every occurrence.</summary>
        internal List<(int Start, int End)> Ranges { get; } = new(1);

        /// <summary>
        /// The key lines of the section by the canonical name of the key. Read on the first request:
        /// only the few sections with a change need them.
        /// </summary>
        internal Dictionary<string, KeyGroup> Keys => _keys ??= _readKeys(this);
    }

    /// <summary>
    /// The lines of one key. Several spellings can be one key (<c>Dummy1</c> and <c>Dummy0001</c>); the
    /// reader walks the keys in the order of their first occurrence and the last one it reads wins.
    /// </summary>
    private sealed class KeyGroup
    {
        // Nearly every key has one line; a large file has tens of thousands of keys.
        private readonly List<(string Spelling, int Line)> _lines = new(1);

        /// <summary>Every line of the key, in text order.</summary>
        internal IEnumerable<int> Lines => _lines.Select(static l => l.Line);

        internal int LastLine => _lines[_lines.Count - 1].Line;

        /// <summary>The line the reader takes the value from: the last line of the spelling that comes last.</summary>
        internal int ValueLine
        {
            get
            {
                var first = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var winner = _lines[0].Spelling;
                foreach (var (spelling, _) in _lines)
                {
                    if (first.Add(spelling))
                        winner = spelling;
                }

                return _lines.FindLast(l => l.Spelling.Equals(winner, StringComparison.OrdinalIgnoreCase)).Line;
            }
        }

        internal void Add(string spelling, int line) => _lines.Add((spelling, line));
    }

    private sealed class ScannedText
    {
        private readonly string _text;

        // The start of every line, then the end of the text: line i is [_starts[i], _starts[i + 1]).
        private readonly List<int> _starts = new();

        internal ScannedText(string text)
        {
            _text = text;

            // Physical lines exactly as IniParser splits them: CR, LF and CRLF each end one line.
            for (var start = 0; IniParser.TryGetLine(text, start, text.Length, out _, out var next); start = next)
                _starts.Add(start);

            _starts.Add(text.Length);
        }

        internal string Text => _text;

        internal int Count => _starts.Count - 1;

        internal int Start(int line) => _starts[line];

        /// <summary>The line without its terminator.</summary>
        internal string Content(int line) => _text.Substring(_starts[line], ContentEnd(line) - _starts[line]);

        internal string Terminator(int line) => (_starts[line + 1] - ContentEnd(line)) switch
        {
            0 => string.Empty,
            2 => "\r\n",
            _ => _text[_starts[line + 1] - 1] == '\r' ? "\r" : "\n"
        };

        /// <summary>The line without its terminator and the white space around it.</summary>
        internal (int Start, int End) Trimmed(int line)
        {
            var start = _starts[line];
            var end = _starts[line + 1];
            IniParser.Trim(_text, ref start, ref end);
            return (start, end);
        }

        internal bool IsBlank(int line)
        {
            var (start, end) = Trimmed(line);
            return start == end;
        }

        internal bool IsComment(int line)
        {
            var (start, end) = Trimmed(line);
            return start < end
                && (_text[start] == ';' || (_text[start] == '#' && _text.IndexOf('=', start, end - start) < 0));
        }

        private int ContentEnd(int line)
        {
            var start = _starts[line];
            var end = _starts[line + 1];

            // A line has at least one character: its text or its terminator.
            if (_text[end - 1] == '\n')
                return end - 1 > start && _text[end - 2] == '\r' ? end - 2 : end - 1;

            return _text[end - 1] == '\r' ? end - 1 : end;
        }

        internal Dictionary<string, TextSection> Sections { get; } = new(StringComparer.OrdinalIgnoreCase);

        internal int LastNonBlankLine { get; set; } = -1;

        internal bool SeparatesSectionsByBlankLine { get; set; }

        internal List<string> SectionBlock(string name, IniSectionDictionary keys)
        {
            var block = new List<string>();
            if (SeparatesSectionsByBlankLine)
                block.Add(string.Empty);

            block.Add("[" + name + "]");
            foreach (var entry in keys.EntriesInOrder())
                block.Add(entry.Key + "=" + entry.Value);

            return block;
        }
    }

    private static ScannedText Scan(string text, CanonicalIniText a, CanonicalIniText b, IniNameAliases aliases)
    {
        var result = new ScannedText(text);
        Func<TextSection, Dictionary<string, KeyGroup>> readKeys = section => ReadKeys(result, section, a, aliases);

        var count = result.Count;
        var headers = new List<(int Line, string? Name)>();
        for (var i = 0; i < count; i++)
        {
            var (start, end) = result.Trimmed(i);
            if (start == end)
                continue;

            result.LastNonBlankLine = i;
            if (text[start] != '[')
                continue;

            var name = HeaderName(text.Substring(start, end - start));
            if (name != null)
            {
                name = CanonicalSectionName(name, a, b, aliases);
                if (!result.Sections.ContainsKey(name))
                    result.Sections[name] = new TextSection(name, i, readKeys);
            }

            headers.Add((i, name));
        }

        // Each header owns the comment block immediately above it, including on duplicate sections.
        for (var h = 0; h < headers.Count; h++)
        {
            var (headerLine, name) = headers[h];
            if (name == null)
                continue;

            var end = h + 1 < headers.Count ? headers[h + 1].Line : count;
            if (h + 1 < headers.Count)
            {
                while (end - 1 > headerLine && result.IsComment(end - 1))
                    end--;

                // A blank line in front of the next header (or of its comments) separates sections.
                if (end - 1 > headerLine && result.IsBlank(end - 1))
                    result.SeparatesSectionsByBlankLine = true;
            }

            var section = result.Sections[name];
            var first = headerLine;
            while (first > 0 && result.IsComment(first - 1))
                first--;
            section.Ranges.Add((first, end));
            var last = end - 1;
            while (last > headerLine && result.IsBlank(last))
                last--;
            section.LastNonBlankLine = Math.Max(section.LastNonBlankLine, last);
        }

        return result;
    }

    // The ranges of a section hold its headers, its key lines and comments; no line of another section.
    private static Dictionary<string, KeyGroup> ReadKeys(
        ScannedText lines,
        TextSection section,
        CanonicalIniText a,
        IniNameAliases aliases)
    {
        var text = lines.Text;
        var keys = new Dictionary<string, KeyGroup>(StringComparer.OrdinalIgnoreCase);
        foreach (var (first, afterLast) in section.Ranges)
        {
            for (var i = first; i < afterLast; i++)
            {
                var (start, end) = lines.Trimmed(i);
                if (start == end || text[start] == ';' || text[start] == '[')
                    continue;

                var equalIndex = text.IndexOf('=', start, end - start);
                if (equalIndex <= start)
                    continue;

                var spelling = text.Substring(start, equalIndex - start).Trim();
                var key = CanonicalKeyName(section.Name, spelling, a, aliases);
                if (!keys.TryGetValue(key, out var group))
                {
                    group = new KeyGroup();
                    keys[key] = group;
                }

                group.Add(spelling, i);
            }
        }

        return keys;
    }

    // A name that the canonical original has is that name. Otherwise the canonical spelling the reader
    // maps it to, if the canonical original has that; else the name as written. A section the
    // writer leaves out of the canonical original (the reader took it for the omitted state) is
    // found through the canonical update instead, unless that has the written name itself.
    private static string CanonicalSectionName(
        string name,
        CanonicalIniText a,
        CanonicalIniText b,
        IniNameAliases aliases)
    {
        if (a.ContainsKey(name))
            return name;

        var alias = aliases.Section(name);
        if (alias == null)
            return name;

        if (a.ContainsKey(alias))
            return alias;

        return b.ContainsKey(alias) && !b.ContainsKey(name) ? alias : name;
    }

    private static string CanonicalKeyName(
        string canonicalSection,
        string key,
        CanonicalIniText a,
        IniNameAliases aliases)
    {
        if (!a.TryGetValue(canonicalSection, out var keys) || keys.ContainsKey(key))
            return key;

        var alias = aliases.Key(canonicalSection, key);
        return alias != null && keys.ContainsKey(alias) ? alias : key;
    }

    // Same rule as IniParser: "[name]" optionally followed by a ';' comment; null when malformed.
    internal static string? HeaderName(string trimmedLine)
    {
        var close = trimmedLine.IndexOf(']');
        if (close < 0)
            return null;

        var trailing = trimmedLine.Substring(close + 1).Trim();
        if (trailing.Length > 0 && !trailing.StartsWith(';'))
            return null;

        return trimmedLine.Substring(1, close - 1).Trim();
    }

    // ------------------------------------------------------------------ edits

    private sealed class Edits
    {
        private readonly HashSet<int> _deleted = new();
        private readonly Dictionary<int, (string Value, bool Numeric)> _values = new();
        private readonly Func<string, string, bool>? _numericKey;
        private readonly Dictionary<int, List<string>> _inserted = new();

        internal Edits(Func<string, string, bool>? numericKey) => _numericKey = numericKey;

        internal bool IsEmpty => _deleted.Count == 0 && _values.Count == 0 && _inserted.Count == 0;

        internal void DeleteLine(int line) => _deleted.Add(line);

        internal void DeleteSection(TextSection section)
        {
            foreach (var (start, end) in section.Ranges)
            {
                for (var i = start; i < end; i++)
                    _deleted.Add(i);
            }
        }

        internal void ReplaceValue(int line, string name, string key, string value)
            => _values[line] = (value, _numericKey?.Invoke(name, key) == true);

        internal void InsertAfter(int line, string text) => Add(line, new[] { text });

        internal void InsertSection(int afterLine, List<string> block) => Add(afterLine, block);

        private void Add(int line, IEnumerable<string> block)
        {
            if (!_inserted.TryGetValue(line, out var list))
            {
                list = new List<string>();
                _inserted[line] = list;
            }

            list.AddRange(block);
        }

        internal string Apply(ScannedText text, string? newLine)
        {
            var count = text.Count;
            var sb = new StringBuilder();

            // Inserted lines of an empty or blank-only text (anchor -1) go in front of everything.
            if (_inserted.TryGetValue(-1, out var leading))
                AppendInserted(sb, leading, text, -1, newLine, followedByLine: count > 0);

            // Lines without an edit are copied together, from copied up to the next edited line.
            var copied = 0;
            for (var i = 0; i < count; i++)
            {
                var deleted = _deleted.Contains(i);
                var hasValue = _values.TryGetValue(i, out var value);
                var hasInsert = _inserted.TryGetValue(i, out var inserted);
                if (!deleted && !hasValue && !hasInsert)
                    continue;

                sb.Append(text.Text, copied, text.Start(i) - copied);
                copied = text.Start(i + 1);

                // An anchor line is never deleted by the delta; its insertions are kept if it ever is.
                if (!deleted)
                {
                    var content = text.Content(i);
                    sb.Append(hasValue ? ReplaceValuePart(content, value.Value, value.Numeric) : content);
                    var terminator = text.Terminator(i);
                    sb.Append(terminator.Length == 0 && hasInsert ? FallbackTerminator(text, i, newLine) : terminator);
                }

                if (hasInsert)
                    AppendInserted(sb, inserted!, text, i, newLine, followedByLine: i + 1 < count);
            }

            sb.Append(text.Text, copied, text.Text.Length - copied);
            return sb.ToString();
        }

        private static void AppendInserted(
            StringBuilder sb,
            List<string> lines,
            ScannedText text,
            int after,
            string? newLine,
            bool followedByLine)
        {
            var terminator = after >= 0 && text.Terminator(after).Length > 0
                ? text.Terminator(after)
                : FallbackTerminator(text, after, newLine);

            // Appended after a last line that had no terminator: the text stays without one.
            var keepOpenEnd = !followedByLine && after >= 0 && text.Terminator(after).Length == 0;
            for (var i = 0; i < lines.Count; i++)
            {
                sb.Append(lines[i]);
                if (!(keepOpenEnd && i == lines.Count - 1))
                    sb.Append(terminator);
            }
        }

        // Terminator of the nearest earlier line that has one, else the configured/default one.
        private static string FallbackTerminator(ScannedText text, int line, string? newLine)
        {
            // Only the last line of a text can have none. In front of the first line: that line's own terminator.
            var source = line < 0 ? 0 : line - 1;
            if (source >= 0 && source < text.Count && text.Terminator(source).Length > 0)
                return text.Terminator(source);

            return newLine ?? Environment.NewLine;
        }

        // Replaces the value of "  Key = value  " by <paramref name="value"/>; everything else stays.
        private static string ReplaceValuePart(string rawLine, string value, bool numeric)
        {
            var equal = rawLine.IndexOf('=');
            var valueStart = equal + 1;
            while (valueStart < rawLine.Length && char.IsWhiteSpace(rawLine[valueStart]))
                valueStart++;

            var valueEnd = rawLine.Length;
            while (valueEnd > valueStart && char.IsWhiteSpace(rawLine[valueEnd - 1]))
                valueEnd--;

            if (valueStart == rawLine.Length)
            {
                // Empty value: insert right after '=', keep the white space that follows.
                valueStart = equal + 1;
                valueEnd = equal + 1;
            }

            if (numeric)
                value = IniUpdateRules.FormatNumber(rawLine[valueStart..valueEnd], value);
            return rawLine[..valueStart] + value + rawLine[valueEnd..];
        }
    }
}
