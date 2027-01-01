namespace EdsDcfNet;

using System.Xml;
using System.Xml.Linq;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Location of translated text in an imported FD device profile.</summary>
public enum CanOpenFdTextGroup
{
    /// <summary>Vendor information in the device identity.</summary>
    Vendor,
    /// <summary>A capabilities element in document order across device functions.</summary>
    Capabilities,
    /// <summary>Translated device names in legacy files. Use a compatible update.</summary>
    LegacyDeviceName
}

/// <summary>One label or description. Only descriptions can carry an optional URI.</summary>
public sealed record CanOpenFdText(string Language, string Text, bool IsDescription = false, string? Uri = null);

/// <summary>Edits translations in an imported FD document without exposing its XML template.</summary>
public static class CanOpenFdMetadata
{
    /// <summary>Returns a snapshot in document order. Group and entry indices start at zero.</summary>
    public static IReadOnlyList<CanOpenFdText> GetTexts(DeviceInfo device, CanOpenFdTextGroup group, int occurrence = 0)
    {
        var parent = Parent(Template(device), group, occurrence, false);
        if (parent == null)
            return Array.Empty<CanOpenFdText>();
        var texts = Entries(parent).Select(e => new CanOpenFdText((string?)e.Attribute("lang") ?? "",
            e.Value, e.Name == Ns + "description", (string?)e.Attribute("URI"))).ToArray();
        var first = Array.FindIndex(texts, item => !item.IsDescription);
        if (group != CanOpenFdTextGroup.Capabilities && first >= 0)
            texts[first] = texts[first] with { Text = group == CanOpenFdTextGroup.Vendor ? device.VendorName : device.ProductName };
        return texts;
    }

    /// <summary>Replaces a translation, appends at Count or removes at index when value is null.
    /// The last required text and entries with nested extensions cannot be removed.</summary>
    public static void SetText(DeviceInfo device, CanOpenFdTextGroup group, int index, CanOpenFdText? value, int occurrence = 0)
    {
        // Copy on write. Conversions and clones can share the original template.
        var doc = new XDocument(Template(device));
        var parent = Parent(doc, group, occurrence, true)!;
        var entries = Entries(parent).ToList();
        if (index < 0 || index > entries.Count || index == entries.Count && value == null)
            throw new ArgumentOutOfRangeException(nameof(index));
        var existing = index == entries.Count ? null : entries[index];
        if (existing?.HasElements == true)
            throw new InvalidOperationException("Cannot edit mixed translation content.");

        if (group != CanOpenFdTextGroup.Capabilities && parent.Element(Ns + "label") is { } first)
        {
            var primary = group == CanOpenFdTextGroup.Vendor ? device.VendorName : device.ProductName;
            if (first.HasElements && first.Value != primary)
                throw new InvalidOperationException("Cannot synchronize a primary label containing nested elements.");
            CanOpenFdWriter.SetLabelText(first, primary);
        }

        if (value == null)
        {
            if (existing!.Nodes().Any(n => n is not XText) || existing.Attributes().Any(a => !a.IsNamespaceDeclaration && a.Name != "lang" && a.Name != "URI"))
                throw new InvalidOperationException("Removing this translation would discard annotations.");
            if (group == CanOpenFdTextGroup.LegacyDeviceName && existing.Name == Ns + "label" && parent.Elements(Ns + "label").Count() == 1)
                throw new InvalidOperationException("Keep at least one device name label.");
            existing.Remove();
            if (entries.Count == 1)
            {
                if (group != CanOpenFdTextGroup.Vendor || parent.HasAttributes ||
                    parent.Nodes().Any(n => n is not XText text || !string.IsNullOrWhiteSpace(text.Value)))
                    throw new InvalidOperationException("Cannot remove the last text from this group.");
                parent.Remove();
            }
        }
        else
        {
            if (value.Text == null || string.IsNullOrEmpty(value.Language) ||
                !System.Text.RegularExpressions.Regex.IsMatch(value.Language, @"\A[A-Za-z]{1,8}(-[A-Za-z0-9]{1,8})*\z") ||
                !value.IsDescription && value.Uri != null ||
                value.IsDescription && group == CanOpenFdTextGroup.LegacyDeviceName && existing?.Name != Ns + "description")
                throw new ArgumentException("Expected a language tag and valid label or description.", nameof(value));
            XmlConvert.VerifyXmlChars(value.Text);
            if (value.Uri != null)
                XmlConvert.VerifyXmlChars(value.Uri);
            var name = Ns + (value.IsDescription ? "description" : "label");
            var entry = existing ?? new XElement(name);
            entry.Name = name;
            entry.SetAttributeValue("lang", value.Language);
            entry.SetAttributeValue("URI", value.Uri);
            CanOpenFdWriter.SetLabelText(entry, value.Text);
            if (existing == null)
                parent.Add(entry);
        }

        var fd = device.Fd!;
        if (group == CanOpenFdTextGroup.Vendor)
            device.VendorName = (string?)parent.Element(Ns + "label") ?? "";
        else if (group == CanOpenFdTextGroup.LegacyDeviceName)
        {
            device.ProductName = parent.Element(Ns + "label")!.Value;
            fd.EditedLegacyNames |= !XNode.DeepEquals(doc, fd.Source);
        }
        else
            fd.Capabilities = Groups(Body(doc, Device)).Elements(Ns + "label").Select(e => e.Value).ToArray();
        fd.Source = doc;
    }

    private static XDocument Template(DeviceInfo device) => device?.Fd?.Source ??
        throw new ArgumentException("An imported CANopen FD document is required.", nameof(device));

    private static IEnumerable<XElement> Groups(XElement body)
        => body.Elements(Ns + "DeviceFunction").Elements(Ns + "capabilities");

    private static IEnumerable<XElement> Entries(XElement parent)
        => parent.Elements().Where(e => e.Name == Ns + "label" || e.Name == Ns + "description");

    private static XElement? Parent(XDocument doc, CanOpenFdTextGroup group, int occurrence, bool create)
    {
        var body = Body(doc, Device);
        if (group == CanOpenFdTextGroup.Capabilities)
            return Groups(body).ElementAtOrDefault(occurrence) ?? throw new ArgumentOutOfRangeException(nameof(occurrence));
        if (occurrence != 0)
            throw new ArgumentOutOfRangeException(nameof(occurrence), "Identity groups occur at most once.");
        var identity = body.Element(Ns + "DeviceIdentity")!;
        if (group == CanOpenFdTextGroup.Vendor)
            return create ? CanOpenFdWriter.Child(identity, "vendorInfo") : identity.Element(Ns + "vendorInfo");
        if (group != CanOpenFdTextGroup.LegacyDeviceName)
            throw new ArgumentOutOfRangeException(nameof(group));
        var name = identity.Element(Ns + "deviceName");
        if (name?.Element(Ns + "label") != null)
            return name;
        if (create)
            throw new InvalidOperationException("The device name is not a legacy label group.");
        return null;
    }
}
