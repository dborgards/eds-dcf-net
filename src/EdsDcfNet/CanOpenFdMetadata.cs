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

/// <summary>Identifies a profile by its CANopen FD body type, independent of document order.</summary>
public enum CanOpenFdProfileKind
{
    /// <summary>The device profile.</summary>
    Device,
    /// <summary>The communication network profile.</summary>
    CommunicationNetwork
}

/// <summary>Edits metadata in an imported FD document without exposing its XML template.</summary>
public static class CanOpenFdMetadata
{
    /// <summary>Reads ProfileIdentification, ProfileRevision, ProfileName or ProfileSource
    /// by XML local name from the selected profile header (CiA 1311-1 Table 8).</summary>
    public static string GetHeaderText(DeviceInfo device, CanOpenFdProfileKind profile, string element)
        => HeaderField(Template(device), profile, element).Value;

    /// <summary>Replaces one existing header string supported by <see cref="GetHeaderText"/>.
    /// Preserves the other profile, attributes, comments and processing instructions.
    /// Missing, ambiguous or nested fields cannot be edited.</summary>
    public static void SetHeaderText(DeviceInfo device, CanOpenFdProfileKind profile, string element, string value)
    {
#if NETSTANDARD2_0
        if (value == null)
            throw new ArgumentNullException(nameof(value));
#else
        ArgumentNullException.ThrowIfNull(value);
#endif
        XmlConvert.VerifyXmlChars(value);
        var copy = new XDocument(Template(device));
        var field = HeaderField(copy, profile, element);
        if (field.Value == value)
            return;

        SetFieldText(field, value);
        device.Fd!.Source = copy;
    }

    private static void SetFieldText(XElement field, string value)
    {
        var parts = field.Nodes().OfType<XText>().ToList();
        if (parts.Count == 0)
            field.Add(new XText(value));
        else
        {
            // Keep the first node's CDATA form in sync with XmlTextUpdater.
            parts[0].Value = value;
            parts.Skip(1).Remove();
        }
    }

    /// <summary>Reads ProfileDate or AdditionalInformation from the selected FD profile header.
    /// Returns null when absent. An empty URI is distinct from an absent field.</summary>
    public static string? GetOptionalHeaderText(DeviceInfo device, CanOpenFdProfileKind profile, string element)
        => OptionalField(Header(Template(device), profile), element)?.Value;

    /// <summary>Inserts or edits ProfileDate (XML date) or AdditionalInformation (XML anyURI).
    /// Passing null removes an unannotated field. URI references are never opened.</summary>
    public static void SetOptionalHeaderText(DeviceInfo device, CanOpenFdProfileKind profile, string element, string? value)
    {
        var copy = new XDocument(Template(device));
        var header = Header(copy, profile);
        var field = OptionalField(header, element);
        if (value == null)
        {
            if (field == null)
                return;
            if (field.Attributes().Any(a => !a.IsNamespaceDeclaration) || field.Nodes().Any(n => n is not XText))
                throw new InvalidOperationException("Removing " + element + " would discard annotations.");
            field.Remove();
        }
        else
        {
            XmlConvert.VerifyXmlChars(value);
            if (!CanOpenFdProfile.ValidXmlValue(value, element == "ProfileDate" ? "date" : "anyURI"))
                throw new ArgumentException("Invalid " + element + " value.", nameof(value));
            if (field?.Value == value)
                return;
            if (field == null)
            {
                // Legacy headers may omit, repeat or reorder the reference. Keep existing siblings intact.
                var next = header.Elements().FirstOrDefault(e =>
                    e.Name == Ns + "ISO15745Reference" || e.Name == Ns + "IASInterfaceType" ||
                    element == "ProfileDate" && e.Name == Ns + "AdditionalInformation");
                var added = new XElement(Ns + element, value);
                if (next == null)
                    header.Add(added);
                else
                    next.AddBeforeSelf(added);
            }
            else
                SetFieldText(field, value);
        }
        device.Fd!.Source = copy;
    }

    private static XElement? OptionalField(XElement header, string element)
    {
        if (element is not ("ProfileDate" or "AdditionalInformation"))
            throw new ArgumentException("Expected ProfileDate or AdditionalInformation.", nameof(element));
        var fields = header.Elements(Ns + element).Take(2).ToList();
        if (fields.Count > 1 || fields.Count == 1 && fields[0].HasElements)
            throw new InvalidOperationException("Expected at most one simple " + element + ".");
        return fields.FirstOrDefault();
    }

    internal static bool IsHeaderText(string element)
        => element is "ProfileIdentification" or "ProfileRevision" or "ProfileName" or "ProfileSource";

    private static XElement Header(XDocument doc, CanOpenFdProfileKind profile)
    {
        var type = profile switch
        {
            CanOpenFdProfileKind.Device => Device,
            CanOpenFdProfileKind.CommunicationNetwork => Network,
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
        var headers = Body(doc, type).Parent!.Elements(Ns + "ProfileHeader").Take(2).ToList();
        if (headers.Count != 1)
            throw new InvalidOperationException("Expected exactly one ProfileHeader.");
        return headers[0];
    }

    private static XElement HeaderField(XDocument doc, CanOpenFdProfileKind profile, string element)
    {
        if (!IsHeaderText(element))
            throw new ArgumentException("Expected a text field from CiA 1311-1 Table 8.", nameof(element));
        var fields = Header(doc, profile).Elements(Ns + element).Take(2).ToList();
        if (fields.Count != 1 || fields[0].HasElements)
            throw new InvalidOperationException("Expected one simple " + element + " in one ProfileHeader.");
        return fields[0];
    }
    /// <summary>Reads the explicit readOnly attribute on an existing DeviceIdentity child
    /// by XML local name. Omission returns null and means true in Annex A.</summary>
    public static bool? GetIdentityReadOnly(DeviceInfo device, string element)
    {
        var entry = IdentityField(Template(device), element);
        return entry.Attribute("readOnly") == null ? null : Flag(entry, "readOnly");
    }

    /// <summary>Sets the readOnly attribute on an existing DeviceIdentity child by XML local
    /// name, or removes it for null. This metadata describes the downstream user interface.</summary>
    public static void SetIdentityReadOnly(DeviceInfo device, string element, bool? value)
    {
        var copy = new XDocument(Template(device));
        IdentityField(copy, element).SetAttributeValue("readOnly", value);
        device.Fd!.Source = copy;
    }

    private static XElement IdentityField(XDocument doc, string element)
    {
        if (element == "buildDate" || !CanOpenFdWriter.IdentityOrder.Contains(element))
            throw new ArgumentException("Expected a CiA 1311-1 identity field supporting readOnly.", nameof(element));
        return Body(doc, Device).Element(Ns + "DeviceIdentity")!.Element(Ns + element) ??
            throw new InvalidOperationException("The imported identity has no " + element + " element.");
    }

    /// <summary>Returns a snapshot in document order. Group and entry indices start at zero.</summary>
    public static IReadOnlyList<CanOpenFdText> GetTexts(DeviceInfo device, CanOpenFdTextGroup group, int occurrence = 0)
    {
        var parent = Parent(Template(device), group, occurrence, false);
        var texts = (parent == null ? Enumerable.Empty<XElement>() : Entries(parent)).Select(e => new CanOpenFdText((string?)e.Attribute("lang") ?? "",
            e.Value, e.Name == Ns + "description", (string?)e.Attribute("URI"))).ToArray();
        var first = Array.FindIndex(texts, item => !item.IsDescription);
        if (group != CanOpenFdTextGroup.Capabilities && first >= 0)
            texts[first] = texts[first] with { Text = group == CanOpenFdTextGroup.Vendor ? device.VendorName : device.ProductName };
        if (group == CanOpenFdTextGroup.Vendor && first < 0 && device.VendorName.Length != 0)
            return texts.Concat(new[] { new CanOpenFdText(device.Fd!.DefaultLabelLanguage, device.VendorName) }).ToArray();
        return texts;
    }

    /// <summary>Replaces a translation, appends at Count or removes at index when value is null.
    /// The last required text and entries with nested extensions cannot be removed.</summary>
    public static void SetText(DeviceInfo device, CanOpenFdTextGroup group, int index, CanOpenFdText? value, int occurrence = 0)
    {
        // Copy on write. Conversions and clones can share the original template.
        var source = Template(device);
        var doc = new XDocument(source);
        var parent = Parent(doc, group, occurrence, true)!;
        var entries = Entries(parent).ToList();
        var positions = new TranslationPositions();
        if (device.Fd!.Translations is { } previous)
            foreach (var pair in previous)
                positions.Add(pair.Key, pair.Value);
        var key = (group, occurrence);
        positions.TryGetValue(key, out var saved);
        var original = saved?.Original ?? entries.Select(e => new XElement(e)).ToArray();
        var slots = saved?.Slots.ToList() ?? Enumerable.Range(0, entries.Count).ToList();
        var next = saved?.Next ?? entries.Count;

        if (group == CanOpenFdTextGroup.Vendor && parent.Element(Ns + "label") == null && device.VendorName.Length != 0)
        {
            // The scalar alias already represents a pending label. A
            // description at that position goes before it, never over it.
            var pending = new XElement(Ns + "label", new XAttribute("lang", device.Fd.DefaultLabelLanguage), device.VendorName);
            parent.Add(pending);
            var pendingSlot = next++;
            if (index == entries.Count && value?.IsDescription == true)
            {
                var description = new XElement(Ns + "description");
                pending.AddBeforeSelf(description);
                entries.Add(description);
                slots.Add(next++);
            }
            entries.Add(pending);
            slots.Add(pendingSlot);
        }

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
            slots.RemoveAt(index);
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
            {
                parent.Add(entry);
                slots.Add(next++);
            }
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
        positions[key] = new(original, slots.ToArray(), next) { LastSave = saved?.LastSave };
        fd.Translations = positions;
        fd.Source = doc;
    }

    // Stable identifiers survive deletions, appends and language changes.
    // Keep only the imported and last successful save baselines per edited group.
    internal sealed record SavedGroup(XElement[] Entries, Dictionary<int, int> Ordinals);
    internal sealed record TranslationGroup(XElement[] Original, int[] Slots, int Next)
    {
        internal SavedGroup? LastSave { get; init; }

        // The writer can append the scalar vendor label before SetText
        // materializes that same pending slot in the template.
        internal int[] ProjectedSlots(int count) =>
            count > Slots.Length ? Slots.Concat(Enumerable.Range(Next, count - Slots.Length)).ToArray() : Slots;
    }

    internal sealed class TranslationPositions : Dictionary<(CanOpenFdTextGroup Group, int Occurrence), TranslationGroup> { }

    internal static void RememberTranslations(CanOpenFdProfile profile, XDocument saved)
    {
        // VendorName and ProductName can change a primary label even before
        // SetText is used. Preserve those positions on the first save too.
        var positions = new TranslationPositions();
        if (profile.Translations is { } existing)
            foreach (var pair in existing)
                positions.Add(pair.Key, pair.Value);
        foreach (var kind in new[] { CanOpenFdTextGroup.Vendor, CanOpenFdTextGroup.LegacyDeviceName })
        {
            if (positions.ContainsKey((kind, 0)))
                continue;
            var source = Parent(profile.Source ?? saved, kind, 0, false);
            var entries = source == null ? Array.Empty<XElement>() : Entries(source).Select(e => new XElement(e)).ToArray();
            positions.Add((kind, 0), new(entries, Enumerable.Range(0, entries.Length).ToArray(), entries.Length));
        }

        // A cloned profile may share its immutable snapshots. Publish the
        // new baseline only on the model whose update was verified.
        var updated = new TranslationPositions();
        foreach (var pair in positions)
        {
            var group = pair.Value;
            var parent = Parent(saved, pair.Key.Group, pair.Key.Occurrence, false);
            if (parent == null)
            {
                updated.Add(pair.Key, group);
                continue;
            }
            var entries = Entries(parent).Select(e => new XElement(e)).ToArray();
            var slots = group.ProjectedSlots(entries.Length);
            var ordinals = new Dictionary<int, int>();
            for (var i = 0; i < slots.Length; i++)
                ordinals.Add(slots[i], i);
            updated.Add(pair.Key, group with { LastSave = new(entries, ordinals) });
        }
        profile.Translations = updated;
    }

    internal static int[]? TranslationSlots(XContainer source, XContainer after)
    {
        if (after.Annotation<TranslationGroup>() is not { } group)
            return null;

        var entries = Entries((XElement)source).ToArray();
        var slots = group.ProjectedSlots(Entries((XElement)after).Count());
        if (group.LastSave is { } saved && entries.SequenceEqual(saved.Entries, XNode.EqualityComparer))
            return slots.Select(id => saved.Ordinals.TryGetValue(id, out var ordinal) ? ordinal : -1).ToArray();
        return entries.SequenceEqual(group.Original, XNode.EqualityComparer) ? slots : null;
    }

    internal static void MarkTranslations(TranslationPositions? positions, XDocument target)
    {
        if (positions == null)
            return;
        foreach (var pair in positions)
        {
            var parent = Parent(target, pair.Key.Group, pair.Key.Occurrence, false);
            parent?.AddAnnotation(pair.Value);
        }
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
