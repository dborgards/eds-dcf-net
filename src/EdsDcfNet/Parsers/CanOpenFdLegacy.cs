namespace EdsDcfNet.Parsers;

using System.Globalization;
using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using static CanOpenFdReader;

/// <summary>Compatibility with early CANopen Architect FD exports. Never match vendor extensions by local name.</summary>
internal static class CanOpenFdLegacy
{
    // A changed bitrate key replaces a whole element during text updates.
    // Remember the spelling on the source, never in the canonical projection.
    private sealed class LegacyClock;

    internal static XNode ForInsertion(XContainer source, XNode node)
    {
        if (source.Annotation<LegacyClock>() == null || node is not XElement rate
            || rate.Name != Ns + "supportedBitrates" || rate.Attribute("baseClock") is not { } clock)
            return node;
        var copy = new XElement(rate);
        // Keep the original attribute slot so re-reading the inserted fragment
        // reproduces the writer projection even when bitratesIndexInfo follows.
        copy.ReplaceAttributes(rate.Attributes().Select(a =>
            a == clock ? new XAttribute("clockVal", a.Value) : new XAttribute(a)).ToArray());
        return copy;
    }

    private static readonly (string Old, string? Current)[] CommissioningFields =
    [
        ("bitratesIndexActual", "actualBitrates"), ("netNumber", "networkID"),
        ("netName", "networkName"), ("netRefd", "networkRefd"),
        ("clockValActual", null), ("bitratesIndexActualInfo", null)
    ];

    internal static bool HasLegacyNetwork(XElement network)
    {
        var management = network.Elements(Ns + "NetworkManagement");
        return management.Elements(Ns + "CANopenFDGeneralFeatures").Any()
            || Rates(network).Attributes("clockVal").Any()
            || management.Elements(Ns + "deviceCommissioning")
                .Any(c => CommissioningFields.Any(field => c.Attribute(field.Old) != null));
    }

    private static IEnumerable<XElement> Rates(XElement network) =>
        network.Elements(Ns + "TransportLayers").Elements(Ns + "PhysicalLayer")
            .Elements(Ns + "Bitrates").Elements(Ns + "supportedBitrates");

    // The writer and text updater share this parsed tree. Normalize names and keys in place
    // without changing node or attribute positions, which XmlSourceSpans uses to edit the input.
    internal static void NormalizeNetwork(XElement network)
    {
        foreach (var rate in Rates(network))
        {
            if (rate.Attribute("clockVal") != null && rate.Parent!.Annotation<LegacyClock>() == null)
                rate.Parent.AddAnnotation(new LegacyClock());
            Rename(rate, "clockVal", "baseClock");
            var code = Attr(rate, "bitratesIndex").Trim();
            if (code.Length == 1)
            {
                Warn(rate, "bitratesIndex", code, "0" + code);
                rate.SetAttributeValue("bitratesIndex", "0" + code);
            }
        }

        foreach (var management in network.Elements(Ns + "NetworkManagement"))
        {
            foreach (var old in management.Elements(Ns + "CANopenFDGeneralFeatures").ToList())
            {
                Warn(old, "CANopenFDGeneralFeatures", old.Name.LocalName, "CANopenFDGeneralProperties");
                old.Name = Ns + "CANopenFDGeneralProperties";
            }
            foreach (var c in management.Elements(Ns + "deviceCommissioning"))
            {
                foreach (var (old, current) in CommissioningFields)
                {
                    if (current != null)
                        Rename(c, old, current);
                    else if (c.Attribute(old) is { } extra)
                        Warn(c, old, extra.Value, extra.Value, "Preserved in the XML template only.");
                }
            }
        }

        static void Rename(XElement e, string old, string current)
        {
            if (e.Attribute(old) is not { } attribute)
                return;
            if (e.Attribute(current) != null)
                throw Error(e, "ambiguous " + old + " and " + current);
            Warn(e, old, attribute.Value, attribute.Value, "Read as " + current + ".");
            e.ReplaceAttributes(e.Attributes().Select(a => a == attribute ? new XAttribute(current, a.Value) : a).ToArray());
        }
    }

    internal static void RecoverComposite(XElement e, CanOpenObject obj)
    {
        // Early exporters wrote VAR for every object. Only recover a counted group,
        // never turn an isolated subindex or optional structure entry into an array.
        var subs = obj.SubObjects;
        if (obj.ObjectType != CanOpenObjectType.Var || !subs.ContainsKey(1)
            || !subs.TryGetValue(0, out var count) || count.DataType != CanOpenDataType.Unsigned8)
            return;

        var declaredType = obj.DataType.GetValueOrDefault();
        var record = declaredType is 0x20 or 0x21 or 0x23 || obj.Index == 0x1020 ||
            subs.Any(s => s.Key is not (0 or 0xFF) && s.Value.DataType != declaredType);
        obj.ObjectType = record ? CanOpenObjectType.Record : CanOpenObjectType.Array;
        Warn(e, "objectType", Attr(e, "objectType"), obj.ObjectType.ToString(CultureInfo.InvariantCulture),
            record ? "Inferred RECORD from the subentries." : "Inferred ARRAY from the subentries.");
    }

    internal static void Warn(XElement element, string field, string raw, string value,
        string? detail = null, string code = ParseDiagnosticCodes.XddLegacyAttribute)
    {
        if (!StrictParsingScope.IsEnabled && !ParseDiagnosticScope.IsCollecting)
            return;
        var path = Location(element) + "/" + field;
        var message = "Legacy CANopen FD " + field + ". " + (detail ?? "Interpreted as " + value + ".");
        if (StrictParsingScope.IsEnabled)
            throw new EdsParseException(path + ": " + message) { Code = code };
        ParseDiagnosticScope.Report(new(ParseSeverity.Warning, code, path, message, rawValue: raw, coercedTo: value));
    }
}
