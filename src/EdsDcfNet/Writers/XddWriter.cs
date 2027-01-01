namespace EdsDcfNet.Writers;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;

/// <summary>
/// Writer for CiA 311 XDD (XML Device Description) files.
/// Orchestrates document construction by delegating section-specific concerns to
/// <see cref="XddProfileBuilder"/>, <see cref="XddTransportLayersBuilder"/>,
/// <see cref="XddApplicationProcessBuilder"/>, and <see cref="XddFormatHelper"/>.
/// </summary>
public class XddWriter
{
    /// <summary>
    /// Writes an ElectronicDataSheet as an XDD file to the specified path.
    /// </summary>
    /// <param name="eds">The ElectronicDataSheet to write</param>
    /// <param name="filePath">Path where the XDD file should be written</param>
    /// <remarks>
    /// The content is written to a temporary file in the target directory and then moved or
    /// replaced over the target. On failure the target is left untouched and the temporary file
    /// is removed. Whether the final replace is atomic depends on the file system (for example,
    /// network shares may not guarantee it).
    /// A symbolic link is followed: its final target is replaced and the link is kept. The
    /// netstandard2.0 build cannot resolve links; it serializes the content completely and then
    /// overwrites the link target in place, which is not atomic.
    /// On Unix the new file keeps the permission bits of the file it replaces; the netstandard2.0
    /// build on a runtime older than .NET 7 overwrites an existing file in place instead.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="eds"/> is <see langword="null"/>.</exception>
    public void WriteFile(ElectronicDataSheet eds, string filePath)
    {
        ThrowIfNull(eds, nameof(eds));

        WriteEntryPoints.ToFile(
            filePath,
            "XDD",
            () =>
            {
                var doc = BuildOutputDocument(eds, commissioning: null);
                TextFileIo.WriteFileAtomic(filePath, stream => SerializeDocument(doc, stream));
            },
            (message, inner) => new XddWriteException(message, inner));
    }

    /// <summary>
    /// Writes an ElectronicDataSheet as XDD content to the specified stream.
    /// </summary>
    /// <param name="eds">The ElectronicDataSheet to write</param>
    /// <param name="stream">Writable destination stream</param>
    /// <exception cref="ArgumentNullException"><paramref name="eds"/> or <paramref name="stream"/> is <see langword="null"/>.</exception>
    public void WriteStream(ElectronicDataSheet eds, Stream stream)
    {
        ThrowIfNull(eds, nameof(eds));
        ThrowIfNull(stream, nameof(stream));
        if (!stream.CanWrite)
            throw new ArgumentException("Stream must be writable.", nameof(stream));

        WriteEntryPoints.ToStream(
            "XDD",
            () =>
            {
                var doc = BuildOutputDocument(eds, commissioning: null);
                SerializeDocument(doc, stream);
            },
            (message, inner) => new XddWriteException(message, inner));
    }

    /// <summary>
    /// Writes an ElectronicDataSheet as an XDD file to the specified path asynchronously.
    /// </summary>
    /// <param name="eds">The ElectronicDataSheet to write</param>
    /// <param name="filePath">Path where the XDD file should be written</param>
    /// <param name="cancellationToken">Cancellation token for aborting file I/O</param>
    /// <remarks>
    /// The content is written to a temporary file in the target directory and then moved or
    /// replaced over the target. On failure or cancellation the target is left untouched and the
    /// temporary file is removed. Whether the final replace is atomic depends on the file system
    /// (for example, network shares may not guarantee it).
    /// A symbolic link is followed: its final target is replaced and the link is kept. The
    /// netstandard2.0 build cannot resolve links; it serializes the content completely and then
    /// overwrites the link target in place, which is not atomic.
    /// On Unix the new file keeps the permission bits of the file it replaces; the netstandard2.0
    /// build on a runtime older than .NET 7 overwrites an existing file in place instead.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="eds"/> is <see langword="null"/>.</exception>
    public async Task WriteFileAsync(
        ElectronicDataSheet eds,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(eds, nameof(eds));

        await WriteEntryPoints.ToFileAsync(
            filePath,
            "XDD",
            async () =>
            {
                var doc = BuildOutputDocument(eds, commissioning: null);
                await TextFileIo.WriteFileAtomicAsync(
                    filePath,
                    stream => SerializeDocumentAsync(doc, stream, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
            },
            (message, inner) => new XddWriteException(message, inner),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes an ElectronicDataSheet as XDD content to the specified stream asynchronously.
    /// </summary>
    /// <param name="eds">The ElectronicDataSheet to write</param>
    /// <param name="stream">Writable destination stream</param>
    /// <param name="cancellationToken">Cancellation token for aborting stream I/O</param>
    /// <exception cref="ArgumentNullException"><paramref name="eds"/> or <paramref name="stream"/> is <see langword="null"/>.</exception>
    public async Task WriteStreamAsync(
        ElectronicDataSheet eds,
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(eds, nameof(eds));
        ThrowIfNull(stream, nameof(stream));
        if (!stream.CanWrite)
            throw new ArgumentException("Stream must be writable.", nameof(stream));

        await WriteEntryPoints.ToStreamAsync(
            "XDD",
            async () =>
            {
                var doc = BuildOutputDocument(eds, commissioning: null);
                await SerializeDocumentAsync(doc, stream, cancellationToken).ConfigureAwait(false);
            },
            (message, inner) => new XddWriteException(message, inner),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Generates XDD content as a string.
    /// </summary>
    /// <param name="eds">The ElectronicDataSheet to convert</param>
    /// <returns>XDD content as string</returns>
    /// <exception cref="ArgumentNullException"><paramref name="eds"/> is <see langword="null"/>.</exception>
    public string GenerateString(ElectronicDataSheet eds)
    {
        ThrowIfNull(eds, nameof(eds));
        return GenerateString(eds, commissioning: null);
    }

    /// <summary>
    /// Generates XDD/XDC content as a string, optionally including device commissioning data.
    /// Called by <see cref="XdcWriter"/> to pass commissioning through the virtual call chain
    /// without resorting to mutable instance state.
    /// </summary>
    internal string GenerateString(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
    {
        return WriteContext(
            "Document",
            () =>
            {
                var doc = BuildDocument(eds, commissioning);
                return SerializeDocument(doc);
            });
    }

    /// <summary>
    /// Builds the document for file and stream output. Failures are reported as
    /// <see cref="XddWriteException"/> for section <c>Document</c>, like <see cref="GenerateString(ElectronicDataSheet, DeviceCommissioning?)"/>.
    /// </summary>
    internal XDocument BuildOutputDocument(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
        => WriteContext("Document", () => BuildDocument(eds, commissioning));

    /// <summary>
    /// Builds the XDocument for the given EDS without commissioning data.
    /// Override this in subclasses for commissioning-unaware customisation.
    /// Called by <see cref="BuildDocument(ElectronicDataSheet, DeviceCommissioning?)"/>
    /// when no commissioning data is present, keeping this override in the call chain
    /// for backward compatibility.
    /// </summary>
    protected virtual XDocument BuildDocument(ElectronicDataSheet eds)
        => BuildDocumentCore(eds, commissioning: null);

    /// <summary>
    /// Builds the XDocument for the given EDS, optionally including commissioning data.
    /// Override this in subclasses to customise commissioning-aware output.
    /// When <paramref name="commissioning"/> is <see langword="null"/>, delegates to
    /// <see cref="BuildDocument(ElectronicDataSheet)"/> so that single-argument overrides
    /// remain in the call chain.
    /// </summary>
    protected virtual XDocument BuildDocument(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
        => commissioning == null
            ? BuildDocument(eds)
            : BuildDocumentCore(eds, commissioning);

    private XDocument BuildDocumentCore(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
    {
        var validation = Parsers.FileEncodingScope.CurrentWriteValidation;
        if (eds.DeviceInfo?.Fd != null)
        {
            var doc = CanOpenFdWriter.Build(eds, commissioning);
            Validation.CanOpenFdStructure.CheckOutput(doc, validation);
            return doc;
        }
        if (validation is CanOpenFdWriteOptions { Schema: not null })
            throw new XddWriteException("CANopen FD schema requires an FD model.");

        // The resolver is ambient so protected virtual object builders keep their
        // signatures and can still see whether uniqueIDRef's parameter exists.
        using (XddUniqueIdResolver.EnterWriteScope(eds.ApplicationProcess))
        {
            // Prefix, not a default namespace: qualified elements use "co" and
            // locally declared elements stay unprefixed. xsi:type uses the same prefix.
            var container = new XElement(XddNames.ProfileContainer,
                new XAttribute(XNamespace.Xmlns + XddNames.Prefix, XddNames.Namespace),
                new XAttribute(XNamespace.Xmlns + "xsi", XddNames.Xsi));

            // The reader selects the last profile of each kind. Write retained duplicates
            // first so a repeated read still selects the generated, model-backed profile.
            foreach (var profile in (eds.XddPreserved ?? new XddPreservedContent())
                         .ElementsAt(XddPreservedContent.ProfileContainer))
            {
                container.Add(new XElement(profile));
            }

            container.Add(WriteContext("DeviceProfile", () => BuildDeviceProfile(eds)));
            container.Add(WriteContext("CommunicationNetworkProfile", () => BuildCommNetProfile(eds, commissioning)));
            var preserved = eds.XddPreserved ?? new XddPreservedContent();
            XddPreservedContentWriter.MergeNonElementNodes(
                container,
                preserved.NonElementNodesAt(XddPreservedContent.ProfileContainer));

            var doc = new XDocument(new XDeclaration("1.0", null, null));

            // Comments of the source document (generator, copyright) come first, then the
            // comments that carry the model's Comments section.
            foreach (var text in preserved.RootComments)
                doc.Add(new XComment(text));

            foreach (var comment in XddRootComments.Build(eds.Comments))
                doc.Add(comment);

            doc.Add(container);
            return doc;
        }
    }

    /// <remarks>
    /// <c>DeviceManager</c> and <c>DeviceFunction</c> are not modelled. Kept ones from an XDD/XDC
    /// read replace the defaults: an empty <c>DeviceManager</c> and the smallest schema-valid
    /// <c>DeviceFunction</c> (<see cref="XddProfileBuilder.BuildDefaultDeviceFunction"/>).
    /// </remarks>
    private static XElement BuildDeviceProfile(ElectronicDataSheet eds)
    {
        var preserved = eds.XddPreserved ?? new XddPreservedContent();
        var profileBody = new XElement(ProfileBodyName,
            XddNames.TypeAttribute(XddNames.DeviceProfileBodyType));

        XddProfileBuilder.AddFileInfoAttributes(profileBody, eds.FileInfo);
        XddPreservedContentWriter.AddAttributes(profileBody, preserved.AttributesAt(XddPreservedContent.DeviceProfileBody));

        var identity = XddProfileBuilder.BuildDeviceIdentity(eds.DeviceInfo);
        foreach (var child in identity.Elements())
        {
            XddPreservedContentWriter.AddAttributes(
                child,
                preserved.AttributesAt(XddPreservedContent.DeviceIdentity + "/" + child.Name.LocalName));
        }

        XddPreservedContentWriter.MergeElements(
            identity,
            preserved.ElementsAt(XddPreservedContent.DeviceIdentity),
            XddPreservedContentWriter.DeviceIdentityOrder);
        XddPreservedContentWriter.MergeNonElementNodes(
            identity,
            preserved.NonElementNodesAt(XddPreservedContent.DeviceIdentity));
        profileBody.Add(identity);
        profileBody.Add(XddNames.ElementOfType(XddNames.DeviceProfileBodyType, "DeviceManager"));
        profileBody.Add(XddProfileBuilder.BuildDefaultDeviceFunction(eds.DeviceInfo));

        if (eds.ApplicationProcess != null)
            profileBody.Add(XddApplicationProcessBuilder.Build(eds.ApplicationProcess));

        XddPreservedContentWriter.MergeElements(
            profileBody,
            preserved.ElementsAt(XddPreservedContent.DeviceProfileBody),
            XddPreservedContentWriter.DeviceProfileBodyOrder,
            "DeviceManager",
            "DeviceFunction");
        XddPreservedContentWriter.MergeNonElementNodes(
            profileBody,
            preserved.NonElementNodesAt(XddPreservedContent.DeviceProfileBody));

        var profile = XddProfileBuilder.BuildProfile("Device", profileBody);
        XddPreservedContentWriter.MergeElements(
            profile,
            preserved.ElementsAt(XddPreservedContent.DeviceProfile),
            XddPreservedContentWriter.ProfileOrder,
            "ProfileHeader");
        XddPreservedContentWriter.MergeNonElementNodes(
            profile,
            preserved.NonElementNodesAt(XddPreservedContent.DeviceProfile));
        return profile;
    }

    /// <remarks>
    /// The schema gives the network <c>ProfileBody</c> a choice: the layer sequence
    /// (<c>ApplicationLayers</c>, <c>TransportLayers</c>, <c>NetworkManagement</c>) or a single
    /// <c>ExternalProfileHandle</c>. A handle kept from an XDD/XDC read is written alone, instead of
    /// the generated layers, while the model holds nothing the handle cannot stand for: the object
    /// dictionary is empty and, in an XDC write, the commissioning is not written (the same
    /// <see cref="DeviceCommissioningSemantics.IsOmitted"/> test that decides whether
    /// <c>deviceCommissioning</c> is emitted; it can only be written inside <c>NetworkManagement</c>).
    /// Otherwise the generated layers are written and the kept handle is dropped, because it cannot
    /// express that data (rule 13, the model wins). This applies to XDD and XDC alike.
    /// </remarks>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Calls virtual members via instance dispatch.")]
    private XElement BuildCommNetProfile(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
    {
        var preserved = eds.XddPreserved ?? new XddPreservedContent();
        var profileBody = new XElement(ProfileBodyName,
            XddNames.TypeAttribute(XddNames.NetworkProfileBodyType));

        XddProfileBuilder.AddFileInfoAttributes(profileBody, XddPreservedContentWriter.NetworkFileInfo(preserved, eds.FileInfo));
        XddPreservedContentWriter.AddAttributes(profileBody, preserved.AttributesAt(XddPreservedContent.NetworkProfileBody));

        var keptBody = preserved.ElementsAt(XddPreservedContent.NetworkProfileBody);
        var handleOnly = eds.ObjectDictionary.Objects.Count == 0
            && (commissioning == null || DeviceCommissioningSemantics.IsOmitted(commissioning))
            && keptBody.Any(element => element.Name.LocalName == ExternalProfileHandleName);

        if (!handleOnly)
            AddNetworkLayers(profileBody, eds, commissioning, preserved);

        XddPreservedContentWriter.MergeElements(
            profileBody,
            handleOnly ? keptBody : keptBody.Where(element => element.Name.LocalName != ExternalProfileHandleName),
            XddPreservedContentWriter.NetworkProfileBodyOrder);
        XddPreservedContentWriter.MergeNonElementNodes(
            profileBody,
            preserved.NonElementNodesAt(XddPreservedContent.NetworkProfileBody));

        var profile = XddProfileBuilder.BuildProfile("CommunicationNetwork", profileBody);
        XddPreservedContentWriter.MergeElements(
            profile,
            preserved.ElementsAt(XddPreservedContent.NetworkProfile),
            XddPreservedContentWriter.ProfileOrder,
            "ProfileHeader");
        XddPreservedContentWriter.MergeNonElementNodes(
            profile,
            preserved.NonElementNodesAt(XddPreservedContent.NetworkProfile));
        return profile;
    }

    private const string ExternalProfileHandleName = "ExternalProfileHandle";

    /// <summary>Adds the generated layer sequence, with the content kept inside it.</summary>
    private void AddNetworkLayers(
        XElement profileBody,
        ElectronicDataSheet eds,
        DeviceCommissioning? commissioning,
        XddPreservedContent preserved)
    {
        var appLayers = BuildApplicationLayers(eds);
        XddPreservedContentWriter.AddAttributes(appLayers, preserved.AttributesAt(XddPreservedContent.ApplicationLayers));
        XddPreservedContentWriter.MergeElements(
            appLayers,
            preserved.ElementsAt(XddPreservedContent.ApplicationLayers),
            XddPreservedContentWriter.ApplicationLayersOrder);
        XddPreservedContentWriter.MergeNonElementNodes(
            appLayers,
            preserved.NonElementNodesAt(XddPreservedContent.ApplicationLayers));
        profileBody.Add(appLayers);
        profileBody.Add(XddTransportLayersBuilder.Build(eds.DeviceInfo));

        // An XDC write has commissioning from the model; it wins over a deviceCommissioning kept
        // from an XDD read (rule 13).
        var networkMgmt = BuildNetworkManagement(eds, commissioning);
        XddPreservedContentWriter.MergeElements(
            networkMgmt,
            preserved.ElementsAt(XddPreservedContent.NetworkManagement)
                .Where(element => commissioning == null || element.Name.LocalName != "deviceCommissioning"),
            XddPreservedContentWriter.NetworkManagementOrder);
        XddPreservedContentWriter.MergeNonElementNodes(
            networkMgmt,
            preserved.NonElementNodesAt(XddPreservedContent.NetworkManagement));
        profileBody.Add(networkMgmt);
    }

    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Calls virtual members via instance dispatch.")]
    private XElement BuildApplicationLayers(ElectronicDataSheet eds)
    {
        var appLayers = new XElement(ApplicationLayersName);

        appLayers.Add(BuildObjectList(eds.ObjectDictionary));

        if (eds.ObjectDictionary.DummyUsage.Count > 0)
            appLayers.Add(XddProfileBuilder.BuildDummyUsage(eds.ObjectDictionary));

        if (eds.DynamicChannels != null && eds.DynamicChannels.Segments.Count > 0)
            appLayers.Add(XddProfileBuilder.BuildDynamicChannels(eds.DynamicChannels));

        return appLayers;
    }

    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Calls virtual members via instance dispatch.")]
    private XElement BuildObjectList(ObjectDictionary dict)
    {
        var objList = new XElement(CanOpenObjectListName,
            new XAttribute("mandatoryObjects",
                dict.MandatoryObjects.Count.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("optionalObjects",
                dict.OptionalObjects.Count.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("manufacturerObjects",
                dict.ManufacturerObjects.Count.ToString(CultureInfo.InvariantCulture)));

        foreach (var obj in dict.Objects.OrderBy(o => o.Key).Select(o => o.Value))
        {
            objList.Add(BuildCanOpenObject(obj));
        }

        return objList;
    }

    /// <summary>
    /// Builds a CANopenObject XElement. Override in subclasses to add extra attributes (e.g. actualValue).
    /// </summary>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
        Justification = "Parameter name is a CANopen domain term, not a VB keyword conflict in context.")]
    protected virtual XElement BuildCanOpenObject(CanOpenObject obj)
    {
        var elem = new XElement(CanOpenObjectName);
        var projection = XddUniqueIdResolver.CurrentWriteProjection(obj.UniqueIdRef);

        elem.Add(new XAttribute("index", FormatIndex(obj.Index)));
        elem.Add(new XAttribute("name", obj.ParameterName));
        elem.Add(new XAttribute("objectType",
            obj.ObjectType.ToString(CultureInfo.InvariantCulture)));

        if (obj.DataType.HasValue && !ReferenceSuppliesDataType(projection, obj.DataType))
            elem.Add(new XAttribute("dataType", FormatDataType(obj.DataType.Value)));

        // Omit accessType while the emitted uniqueIDRef still applies and the model
        // access was not supplied (source attribute, resolved parameter access, or a
        // later assignment). The untouched ReadOnly fallback must not become
        // accessType="ro" and win on the next read. A matching reference is also
        // omitted so readWriteInput/readWriteOutput are not collapsed to "rw".
        // With the parameter gone, a resolved access is written even when the object
        // has no scalar data type (struct-backed RECORD).
        if (ShouldWriteAccessAttribute(
                projection,
                obj.AccessType,
                obj.AccessTypeSpecified,
                writeWhenUnspecified: obj.DataType.HasValue))
            elem.Add(new XAttribute("accessType", XddAccessTypeToString(obj.AccessType)));

        AddStringUnlessSupplied(elem, "defaultValue", obj.DefaultValue, projection, projection?.HasDefault == true, projection?.DefaultValue);
        AddStringUnlessSupplied(elem, "lowLimit", obj.LowLimit, projection, projection?.HasUnambiguousRange == true, projection?.LowLimit);
        AddStringUnlessSupplied(elem, "highLimit", obj.HighLimit, projection, projection?.HasUnambiguousRange == true, projection?.HighLimit);

        if (obj.DataType.HasValue)
            elem.Add(new XAttribute("PDOmapping", ToXddPdoMappingAttribute(obj.PdoMappingMode)));

        // CiA 311 Annex A.1.4: objFlags is xsd:hexBinary. Canonical width is at least
        // four digits, and xsd:hexBinary requires an even count, so five- and
        // seven-digit values are padded to six and eight. A preserved lexical value
        // is emitted only while ObjFlags is still the value captured at read time
        // (a hexBinary quantity that does not fit in the property).
        if (obj.ObjFlagsLexical != null && obj.ObjFlags == obj.ObjFlagsLexicalBaseline)
            elem.Add(new XAttribute("objFlags", obj.ObjFlagsLexical));
        else if (obj.ObjFlags > 0)
            elem.Add(new XAttribute("objFlags", FormatObjFlags(obj.ObjFlags)));

        AddUniqueIdRefAttribute(elem, obj.UniqueIdRef, projection);

        // XML writes every expanded member and has no CompactSubObj template.
        // A compact INI count can be absent or refer only to explicit members.
        var subNumber = obj.CompactSubObj.GetValueOrDefault() > 0 && obj.SubObjects.Count > 0
            ? obj.DescribedSubIndexCount()
            : obj.SubNumber;
        if (subNumber.HasValue)
            elem.Add(new XAttribute("subNumber",
                subNumber.Value.ToString(CultureInfo.InvariantCulture)));

        AddCanOpenObjectXdcAttributes(elem, obj);
        AddPreservedObjectAttributes(elem, obj.XddPreservedAttributes);

        // Sub-objects
        foreach (var subObj in obj.SubObjects.OrderBy(s => s.Key).Select(s => s.Value))
        {
            elem.Add(BuildCanOpenSubObject(subObj));
        }

        return elem;
    }

    /// <summary>
    /// Hook for subclasses to add extra attributes (e.g. actualValue/denotation) to CANopenObject elements.
    /// </summary>
    protected virtual void AddCanOpenObjectXdcAttributes(XElement elem, CanOpenObject obj)
    {
        // Base implementation does nothing
    }

    /// <summary>
    /// Builds a CANopenSubObject XElement. Override in subclasses to add extra attributes.
    /// </summary>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
        Justification = "Parameter name is a CANopen domain term; VB conflict not applicable here.")]
    protected virtual XElement BuildCanOpenSubObject(CanOpenSubObject subObject)
    {
        var elem = new XElement(XddNames.Child(CanOpenObjectName, "CANopenSubObject"));
        var projection = XddUniqueIdResolver.CurrentWriteProjection(subObject.UniqueIdRef);
        var subDataType = subObject.DataType == 0 ? (ushort?)null : subObject.DataType;

        elem.Add(new XAttribute("subIndex",
            subObject.SubIndex.ToString("X2", CultureInfo.InvariantCulture)));
        elem.Add(new XAttribute("name", subObject.ParameterName));
        elem.Add(new XAttribute("objectType",
            subObject.ObjectType.ToString(CultureInfo.InvariantCulture)));
        if (projection == null || !SameResolvedDataType(subDataType, projection.DataType))
            elem.Add(new XAttribute("dataType", FormatDataType(subObject.DataType)));
        if (ShouldWriteAccessAttribute(
                projection,
                subObject.AccessType,
                subObject.AccessTypeSpecified,
                writeWhenUnspecified: true))
            elem.Add(new XAttribute("accessType", XddAccessTypeToString(subObject.AccessType)));

        AddStringUnlessSupplied(elem, "defaultValue", subObject.DefaultValue, projection, projection?.HasDefault == true, projection?.DefaultValue);
        AddStringUnlessSupplied(elem, "lowLimit", subObject.LowLimit, projection, projection?.HasUnambiguousRange == true, projection?.LowLimit);
        AddStringUnlessSupplied(elem, "highLimit", subObject.HighLimit, projection, projection?.HasUnambiguousRange == true, projection?.HighLimit);

        elem.Add(new XAttribute("PDOmapping", ToXddPdoMappingAttribute(subObject.PdoMappingMode)));

        if (subObject.ObjFlagsLexical != null && subObject.ObjFlags == subObject.ObjFlagsLexicalBaseline)
            elem.Add(new XAttribute("objFlags", subObject.ObjFlagsLexical));
        else if (subObject.ObjFlags > 0)
            elem.Add(new XAttribute("objFlags", FormatObjFlags(subObject.ObjFlags)));

        AddUniqueIdRefAttribute(elem, subObject.UniqueIdRef, projection);

        AddCanOpenSubObjectXdcAttributes(elem, subObject);
        AddPreservedObjectAttributes(elem, subObject.XddPreservedAttributes);

        return elem;
    }

    /// <summary>
    /// Adds the attributes kept from an XDD/XDC read (<c>rangeSelector</c>, …) after the generated
    /// ones; a generated attribute of the same name wins.
    /// </summary>
    private void AddPreservedObjectAttributes(XElement elem, List<XAttribute>? kept)
    {
        if (kept == null)
            return;

        XddPreservedContentWriter.AddAttributes(elem, kept.Where(attribute => KeepsPreservedObjectAttribute(attribute.Name)));
    }

    /// <summary>
    /// <see langword="false"/> for a kept object attribute that this format represents in the model,
    /// so the model value wins (rule 13). XDD models no object attribute that it keeps.
    /// </summary>
    internal virtual bool KeepsPreservedObjectAttribute(XName name) => true;

    /// <summary>
    /// Hook for subclasses to add extra attributes to CANopenSubObject elements.
    /// </summary>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
        Justification = "Parameter name is a CANopen domain term; VB conflict not applicable here.")]
    protected virtual void AddCanOpenSubObjectXdcAttributes(XElement elem, CanOpenSubObject subObject)
    {
        // Base implementation does nothing
    }

    /// <summary>
    /// Builds the NetworkManagement element.
    /// Subclasses can override to inspect <paramref name="commissioning"/> and append
    /// a deviceCommissioning child when it is non-null.
    /// </summary>
    protected virtual XElement BuildNetworkManagement(ElectronicDataSheet eds, DeviceCommissioning? commissioning)
    {
        var networkMgmt = new XElement(NetworkManagementName);
        networkMgmt.Add(XddProfileBuilder.BuildGeneralFeatures(eds.DeviceInfo));
        networkMgmt.Add(XddProfileBuilder.BuildMasterFeatures(eds.DeviceInfo));
        return networkMgmt;
    }

    /// <summary>
    /// Writes <paramref name="modelValue"/> unless the emitted <c>uniqueIDRef</c> still
    /// supplies the same text. An empty string is kept when it overrides a different
    /// projected value. <paramref name="projection"/> is null when the reference is not
    /// emitted; empty strings are then omitted, as they were before references existed.
    /// </summary>
    private static void AddStringUnlessSupplied(
        XElement elem,
        string attributeName,
        string? modelValue,
        ParameterProjection? projection,
        bool supplied,
        string? projectedValue)
    {
        if (modelValue == null)
            return;

        if (modelValue.Length == 0 && projection == null)
            return;

        if (projection != null
            && supplied
            && string.Equals(projectedValue, modelValue, StringComparison.Ordinal))
            return;

        elem.Add(new XAttribute(attributeName, modelValue));
    }

    private static bool ReferenceSuppliesDataType(ParameterProjection? projection, ushort? model) =>
        projection != null && SameResolvedDataType(model, projection.DataType);

    internal static bool ReferenceSuppliesAccess(ParameterProjection? projection, AccessType access) =>
        projection != null
        && projection.AccessKind == AccessProjectionKind.Mapped
        && projection.MappedAccess == access;

    /// <summary>
    /// Decides whether <c>accessType</c> is written.
    /// While <paramref name="projection"/> is emitted, only an access that was actually
    /// supplied is written. The untouched <see cref="AccessType.ReadOnly"/> fallback is
    /// left off so the next read can take the parameter access.
    /// <paramref name="writeWhenUnspecified"/> keeps the historical rule once the
    /// reference is gone: VAR objects (those with a data type) and every sub-object emit
    /// access, while a complex object does not unless its access was resolved or assigned.
    /// </summary>
    private static bool ShouldWriteAccessAttribute(
        ParameterProjection? projection,
        AccessType access,
        bool accessSpecified,
        bool writeWhenUnspecified)
    {
        if (ReferenceSuppliesAccess(projection, access))
            return false;

        if (projection != null)
            return accessSpecified;

        return writeWhenUnspecified || accessSpecified;
    }

    /// <summary>
    /// Treats <c>0</c> and <see langword="null"/> as "no CANopen data type" so a sub-object
    /// whose reference has no scalar type is not rewritten as <c>0000</c> while the
    /// reference is still emitted.
    /// </summary>
    private static bool SameResolvedDataType(ushort? model, ushort? projected)
    {
        var normalizedModel = model.GetValueOrDefault() == 0 ? null : model;
        return normalizedModel == projected;
    }

    private static void AddUniqueIdRefAttribute(XElement elem, string? uniqueIdRef, ParameterProjection? projection)
    {
        if (projection == null || string.IsNullOrEmpty(uniqueIdRef))
            return;

        elem.Add(new XAttribute("uniqueIDRef", uniqueIdRef));
    }

    /// <summary>
    /// Formats <c>objFlags</c> as uppercase hex with a minimum of four digits.
    /// <c>xsd:hexBinary</c> requires an even number of digits, so a value whose
    /// natural width is five or seven digits is padded to six or eight.
    /// </summary>
    private static string FormatObjFlags(uint flags) =>
        XddFormatHelper.FormatHexBinary(flags);

    // ── Protected format helpers (part of the extensibility API for subclasses) ──

    /// <summary>Formats a 16-bit index as 4 uppercase hex digits (e.g. "1000").</summary>
    protected static string FormatIndex(ushort index) =>
        XddFormatHelper.FormatIndex(index);

    /// <summary>Formats a data type as 4 uppercase hex digits (e.g. "0007").</summary>
    protected static string FormatDataType(ushort dataType) =>
        XddFormatHelper.FormatDataType(dataType);

    /// <summary>
    /// Converts an AccessType to XDD access type string.
    /// ReadWriteInput/ReadWriteOutput have no XDD equivalent → mapped to "rw".
    /// </summary>
    protected static string XddAccessTypeToString(AccessType accessType) =>
        XddFormatHelper.AccessTypeToString(accessType);

    /// <summary>Formats a baud rate in kbps as the XDD string form (e.g. "250 Kbps").</summary>
    protected static string FormatBaudRate(ushort kbps) =>
        XddFormatHelper.FormatBaudRate(kbps);

    // ── Serialization helpers ──────────────────────────────────────────────────

    internal static T WriteContext<T>(string sectionName, Func<T> writeAction)
    {
        try
        {
            return writeAction();
        }
        catch (XddWriteException)
        {
            throw;
        }
        catch (XdcWriteException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new XddWriteException(
                $"Failed to write section [{sectionName}]",
                ex)
            {
                SectionName = sectionName
            };
        }
    }

    private static XmlWriterSettings CreateWriterSettings(bool async)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            Encoding = TextFileIo.GetOutputEncoding(),
            OmitXmlDeclaration = false,
            CloseOutput = false,
            Async = async
        };

        // Only an explicit CanOpenWriteOptions.NewLine (validated to "\n" or "\r\n") changes the
        // line ending; otherwise XmlWriterSettings keeps the platform default as before.
        var newLine = FileEncodingScope.CurrentWriteNewLine;
        if (newLine != null)
            settings.NewLineChars = newLine;

        return settings;
    }

    /// <summary>String route (<see cref="GenerateString(ElectronicDataSheet)"/>): the declaration follows <see cref="TextFileIo.GetOutputEncoding"/>.</summary>
    internal static string SerializeDocument(XDocument doc)
    {
        using var sb = new StringBuilderWriter();
        using (var writer = XmlWriter.Create(sb, CreateWriterSettings(async: false)))
        {
            doc.Save(writer);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Stream route shared by XDD and XDC. The <see cref="XmlWriter"/> serializes into a buffer
    /// with the encoding from <see cref="TextFileIo.GetOutputEncoding"/> (it emits the matching
    /// declaration itself and keeps its XML context, so characters the encoding cannot represent
    /// are still escaped). The buffer is copied to <paramref name="stream"/> only after that
    /// succeeds, so a content error such as an invalid XML character leaves the stream unchanged.
    /// The bytes match <see cref="SerializeDocument(XDocument)"/>. The stream stays open.
    /// </summary>
    internal static void SerializeDocument(XDocument doc, Stream stream)
    {
        var bytes = SerializeToBuffer(doc);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    /// <summary>Asynchronous variant of <see cref="SerializeDocument(XDocument, Stream)"/>.</summary>
    internal static async Task SerializeDocumentAsync(XDocument doc, Stream stream, CancellationToken cancellationToken)
    {
        var bytes = SerializeToBuffer(doc);
        cancellationToken.ThrowIfCancellationRequested();
#if NET10_0_OR_GREATER
        await stream.WriteAsync(bytes.AsMemory(), cancellationToken).ConfigureAwait(false);
#else
        await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
#endif
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Fully serializes <paramref name="doc"/> in memory. <see cref="ArgumentException"/> from
    /// <see cref="XmlWriter"/> (invalid characters and similar content errors) is reported as a
    /// document-section failure and never reaches the caller stream.
    /// </summary>
    private static byte[] SerializeToBuffer(XDocument doc)
    {
        try
        {
            using var buffer = new MemoryStream();
            using (var writer = XmlWriter.Create(buffer, CreateWriterSettings(async: false)))
            {
                doc.Save(writer);
            }

            return buffer.ToArray();
        }
        catch (ArgumentException ex)
        {
            throw CreateDocumentException(ex);
        }
    }

    private static XddWriteException CreateDocumentException(Exception inner)
        => new("Failed to write section [Document]", inner)
        {
            SectionName = "Document"
        };

    /// <summary>Helper to write XML to a StringBuilder.</summary>
    private sealed class StringBuilderWriter : System.IO.TextWriter
    {
        private readonly StringBuilder _sb = new();

        public override Encoding Encoding => TextFileIo.GetOutputEncoding();

        public override void Write(char value) => _sb.Append(value);
        public override void Write(string? value) => _sb.Append(value);
        public override void Write(char[] buffer, int index, int count) =>
            _sb.Append(buffer, index, count);

        public override string ToString() => _sb.ToString();
    }

    private static readonly XName ProfileName =
        XddNames.Child(XddNames.ProfileContainer, "ISO15745Profile");

    private static readonly XName ProfileBodyName =
        XddNames.Child(ProfileName, "ProfileBody");

    private static readonly XName ApplicationLayersName =
        XddNames.ChildOfType(XddNames.NetworkProfileBodyType, "ApplicationLayers");

    private static readonly XName CanOpenObjectListName =
        XddNames.Child(ApplicationLayersName, "CANopenObjectList");

    private static readonly XName CanOpenObjectName =
        XddNames.Child(CanOpenObjectListName, "CANopenObject");

    private static readonly XName NetworkManagementName =
        XddNames.ChildOfType(XddNames.NetworkProfileBodyType, "NetworkManagement");

    private static string ToXddPdoMappingAttribute(PdoMappingMode mode) => mode switch
    {
        PdoMappingMode.No => "no",
        PdoMappingMode.Default => "default",
        PdoMappingMode.Optional => "optional",
        PdoMappingMode.Tpdo => "TPDO",
        PdoMappingMode.Rpdo => "RPDO",
        _ => "no"
    };

    private static void ThrowIfNull(object? value, string parameterName)
    {
        if (value == null)
            throw new ArgumentNullException(parameterName);
    }
}
