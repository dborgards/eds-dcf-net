namespace EdsDcfNet;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;

/// <summary>
/// DCF-focused read/write operations for CiA DS 306 Device Configuration Files.
/// Access via <see cref="CanOpenFile.Dcf"/>.
/// </summary>
public sealed class DcfCanOpenOperations : FormatCanOpenOperations<DeviceConfigurationFile>
{
    internal static DcfCanOpenOperations Instance { get; } = new();

    /// <summary>
    /// Reports known cross-format omissions and reductions before writing DCF.
    /// This read-only check neither serializes nor validates the model.
    /// </summary>
    /// <param name="dcf">The model to write, including any data retained from another format.</param>
    /// <returns>One diagnostic per affected field, section or subtree. An empty list
    /// does not guarantee a lossless lexical round trip.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance API exposed via CanOpenFile.Dcf.")]
    public IReadOnlyList<WriteDiagnostic> GetWriteDiagnostics(DeviceConfigurationFile dcf)
    {
        ThrowIfNull(dcf, nameof(dcf));
        return FormatWriteDiagnostics.ForIni(dcf, dcf.ApplicationProcess, dcf.XddPreserved);
    }

    private DcfCanOpenOperations()
        : base(
            (model, options) => CanOpenWriteGuard.EnsureValidForWrite(model, options, IniWriteRules.Apply),
            (filePath, maxInputSize) => new DcfReader().ReadFile(filePath, maxInputSize),
            (filePath, maxInputSize, cancellationToken) =>
                new DcfReader().ReadFileAsync(filePath, maxInputSize, cancellationToken),
            (content, maxInputSize) => new DcfReader().ReadString(content, maxInputSize),
            (stream, maxInputSize) => new DcfReader().ReadStream(stream, maxInputSize),
            (stream, maxInputSize, cancellationToken) =>
                new DcfReader().ReadStreamAsync(stream, maxInputSize, cancellationToken),
            (dcf, filePath) => new DcfWriter().WriteFile(dcf, filePath),
            (dcf, stream) => new DcfWriter().WriteStream(dcf, stream),
            (dcf, filePath, cancellationToken) =>
                new DcfWriter().WriteFileAsync(dcf, filePath, cancellationToken),
            (dcf, stream, cancellationToken) =>
                new DcfWriter().WriteStreamAsync(dcf, stream, cancellationToken),
            dcf => new DcfWriter().GenerateString(dcf),
            (model, options, cancellationToken) => CanOpenWriteGuard.EnsureValidForWriteAsync(
                model,
                options,
                IniWriteRules.Apply,
                cancellationToken))
    {
    }

#pragma warning disable CA1822 // Instance API exposed via CanOpenFile.Dcf.
    /// <summary>
    /// Whether the DCF writer supports the named model key for this object and its current compact layout.
    /// Optional values can still be omitted when unset. Unknown and vendor keys return false.
    /// </summary>
    /// <param name="obj">The object to edit.</param>
    /// <param name="key">Case-insensitive INI key, for example <c>LowLimit</c>.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public bool SupportsObjectKey(CanOpenObject obj, string key)
    {
        ThrowIfNull(obj, nameof(obj));
        ThrowIfNull(key, nameof(key));
        return IniWriterBase.SupportsObjectKey(obj, key, dcf: true);
    }

    /// <summary>
    /// Whether the DCF writer supports the named model key for this sub-index section.
    /// Optional values can still be omitted when unset. Unknown and vendor keys return false.
    /// </summary>
    /// <param name="subObject">The sub-object to edit.</param>
    /// <param name="key">Case-insensitive INI key, for example <c>LowLimit</c>.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public bool SupportsSubObjectKey(CanOpenSubObject subObject, string key)
    {
        ThrowIfNull(subObject, nameof(subObject));
        ThrowIfNull(key, nameof(key));
        return IniWriterBase.SupportsSubObjectKey(subObject, key, dcf: true);
    }

#pragma warning restore CA1822

    /// <summary>
    /// Writes a DCF to disk.
    /// </summary>
    public override void WriteFile(DeviceConfigurationFile dcf, string filePath)
        => base.WriteFile(dcf, filePath);

    /// <summary>
    /// Writes a DCF to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteFile(DeviceConfigurationFile dcf, string filePath, CanOpenWriteOptions? options)
        => base.WriteFile(dcf, filePath, options);

    /// <summary>
    /// Writes a DCF to a stream. The stream is not disposed.
    /// </summary>
    public override void WriteStream(DeviceConfigurationFile dcf, Stream stream)
        => base.WriteStream(dcf, stream);

    /// <summary>
    /// Writes a DCF to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteStream(DeviceConfigurationFile dcf, Stream stream, CanOpenWriteOptions? options)
        => base.WriteStream(dcf, stream, options);

    /// <summary>
    /// Writes a DCF to disk asynchronously.
    /// </summary>
    public override Task WriteFileAsync(
        DeviceConfigurationFile dcf,
        string filePath,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(dcf, filePath, cancellationToken);

    /// <summary>
    /// Writes a DCF to disk asynchronously.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteFileAsync(
        DeviceConfigurationFile dcf,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(dcf, filePath, options, cancellationToken);

    /// <summary>
    /// Writes a DCF to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public override Task WriteStreamAsync(
        DeviceConfigurationFile dcf,
        Stream stream,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(dcf, stream, cancellationToken);

    /// <summary>
    /// Writes a DCF to a stream asynchronously. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteStreamAsync(
        DeviceConfigurationFile dcf,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(dcf, stream, options, cancellationToken);

    /// <summary>
    /// Serializes a DCF to a string.
    /// </summary>
    public override string WriteToString(DeviceConfigurationFile dcf)
        => base.WriteToString(dcf);

    /// <summary>
    /// Serializes a DCF to a string.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override string WriteToString(DeviceConfigurationFile dcf, CanOpenWriteOptions? options)
        => base.WriteToString(dcf, options);

    /// <summary>
    /// Updates an existing DCF text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="dcf"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="dcf">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <returns>
    /// <paramref name="originalText"/> itself when dcf carries no difference to the text; otherwise a copy in
    /// which changed values, added or removed keys and added or removed sections are applied line by line.
    /// </returns>
    /// <remarks>
    /// Since 1.21.0-beta.1, deleting a section also removes the comment block directly above its header.
    /// A blank line separates a preamble from the header.
    /// See <see cref="UpdateString(string, DeviceConfigurationFile, CanOpenWriteOptions?)"/> for the rules.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="dcf"/> is <see langword="null"/>.</exception>
    /// <exception cref="DcfWriteException">
    /// <c>CompactSubObj</c> would recreate a member removed from a reader-expanded object. Reduce or clear the template first.
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, DeviceConfigurationFile dcf)
        => UpdateString(originalText, dcf, options: null);

    /// <summary>
    /// Updates an existing DCF text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="dcf"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="dcf">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <param name="options">
    /// Write options. <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> validates <paramref name="dcf"/>
    /// exactly as <see cref="WriteToString(DeviceConfigurationFile, CanOpenWriteOptions?)"/> does.
    /// <see cref="CanOpenWriteOptions.Encoding"/> does not apply to a string.
    /// <see cref="CanOpenWriteOptions.NewLine"/> is used only to end the lines of a text that has no
    /// line ending of its own; otherwise inserted lines take the line ending of the line they follow.
    /// </param>
    /// <returns>
    /// <paramref name="originalText"/> itself when dcf carries no difference to the text; otherwise the updated text.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The text is read with the defaults of <see cref="FormatCanOpenOperations{TModel}.ReadString"/> and written
    /// back in canonical form; the same is done for <paramref name="dcf"/>. Only the semantic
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
    /// <para>
    /// A <c>NodeID</c> outside 1..127 that <paramref name="originalText"/> already carries (the lenient reader
    /// accepts it) does not stop the update, so the file can be edited and the node id corrected. Changing the
    /// node id to another out-of-range value throws <see cref="DcfWriteException"/>, as a normal write does.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="dcf"/> is <see langword="null"/>.</exception>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    /// <exception cref="EdsParseException"><paramref name="originalText"/> is rejected by the reader (the exception <c>ReadString</c> throws).</exception>
    /// <exception cref="DcfWriteException">
    /// <c>CompactSubObj</c> would recreate a member removed from a reader-expanded object. Reduce or clear the template first.
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, DeviceConfigurationFile dcf, CanOpenWriteOptions? options)
    {
        return UpdateIniText(
            originalText,
            dcf,
            options,
            nameof(dcf),
            Writers.IniNameAliases.Dcf,
            static (message, inner) => new DcfWriteException(message, inner!),
            // Only a number the text states is accepted: an empty NodeID is read as 0, but the text has no 0.
            static original => original.DeviceCommissioning.IsNodeIdAssumed || CanOpenNodeId.IsInRange(original.DeviceCommissioning.NodeId)
                ? null
                : Writers.OutOfRangeNodeIdScope.Enter(original.DeviceCommissioning.NodeId));
    }
}
