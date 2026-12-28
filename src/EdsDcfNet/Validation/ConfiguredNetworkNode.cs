namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>An active producer with its object dictionary address and unflagged CAN identifier.</summary>
public sealed record ConfiguredProducer(ushort Index, byte SubIndex, uint Identifier, bool Extended);

/// <summary>Network facts from a DCF or XDC. A missing or assumed bit rate is unknown.</summary>
public sealed record ConfiguredNetworkNode(byte NodeId, ulong NetNumber, string NodeName, ushort? BitRate, IReadOnlyList<ConfiguredProducer> Producers)
{
    /// <summary>Returns null when there is no explicit node-ID in the range 1 to 127.</summary>
    public static ConfiguredNetworkNode? From(DeviceConfigurationFile configuration)
    {
        _ = configuration ?? throw new ArgumentNullException(nameof(configuration));

        var dc = configuration.DeviceCommissioning;
        if (dc.IsNodeIdAssumed || dc.NodeId is 0 or > 127)
        {
            return null;
        }

        ulong network = dc.NetNumber == dc.NetworkNumberLexicalBaseline &&
            ulong.TryParse(dc.NetworkNumberLexical, NumberStyles.Integer, CultureInfo.InvariantCulture, out var original)
            ? original : dc.NetNumber;
        return new ConfiguredNetworkNode(dc.NodeId, network, dc.NodeName,
            dc.IsBaudrateAssumed || dc.Baudrate == 0 ? null : dc.Baudrate,
            ProducersOf(configuration.ObjectDictionary, dc.NodeId).ToArray());
    }

    private static IEnumerable<ConfiguredProducer> ProducersOf(ObjectDictionary dictionary, byte node)
    {
        foreach (var obj in dictionary.Objects.Values.OrderBy(o => o.Index))
        {
            foreach (var sub in CobIdRules.CobIdSubIndexes(obj.Index))
            {
                if (Raw(obj, sub) is { } raw &&
                    CobIdRules.TryRead(obj.Index, sub, raw, node, out var id, out var extended, out var sent) &&
                    sent && (extended || id <= 0x7FF))
                {
                    yield return new ConfiguredProducer(obj.Index, sub, id, extended);
                }
            }

            if (obj.Index is >= 0x1301 and <= 0x1340 && Number(obj, 1, node) == 1)
            {
                for (byte sub = 5; sub <= 6; sub++)
                {
                    if (Number(obj, sub, node) is <= 0x7FF and uint identifier)
                    {
                        yield return new ConfiguredProducer(obj.Index, sub, identifier, false);
                    }
                }
            }
        }
    }

    private static string? Raw(CanOpenObject obj, byte sub)
    {
        // ParseInteger accepts empty text as zero. Only an explicit zero denotes CAN-ID 0.
        static string? Value(string? configured, string? initial)
            => !string.IsNullOrWhiteSpace(configured) ? configured
                : string.IsNullOrWhiteSpace(initial) ? null : initial;

        if (sub == 0)
        {
            return Value(obj.ParameterValue, obj.DefaultValue);
        }

        return obj.SubObjects.TryGetValue(sub, out var entry)
            ? Value(entry.ParameterValue, entry.DefaultValue)
            : null;
    }

    private static uint? Number(CanOpenObject obj, byte sub, byte node)
    {
        try
        {
            return Raw(obj, sub) is { } raw ? ValueConverter.ParseInteger(raw, node) : null;
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
        {
            return null;
        }
    }
}
