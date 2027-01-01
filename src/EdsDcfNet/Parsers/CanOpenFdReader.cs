namespace EdsDcfNet.Parsers;

using System.Globalization;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;

/// <summary>CiA 1311-1. Only qualified FD elements participate in the device model.</summary>
internal static class CanOpenFdReader
{
    internal static readonly XNamespace Ns = XddParsingPrimitives.FdNamespace;
    internal const string Device = "ProfileBody_Device_CANopenFD";
    internal const string Network = "ProfileBody_CommunicationNetwork_CANopenFD";

    internal static XElement Body(XDocument doc, string name)
    {
        var bodies = doc.Root!.Elements(Ns + "ISO15745Profile").Elements(Ns + "ProfileBody")
            .Where(body => IsType(body, name)).Take(2).ToList();
        if (bodies.Count != 1)
            throw new EdsParseException("CANopen FD document is not supported without exactly one " + name + ".");
        return bodies[0];
    }

    internal static bool IsType(XElement body, string name)
    {
        var type = ((string?)body.Attribute(XddNames.Xsi + "type"))?.Trim() ?? "";
        var i = type.IndexOf(':');
        var ns = i > 0 ? body.GetNamespaceOfPrefix(type[..i]) : body.GetDefaultNamespace();
        return i != 0 && ns == Ns && type[(i + 1)..] == name;
    }

    internal static (ElectronicDataSheet, XElement) Parse(XDocument doc, bool configured)
    {
        if (doc.Root!.Name != Ns + "ISO15745ProfileContainer")
            throw Error(doc.Root, "expected ISO15745ProfileContainer");
        var device = Body(doc, Device);
        var network = Body(doc, Network);
        var legacy = CanOpenFdLegacy.HasLegacyNetwork(network);
        if (legacy)
            CanOpenFdLegacy.NormalizeNetwork(network);
        foreach (var body in new[] { device, network })
            if ((string?)body.Attribute("formatVersion") is not (null or "1.0"))
                throw Error(body, "unsupported formatVersion");

        if (StrictParsingScope.IsEnabled)
            Validation.CanOpenFdStructure.Check(doc);
        var identity = Required(device, "DeviceIdentity");
        CheckSingletons(identity, "vendorID", "vendorInfo", "productCode", "revisionNumber",
            "deviceName", "deviceType", "versionInfo", "buildDate");
        CheckSingletons(network, "TransportLayers", "NetworkManagement");
        var fd = new CanOpenFdProfile
        {
            Source = doc,
            DeviceClass = (string?)device.Attribute("deviceClass"),
            SupportedLanguages = (string?)device.Attribute("supportedLanguages"),
            DeviceType = (string?)identity.Element(Ns + "deviceType"),
            VersionInfo = (string?)identity.Element(Ns + "versionInfo"),
            BuildDate = (string?)identity.Element(Ns + "buildDate"),
            Capabilities = device.Elements(Ns + "DeviceFunction").Elements(Ns + "capabilities")
                .Elements(Ns + "label").Select(x => x.Value).ToArray()
        };
        if (fd.InvalidMetadata() is { } field)
            throw Error(device, "invalid " + field);
        var deviceName = identity.Element(Ns + "deviceName");
        if (deviceName?.Element(Ns + "label") is { } label)
            CanOpenFdLegacy.Warn(deviceName, "label", deviceName.Value, label.Value, "Using the first device name label.");
        var info = new DeviceInfo
        {
            Fd = fd,
            VendorNumber = IdentityNumber(identity, "vendorID"),
            ProductNumber = IdentityNumber(identity, "productCode"),
            RevisionNumber = IdentityNumber(identity, "revisionNumber"),
            ProductName = (string?)deviceName?.Element(Ns + "label") ?? (string?)deviceName ?? "",
            VendorName = (string?)identity.Element(Ns + "vendorInfo")?.Element(Ns + "label") ?? ""
        };
        if (StrictParsingScope.IsEnabled)
            foreach (var body in new[] { device, network })
                if (!CanOpenFdWriter.IsValidFileName((string?)body.Attribute("fileName"), info, configured))
                    throw Error(body, "invalid CANopen FD fileName for the selected format or vendor");

        var model = new ElectronicDataSheet { DeviceInfo = info, FileInfo = XddDeviceProfileParser.ParseFileInfo(device) };
        model.FileInfo.RetainInvalidFdNetworkName =
            !CanOpenFdWriter.IsValidFileName((string?)network.Attribute("fileName"), info, configured);
        var layers = Required(network, "ApplicationLayers");
        CheckSingletons(layers, "networkVariableChannels", "dummyUsage");
        if (identity.Element(Ns + "vendorInfo")?.Elements(Ns + "label").Any(e => e.Attribute("lang") == null) == true)
            throw Error(identity, "vendorInfo label requires lang");
        var dictionary = model.ObjectDictionary;
        foreach (var element in Required(layers, "CANopenFDObjectList").Elements(Ns + "CANopenFDDataObject"))
        {
            var index = (ushort)Hex(element, "index", 4);
            if (dictionary.Objects.ContainsKey(index))
                throw Error(element, "duplicate index");

            var obj = ReadObject(element, index, configured, legacy);
            dictionary.Objects.Add(index, obj);
            var category = index switch
            {
                0x1000 or 0x1001 or 0x1017 or 0x1018 or 0x1030 or 0x1032 => dictionary.MandatoryObjects,
                >= 0x2000 and <= 0x5FFF => dictionary.ManufacturerObjects,
                _ => dictionary.OptionalObjects
            };
            category.Add(index);
        }
        if (dictionary.Objects.Count == 0)
            throw Error(layers, "empty CANopenFDObjectList");

        foreach (var d in layers.Elements(Ns + "dummyUsage").Elements(Ns + "dummy"))
        {
            var token = Attr(d, "entry");
            if (legacy && token is ("Dummy0001=0" or "Dummy0001=1"))
                CanOpenFdLegacy.Warn(d, "entry", token, token, "Retained reserved dummy type 0001 for inspection.");
            else if (token.Length != 11 || !token.StartsWith("Dummy000", StringComparison.Ordinal)
                || token[8] is < '2' or > '7' || token[9] != '=' || token[10] is not ('0' or '1'))
                throw Error(d, "invalid dummy entry");
            var key = (ushort)(token[8] - '0');
            if (dictionary.DummyUsage.ContainsKey(key))
                throw Error(d, "duplicate " + token[..9]);
            dictionary.DummyUsage.Add(key, token[10] == '1');
        }
        foreach (var c in layers.Elements(Ns + "networkVariableChannels").Elements(Ns + "networkVariableChannel"))
        {
            fd.Channels.Add(new((ushort)Hex(c, "dataType", 4), (ushort)Hex(c, "startIndex", 4),
                (ushort)Hex(c, "endIndex", 4), Number(c, "maxNumber", uint.MaxValue), Hex(c, "addressOffset", 8),
                c.Attribute("byteAlignment") == null ? null : (byte)Number(c, "byteAlignment", 255), Access(c)));
        }

        var transport = network.Element(Ns + "TransportLayers");
        CheckSingletons(transport, "PhysicalLayer");
        var physical = transport?.Element(Ns + "PhysicalLayer");
        CheckSingletons(physical, "Bitrates");
        var rates = physical?.Element(Ns + "Bitrates");
        if (rates != null)
        {
            foreach (var rate in rates.Elements(Ns + "supportedBitrates"))
            {
                var code = Hex(rate, "bitratesIndex", 2).ToString("X2", CultureInfo.InvariantCulture);
                fd.Bitrates.Add(new(code, (byte)Number(rate, "baseClock", 255), (string?)rate.Attribute("bitratesIndexInfo")));
            }
        }

        var management = network.Element(Ns + "NetworkManagement");
        CheckSingletons(management, "CANopenFDGeneralProperties", "CANopenFDMasterFeatures", "deviceCommissioning");
        if (management?.Element(Ns + "CANopenFDGeneralProperties") is { } general)
        {
            info.Granularity = (byte)Number(general, "granularity", 255);
            info.NrOfRxPdo = (ushort)Number(general, "nrOfRxPDO", 65535, true);
            info.NrOfTxPdo = (ushort)Number(general, "nrOfTxPDO", 65535, true);
            info.DynamicChannelsSupported = (byte)Number(general, "networkVariableChannelNumber", 255, true);
            fd.MaxParallelSessionsUsdo = (ushort)Number(general, "maxParallelSessionsUSDO", 65535, true);
            info.SimpleBootUpSlave = Flag(general, "startUpSlave");
            info.GroupMessaging = Flag(general, "groupMessaging");
            info.LssSupported = Flag(general, "layerSettingServiceSlave");
        }
        if (management?.Element(Ns + "CANopenFDMasterFeatures") is { } master)
        {
            fd.MasterCapable = Flag(master, "masterCapable");
            info.SimpleBootUpMaster = Flag(master, "masterStartUpCapable");
            info.FlyingMaster = Flag(master, "flyingMaster");
            info.ConfigurationManager = Flag(master, "configurationManager");
            info.LayerSettingServiceMaster = Flag(master, "layerSettingServiceMaster");
        }
        if (!configured && management?.Element(Ns + "deviceCommissioning") != null)
            throw Error(management, "deviceCommissioning requires XDC");
        return (model, network);
    }

    internal static DeviceCommissioning Commissioning(XElement network)
    {
        var c = network.Element(Ns + "NetworkManagement")?.Element(Ns + "deviceCommissioning");
        if (c == null)
            return new();
        return new()
        {
            NodeId = (byte)Number(c, "nodeID", 255),
            NodeName = (string?)c.Attribute("nodeName") ?? "",
            NodeRefd = (string?)c.Attribute("nodeRefd"),
            NetNumber = Number(c, "networkID", 255),
            NetworkName = (string?)c.Attribute("networkName") ?? "",
            NetRefd = (string?)c.Attribute("networkRefd"),
            CANopenManager = Flag(c, "master"),
            FdBitrateIndex = c.Attribute("actualBitrates") == null ? null : (byte)Number(c, "actualBitrates", 255)
        };
    }

    private static CanOpenObject ReadObject(XElement e, ushort index, bool configured, bool legacy)
    {
        var dataType = (ushort)Hex(e, "dataType", 4);
        var obj = new CanOpenObject
        {
            Index = index, ParameterName = Attr(e, "name"), ObjectType = (byte)Number(e, "objectType", 255),
            DataType = dataType
        };
        foreach (var item in e.Elements(Ns + "CANopenFDDataElement"))
        {
            var sub = (byte)Hex(item, "subIndex", 2);
            var type = (ushort)Hex(item, "dataType", 4);
            var access = Access(item);
            if (!configured && (item.Attribute("actualValue") ?? item.Attribute("denotation") ?? item.Attribute("paramRefd")) != null)
                throw Error(item, "configuration attributes require XDC");

            var value = new CanOpenSubObject
            {
                SubIndex = sub, ParameterName = Attr(item, "name"), DataType = type, FdAccess = access,
                DefaultValue = Value(item, "defaultValue", type), ParameterValue = Value(item, "actualValue", type),
                LowLimit = Value(item, "lowLimit", type), HighLimit = Value(item, "highLimit", type),
                Denotation = (string?)item.Attribute("denotation"), ParamRefd = (string?)item.Attribute("paramRefd"),
                ObjFlags = item.Attribute("objFlags") == null ? 0 : Hex(item, "objFlags", 8),
                PdoMappingMode = access.Pdo switch
                {
                    ProcessDataAccess.Transmit => PdoMappingMode.Tpdo,
                    ProcessDataAccess.Receive => PdoMappingMode.Rpdo,
                    ProcessDataAccess.Both => PdoMappingMode.Optional,
                    _ => PdoMappingMode.No
                }
            };
            if (obj.SubObjects.ContainsKey(sub))
                throw Error(item, "duplicate subIndex");
            obj.SubObjects.Add(sub, value);
        }
        // Some descriptions include all 256 addresses. The XSD write limit is 255.
        if (obj.SubObjects.Count == 0)
            throw Error(e, "expected at least one data element");
        if (legacy)
            CanOpenFdLegacy.RecoverComposite(e, obj);
        if (obj.ObjectType is CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType)
        {
            if (obj.SubObjects.Keys.Any(key => key is not (0 or 0xFF))
                || !obj.SubObjects.TryGetValue(0, out var scalar) || dataType != scalar.DataType)
                throw Error(e, "scalar requires subIndex 00 with matching dataType");
            obj.SubObjects.Remove(0);
            obj.FdAccess = scalar.FdAccess;
            obj.PdoMappingMode = scalar.PdoMappingMode;
            obj.ParameterValue = scalar.ParameterValue;
            obj.DefaultValue = scalar.DefaultValue;
            obj.LowLimit = scalar.LowLimit;
            obj.HighLimit = scalar.HighLimit;
            obj.ObjFlags = scalar.ObjFlags;
            obj.Denotation = scalar.Denotation;
            obj.ParamRefd = scalar.ParamRefd;
        }
        else
            obj.SubNumber = obj.DescribedSubIndexCount();
        return obj;
    }

    private static CanOpenFdAccess Access(XElement e)
    {
        var usdo = (string?)e.Attribute("accessUSDO") switch
        {
            "ro" => UsdoAccess.ReadOnly, "wo" => UsdoAccess.WriteOnly, "rw" => UsdoAccess.ReadWrite,
            "no" => UsdoAccess.None, null => (UsdoAccess?)null, _ => throw Error(e, "invalid accessUSDO")
        };
        var pdo = (string?)e.Attribute("accessPDO") switch
        {
            "t" => ProcessDataAccess.Transmit, "r" => ProcessDataAccess.Receive, "tr" => ProcessDataAccess.Both,
            "no" => ProcessDataAccess.None, null => (ProcessDataAccess?)null, _ => throw Error(e, "invalid accessPDO")
        };
        var srdo = (string?)e.Attribute("accessSRDO") switch
        {
            "tx" => ProcessDataAccess.Transmit, "rx" => ProcessDataAccess.Receive, "trx" => ProcessDataAccess.Both,
            "no" => ProcessDataAccess.None, null => (ProcessDataAccess?)null, _ => throw Error(e, "invalid accessSRDO")
        };
        return new(usdo, pdo, srdo, e.Attribute("modification") == null ? null : Flag(e, "modification"),
            (string?)e.Attribute("unit"), (string?)e.Attribute("name"));
    }

    private static string? Value(XElement element, string name, ushort type)
    {
        var value = (string?)element.Attribute(name);
        if (name == "defaultValue" && type == CanOpenDataType.Unsigned32 && value != null && FdValue.NodeIdOffset(value).HasValue)
        {
            CanOpenFdLegacy.Warn(element, name, value, value, "Preserved a node-relative default.");
            return value;
        }
        if (value is { Length: > 0 } && !(FdValue.IsNumeric(type) && string.IsNullOrWhiteSpace(value)))
        {
            try
            {
                if (StrictParsingScope.IsEnabled)
                    FdValue.ParseChecked(value, type);
                else
                    FdValue.Parse(value, type);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                throw Error(element, "invalid " + name);
            }
        }
        return value;
    }

    private static uint IdentityNumber(XElement e, string name)
    {
        if (e.Element(Ns + name) is not { } entry)
            return 0;
        var text = entry.Value.Trim();
        var hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return uint.TryParse(hex ? text[2..] : text, hex ? NumberStyles.HexNumber : NumberStyles.Integer,
            CultureInfo.InvariantCulture, out var n) ? n : throw Error(entry, "invalid identity value");
    }

    // Never use the first declaration as a template when the model can represent only one.
    private static void CheckSingletons(XElement? parent, params string[] names)
    {
        if (parent == null)
            return;
        foreach (var name in names)
            if (parent.Elements(Ns + name).Skip(1).Any())
                throw Error(parent, "duplicate " + name);
    }

    internal static XElement Required(XElement e, string name)
    {
        var children = e.Elements(Ns + name).Take(2).ToList();
        return children.Count == 1 ? children[0] : throw Error(e, "expected exactly one " + name);
    }

    internal static string Attr(XElement e, string name)
        => (string?)e.Attribute(name) ?? throw Error(e, "missing " + name);

    internal static uint Hex(XElement e, string name, int digits)
    {
        var s = Attr(e, name).Trim();
        if (s.Length > digits || !uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            throw Error(e, "invalid " + name);
        if (s.Length % 2 != 0)
        {
            if (name != "objFlags")
                throw Error(e, "invalid " + name);
            CanOpenFdLegacy.Warn(e, name, s, "0" + s, code: Diagnostics.ParseDiagnosticCodes.XddObjFlagsOddHexLength);
        }
        return value;
    }

    internal static uint Number(XElement e, string name, uint max, bool optional = false)
        => optional && e.Attribute(name) == null ? 0 :
            uint.TryParse(Attr(e, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n <= max
                ? n : throw Error(e, "invalid " + name);

    internal static bool Flag(XElement e, string name) => ((string?)e.Attribute(name))?.Trim() switch
    {
        "true" or "1" => true, "false" or "0" or null => false, _ => throw Error(e, "invalid " + name)
    };

    internal static EdsParseException Error(XElement e, string problem)
        => new("CANopen FD " + Location(e) + ": " + problem);

    internal static string Location(XElement e)
        => string.Join("/", e.AncestorsAndSelf().Reverse().Select(a => a.Name.LocalName +
            ((a.Attribute("index") ?? a.Attribute("subIndex")) is { } key ? "[" + key.Value + "]" : "")));
}
