namespace EdsDcfNet.Writers;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Normalizes only the private model and template read for this export.</summary>
internal static class CanOpenFdExportWriter
{
    internal static CanOpenFdStrictExport ExportStrict<T>(Func<CanOpenReadResult<T>> import,
        Func<CanOpenReadResult<T>, CanOpenFdExport> canonicalize, Func<string, CanOpenFileOptions?, T> read,
        Func<T, CanOpenValidationOptions, IReadOnlyList<ValidationIssue>> validate, CanOpenFdSchema? schema,
        CanOpenValidationOptions validationOptions)
    {
#if NETSTANDARD2_0
        if (validationOptions == null)
            throw new ArgumentNullException(nameof(validationOptions));
#else
        ArgumentNullException.ThrowIfNull(validationOptions);
#endif
        if (validationOptions.FdCompatibility)
            throw new ArgumentException("Strict export does not allow FD compatibility mode.", nameof(validationOptions));
        const CanOpenFdRoles supported = CanOpenFdRoles.SyncConsumer | CanOpenFdRoles.SyncProducer |
            CanOpenFdRoles.Time | CanOpenFdRoles.EmcyProducer | CanOpenFdRoles.NmtManager;
        if ((validationOptions.FdRoles & ~supported) != 0 || validationOptions.FdProfileOverride == 0)
            throw new ArgumentOutOfRangeException(nameof(validationOptions), "Expected known FD roles and a nonzero profile override.");

        var warnings = new List<ValidationIssue>();
        var blockers = new List<CanOpenFdExportBlocker>();
        CanOpenReadResult<T> input;
        try { input = import(); }
        catch (EdsParseException ex)
        {
            Report(CanOpenFdExportStage.Import, ex);
            return new(null, Array.Empty<ParseDiagnostic>(), Array.Empty<WriteDiagnostic>(), blockers.AsReadOnly());
        }

        CanOpenFdExport candidate;
        try { candidate = canonicalize(input); }
        catch (WriteException ex)
        {
            blockers.Add(new(CanOpenFdExportStage.Canonicalization, ex.Message));
            return new(null, input.Diagnostics, Array.Empty<WriteDiagnostic>(), blockers.AsReadOnly());
        }

        // Check the emitted text independently so schema failures cannot hide syntax errors.
        try { schema?.Validate(candidate.Xml); }
        catch (EdsParseException ex) { Report(CanOpenFdExportStage.Schema, ex); }

        T model;
        try { model = read(candidate.Xml, new() { StrictParsing = true }); }
        catch (EdsParseException ex)
        {
            Report(CanOpenFdExportStage.Syntax, ex);
            // Recover paths for all invalid values, even when strict reading stopped at the first one.
            try { model = read(candidate.Xml, null); }
            catch (EdsParseException) { return Result(); }
        }

        foreach (var issue in validate(model, validationOptions))
            if (issue.Severity == ValidationSeverity.Error)
                blockers.Add(new(CanOpenFdExportStage.Model, issue.Message, issue.Path, issue.Code));
            else
                warnings.Add(issue);
        return Result();

        CanOpenFdStrictExport Result() => new(blockers.Count == 0 ? candidate.Xml : null,
            candidate.ImportDiagnostics, candidate.Losses, blockers.AsReadOnly())
            { ModelWarnings = warnings.AsReadOnly() };

        void Report(CanOpenFdExportStage stage, EdsParseException error)
        {
            var message = error.Message;
            var path = error.SectionName;
            if (error.InnerException is System.Xml.XmlException xml)
            {
                message += " " + xml.Message;
                if (xml.LineNumber > 0)
                    path ??= FormattableString.Invariant($"line {xml.LineNumber}, position {xml.LinePosition}");
            }
            blockers.Add(new(stage, message, path, error.Code));
        }
    }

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
