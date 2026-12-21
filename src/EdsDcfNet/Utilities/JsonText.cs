namespace EdsDcfNet.Utilities;

using System.Globalization;
using System.Text;

/// <summary>
/// A small JSON reader for configuration files. It exists so that the library needs no JSON
/// dependency on netstandard2.0. Beyond RFC 8259 it accepts <c>//</c> and <c>/* */</c> comments,
/// trailing commas and a leading byte order mark.
/// </summary>
/// <remarks>
/// Values map to <see cref="JsonObject"/>, <see cref="List{T}"/> of <see cref="object"/>,
/// <see cref="string"/>, <see cref="JsonNumber"/>, a boxed <see cref="bool"/> and <see langword="null"/>.
/// </remarks>
internal static class JsonText
{
    /// <summary>The deepest allowed nesting of arrays and objects.</summary>
    internal const int MaxDepth = 64;

    /// <summary>Reads one JSON value. Throws <see cref="FormatException"/> for invalid text.</summary>
    internal static object? Parse(string json)
    {
        ThrowIfNull(json, nameof(json));

        var reader = new Reader(json);
        var value = reader.ReadRoot();
        return value;
    }

    private static void ThrowIfNull(object? value, string parameterName)
    {
        if (value == null)
            throw new ArgumentNullException(parameterName);
    }

    private sealed class Reader
    {
        private readonly string _text;
        private readonly int _start;
        private int _pos;

        internal Reader(string text)
        {
            _text = text;
            _start = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
            _pos = _start;
        }

        private bool AtEnd => _pos >= _text.Length;

        internal object? ReadRoot()
        {
            var value = ReadValue(0);
            SkipTrivia();
            if (!AtEnd)
                throw Fail("unexpected content after the root value");
            return value;
        }

        private object? ReadValue(int depth)
        {
            SkipTrivia();
            if (AtEnd)
                throw Fail("unexpected end of input");

            var c = _text[_pos];
            switch (c)
            {
                case '{':
                    return ReadObject(depth + 1);
                case '[':
                    return ReadArray(depth + 1);
                case '"':
                    return ReadString();
                case 't':
                    ReadLiteral("true");
                    return true;
                case 'f':
                    ReadLiteral("false");
                    return false;
                case 'n':
                    ReadLiteral("null");
                    return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9'))
                        return ReadNumber();
                    throw Fail("unexpected character '" + c + "'");
            }
        }

        private JsonObject ReadObject(int depth)
        {
            if (depth > MaxDepth)
                throw Fail("nesting is deeper than " + MaxDepth.ToString(CultureInfo.InvariantCulture));

            _pos++;
            var result = new JsonObject();
            SkipTrivia();
            if (!AtEnd && _text[_pos] == '}')
            {
                _pos++;
                return result;
            }

            while (true)
            {
                SkipTrivia();
                if (AtEnd)
                    throw Fail("unexpected end of input");
                if (_text[_pos] != '"')
                    throw Fail("expected a property name");

                var name = ReadString();
                SkipTrivia();
                if (AtEnd || _text[_pos] != ':')
                    throw Fail("expected ':' after the property name");

                _pos++;
                var value = ReadValue(depth);
                result.Add(name, value);

                SkipTrivia();
                if (AtEnd)
                    throw Fail("unexpected end of input");

                var next = _text[_pos];
                if (next == ',')
                {
                    _pos++;
                    SkipTrivia();
                    if (!AtEnd && _text[_pos] == '}')
                    {
                        _pos++;
                        return result;
                    }

                    continue;
                }

                if (next == '}')
                {
                    _pos++;
                    return result;
                }

                throw Fail("expected ',' or '}'");
            }
        }

        private List<object?> ReadArray(int depth)
        {
            if (depth > MaxDepth)
                throw Fail("nesting is deeper than " + MaxDepth.ToString(CultureInfo.InvariantCulture));

            _pos++;
            var result = new List<object?>();
            SkipTrivia();
            if (!AtEnd && _text[_pos] == ']')
            {
                _pos++;
                return result;
            }

            while (true)
            {
                result.Add(ReadValue(depth));
                SkipTrivia();
                if (AtEnd)
                    throw Fail("unexpected end of input");

                var next = _text[_pos];
                if (next == ',')
                {
                    _pos++;
                    SkipTrivia();
                    if (!AtEnd && _text[_pos] == ']')
                    {
                        _pos++;
                        return result;
                    }

                    continue;
                }

                if (next == ']')
                {
                    _pos++;
                    return result;
                }

                throw Fail("expected ',' or ']'");
            }
        }

        private string ReadString()
        {
            _pos++; // opening quote
            var sb = new StringBuilder();
            while (true)
            {
                if (AtEnd)
                    throw Fail("unterminated string");

                var c = _text[_pos];
                if (c == '"')
                {
                    _pos++;
                    return sb.ToString();
                }

                if (c < ' ')
                    throw Fail("control character in string");

                if (c != '\\')
                {
                    sb.Append(c);
                    _pos++;
                    continue;
                }

                _pos++;
                if (AtEnd)
                    throw Fail("unterminated string");

                var escape = _text[_pos];
                switch (escape)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        sb.Append(ReadUnicodeEscape());
                        continue; // position is already after the four digits
                    default:
                        throw Fail("invalid escape sequence '\\" + escape + "'");
                }

                _pos++;
            }
        }

        // _pos is on the 'u'. Returns the code unit and leaves _pos after the fourth digit.
        private char ReadUnicodeEscape()
        {
            var value = 0;
            for (var i = 1; i <= 4; i++)
            {
                if (_pos + i >= _text.Length)
                {
                    _pos = _text.Length;
                    throw Fail("unterminated string");
                }

                var digit = HexValue(_text[_pos + i]);
                if (digit < 0)
                {
                    _pos += i;
                    throw Fail("invalid \\u escape sequence");
                }

                value = (value << 4) | digit;
            }

            _pos += 5;
            return (char)value;
        }

        private static int HexValue(char c) =>
            c >= '0' && c <= '9' ? c - '0' :
            c >= 'a' && c <= 'f' ? c - 'a' + 10 :
            c >= 'A' && c <= 'F' ? c - 'A' + 10 :
            -1;

        private JsonNumber ReadNumber()
        {
            var begin = _pos;
            if (_text[_pos] == '-')
                _pos++;

            if (AtEnd || !IsDigit(_text[_pos]))
                throw Fail("invalid number");

            if (_text[_pos] == '0')
            {
                _pos++;
            }
            else
            {
                SkipDigits();
            }

            if (!AtEnd && _text[_pos] == '.')
            {
                _pos++;
                if (AtEnd || !IsDigit(_text[_pos]))
                    throw Fail("invalid number");
                SkipDigits();
            }

            if (!AtEnd && (_text[_pos] == 'e' || _text[_pos] == 'E'))
            {
                _pos++;
                if (!AtEnd && (_text[_pos] == '+' || _text[_pos] == '-'))
                    _pos++;
                if (AtEnd || !IsDigit(_text[_pos]))
                    throw Fail("invalid number");
                SkipDigits();
            }

            return new JsonNumber(_text.Substring(begin, _pos - begin));
        }

        private void SkipDigits()
        {
            while (!AtEnd && IsDigit(_text[_pos]))
                _pos++;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private void ReadLiteral(string literal)
        {
            // CompareOrdinal on .NET Framework throws when fewer than literal.Length
            // characters remain. Truncated true/false/null must be FormatException.
            if (_text.Length - _pos < literal.Length ||
                string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
            {
                throw Fail("unexpected character '" + _text[_pos] + "'");
            }

            _pos += literal.Length;
        }

        private void SkipTrivia()
        {
            while (!AtEnd)
            {
                var c = _text[_pos];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                {
                    _pos++;
                }
                else if (c == '/')
                {
                    if (_pos + 1 >= _text.Length)
                        throw Fail("unexpected character '/'");

                    var next = _text[_pos + 1];
                    if (next == '/')
                    {
                        _pos += 2;
                        while (!AtEnd && _text[_pos] != '\n' && _text[_pos] != '\r')
                            _pos++;
                    }
                    else if (next == '*')
                    {
                        var end = _text.IndexOf("*/", _pos + 2, StringComparison.Ordinal);
                        if (end < 0)
                        {
                            _pos = _text.Length;
                            throw Fail("unterminated comment");
                        }

                        _pos = end + 2;
                    }
                    else
                    {
                        throw Fail("unexpected character '/'");
                    }
                }
                else
                {
                    return;
                }
            }
        }

        private FormatException Fail(string reason)
        {
            var line = 1;
            var column = 1;
            var end = Math.Min(_pos, _text.Length);
            for (var i = _start; i < end; i++)
            {
                var c = _text[i];
                if (c == '\n' || (c == '\r' && !(i + 1 < _text.Length && _text[i + 1] == '\n')))
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }

            return new FormatException(string.Format(
                CultureInfo.InvariantCulture, "Invalid JSON: {0} (line {1}, column {2}).", reason, line, column));
        }
    }
}

/// <summary>A JSON object that keeps property order and duplicate names.</summary>
internal sealed class JsonObject
{
    private readonly List<KeyValuePair<string, object?>> _properties = new();

    /// <summary>The properties in document order, duplicates included.</summary>
    internal IReadOnlyList<KeyValuePair<string, object?>> Properties => _properties;

    internal void Add(string name, object? value) => _properties.Add(new KeyValuePair<string, object?>(name, value));

    /// <summary>Finds a property by exact name; the last one wins when the name is repeated.</summary>
    internal bool TryGetLast(string name, out object? value)
    {
        for (var i = _properties.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_properties[i].Key, name, StringComparison.Ordinal))
            {
                value = _properties[i].Value;
                return true;
            }
        }

        value = null;
        return false;
    }
}

/// <summary>A JSON number as written in the document.</summary>
internal sealed class JsonNumber
{
    internal JsonNumber(string text) => Text = text;

    /// <summary>The number's source text.</summary>
    internal string Text { get; }
}
