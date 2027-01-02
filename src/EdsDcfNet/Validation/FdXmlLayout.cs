namespace EdsDcfNet.Validation;

using System.Xml.Linq;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Checks FD-owned XML before projection hides stray fields or normalizes their order.</summary>
internal static class FdXmlLayout
{
    // CiA 1311-1 §§5.3–5.5 and Annex A. Required fields and typed values are
    // checked by CanOpenFdStructure and the reader. These lists also cover
    // optional fields retained only in the template.
    private const string FileFields = "formatName formatVersion fileName fileCreator fileModifiedBy fileVersion " +
        "fileCreationDate fileCreationTime fileModificationDate fileModificationTime";

    private sealed class Layout(string children = "", string attributes = "", bool text = false)
    {
        internal readonly string[] Children = children.Split(' ');
        internal readonly string[] Attributes = attributes.Split(' ');
        internal readonly bool Text = text;
    }

    private static readonly Layout Scalar = new(text: true);
    private static readonly Layout Identity = new(attributes: "readOnly", text: true);
    private static readonly Dictionary<string, Layout> Layouts = new(StringComparer.Ordinal)
    {
        ["ISO15745ProfileContainer"] = new("ISO15745Profile"),
        ["ISO15745Profile"] = new("ProfileHeader ProfileBody"),
        ["ProfileHeader"] = new("ProfileIdentification ProfileRevision ProfileName ProfileSource ProfileClassID " +
            "ProfileDate AdditionalInformation ISO15745Reference IASInterfaceType"),
        ["ISO15745Reference"] = new("ISO15745Part ISO15745Edition ProfileTechnology"),
        [Device] = new("DeviceIdentity DeviceFunction", FileFields + " supportedLanguages deviceClass"),
        [Network] = new("ApplicationLayers TransportLayers NetworkManagement", FileFields),
        ["DeviceIdentity"] = new(string.Join(" ", Writers.CanOpenFdWriter.IdentityOrder)),
        ["vendorInfo"] = new("label description", "readOnly"),
        ["DeviceFunction"] = new("capabilities"),
        ["capabilities"] = new("label description"),
        ["label"] = new(attributes: "lang", text: true),
        ["description"] = new(attributes: "lang URI", text: true),
        ["ApplicationLayers"] = new("CANopenFDObjectList dummyUsage networkVariableChannels"),
        ["CANopenFDObjectList"] = new("CANopenFDDataObject"),
        ["CANopenFDDataObject"] = new("CANopenFDDataElement", "index name objectType dataType"),
        ["CANopenFDDataElement"] = new(attributes: "subIndex name dataType lowLimit highLimit modification unit " +
            "accessUSDO accessPDO accessSRDO defaultValue actualValue denotation paramRefd objFlags"),
        ["dummyUsage"] = new("dummy"),
        ["dummy"] = new(attributes: "entry"),
        ["networkVariableChannels"] = new("networkVariableChannel"),
        ["networkVariableChannel"] = new(attributes: "dataType accessUSDO accessPDO accessSRDO startIndex endIndex maxNumber addressOffset byteAlignment"),
        ["TransportLayers"] = new("PhysicalLayer"),
        ["PhysicalLayer"] = new("Bitrates"),
        ["Bitrates"] = new("supportedBitrates"),
        ["supportedBitrates"] = new(attributes: "bitratesIndex baseClock bitratesIndexInfo"),
        ["NetworkManagement"] = new("CANopenFDGeneralProperties CANopenFDMasterFeatures deviceCommissioning"),
        ["CANopenFDGeneralProperties"] = new(attributes: "groupMessaging networkVariableChannelNumber maxParallelSessionsUSDO " +
            "granularity nrOfRxPDO nrOfTxPDO startUpSlave layerSettingServiceSlave"),
        ["CANopenFDMasterFeatures"] = new(attributes: "masterCapable masterStartUpCapable flyingMaster configurationManager layerSettingServiceMaster"),
        ["deviceCommissioning"] = new(attributes: "nodeID nodeName nodeRefd actualBitrates networkID networkName networkRefd master")
    };

    internal static void Check(XElement parent)
    {
        var name = parent.Name.LocalName;
        if (name == "ProfileBody")
            name = IsType(parent, Device) ? Device : IsType(parent, Network) ? Network :
                throw Error(parent, "unexpected profile body type");
        if (!Layouts.TryGetValue(name, out var layout))
            layout = parent.Parent!.Name == Ns + "DeviceIdentity" && name != "buildDate" ? Identity : Scalar;
        foreach (var attribute in parent.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
                continue;
            var key = attribute.Name;
            if (key.Namespace == Ns || key.Namespace == XNamespace.None && !layout.Attributes.Contains(key.LocalName))
                throw Error(parent, "unexpected attribute " + key.ToString());
            if (key == "readOnly")
                Flag(parent, "readOnly");
            if (key == "fileCreationDate" || key == "fileModificationDate")
                CheckCalendar(parent, attribute.Value, key.LocalName, "date");
            if (key == "fileCreationTime" || key == "fileModificationTime")
                CheckCalendar(parent, attribute.Value, key.LocalName, "time");
        }
        if (name == "ProfileDate")
            CheckCalendar(parent, parent.Value, name, "date");

        var previous = -1;
        var count = 0;
        foreach (var node in parent.Nodes())
        {
            if (node is XText value && !layout.Text && !string.IsNullOrWhiteSpace(value.Value))
                throw Error(parent, "unexpected text");
            if (node is not XElement child)
                continue;
            // Keep extensions in a foreign namespace opaque, including their descendants.
            if (child.Name.Namespace != Ns && child.Name.Namespace != XNamespace.None)
                continue;
            var local = child.Name.LocalName;
            var position = Array.IndexOf(layout.Children, local);
            if (position < 0 || child.Name.Namespace != Ns)
                throw Error(parent, "unexpected element " + child.Name.ToString());
            if (name is not ("vendorInfo" or "capabilities") &&
                (position < previous || position == previous && !Repeatable.Contains(local)))
                throw Error(parent, "duplicate or out-of-order " + local);
            previous = position;
            count++;
            Check(child);
        }
        if (name == "CANopenFDDataObject" && count > 255)
            throw Error(parent, "expected at most 255 data elements");
        if (count == 0 && name is "vendorInfo" or "dummyUsage" or "networkVariableChannels")
            throw Error(parent, "empty " + name);
    }

    private static readonly HashSet<string> Repeatable = new(StringComparer.Ordinal)
    {
        "ISO15745Profile", "IASInterfaceType", "DeviceFunction", "capabilities", "CANopenFDDataObject",
        "CANopenFDDataElement", "dummy", "networkVariableChannel", "supportedBitrates"
    };

    private static void CheckCalendar(XElement element, string value, string field, string type)
    {
        if (!Models.CanOpenFdProfile.ValidXmlValue(value, type))
            throw Error(element, "invalid " + field);
    }
}
