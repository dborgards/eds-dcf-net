namespace EdsDcfNet.Writers;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Normalizes only the private model and template read for this export.</summary>
internal static class CanOpenFdExportWriter
{
    internal static CanOpenFdExport Export<T>(CanOpenReadResult<T> input, string fileName,
        Func<T, string> write, Func<string, WriteException> failure) where T : ICanOpenFileModel
    {
#if NETSTANDARD2_0
        if (fileName == null)
            throw new ArgumentNullException(nameof(fileName));
#else
        ArgumentNullException.ThrowIfNull(fileName);
#endif
        var model = input.Model;
        if (model.DeviceInfo.Fd?.Source is not { } doc)
            throw failure("Canonical FD export requires CANopen FD XML.");

        var losses = new List<WriteDiagnostic>();
        var device = Body(doc, Device);
        var network = Body(doc, Network);
        model.FileInfo.FileName = fileName;
        device.SetAttributeValue("fileName", fileName);
        network.SetAttributeValue("fileName", fileName);

        var identity = device.Element(Ns + "DeviceIdentity")!;
        var name = identity.Element(Ns + "deviceName");
        if (name?.HasElements == true)
        {
            if (name.Element(Ns + "label") == null ||
                name.Elements().Any(e => (e.Name != Ns + "label" && e.Name != Ns + "description") || e.HasElements)
                || name.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                throw failure("Cannot flatten mixed deviceName content.");
            losses.Add(new(WriteDiagnosticKind.Reduced, "DeviceIdentity/deviceName",
                "Only the first label text is representable. Language metadata, descriptions and other labels are omitted."));
        }

        // Sort known fields within their existing slots, preserving foreign
        // children and comments between the fields.
        var order = CanOpenFdWriter.IdentityOrder;
        var slots = identity.Elements().Where(e => e.Name.Namespace == Ns && order.Contains(e.Name.LocalName)).ToList();
        var sorted = slots.OrderBy(e => Array.IndexOf(order, e.Name.LocalName)).ToList();
        for (var i = 0; i < slots.Count; i++)
            if (slots[i] != sorted[i])
                slots[i].ReplaceWith(new XElement(sorted[i]));

        var commissioning = network.Element(Ns + "NetworkManagement")?.Element(Ns + "deviceCommissioning");
        foreach (var attribute in new[] { "clockValActual", "bitratesIndexActualInfo" })
        {
            if (commissioning?.Attribute(attribute) is not { } extra)
                continue;
            losses.Add(new(WriteDiagnosticKind.Omitted, "deviceCommissioning/" + attribute,
                "No CiA 1311-1 commissioning attribute represents this legacy field."));
            extra.Remove();
        }

        var node = (model as DeviceConfigurationFile)?.DeviceCommissioning;
        if (commissioning != null && CanOpenFdWriter.OmitsCommissioning(node))
            losses.Add(new(WriteDiagnosticKind.Omitted, "deviceCommissioning",
                "The unset commissioning element is omitted, including all its attributes and children."));

        if (model.ObjectDictionary.DummyUsage.Remove(1))
        {
            var dummy = network.Element(Ns + "ApplicationLayers")!.Element(Ns + "dummyUsage")!
                .Elements(Ns + "dummy").Single(e => (string?)e.Attribute("entry") is "Dummy0001=0" or "Dummy0001=1");
            if (dummy.Attributes().Any(a => a.Name != "entry" && !a.IsNamespaceDeclaration)
                || dummy.Nodes().Any(n => n is not XText text || !string.IsNullOrWhiteSpace(text.Value)))
                throw failure("Cannot remove Dummy0001 with additional content.");
            losses.Add(new(WriteDiagnosticKind.Omitted, "dummyUsage/Dummy0001",
                "Reserved Dummy0001 declaration omitted. PDO mappings are unchanged."));
        }

        return new(write(model), input.Diagnostics, losses.AsReadOnly());
    }
}
