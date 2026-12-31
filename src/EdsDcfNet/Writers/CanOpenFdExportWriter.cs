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
            if (name.Elements().Any(e => e.Name != Ns + "label" || e.HasElements)
                || name.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                throw failure("Cannot flatten mixed deviceName content.");
            losses.Add(new(WriteDiagnosticKind.Reduced, "DeviceIdentity/deviceName",
                "Only the first label text is representable. Language metadata and other labels are omitted."));
        }

        // Older tools place vendorInfo after revisionNumber. Move the original nodes
        // so that translations and attributes on vendorInfo survive.
        var order = CanOpenFdWriter.IdentityOrder;
        var known = identity.Elements().Where(e => e.Name.Namespace == Ns && order.Contains(e.Name.LocalName))
            .OrderBy(e => Array.IndexOf(order, e.Name.LocalName)).ToList();
        known.Remove();
        identity.Add(known);

        var commissioning = network.Element(Ns + "NetworkManagement")?.Element(Ns + "deviceCommissioning");
        foreach (var attribute in new[] { "clockValActual", "bitratesIndexActualInfo" })
        {
            if (commissioning?.Attribute(attribute) is not { } extra)
                continue;
            losses.Add(new(WriteDiagnosticKind.Omitted, "deviceCommissioning/" + attribute,
                "No CiA 1311-1 commissioning attribute represents this legacy field."));
            extra.Remove();
        }

        if (model.ObjectDictionary.DummyUsage.Remove(1))
        {
            var dummy = network.Element(Ns + "ApplicationLayers")!.Element(Ns + "dummyUsage")!
                .Elements(Ns + "dummy").Single(e => (string?)e.Attribute("entry") is "Dummy0001=0" or "Dummy0001=1");
            if (dummy.Attributes().Any(a => a.Name != "entry" && !a.IsNamespaceDeclaration) || dummy.Nodes().Any())
                throw failure("Cannot remove Dummy0001 with additional content.");
            losses.Add(new(WriteDiagnosticKind.Omitted, "dummyUsage/Dummy0001",
                "Reserved Dummy0001 declaration omitted. PDO mappings are unchanged."));
        }

        return new(write(model), input.Diagnostics, losses.AsReadOnly());
    }
}
