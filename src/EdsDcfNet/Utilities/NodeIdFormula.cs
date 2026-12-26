namespace EdsDcfNet.Utilities;

using System.Text.RegularExpressions;

/// <summary>
/// Tells <c>$NODEID</c> formulas from literals and reads those with a factor, such as
/// <c>0xFF+2*$NODEID</c>.
/// </summary>
/// <remarks>
/// CiA 306-1 §6.3 defines <c>IntEntryValue = $NODEID {"+" number}</c>, which cannot express the
/// COB-IDs of an SRDO that depend on twice the node-ID (CANopen Safety, EN 50325-5). EDS files of
/// such devices multiply the node-ID, and place the offset before or after it. A formula without a
/// factor can be written as CiA 306 defines it, so <c>0x180+$NODEID</c> is still no formula.
/// </remarks>
internal static class NodeIdFormula
{
    private const string Token = "$NODEID";

    // A number starts with a digit and every offset with a '+', so the pattern matches in one way only.
    private static readonly Regex WithFactor = new(
        @"^(?:(?<offset>[0-9][0-9A-Z]*)\s*\+\s*)*" +
        @"(?:(?<factor>[0-9][0-9A-Z]*)\s*\*\s*\$NODEID|\$NODEID\s*\*\s*(?<factor>[0-9][0-9A-Z]*))" +
        @"(?:\s*\+\s*(?<offset>[0-9][0-9A-Z]*))*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Whether <paramref name="value"/> depends on the node-ID; a malformed formula that starts with <c>$NODEID</c> counts.</summary>
    /// <param name="value">The trimmed value.</param>
    public static bool IsFormula(string value) =>
        value.StartsWith(Token, StringComparison.OrdinalIgnoreCase) || TrySplitFactor(value, out _, out _);

    /// <summary>Splits a formula with one factor and any number of added offsets into its literals.</summary>
    /// <param name="value">The trimmed value.</param>
    /// <param name="factor">The literal the node-ID is multiplied with.</param>
    /// <param name="offsets">The literals that are added, in the order of the text.</param>
    /// <returns><see langword="false"/> for anything else, a formula without a factor included.</returns>
    public static bool TrySplitFactor(string value, out string factor, out List<string> offsets)
    {
        factor = string.Empty;
        offsets = new List<string>();

        // Most values are literals: spare them the pattern.
        if (!value.Contains('*'))
        {
            return false;
        }

        var match = WithFactor.Match(value);
        if (!match.Success)
        {
            return false;
        }

        factor = match.Groups["factor"].Value;
        foreach (Capture offset in match.Groups["offset"].Captures)
        {
            offsets.Add(offset.Value);
        }

        return true;
    }
}
