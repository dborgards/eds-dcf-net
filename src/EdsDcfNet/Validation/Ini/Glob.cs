namespace EdsDcfNet.Validation;

/// <summary>
/// A path glob over <c>/</c>-separated paths, matched case-insensitively. It is evaluated by a
/// linear scan over the pattern tokens (no backtracking), so no pattern can take exponential time.
/// </summary>
internal sealed class Glob
{
    private enum Kind
    {
        Literal,
        Any,            // ?  one char that is not '/'
        Star,           // *  any run without '/'
        DoubleStar,     // ** any run
        DoubleStarSlash // **/ any run ending in '/', or nothing
    }

    private readonly Kind[] _kinds;
    private readonly char[] _literals;

    /// <summary>Compiles <paramref name="pattern"/>; a backslash counts as <c>/</c>.</summary>
    internal Glob(string pattern)
    {
        var text = pattern.Replace('\\', '/');
        var kinds = new List<Kind>();
        var literals = new List<char>();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            Kind kind;
            if (c == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                i++;
                if (i + 1 < text.Length && text[i + 1] == '/')
                {
                    i++;
                    kind = Kind.DoubleStarSlash;
                }
                else
                {
                    kind = Kind.DoubleStar;
                }
            }
            else if (c == '*')
            {
                kind = Kind.Star;
            }
            else if (c == '?')
            {
                kind = Kind.Any;
            }
            else
            {
                kind = Kind.Literal;
            }

            kinds.Add(kind);
            literals.Add(kind == Kind.Literal ? char.ToUpperInvariant(c) : '\0');
        }

        _kinds = kinds.ToArray();
        _literals = literals.ToArray();
    }

    /// <summary>Whether the whole <paramref name="path"/> matches.</summary>
    internal bool IsMatch(string path)
    {
        var n = path.Length;
        var current = new bool[n + 1];
        var next = new bool[n + 1];
        current[0] = true;

        for (var t = 0; t < _kinds.Length; t++)
        {
            Array.Clear(next, 0, next.Length);
            switch (_kinds[t])
            {
                case Kind.Literal:
                    for (var j = 0; j < n; j++)
                        next[j + 1] = current[j] && char.ToUpperInvariant(path[j]) == _literals[t];
                    break;
                case Kind.Any:
                    for (var j = 0; j < n; j++)
                        next[j + 1] = current[j] && path[j] != '/';
                    break;
                case Kind.Star:
                    for (var j = 0; j <= n; j++)
                        next[j] = current[j] || (j > 0 && next[j - 1] && path[j - 1] != '/');
                    break;
                case Kind.DoubleStar:
                    for (var j = 0; j <= n; j++)
                        next[j] = current[j] || (j > 0 && next[j - 1]);
                    break;
                default:
                    // "(?:.*/)?": nothing, or any run that ends with '/'.
                    var reachable = false; // current[k] for some k < j
                    for (var j = 0; j <= n; j++)
                    {
                        next[j] = current[j] || (j > 0 && path[j - 1] == '/' && reachable);
                        reachable |= current[j];
                    }

                    break;
            }

            (current, next) = (next, current);
        }

        return current[n];
    }
}
