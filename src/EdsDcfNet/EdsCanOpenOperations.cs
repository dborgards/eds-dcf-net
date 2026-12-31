namespace EdsDcfNet;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;
using System.Globalization;

/// <summary>
/// EDS-focused read/write operations for CiA DS 306 Electronic Data Sheets.
/// Access via <see cref="CanOpenFile.Eds"/>.
/// </summary>
#pragma warning disable CA1822 // Instance API exposed via CanOpenFile.Eds entry point.
public sealed class EdsCanOpenOperations : FormatCanOpenOperations<ElectronicDataSheet>
{
    internal static EdsCanOpenOperations Instance { get; } = new();

    /// <summary>
    /// Reports known cross-format omissions and reductions before writing EDS.
    /// This read-only check neither serializes nor validates the model.
    /// </summary>
    /// <param name="eds">The model to write, including any data retained from another format.</param>
    /// <returns>One diagnostic per affected field, section or subtree. An empty list
    /// does not guarantee a lossless lexical round trip.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance API exposed via CanOpenFile.Eds.")]
    public IReadOnlyList<WriteDiagnostic> GetWriteDiagnostics(ElectronicDataSheet eds)
    {
        ThrowIfNull(eds, nameof(eds));
        return FormatWriteDiagnostics.ForIni(eds, eds.ApplicationProcess, eds.XddPreserved);
    }

    private EdsCanOpenOperations()
        : base(
            (model, options) => CanOpenWriteGuard.EnsureValidForWrite(model, options, IniWriteRules.Apply),
            (filePath, maxInputSize) => new EdsReader().ReadFile(filePath, maxInputSize),
            (filePath, maxInputSize, cancellationToken) =>
                new EdsReader().ReadFileAsync(filePath, maxInputSize, cancellationToken),
            (content, maxInputSize) => new EdsReader().ReadString(content, maxInputSize),
            (stream, maxInputSize) => new EdsReader().ReadStream(stream, maxInputSize),
            (stream, maxInputSize, cancellationToken) =>
                new EdsReader().ReadStreamAsync(stream, maxInputSize, cancellationToken),
            (eds, filePath) => new EdsWriter().WriteFile(eds, filePath),
            (eds, stream) => new EdsWriter().WriteStream(eds, stream),
            (eds, filePath, cancellationToken) =>
                new EdsWriter().WriteFileAsync(eds, filePath, cancellationToken),
            (eds, stream, cancellationToken) =>
                new EdsWriter().WriteStreamAsync(eds, stream, cancellationToken),
            eds => new EdsWriter().GenerateString(eds),
            (model, options, cancellationToken) => CanOpenWriteGuard.EnsureValidForWriteAsync(
                model,
                options,
                IniWriteRules.Apply,
                cancellationToken))
    {
    }

    /// <summary>
    /// Whether the EDS writer supports the named model key for this object and its current compact layout.
    /// Optional values can still be omitted when unset. Unknown and vendor keys return false.
    /// </summary>
    /// <param name="obj">The object to edit.</param>
    /// <param name="key">Case-insensitive INI key, for example <c>LowLimit</c>.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public bool SupportsObjectKey(CanOpenObject obj, string key)
    {
        ThrowIfNull(obj, nameof(obj));
        ThrowIfNull(key, nameof(key));
        return IniWriterBase.SupportsObjectKey(obj, key, dcf: false);
    }

    /// <summary>
    /// Whether the EDS writer supports the named model key for this sub-index section.
    /// Optional values can still be omitted when unset. Unknown and vendor keys return false.
    /// </summary>
    /// <param name="subObject">The sub-object to edit.</param>
    /// <param name="key">Case-insensitive INI key, for example <c>LowLimit</c>.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public bool SupportsSubObjectKey(CanOpenSubObject subObject, string key)
    {
        ThrowIfNull(subObject, nameof(subObject));
        ThrowIfNull(key, nameof(key));
        return IniWriterBase.SupportsSubObjectKey(subObject, key, dcf: false);
    }

    /// <summary>
    /// Converts an EDS to a DCF with specified commissioning parameters and an explicit timestamp.
    /// </summary>
    /// <param name="eds">The EDS to convert</param>
    /// <param name="nodeId">Node ID for the device</param>
    /// <param name="timestamp">Timestamp used for generated FileInfo creation date/time fields.</param>
    /// <param name="baudrate">Baudrate in kbit/s (default: 250)</param>
    /// <param name="nodeName">Optional node name</param>
    /// <remarks>
    /// The timestamp is formatted with invariant culture as <c>MM-dd-yyyy</c> for
    /// <c>CreationDate</c> and <c>hh:mmtt</c> for <c>CreationTime</c>; no timezone
    /// conversion is applied. The generated <c>Description</c> names the source EDS file; when the
    /// EDS has no <c>FileName</c> it is <c>DCF generated from EDS</c>.
    /// </remarks>
    /// <returns>A new DeviceConfigurationFile</returns>
    public DeviceConfigurationFile ConvertToDcf(
        ElectronicDataSheet eds,
        byte nodeId,
        DateTime timestamp,
        ushort baudrate = 250,
        string? nodeName = null)
    {
        if (!CanOpenNodeId.IsInRange(nodeId))
            throw new ArgumentOutOfRangeException(
                nameof(nodeId),
                nodeId,
                "CANopen Node-ID must be in range " + CanOpenNodeId.RangeDescription + ".");

        if (eds.DeviceInfo.Fd != null)
            throw new InvalidOperationException("CANopen FD cannot be represented in a CiA 306 DCF.");

        var dcf = new DeviceConfigurationFile
        {
            FileInfo = new EdsFileInfo
            {
                FileName = Path.ChangeExtension(eds.FileInfo.FileName, ".dcf"),
                FileVersion = eds.FileInfo.FileVersion,
                FileRevision = (byte)Math.Min(eds.FileInfo.FileRevision + 1, byte.MaxValue),
                EdsVersion = eds.FileInfo.EdsVersion,
                Description = string.IsNullOrWhiteSpace(eds.FileInfo.FileName)
                    ? "DCF generated from EDS"
                    : $"DCF generated from {eds.FileInfo.FileName.Trim()}",
                CreationDate = timestamp.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture),
                CreationTime = timestamp.ToString("hh:mmtt", CultureInfo.InvariantCulture),
                CreatedBy = "EdsDcfNet Library",
                LastEds = eds.FileInfo.FileName
            },
            DeviceInfo = ModelCloner.CloneDeviceInfo(eds.DeviceInfo),
            DeviceCommissioning = new DeviceCommissioning
            {
                NodeId = nodeId,
                Baudrate = baudrate,
                NodeName = nodeName ?? eds.DeviceInfo.ProductName + "_Node" + nodeId.ToString(CultureInfo.InvariantCulture),
                NetNumber = 1,
                NetworkName = "CANopen Network",
                CANopenManager = false
            },
            ObjectDictionary = ModelCloner.CloneObjectDictionary(eds.ObjectDictionary),
            Comments = ModelCloner.CloneComments(eds.Comments),
            DynamicChannels = ModelCloner.CloneDynamicChannels(eds.DynamicChannels),
            ApplicationProcess = ModelCloner.CloneApplicationProcess(eds.ApplicationProcess),
            XddPreserved = ModelCloner.CloneXddPreserved(eds.XddPreserved)
        };

        dcf.SupportedModules.AddRange(ModelCloner.CloneSupportedModules(eds.SupportedModules));
        dcf.Tools.AddRange(ModelCloner.CloneTools(eds.Tools));
        foreach (var kvp in ModelCloner.CloneAdditionalSections(eds.AdditionalSections))
            dcf.AdditionalSections[kvp.Key] = kvp.Value;
        ModelCloner.CopyAdditionalSectionOrder(eds, dcf);
        foreach (var kvp in ModelCloner.CloneSectionRemainingEntries(eds.SectionRemainingEntries))
            dcf.SectionRemainingEntries[kvp.Key] = kvp.Value;

        // Unmapped [FileInfo] entries travel with the file; the DCF writer skips LastEDS,
        // which the conversion sets from the source file name.
        ModelCloner.CopyFileInfoRemainingEntries(eds.FileInfo, dcf.FileInfo);
        ModelCloner.CopyFileVersionText(eds.FileInfo, dcf.FileInfo);

        // Without a source file name there is no derived LastEDS. A kept, non-empty LastEDS
        // entry of the EDS then becomes the property. An empty one stays a kept entry, which
        // the DCF writer outputs while the property is empty.
        if (string.IsNullOrEmpty(dcf.FileInfo.LastEds)
            && dcf.FileInfo.RemainingEntries.TryGetValue("LastEDS", out var retainedLastEds)
            && !string.IsNullOrEmpty(retainedLastEds))
        {
            dcf.FileInfo.LastEds = retainedLastEds;
            dcf.FileInfo.RemainingEntries.Remove("LastEDS");
        }

        // EDS stores DCF-only keywords in RemainingEntries. Move them onto the
        // properties so a commissioned value assigned after conversion is the
        // only copy written.
        foreach (var obj in dcf.ObjectDictionary.Objects.Values)
            ModelCloner.AdoptDcfKeywords(obj);

        return dcf;
    }

    /// <summary>
    /// Converts an EDS to a DCF with specified commissioning parameters.
    /// </summary>
    /// <param name="eds">The EDS to convert</param>
    /// <param name="nodeId">Node ID for the device</param>
    /// <param name="baudrate">Baudrate in kbit/s (default: 250)</param>
    /// <param name="nodeName">Optional node name</param>
    /// <remarks>
    /// Uses <see cref="DateTime.UtcNow"/> for generated FileInfo date/time fields.
    /// Use <see cref="ConvertToDcf(ElectronicDataSheet, byte, DateTime, ushort, string?)"/> for fully deterministic output.
    /// </remarks>
    /// <returns>A new DeviceConfigurationFile</returns>
    public DeviceConfigurationFile ConvertToDcf(
        ElectronicDataSheet eds,
        byte nodeId,
        ushort baudrate = 250,
        string? nodeName = null)
        => ConvertToDcf(eds, nodeId, DateTime.UtcNow, baudrate, nodeName);

    /// <summary>
    /// Writes an EDS to disk.
    /// </summary>
    public override void WriteFile(ElectronicDataSheet eds, string filePath)
        => base.WriteFile(eds, filePath);

    /// <summary>
    /// Writes an EDS to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteFile(ElectronicDataSheet eds, string filePath, CanOpenWriteOptions? options)
        => base.WriteFile(eds, filePath, options);

    /// <summary>
    /// Writes an EDS to a stream. The stream is not disposed.
    /// </summary>
    public override void WriteStream(ElectronicDataSheet eds, Stream stream)
        => base.WriteStream(eds, stream);

    /// <summary>
    /// Writes an EDS to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteStream(ElectronicDataSheet eds, Stream stream, CanOpenWriteOptions? options)
        => base.WriteStream(eds, stream, options);

    /// <summary>
    /// Writes an EDS to disk asynchronously.
    /// </summary>
    public override Task WriteFileAsync(
        ElectronicDataSheet eds,
        string filePath,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(eds, filePath, cancellationToken);

    /// <summary>
    /// Writes an EDS to disk asynchronously.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteFileAsync(
        ElectronicDataSheet eds,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(eds, filePath, options, cancellationToken);

    /// <summary>
    /// Writes an EDS to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public override Task WriteStreamAsync(
        ElectronicDataSheet eds,
        Stream stream,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(eds, stream, cancellationToken);

    /// <summary>
    /// Writes an EDS to a stream asynchronously. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteStreamAsync(
        ElectronicDataSheet eds,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(eds, stream, options, cancellationToken);

    /// <summary>
    /// Serializes an EDS to a string.
    /// </summary>
    public override string WriteToString(ElectronicDataSheet eds)
        => base.WriteToString(eds);

    /// <summary>
    /// Serializes an EDS to a string.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override string WriteToString(ElectronicDataSheet eds, CanOpenWriteOptions? options)
        => base.WriteToString(eds, options);

    /// <summary>
    /// Updates an existing EDS text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="eds"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="eds">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <returns>
    /// <paramref name="originalText"/> itself when eds carries no difference to the text; otherwise a copy in
    /// which changed values, added or removed keys and added or removed sections are applied line by line.
    /// </returns>
    /// <remarks>
    /// Since 1.21.0-beta.1, deleting a section also removes the comment block directly above its header.
    /// A blank line separates a preamble from the header.
    /// See <see cref="UpdateString(string, ElectronicDataSheet, CanOpenWriteOptions?)"/> for the rules.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="eds"/> is <see langword="null"/>.</exception>
    /// <exception cref="EdsWriteException">
    /// <c>CompactSubObj</c> would recreate a member removed from a reader-expanded object. Reduce or clear the template first.
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, ElectronicDataSheet eds)
        => UpdateString(originalText, eds, options: null);

    /// <summary>
    /// Updates an existing EDS text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="eds"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="eds">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <param name="options">
    /// Write options. <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> validates <paramref name="eds"/>
    /// exactly as <see cref="WriteToString(ElectronicDataSheet, CanOpenWriteOptions?)"/> does.
    /// <see cref="CanOpenWriteOptions.Encoding"/> does not apply to a string.
    /// <see cref="CanOpenWriteOptions.NewLine"/> is used only to end the lines of a text that has no
    /// line ending of its own; otherwise inserted lines take the line ending of the line they follow.
    /// </param>
    /// <returns>
    /// <paramref name="originalText"/> itself when eds carries no difference to the text; otherwise the updated text.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The text is read with the defaults of <see cref="FormatCanOpenOperations{TModel}.ReadString"/> and written
    /// back in canonical form; the same is done for <paramref name="eds"/>. Only the semantic
    /// difference of the two canonical texts is applied to <paramref name="originalText"/>: sections and keys are
    /// matched case-insensitively, a different order of sections or keys is not a difference.
    /// Everything else stays byte for byte: comments, blank lines, order, hex spelling (<c>0x00000001</c> stays),
    /// key and section casing, white space, unknown content and mixed line endings.
    /// </para>
    /// <list type="bullet">
    /// <item><description>A changed value replaces only the value part of its line. A key the text does not contain
    /// (the writer emits defaults the file left out) is inserted like an added key.</description></item>
    /// <item><description>A removed key loses its line. An added key is inserted after the nearest preceding key of its
    /// section that the text contains, else directly after the section header.</description></item>
    /// <item><description>A removed section loses its immediately preceding comment block, header and body.
    /// A blank line separates a preamble from the header. Comments attached to the next header stay.
    /// Version 1.20.0 kept the preceding block. Since 1.21.0-beta.1 it goes with the removed section.
    /// Changing an object index removes the old section and writes a new one without carrying over its comments.
    /// </description></item>
    /// <item><description>An added section goes after the nearest preceding section that the text contains, else at the end;
    /// it is preceded by a blank line when the text separates its sections that way.</description></item>
    /// <item><description>Inserted lines use the line ending of the neighbouring line. A text without a final line
    /// ending stays without one when lines are appended at its end.</description></item>
    /// <item><description>For duplicate keys the last occurrence (the one the reader uses) is edited; duplicate sections
    /// are one section, as in the reader.</description></item>
    /// <item><description>A section or key that the reader accepts in a spelling the writer renames is found by its canonical name
    /// and edited under its own spelling; only inserted lines use the canonical spelling. Such spellings are
    /// <c>Dummy1</c> for <c>Dummy0001</c> in <c>[DummyUsage]</c>, module sections with leading zeros (<c>[M01SubExt06100]</c>)
    /// and, in a DCF, <c>[DeviceCommissioning]</c> for <c>[DeviceComissioning]</c>.</description></item>
    /// </list>
    /// <para>
    /// The method works on text: the caller owns bytes, encoding and byte-order mark and passes the decoded text
    /// without a leading U+FEFF (the byte-order mark is not part of the content; a text that starts with it is not
    /// accepted by the reader). There are no file or stream overloads.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="eds"/> is <see langword="null"/>.</exception>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    /// <exception cref="EdsParseException"><paramref name="originalText"/> is rejected by the reader (the exception <c>ReadString</c> throws).</exception>
    /// <exception cref="EdsWriteException">
    /// <c>CompactSubObj</c> would recreate a member removed from a reader-expanded object. Reduce or clear the template first.
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, ElectronicDataSheet eds, CanOpenWriteOptions? options)
    {
        return UpdateIniText(
            originalText,
            eds,
            options,
            nameof(eds),
            IniNameAliases.Eds,
            static (message, inner) => new EdsWriteException(message, inner!));
    }
}
#pragma warning restore CA1822
