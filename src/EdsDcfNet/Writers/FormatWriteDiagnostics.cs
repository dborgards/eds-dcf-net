namespace EdsDcfNet.Writers;

using System.Globalization;
using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

/// <summary>Inspect the source directly so checking a conversion needs no write or re-read.</summary>
internal static class FormatWriteDiagnostics
{
    internal static IReadOnlyList<WriteDiagnostic> ForXml(ICanOpenFileModel model, ApplicationProcess? process)
    {
        var resolver = XddUniqueIdResolver.Create(process);
        var result = new List<WriteDiagnostic>();
        void Omit(string path) => result.Add(new(WriteDiagnosticKind.Omitted, path,
            "The XML writer has no mapping for this INI data."));

        // The INI module definitions and CiA 311 module management use different models.
        for (var i = 0; i < model.SupportedModules.Count; i++)
            Omit(FormattableString.Invariant($"SupportedModules[{i}]"));
        for (var i = 0; i < model.Tools.Count; i++)
            Omit(FormattableString.Invariant($"Tools[{i}]"));
        foreach (var name in model.AdditionalSections.Keys)
            Omit("AdditionalSections[" + name + "]");
        foreach (var section in model.SectionRemainingEntries)
            Entries("SectionRemainingEntries[" + section.Key + "]", section.Value);

        void Entries(string path, OrderedStringDictionary entries)
        {
            foreach (var key in entries.Keys)
                Omit(path + "[" + key + "]");
        }

        Entries("DeviceInfo.RemainingEntries", model.DeviceInfo.RemainingEntries);
        Entries("FileInfo.RemainingEntries", model.FileInfo.RemainingEntries);
        if (model.Comments != null)
            Entries("Comments.RemainingEntries", model.Comments.RemainingEntries);
        if (model.DynamicChannels != null)
        {
            Entries("DynamicChannels.RemainingEntries", model.DynamicChannels.RemainingEntries);
            var segments = model.DynamicChannels.Segments;
            for (var i = 0; i < segments.Count; i++)
            {
                var path = FormattableString.Invariant($"DynamicChannels.Segments[{i}]");
                var segment = segments[i];
                if (segment.PPOffsetAddressDifference.HasValue)
                    Omit(path + ".PPOffsetAddressDifference");
                if (segment.Dir is AccessType.Constant or AccessType.ReadWrite or AccessType.ReadWriteInput)
                    result.Add(new(WriteDiagnosticKind.Reduced, path + ".Dir",
                        "XML uses " + XddFormatHelper.DynamicChannelAccessTypeToString(segment.Dir) + "."));
            }
        }

        if (model.FileInfo.Description.Length > 0) Omit("FileInfo.Description");
        if (model.FileInfo.FileRevision != 0) Omit("FileInfo.FileRevision");
        if (model.DeviceInfo.CompactPdo != 0) Omit("DeviceInfo.CompactPdo");
        if (model.DeviceInfo.CANopenSafetySupported) Omit("DeviceInfo.CANopenSafetySupported");
        if (model is DeviceConfigurationFile dcf)
        {
            if (dcf.ConnectedModules.Count > 0) Omit("ConnectedModules");
            if (!string.IsNullOrEmpty(dcf.FileInfo.LastEds)) Omit("FileInfo.LastEds");
            var dc = dcf.DeviceCommissioning;
            Entries("DeviceCommissioning.RemainingEntries", dc.RemainingEntries);
            if (dc.IsNodeIdAssumed && CanOpenNodeId.IsInRange(dc.NodeId))
                result.Add(new(WriteDiagnosticKind.Reduced, "DeviceCommissioning.NodeId",
                    FormattableString.Invariant($"The source states no node-ID. XDC requires one and states {dc.NodeId}.")));
            if (dc.IsBaudrateAssumed && dc.Baudrate != 0)
                result.Add(new(WriteDiagnosticKind.Reduced, "DeviceCommissioning.Baudrate",
                    FormattableString.Invariant($"The source states no baudrate. The XDC states {dc.Baudrate} kbit/s.")));
            if (dc.LssSerialNumber.HasValue) Omit("DeviceCommissioning.LssSerialNumber");
            if (!string.IsNullOrEmpty(dc.NodeRefd)) Omit("DeviceCommissioning.NodeRefd");
            if (!string.IsNullOrEmpty(dc.NetRefd)) Omit("DeviceCommissioning.NetRefd");
        }

        foreach (var pair in model.ObjectDictionary.Objects)
        {
            var obj = pair.Value;
            var path = ObjectPath(pair.Key);
            if (obj.ObjectLinks.Count > 0) Omit(path + ".ObjectLinks");
            if (!string.IsNullOrEmpty(obj.UploadFile)) Omit(path + ".UploadFile");
            if (!string.IsNullOrEmpty(obj.DownloadFile)) Omit(path + ".DownloadFile");
            CheckMember(path, obj.AccessType, obj.UniqueIdRef, obj.SrdoMappingSpecified,
                obj.InvertedSrad, obj.ParamRefd, obj.RemainingEntries);
            foreach (var member in obj.SubObjects)
            {
                var sub = member.Value;
                CheckMember(SubPath(path, member.Key), sub.AccessType, sub.UniqueIdRef, sub.SrdoMappingSpecified,
                    sub.InvertedSrad, sub.ParamRefd, sub.RemainingEntries);
            }
        }

        void CheckMember(string path, AccessType access, string? uniqueId, bool srdo, string? inverted, string? reference,
            OrderedStringDictionary entries)
        {
            if (access is AccessType.ReadWriteInput or AccessType.ReadWriteOutput &&
                !XddWriter.ReferenceSuppliesAccess(resolver.TryProject(uniqueId), access))
                result.Add(new(WriteDiagnosticKind.Reduced, path + ".AccessType", "The XML object uses rw."));
            if (srdo) Omit(path + ".SrdoMapping");
            if (!string.IsNullOrEmpty(inverted)) Omit(path + ".InvertedSrad");
            if (!string.IsNullOrEmpty(reference)) Omit(path + ".ParamRefd");
            Entries(path + ".RemainingEntries", entries);
        }

        return result.AsReadOnly();
    }

    private static string ObjectPath(ushort index) => FormattableString.Invariant($"ObjectDictionary.Objects[0x{index:X4}]");
    private static string SubPath(string path, byte index) => FormattableString.Invariant($"{path}.SubObjects[0x{index:X2}]");

    internal static IReadOnlyList<WriteDiagnostic> ForIni(ICanOpenFileModel model,
        ApplicationProcess? process, XddPreservedContent? preserved)
    {
        var result = new List<WriteDiagnostic>();
        void Omit(string path) => result.Add(new(WriteDiagnosticKind.Omitted, path,
            "The INI writer has no mapping for this XML data."));

        var info = model.DeviceInfo;
        if (process != null) Omit("ApplicationProcess");
        if (XddProfileBuilder.FileVersionAttribute(model.FileInfo) != model.FileInfo.FileVersion.ToString(CultureInfo.InvariantCulture))
            result.Add(new(WriteDiagnosticKind.Reduced, "FileInfo.FileVersionText", "INI writes the numeric FileVersion."));
        if (info.SupportedBaudRates.BaudRate100) Omit("DeviceInfo.SupportedBaudRates.BaudRate100");
        if (info.SupportedBaudRates.AutoBaudRate) Omit("DeviceInfo.SupportedBaudRates.AutoBaudRate");
        if (XddFormatHelper.GetDefaultBaudRateString(info.SupportedBaudRates) !=
            XddFormatHelper.PreferredBaudRateString(info.SupportedBaudRates))
            Omit("DeviceInfo.SupportedBaudRates/@defaultValue");
        if (info.SelfStartingDevice) Omit("DeviceInfo.SelfStartingDevice");
        if (info.SdoRequestingDevice) Omit("DeviceInfo.SdoRequestingDevice");
        if (info.FlyingMaster) Omit("DeviceInfo.FlyingMaster");
        if (info.SdoManager) Omit("DeviceInfo.SdoManager");
        if (info.ConfigurationManager) Omit("DeviceInfo.ConfigurationManager");
        if (info.LayerSettingServiceMaster) Omit("DeviceInfo.LayerSettingServiceMaster");

        if (model is DeviceConfigurationFile dcf)
        {
            var dc = dcf.DeviceCommissioning;
            // The XML reader also retains lexical forms of ordinary numeric
            // values. Only report an active value the DCF scalar cannot carry.
            if (dc.Baudrate == 0 && !string.IsNullOrWhiteSpace(dc.ActualBaudRateLexical)
                && dc.Baudrate == dc.ActualBaudRateLexicalBaseline)
                Omit("DeviceCommissioning/@actualBaudRate");
            if (dc.NetworkNumberLexical != null && dc.NetNumber == dc.NetworkNumberLexicalBaseline &&
                !uint.TryParse(dc.NetworkNumberLexical, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                Omit("DeviceCommissioning/@networkNumber");
        }

        if (model.DynamicChannels != null)
        {
            var segments = model.DynamicChannels.Segments;
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                var path = FormattableString.Invariant($"DynamicChannels.Segments[{i}]");
                if (segment.BitAlignment.HasValue) Omit(path + ".BitAlignment");
                if (segment.MaxNumber.HasValue && segment.MaxNumber != XddProfileBuilder.DeriveMaxNumber(segment.Range))
                    Omit(path + ".MaxNumber");
                if (!string.IsNullOrWhiteSpace(segment.AddressOffsetLexical) &&
                    segment.PPOffset == segment.AddressOffsetLexicalBaseline &&
                    !uint.TryParse(segment.AddressOffsetLexical, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                    Omit(path + "/@addressOffset");
            }
        }

        // Match the scalar mirrors populated by XddDeviceProfileParser. Only one
        // numeric firmware version and the first order number can be carried over.
        var singleFirmware = info.Versions.Count(v => v.Type == DeviceVersionType.Firmware) == 1;
        for (var i = 0; i < info.Versions.Count; i++)
        {
            var version = info.Versions[i];
            var path = FormattableString.Invariant($"DeviceInfo.Versions[{i}]");
            if (!singleFirmware || version.Type != DeviceVersionType.Firmware ||
                !uint.TryParse(version.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
                number != info.RevisionNumber)
                Omit(path);
            else if (!version.ReadOnly || version.Value != number.ToString(CultureInfo.InvariantCulture))
                result.Add(new(WriteDiagnosticKind.Reduced, path, "INI keeps only the numeric RevisionNumber."));
        }
        for (var i = 0; i < info.OrderNumbers.Count; i++)
        {
            var order = info.OrderNumbers[i];
            var path = FormattableString.Invariant($"DeviceInfo.OrderNumbers[{i}]");
            if (i != 0 || order.Value.Trim() != info.OrderCode)
                Omit(path);
            else if (!order.ReadOnly || order.Value != info.OrderCode)
                result.Add(new(WriteDiagnosticKind.Reduced, path, "INI keeps only the OrderCode."));
        }

        if (preserved != null)
        {
            var network = XddPreservedContentWriter.NetworkFileInfo(preserved, model.FileInfo);
            foreach (var name in XddPreservedContent.FileAttributeNames)
                if (XddPreservedContent.FileInfoField(network, name) != XddPreservedContent.FileInfoField(model.FileInfo, name))
                    Omit("NetworkProfileBody/@" + name);
            foreach (var group in preserved.Elements)
                foreach (var element in group.Value)
                    if (!IsGeneratedDefault(group.Key, element))
                        Omit(group.Key + "/" + element.Name.LocalName);
            foreach (var group in preserved.Attributes)
                Attributes(group.Key, group.Value);
            if (preserved.RootComments.Count > 0) Omit("RootComments");
            foreach (var key in preserved.NonElementNodes.Keys)
                Omit(key + "/comments-or-processing-instructions");
        }

        foreach (var pair in model.ObjectDictionary.Objects)
        {
            var obj = pair.Value;
            var path = ObjectPath(pair.Key);
            Member(path, obj.UniqueIdRef, obj.PdoMappingMode, obj.XddPreservedAttributes);
            if (obj.ObjFlagsLexical != null && obj.ObjFlags == obj.ObjFlagsLexicalBaseline)
                Omit(path + "/@objFlags");
            foreach (var member in obj.SubObjects)
            {
                var sub = member.Value;
                var subPath = SubPath(path, member.Key);
                Member(subPath, sub.UniqueIdRef, sub.PdoMappingMode, sub.XddPreservedAttributes);
                if (sub.ObjFlagsLexical != null && sub.ObjFlags == sub.ObjFlagsLexicalBaseline)
                    Omit(subPath + "/@objFlags");
            }
        }

        void Member(string path, string? reference, PdoMappingMode mode, List<XAttribute>? attributes)
        {
            if (!string.IsNullOrEmpty(reference)) Omit(path + ".UniqueIdRef");
            if (mode is not (PdoMappingMode.No or PdoMappingMode.Optional))
                result.Add(new(WriteDiagnosticKind.Reduced, path + ".PdoMappingMode",
                    "INI can express only a Boolean PDO mapping flag."));
            if (attributes != null) Attributes(path, attributes);
        }

        void Attributes(string path, List<XAttribute> attributes)
        {
            foreach (var attribute in attributes)
                if (!attribute.IsNamespaceDeclaration)
                    Omit(path + "/@" + attribute.Name.ToString());
        }

        return result.AsReadOnly();
    }

    private static bool IsGeneratedDefault(string group, XElement element)
    {
        if (element.Name.LocalName == "DeviceManager")
            return !element.HasElements && !element.HasAttributes && element.Value.Length == 0;
        if (element.Name.LocalName != "ProfileHeader")
            return false;
        var id = group == XddPreservedContent.DeviceProfile ? "Device" : "CommunicationNetwork";
        var header = XddProfileBuilder.BuildProfile(id, new XElement("body")).Elements().First();
        var normalized = new XElement(element);
        normalized.DescendantNodes().OfType<XText>().Where(t => string.IsNullOrWhiteSpace(t.Value)).Remove();
        normalized.DescendantsAndSelf().Attributes().Where(a => a.IsNamespaceDeclaration).Remove();
        return XNode.DeepEquals(normalized, header);
    }
}
