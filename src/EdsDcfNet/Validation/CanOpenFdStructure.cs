namespace EdsDcfNet.Validation;

using System.Xml.Linq;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Mandatory structural checks available without installing licensed schemas.</summary>
internal static class CanOpenFdStructure
{
    internal static void Check(XDocument doc)
    {
        foreach (var profile in doc.Root!.Elements(Ns + "ISO15745Profile"))
        {
            var header = Required(profile, "ProfileHeader");
            var body = Required(profile, "ProfileBody");
            if (header.IsAfter(body))
                throw Error(profile, "ProfileHeader must precede ProfileBody");
            foreach (var field in new[] { "ProfileIdentification", "ProfileRevision", "ProfileName", "ProfileSource" })
                Required(header, field);
            CheckProfile(header, body);
            Attr(body, "fileName");
            Attr(body, "fileCreator");
            Attr(body, "fileCreationDate");
            Attr(body, "fileVersion");
        }

        var device = Body(doc, Device);
        var identity = Required(device, "DeviceIdentity");
        var previous = -1;
        foreach (var field in identity.Elements().Where(e => e.Name.Namespace == Ns))
        {
            var position = Array.IndexOf(Writers.CanOpenFdWriter.IdentityOrder, field.Name.LocalName);
            if (position <= previous)
                throw Error(field, "unexpected DeviceIdentity element or order");
            previous = position;
        }

        foreach (var function in Children(device, "DeviceFunction"))
        {
            foreach (var capabilities in Children(function, "capabilities"))
            {
                if (!capabilities.Elements(Ns + "label").Any() && !capabilities.Elements(Ns + "description").Any())
                    throw Error(capabilities, "missing label or description");
            }
        }

        var network = Body(doc, Network);
        var app = Required(network, "ApplicationLayers");
        foreach (var item in Children(Required(app, "CANopenFDObjectList"), "CANopenFDDataObject"))
        {
            Attr(item, "name");
            foreach (var entry in item.Elements(Ns + "CANopenFDDataElement"))
                Attr(entry, "name");
        }
        var physical = Required(Required(network, "TransportLayers"), "PhysicalLayer");
        foreach (var rate in Children(Required(physical, "Bitrates"), "supportedBitrates"))
        {
            Attr(rate, "bitratesIndex");
            Attr(rate, "baseClock");
        }
        if (network.Element(Ns + "NetworkManagement") is { } management)
        {
            Attr(Required(management, "CANopenFDGeneralProperties"), "granularity");
            if (management.Element(Ns + "deviceCommissioning") is { } node)
                foreach (var field in new[] { "nodeID", "nodeName", "actualBitrates", "networkID", "networkName", "master" })
                    Attr(node, field);
        }
    }

    private static void CheckProfile(XElement header, XElement body)
    {
        if (body.Attribute("formatName") is { Value: not "CANopen FD" })
            throw Error(body, "invalid formatName");

        // Annex B uses Device on both profiles and spells the technology without a space.
        var kind = Required(header, "ProfileClassID").Value;
        if (kind != "Device" && !(kind == "CommunicationNetwork" && IsType(body, Network)))
            throw Error(header, "ProfileClassID does not match " + (IsType(body, Device) ? "device body" : "network body"));

        var reference = Required(header, "ISO15745Reference");
        foreach (var field in new[] { "ISO15745Part", "ISO15745Edition" })
        {
            var value = Required(reference, field).Value.Trim(' ', '\t', '\r', '\n');
            // Annex A uses positiveInteger, without a maximum or a fixed edition.
            if (!System.Text.RegularExpressions.Regex.IsMatch(value, @"\A\+?0*[1-9][0-9]*\z"))
                throw Error(reference, "invalid " + field);
        }
        if (Required(reference, "ProfileTechnology").Value is not ("CANopen FD" or "CANopenFD"))
            throw Error(reference, "invalid ProfileTechnology");
    }

    private static IEnumerable<XElement> Children(XElement parent, string name)
    {
        var elements = parent.Elements(Ns + name);
        return elements.Any() ? elements : throw Error(parent, "missing " + name);
    }

    internal static void CheckOutput(XDocument doc, CanOpenWriteOptions? options)
    {
        // An explicitly supplied schema also rejects a non-FD root. Otherwise
        // callers only route FD models through this check.
        (options as CanOpenFdWriteOptions)?.Schema?.Check(doc);
        if (options?.ValidateBeforeWrite == true)
            Check(doc);
    }
}
