namespace EdsDcfNet.Writers;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Projects the edited model onto a private copy of its FD document, preserving extensions.</summary>
internal static class CanOpenFdWriter
{
    internal static readonly string[] IdentityOrder =
        { "vendorID", "vendorInfo", "productCode", "revisionNumber", "deviceName", "deviceType", "versionInfo", "buildDate" };

    internal static bool IsValidFileName(string? fileName, DeviceInfo info, bool configured)
    {
        var pattern = !configured
            ? @"\A(?:[A-Za-z0-9][A-Za-z0-9-]*_)?" + Code(info.VendorNumber, "X8") + @"(?:_[A-Za-z0-9-]*[A-Za-z0-9])?\.xdd\z"
            : @"\A[A-Za-z0-9][A-Za-z0-9_-]*\.xdc\z";
        return Regex.IsMatch(fileName ?? "", pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal static XDocument Build(ICanOpenFileModel model, DeviceCommissioning? node,
        ICanOpenFileModel? editSource = null, bool preserveSourceName = false)
    {
        var info = model.DeviceInfo;
        var fd = info.Fd!;
        if (TextFileIo.GetOutputEncoding().CodePage != Encoding.UTF8.CodePage)
            throw new XddWriteException("CANopen FD requires UTF-8.");
        if (model.ObjectDictionary.Objects.Count == 0 || fd.Bitrates.Count == 0)
            throw new XddWriteException("CANopen FD requires objects and supported bitrates.");
        // An edit can retain an existing non-standard name, never introduce one.
        if ((editSource == null || model.FileInfo.FileName != editSource.FileInfo.FileName
            || (node == null && info.VendorNumber != editSource.DeviceInfo.VendorNumber))
            && !IsValidFileName(model.FileInfo.FileName, info, node != null))
            throw new XddWriteException("Invalid CANopen FD fileName. XDD names require the eight-digit vendor ID.");

        var doc = fd.Source == null ? Create() : new XDocument(fd.Source);
        // Canonical output must be independent of indentation and local xmlns
        // declarations introduced when the text updater inserts a fragment.
        foreach (var e in doc.Descendants().Where(x => x.Name.Namespace == Ns))
        {
            if (e.Parent?.GetDefaultNamespace() == Ns && e.Attribute("xmlns")?.Value == Ns.NamespaceName)
                e.Attribute("xmlns")!.Remove();
            if (e.HasElements && !e.AncestorsAndSelf().Any(x => (string?)x.Attribute(XNamespace.Xml + "space") == "preserve")
                && !e.Nodes().OfType<XText>().Any(t => t is XCData || !string.IsNullOrWhiteSpace(t.Value)))
                e.Nodes().OfType<XText>().Remove();
        }
        var device = Body(doc, Device);
        var network = Body(doc, Network);
        // Preserve valid independent names and the original spelling on compatible edits.
        if (!preserveSourceName && (editSource == null || !model.FileInfo.RetainInvalidFdNetworkName)
            && !IsValidFileName((string?)network.Attribute("fileName"), info, node != null))
            network.SetAttributeValue("fileName", model.FileInfo.FileName);
        var metadata = new XElement("metadata");
        XddProfileBuilder.AddFileInfoAttributes(metadata, model.FileInfo);
        if (metadata.Attribute("fileCreationDate") == null &&
            (editSource == null || model.FileInfo.CreationDate != editSource.FileInfo.CreationDate))
            throw new XddWriteException("CANopen FD requires a file creation date.");
        // Omitted optional fields can mean removal. An unencodable edit must
        // never be mistaken for removal or for an unchanged absent attribute.
        var originalInfo = fd.Source == null ? null : Parsers.XddDeviceProfileParser.ParseFileInfo(device);
        CheckSpelling("fileCreationTime", model.FileInfo.CreationTime, originalInfo?.CreationTime);
        CheckSpelling("fileModificationDate", model.FileInfo.ModificationDate, originalInfo?.ModificationDate);
        CheckSpelling("fileModificationTime", model.FileInfo.ModificationTime, originalInfo?.ModificationTime);

        void CheckSpelling(string attribute, string? text, string? original)
        {
            if (!string.IsNullOrEmpty(text) && text != original && metadata.Attribute(attribute) == null)
                throw new XddWriteException("Cannot represent edited " + attribute + " in CANopen FD XML.");
        }

        // FileInfo models the device body. Only deliberate edits apply to both profiles.
        var baseline = new XElement("metadata");
        if (originalInfo != null)
            XddProfileBuilder.AddFileInfoAttributes(baseline, originalInfo);
        foreach (var name in metadata.Attributes().Concat(baseline.Attributes()).Select(a => a.Name).Distinct())
        {
            var value = (string?)metadata.Attribute(name);
            if (value == (string?)baseline.Attribute(name))
                continue;
            device.SetAttributeValue(name, value);
            network.SetAttributeValue(name, value);
        }

        if (fd.InvalidMetadata() is { } field)
            throw new XddWriteException("Invalid CANopen FD " + field + ".");
        device.SetAttributeValue("deviceClass", fd.DeviceClass);
        device.SetAttributeValue("supportedLanguages", fd.SupportedLanguages);
        if (!string.IsNullOrEmpty(info.OrderCode) || info.OrderNumbers.Count != 0 || info.Versions.Count != 0)
            throw new XddWriteException("Classic order numbers and version lists cannot be represented in CANopen FD DeviceIdentity.");
        var identity = Child(device, "DeviceIdentity");
        IdentityNumber(identity, "vendorID", info.VendorNumber, required: fd.Source == null);
        if (info.VendorName.Length != 0 || identity.Element(Ns + "vendorInfo")?.Element(Ns + "label") != null)
            Label(Child(identity, "vendorInfo"), info.VendorName, fd);
        IdentityNumber(identity, "productCode", info.ProductNumber);
        IdentityNumber(identity, "revisionNumber", info.RevisionNumber);
        if (editSource != null && identity.Element(Ns + "deviceName")?.Element(Ns + "label") is { } primary)
            SetLabelText(primary, info.ProductName);
        else if (fd.EditedLegacyNames)
            throw new XddWriteException("Use UpdateCompatibleString for translated device names, then ExportCanonicalString to review losses.");
        else if (info.ProductName.Length != 0 || identity.Element(Ns + "deviceName") != null)
        {
            // Keep annotations next to the name. Inside it, indentation would become
            // part of the text and prevent targeted edits.
            var name = Child(identity, "deviceName");
            foreach (var note in name.DescendantNodes().Where(n => n is XComment or XProcessingInstruction).ToArray())
            {
                note.Remove();
                name.AddBeforeSelf(note);
            }
            name.Value = info.ProductName;
        }
        OptionalIdentity(identity, "deviceType", fd.DeviceType);
        OptionalIdentity(identity, "versionInfo", fd.VersionInfo);
        OptionalIdentity(identity, "buildDate", fd.BuildDate);
        if (fd.Source == null)
            Label(Child(Child(device, "DeviceFunction"), "capabilities"), info.ProductName, fd);

        // Put the indented XML writer into mixed-content mode before a leading
        // annotation or extension. Otherwise it inserts whitespace into the text value.
        var headers = doc.Root!.Elements(Ns + "ISO15745Profile").Elements(Ns + "ProfileHeader");
        foreach (var text in device.Descendants().Where(e => e.Name == Ns + "label" || e.Name == Ns + "description")
            .Concat(identity.Elements().Where(e => e.Name.Namespace == Ns && e.Name.LocalName != "vendorInfo"))
            .Concat(headers.Elements().Where(e => e.Name.Namespace == Ns &&
                (CanOpenFdMetadata.IsHeaderText(e.Name.LocalName) || e.Name.LocalName is "ProfileDate" or "AdditionalInformation"))))
            if (text.FirstNode is XElement or XComment or XProcessingInstruction)
                text.AddFirst(new XText(string.Empty));

        var app = Child(network, "ApplicationLayers");
        Objects(Child(app, "CANopenFDObjectList"), model.ObjectDictionary, node != null, editSource?.ObjectDictionary);
        Channels(app, model.ObjectDictionary, fd, editSource);
        var rates = Child(Child(Child(network, "TransportLayers"), "PhysicalLayer"), "Bitrates");
        var supported = Detach(rates, "supportedBitrates");
        foreach (var rate in fd.Bitrates)
        {
            if (rate.Index.Length != 2 || !HexDigits.IsHexDigitsOnly(rate.Index))
                throw new XddWriteException("Expected a two-digit bitratesIndex.");
            var element = Take(supported, "supportedBitrates", e => Hex(e, "bitratesIndex", 2) ==
                byte.Parse(rate.Index, NumberStyles.HexNumber, CultureInfo.InvariantCulture) && Number(e, "baseClock", 255) == rate.BaseClock);
            element.SetAttributeValue("bitratesIndex", rate.Index);
            element.SetAttributeValue("baseClock", rate.BaseClock);
            element.SetAttributeValue("bitratesIndexInfo", rate.Info);
            rates.Add(element);
        }
        Management(Child(network, "NetworkManagement"), info, node);
        return doc;
    }

    private static void Objects(XElement list, ObjectDictionary dictionary, bool configured, ObjectDictionary? original)
    {
        var objects = list.Elements(Ns + "CANopenFDDataObject").ToDictionary(e => (ushort)Hex(e, "index", 4));
        foreach (var pair in objects)
            if (!dictionary.Objects.ContainsKey(pair.Key))
                pair.Value.Remove();
        foreach (var (index, obj) in dictionary.Objects)
        {
            if (!objects.TryGetValue(index, out var item))
            {
                item = new XElement(Ns + "CANopenFDDataObject", new XAttribute("index", Code(index, "X4")));
                list.Add(item);
            }
            item.SetAttributeValue("name", obj.ParameterName);
            item.SetAttributeValue("objectType", obj.ObjectType);
            item.SetAttributeValue("dataType", Code(obj.DataType ?? throw new XddWriteException("Missing FD dataType.")));
            var elements = item.Elements(Ns + "CANopenFDDataElement").ToDictionary(e => (byte)Hex(e, "subIndex", 2));
            if (obj.ObjectType is CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType)
            {
                if (obj.SubObjects.Keys.Any(key => key != 0xFF))
                    throw new XddWriteException("An FD scalar must store its value on the object.");
                Write(0, obj.FdAccess?.ElementName ?? obj.ParameterName, obj.DataType.Value, obj.FdAccess, obj.DefaultValue,
                    obj.ParameterValue, obj.LowLimit, obj.HighLimit, obj.ObjFlags, obj.Denotation, obj.ParamRefd);
            }
            // Only a compatible edit may retain a source object covering all
            // byte addresses. Never create an oversized object in a new export.
            else if (obj.SubObjects.Count == 0 || (obj.SubObjects.Count > 255 &&
                (original == null || !original.Objects.TryGetValue(index, out var previous) || previous.SubObjects.Count != 256)))
                throw new XddWriteException("Expected 1 to 255 CANopen FD data elements.");

            foreach (var (key, s) in obj.SubObjects)
                Write(key, s.ParameterName, s.DataType, s.FdAccess, s.DefaultValue, s.ParameterValue,
                    s.LowLimit, s.HighLimit, s.ObjFlags, s.Denotation, s.ParamRefd);
            foreach (var stale in elements.Values)
                stale.Remove();

            void Write(byte key, string name, ushort type, CanOpenFdAccess? access, string? initial, string? actual,
                string? low, string? high, uint flags, string? denotation, string? reference)
            {
                if (!configured && (actual ?? denotation ?? reference) != null)
                    throw new XddWriteException("Configured CANopen FD values require XDC.");
                if (!elements.TryGetValue(key, out var e))
                {
                    e = new XElement(Ns + "CANopenFDDataElement", new XAttribute("subIndex", Code(key)));
                    item.Add(e);
                }
                elements.Remove(key);
                e.SetAttributeValue("name", name);
                e.SetAttributeValue("dataType", Code(type));
                Permissions(e, access);
                e.SetAttributeValue("modification", access?.Modification);
                e.SetAttributeValue("unit", access?.Unit);
                e.SetAttributeValue("defaultValue", initial);
                e.SetAttributeValue("actualValue", actual);
                e.SetAttributeValue("lowLimit", low);
                e.SetAttributeValue("highLimit", high);
                e.SetAttributeValue("denotation", denotation);
                e.SetAttributeValue("paramRefd", reference);
                if (flags != 0 || e.Attribute("objFlags") != null)
                    e.SetAttributeValue("objFlags", Code(flags, "X8"));
            }
        }
    }

    private static void Permissions(XElement e, CanOpenFdAccess? a)
    {
        e.SetAttributeValue("accessUSDO", a?.Usdo switch
        {
            UsdoAccess.ReadOnly => "ro", UsdoAccess.WriteOnly => "wo", UsdoAccess.ReadWrite => "rw",
            UsdoAccess.None => "no", null => null, _ => throw new XddWriteException("Invalid USDO permissions.")
        });
        e.SetAttributeValue("accessPDO", Direction(a?.Pdo, false));
        e.SetAttributeValue("accessSRDO", Direction(a?.Srdo, true));

        static string? Direction(ProcessDataAccess? d, bool safety) => d switch
        {
            ProcessDataAccess.Transmit => safety ? "tx" : "t",
            ProcessDataAccess.Receive => safety ? "rx" : "r",
            ProcessDataAccess.Both => safety ? "trx" : "tr",
            ProcessDataAccess.None => "no", null => null, _ => throw new XddWriteException("Invalid FD direction.")
        };
    }

    private static List<XElement> Detach(XElement parent, string name)
    {
        var items = parent.Elements(Ns + name).ToList();
        items.Remove();
        return items;
    }

    private static XElement Take(List<XElement> items, string name, Predicate<XElement> match)
    {
        var element = items.Find(match);
        if (element == null)
            return new XElement(Ns + name);
        items.Remove(element);
        return element;
    }

    private static readonly XName[] ChannelAttributes =
    {
        "startIndex", "endIndex", "dataType", "maxNumber", "addressOffset",
        "byteAlignment", "accessUSDO", "accessPDO", "accessSRDO"
    };

    private static void Channels(XElement app, ObjectDictionary dictionary, CanOpenFdProfile fd, ICanOpenFileModel? editSource)
    {
        var usage = Child(app, "dummyUsage");
        var dummies = Detach(usage, "dummy");
        foreach (var (index, enabled) in dictionary.DummyUsage)
        {
            var retained = index == 1 && editSource != null &&
                editSource.ObjectDictionary.DummyUsage.TryGetValue(index, out var original) && original == enabled;
            if (!retained && index is < 2 or > 7)
                throw new XddWriteException("CANopen FD dummyUsage supports only Dummy0002 through Dummy0007.");
            var prefix = "Dummy" + Code(index, "X4") + "=";
            var dummy = Take(dummies, "dummy", e => Attr(e, "entry").StartsWith(prefix, StringComparison.Ordinal));
            dummy.SetAttributeValue("entry", prefix + (enabled ? "1" : "0"));
            usage.Add(dummy);
        }
        if (dictionary.DummyUsage.Count == 0 && !usage.HasElements && !usage.HasAttributes)
            // The empty container is invalid, but its comments can stay in ApplicationLayers.
            usage.ReplaceWith(usage.Nodes().OfType<XComment>().ToArray());
        var container = Child(app, "networkVariableChannels");
        var channels = Detach(container, "networkVariableChannel");
        foreach (var c in fd.Channels)
        {
            if (c.Access.Modification != null || c.Access.Unit != null || c.Access.ElementName != null || c.Access.IsBoolean)
                throw new XddWriteException("FD channels support access permissions only. Element attributes require a data element.");
            var e = Take(channels, "networkVariableChannel", x => Hex(x, "startIndex", 4) == c.StartIndex);
            e.SetAttributeValue("dataType", Code(c.DataType));
            e.SetAttributeValue("startIndex", Code(c.StartIndex, "X4"));
            e.SetAttributeValue("endIndex", Code(c.EndIndex, "X4"));
            e.SetAttributeValue("maxNumber", c.MaxNumber);
            e.SetAttributeValue("addressOffset", Code(c.AddressOffset, "X8"));
            e.SetAttributeValue("byteAlignment", c.ByteAlignment);
            Permissions(e, c.Access);
            container.Add(e);
        }
        // The start index identifies a channel across reorderings. Reassigning
        // annotations by position after a removal or rekey would be ambiguous.
        foreach (var removed in channels)
            if (removed.Attributes().Any(a => !a.IsNamespaceDeclaration && !ChannelAttributes.Contains(a.Name)) ||
                removed.Nodes().Any(Significant))
                throw new XddWriteException("Removing or rekeying an annotated networkVariableChannel would discard additional content.");
        if (fd.Channels.Count == 0)
        {
            // Annex A requires a channel in this optional container. Preserve
            // comments and processing instructions at its position in ApplicationLayers.
            if (container.Attributes().Any(a => !a.IsNamespaceDeclaration) ||
                container.Nodes().Any(n => n is XElement or XText && Significant(n)))
            {
                // Leave an existing vendor-only container alone when there was no removal.
                if (channels.Count != 0)
                    throw new XddWriteException("Removing networkVariableChannels would discard additional content.");
                return;
            }
            container.ReplaceWith(container.Nodes().Where(n => n is XComment or XProcessingInstruction).ToArray());
        }
    }

    internal static bool OmitsCommissioning([System.Diagnostics.CodeAnalysis.NotNullWhen(false)] DeviceCommissioning? c)
        => c == null || (c.FdBitrateIndex == null && c.NodeId == 0 && c.NetNumber == 0 &&
            c.NodeName.Length == 0 && c.NetworkName.Length == 0 && c.NodeRefd == null && c.NetRefd == null && !c.CANopenManager);

    private static void Management(XElement m, DeviceInfo info, DeviceCommissioning? c)
    {
        var g = Child(m, "CANopenFDGeneralProperties");
        g.SetAttributeValue("granularity", info.Granularity);
        Optional(g, "nrOfRxPDO", info.NrOfRxPdo);
        Optional(g, "nrOfTxPDO", info.NrOfTxPdo);
        Optional(g, "networkVariableChannelNumber", info.DynamicChannelsSupported);
        Optional(g, "maxParallelSessionsUSDO", info.Fd!.MaxParallelSessionsUsdo);
        Optional(g, "startUpSlave", info.SimpleBootUpSlave);
        Optional(g, "groupMessaging", info.GroupMessaging);
        Optional(g, "layerSettingServiceSlave", info.LssSupported);
        if (info.Fd.MasterCapable || info.SimpleBootUpMaster || info.FlyingMaster || info.ConfigurationManager || info.LayerSettingServiceMaster
            || m.Element(Ns + "CANopenFDMasterFeatures") != null)
        {
            var master = Child(m, "CANopenFDMasterFeatures");
            Optional(master, "masterCapable", info.Fd.MasterCapable);
            Optional(master, "masterStartUpCapable", info.SimpleBootUpMaster);
            Optional(master, "flyingMaster", info.FlyingMaster);
            Optional(master, "configurationManager", info.ConfigurationManager);
            Optional(master, "layerSettingServiceMaster", info.LayerSettingServiceMaster);
        }
        if (OmitsCommissioning(c))
        {
            m.Element(Ns + "deviceCommissioning")?.Remove();
            return;
        }
        if (c.FdBitrateIndex == null || c.NetNumber > byte.MaxValue)
            throw new XddWriteException("FD commissioning requires actualBitrates and a byte-sized networkID.");
        var node = Child(m, "deviceCommissioning");
        node.SetAttributeValue("nodeID", c.NodeId);
        node.SetAttributeValue("nodeName", c.NodeName);
        node.SetAttributeValue("nodeRefd", c.NodeRefd);
        node.SetAttributeValue("actualBitrates", c.FdBitrateIndex);
        node.SetAttributeValue("networkID", c.NetNumber);
        node.SetAttributeValue("networkName", c.NetworkName);
        node.SetAttributeValue("networkRefd", c.NetRefd);
        node.SetAttributeValue("master", c.CANopenManager);

        static void Optional<T>(XElement e, string name, T value) where T : struct
        {
            if (!value.Equals(default(T)) || e.Attribute(name) != null)
                e.SetAttributeValue(name, value);
        }
    }

    private static string Code(uint value, string format = "X2")
    {
        var hex = value.ToString(format, CultureInfo.InvariantCulture);
        return hex.Length % 2 == 0 ? hex : "0" + hex;
    }

    internal static XElement Child(XElement parent, string name)
    {
        if (parent.Element(Ns + name) is { } existing)
            return existing;
        var child = new XElement(Ns + name);
        // Insert an optional field at its schema position when editing a previously sparse profile.
        var order = parent.Name.LocalName switch
        {
            "ProfileBody" => new[] { "ApplicationLayers", "TransportLayers", "NetworkManagement" },
            "ApplicationLayers" => new[] { "CANopenFDObjectList", "dummyUsage", "networkVariableChannels" },
            "DeviceIdentity" => IdentityOrder,
            "NetworkManagement" => new[] { "CANopenFDGeneralProperties", "CANopenFDMasterFeatures", "deviceCommissioning" },
            _ => Array.Empty<string>()
        };
        var next = parent.Elements().FirstOrDefault(e => e.Name.Namespace == Ns &&
            Array.IndexOf(order, e.Name.LocalName) > Array.IndexOf(order, name));
        if (next != null)
            next.AddBeforeSelf(child);
        else
            parent.Add(child);
        return child;
    }

    private static bool Significant(XNode node) => node is not XText text || !string.IsNullOrWhiteSpace(text.Value);

    private static void OptionalIdentity(XElement identity, string name, string? text)
    {
        if (text != null)
            SetLabelText(Child(identity, name), text);
        else if (identity.Element(Ns + name) is { } removed)
        {
            if (removed.Attributes().Any(a => !a.IsNamespaceDeclaration && a.Name != "readOnly") ||
                removed.Nodes().Any(n => n is not XText))
                throw new XddWriteException("Removing " + name + " would discard additional content.");
            removed.Remove();
        }
    }

    private static void IdentityNumber(XElement identity, string name, uint number, bool required = false)
    {
        if (required || number != 0 || identity.Element(Ns + name) != null)
            SetLabelText(Child(identity, name), "0x" + Code(number, "X8"));
    }

    private static void Label(XElement parent, string text, CanOpenFdProfile fd)
    {
        var label = Child(parent, "label");
        if (label.Attribute("lang") == null)
            label.SetAttributeValue("lang", fd.DefaultLabelLanguage);
        SetLabelText(label, text);
    }

    internal static void SetLabelText(XElement label, string text)
    {
        if (label.Value == text)
            return;
        if (label.HasElements)
            throw new XddWriteException("Cannot replace mixed label content or mixed identity text.");
        // Match XmlTextUpdater: retain the first text slot and its CDATA
        // representation, leaving all intervening annotations in place.
        var parts = label.Nodes().OfType<XText>().ToList();
        if (parts.Count == 0)
            label.Add(new XText(text));
        else
        {
            parts[0].Value = text;
            parts.Skip(1).Remove();
        }
    }

    private static XDocument Create()
    {
        var root = new XElement(Ns + "ISO15745ProfileContainer", new XAttribute("xmlns", Ns.NamespaceName), new XAttribute(XNamespace.Xmlns + "xsi", XddNames.Xsi));
        foreach (var kind in new[] { "Device", "CommunicationNetwork" })
        {
            var body = new XElement(Ns + "ProfileBody", new XAttribute(XddNames.Xsi + "type", "ProfileBody_" + kind + "_CANopenFD"));
            var profile = XddProfileBuilder.BuildProfile(kind, body);
            foreach (var e in profile.DescendantsAndSelf())
                e.Name = Ns + e.Name.LocalName;
            profile.Descendants(Ns + "ProfileTechnology").Single().Value = "CANopen FD";
            root.Add(profile);
        }
        return new XDocument(root);
    }
}
