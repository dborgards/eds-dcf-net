namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Utilities;
using Finding = EdsDcfNet.Validation.IniValidationIssue;
using Severity = EdsDcfNet.Validation.IniValidationSeverity;

/// <summary>A COB-ID parameter of the object dictionary and the entry that holds its value.</summary>
internal sealed record CobIdEntry(ushort Index, byte SubIndex, RawSection Section, RawEntry Entry, string Raw)
{
    public bool IsFormula => NodeIdFormula.IsFormula(Raw);

    public string Name => SubIndex == 0
        ? string.Format(CultureInfo.InvariantCulture, "0x{0:X4}", Index)
        : string.Format(CultureInfo.InvariantCulture, "0x{0:X4}sub{1:X}", Index, SubIndex);
}

/// <summary>
/// Checks the CAN-IDs that the COB-ID parameters of SYNC, TIME, EMCY, SDO and PDO result in:
/// length (COB001), the restricted CAN-IDs of CiA 301 (COB002) and one CAN-ID used twice in the
/// device (COB003).
/// </summary>
/// <remarks>
/// Every node-ID is evaluated, not only the bounds 1 and 127: a CAN-ID can be restricted or
/// taken for a few node-IDs in between.
/// </remarks>
internal static class CobIdRules
{
    private const uint Bit31 = 1u << 31;
    private const uint Bit30 = 1u << 30;
    private const uint Bit29 = 1u << 29;
    private const uint ExtendedMask = 0x1FFFFFFF;
    private const uint BaseMask = 0x7FF;

    /// <summary>The sub-indexes of <paramref name="index"/> that hold a COB-ID; 0 stands for the object itself.</summary>
    public static byte[] CobIdSubIndexes(ushort index) => index switch
    {
        0x1005 or 0x1012 or 0x1014 => new byte[] { 0 },
        >= 0x1200 and <= 0x12FF => new byte[] { 1, 2 },
        (>= 0x1400 and <= 0x15FF) or (>= 0x1800 and <= 0x19FF) => new byte[] { 1 },
        _ => Array.Empty<byte>(),
    };

    /// <param name="file">File name for the findings.</param>
    /// <param name="entries">The COB-ID parameters in ascending order.</param>
    /// <param name="nodeIds">The node-IDs to evaluate formulas for, ascending.</param>
    /// <param name="findings">Receives the findings.</param>
    /// <param name="cancellationToken">Checked for every entry and node-ID.</param>
    public static void Check(
        string file,
        IReadOnlyList<CobIdEntry> entries,
        IReadOnlyList<byte> nodeIds,
        List<Finding> findings,
        CancellationToken cancellationToken)
    {
        var tooLong = new List<byte>?[entries.Count];
        var restricted = new List<byte>?[entries.Count];
        var repeated = new SortedDictionary<int, List<byte>>?[entries.Count];

        // Otherwise the result is the same for every node-ID.
        var passes = entries.Any(e => e.IsFormula || IsDefaultServer(e)) ? nodeIds.Count : 1;
        for (var n = 0; n < passes; n++)
        {
            var nodeId = nodeIds[n];
            var users = new Dictionary<(uint Identifier, bool IsExtended), int>();
            var senders = new Dictionary<(uint Identifier, bool IsExtended), int>();
            for (var i = 0; i < entries.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryRead(entries[i].Index, entries[i].SubIndex, entries[i].Raw, nodeId, out var identifier, out var isExtended, out var isSent))
                {
                    continue;
                }

                if (!isExtended && identifier > BaseMask)
                {
                    (tooLong[i] ??= new List<byte>()).Add(nodeId);
                    continue;
                }

                if (!isExtended && IsRestricted(identifier, entries[i], nodeId))
                {
                    (restricted[i] ??= new List<byte>()).Add(nodeId);
                }

                // Two objects may listen to the same frame, so one of the two has to send it.
                var key = (identifier, isExtended);
                if ((isSent ? users : senders).TryGetValue(key, out var other))
                {
                    var others = repeated[i] ??= new SortedDictionary<int, List<byte>>();
                    if (!others.TryGetValue(other, out var affected))
                    {
                        others.Add(other, affected = new List<byte>());
                    }

                    affected.Add(nodeId);
                }

                users.TryAdd(key, i);
                if (isSent)
                {
                    senders.TryAdd(key, i);
                }
            }
        }

        for (var i = 0; i < entries.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = entries[i];
            if (tooLong[i] is { } longIds)
            {
                Add(Severity.Error, "COB001.identifier-too-long", entry,
                    "CAN-ID " + Identifier(entry, longIds[0]) + " needs more than 11 bits, but bit 29 (29-bit CAN-ID) is not set" +
                    For(entry.IsFormula, longIds, nodeIds) + ".");
            }

            if (restricted[i] is { } restrictedIds)
            {
                Add(Severity.Warning, "COB002.restricted-identifier", entry,
                    "CAN-ID " + Identifier(entry, restrictedIds[0]) + " is restricted by CiA 301 and must not be used here" +
                    For(entry.IsFormula || IsDefaultServer(entry), restrictedIds, nodeIds) + ".");
            }

            if (repeated[i] is not { } repeatedIds)
            {
                continue;
            }

            foreach (var pair in repeatedIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var other = entries[pair.Key];
                Add(Severity.Warning, "COB003.identifier-repeated", entry,
                    "CAN-ID " + Identifier(entry, pair.Value[0]) + " is already used by " + other.Name + " of the same device" +
                    For(entry.IsFormula || other.IsFormula, pair.Value, nodeIds) + ".");
            }
        }

        void Add(Severity severity, string cause, CobIdEntry entry, string message) =>
            findings.Add(Finding.Create(severity, cause, file, entry.Entry.Line, entry.Section.Name, entry.Entry.Key, entry.Entry.Value, message));
    }

    /// <summary>
    /// Reads the CAN-ID; <see langword="false"/> for an unreadable value (reported by the value
    /// checks) and for a communication object that is switched off.
    /// </summary>
    internal static bool TryRead(ushort index, byte subIndex, string value, byte nodeId, out uint identifier, out bool isExtended, out bool isSent)
    {
        identifier = 0;
        isExtended = false;
        isSent = false;

        uint raw;
        try
        {
            raw = ValueConverter.ParseInteger(value, nodeId);
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
        {
            return false;
        }

        var isUsed = index switch
        {
            // SYNC has no such flag. TIME says separately whether it is consumed and produced.
            0x1005 => true,
            0x1012 => (raw & (Bit31 | Bit30)) != 0,
            _ => (raw & Bit31) == 0,
        };
        if (!isUsed)
        {
            return false;
        }

        identifier = raw & ExtendedMask;
        isExtended = (raw & Bit29) != 0;
        isSent = index switch
        {
            0x1005 or 0x1012 => (raw & Bit30) != 0,
            0x1014 => true,
            <= 0x127F => subIndex == 2,
            <= 0x12FF => subIndex == 1,
            _ => index >= 0x1800,
        };
        return true;
    }

    private static bool IsDefaultServer(CobIdEntry entry) => entry.Index == 0x1200;

    /// <summary>
    /// CiA 301, restricted CAN-IDs. Those of the default SDO are allowed in their own direction:
    /// 0x600 + node-ID from client to server and 0x580 + node-ID from server to client. The first
    /// SDO server uses those of its own node, an SDO client those of the node it talks to.
    /// </summary>
    private static bool IsRestricted(uint identifier, CobIdEntry entry, byte nodeId) => identifier switch
    {
        <= 0x07F => true,
        >= 0x101 and <= 0x180 => true,
        >= 0x581 and <= 0x5FF => !IsDefaultSdo(entry, subIndex: 2, identifier - 0x580, nodeId),
        >= 0x601 and <= 0x67F => !IsDefaultSdo(entry, subIndex: 1, identifier - 0x600, nodeId),
        >= 0x6E0 and <= 0x6FF => true,
        >= 0x701 => identifier <= BaseMask,
        _ => false,
    };

    private static bool IsDefaultSdo(CobIdEntry entry, byte subIndex, uint serverNodeId, byte nodeId) =>
        entry.SubIndex == subIndex &&
        (IsDefaultServer(entry) ? serverNodeId == nodeId : entry.Index is >= 0x1280 and <= 0x12FF);

    private static string Identifier(CobIdEntry entry, byte nodeId) =>
        "0x" + (ValueConverter.ParseInteger(entry.Raw, nodeId) & ExtendedMask).ToString("X3", CultureInfo.InvariantCulture);

    /// <summary>
    /// Names the affected node-IDs. The CAN-ID in the message is that of the first one.
    /// </summary>
    private static string For(bool isFormula, List<byte> affected, IReadOnlyList<byte> nodeIds)
    {
        if (!isFormula)
        {
            return string.Empty;
        }

        if (affected.Count == 1)
        {
            return string.Format(CultureInfo.InvariantCulture, " (node-ID {0})", affected[0]);
        }

        var first = string.Format(CultureInfo.InvariantCulture, " (node-ID {0}; ", affected[0]);
        return affected.Count == nodeIds.Count
            ? first + "affects every node-ID)"
            : first + "affects node-IDs " + Ranges(affected) + ")";
    }

    private static string Ranges(List<byte> nodeIds)
    {
        var parts = new List<string>();
        for (var i = 0; i < nodeIds.Count; i++)
        {
            var start = nodeIds[i];
            while (i + 1 < nodeIds.Count && nodeIds[i + 1] == nodeIds[i] + 1)
            {
                i++;
            }

            parts.Add(start == nodeIds[i]
                ? start.ToString(CultureInfo.InvariantCulture)
                : string.Format(CultureInfo.InvariantCulture, "{0}..{1}", start, nodeIds[i]));
        }

        return string.Join(", ", parts);
    }
}
