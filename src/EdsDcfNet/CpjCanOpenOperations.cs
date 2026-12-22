namespace EdsDcfNet;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;

/// <summary>
/// CPJ-focused read/write operations for CiA DS 306-3 nodelist projects.
/// Access via <see cref="CanOpenFile.Cpj"/>.
/// </summary>
public sealed class CpjCanOpenOperations : FormatCanOpenOperations<NodelistProject>
{
    internal static CpjCanOpenOperations Instance { get; } = new();

    private CpjCanOpenOperations()
        : base(
            (model, options) => CanOpenWriteGuard.EnsureValidForWrite(model, options, IniWriteRules.Apply),
            (filePath, maxInputSize) => new CpjReader().ReadFile(filePath, maxInputSize),
            (filePath, maxInputSize, cancellationToken) =>
                new CpjReader().ReadFileAsync(filePath, maxInputSize, cancellationToken),
            (content, maxInputSize) => new CpjReader().ReadString(content, maxInputSize),
            (stream, maxInputSize) => new CpjReader().ReadStream(stream, maxInputSize),
            (stream, maxInputSize, cancellationToken) =>
                new CpjReader().ReadStreamAsync(stream, maxInputSize, cancellationToken),
            (cpj, filePath) => new CpjWriter().WriteFile(cpj, filePath),
            (cpj, stream) => new CpjWriter().WriteStream(cpj, stream),
            (cpj, filePath, cancellationToken) =>
                new CpjWriter().WriteFileAsync(cpj, filePath, cancellationToken),
            (cpj, stream, cancellationToken) =>
                new CpjWriter().WriteStreamAsync(cpj, stream, cancellationToken),
            cpj => new CpjWriter().GenerateString(cpj),
            (model, options, cancellationToken) => CanOpenWriteGuard.EnsureValidForWriteAsync(
                model,
                options,
                IniWriteRules.Apply,
                cancellationToken))
    {
    }

    /// <summary>
    /// Writes a CPJ to disk.
    /// </summary>
    public override void WriteFile(NodelistProject cpj, string filePath)
        => base.WriteFile(cpj, filePath);

    /// <summary>
    /// Writes a CPJ to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteFile(NodelistProject cpj, string filePath, CanOpenWriteOptions? options)
        => base.WriteFile(cpj, filePath, options);

    /// <summary>
    /// Writes a CPJ to a stream. The stream is not disposed.
    /// </summary>
    public override void WriteStream(NodelistProject cpj, Stream stream)
        => base.WriteStream(cpj, stream);

    /// <summary>
    /// Writes a CPJ to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteStream(NodelistProject cpj, Stream stream, CanOpenWriteOptions? options)
        => base.WriteStream(cpj, stream, options);

    /// <summary>
    /// Writes a CPJ to disk asynchronously.
    /// </summary>
    public override Task WriteFileAsync(
        NodelistProject cpj,
        string filePath,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(cpj, filePath, cancellationToken);

    /// <summary>
    /// Writes a CPJ to disk asynchronously.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteFileAsync(
        NodelistProject cpj,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(cpj, filePath, options, cancellationToken);

    /// <summary>
    /// Writes a CPJ to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public override Task WriteStreamAsync(
        NodelistProject cpj,
        Stream stream,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(cpj, stream, cancellationToken);

    /// <summary>
    /// Writes a CPJ to a stream asynchronously. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteStreamAsync(
        NodelistProject cpj,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(cpj, stream, options, cancellationToken);

    /// <summary>
    /// Serializes a CPJ to a string.
    /// </summary>
    public override string WriteToString(NodelistProject cpj)
        => base.WriteToString(cpj);

    /// <summary>
    /// Serializes a CPJ to a string.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override string WriteToString(NodelistProject cpj, CanOpenWriteOptions? options)
        => base.WriteToString(cpj, options);

    /// <summary>
    /// Updates an existing CPJ text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="cpj"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="cpj">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <returns>
    /// <paramref name="originalText"/> itself when cpj carries no difference to the text; otherwise a copy in
    /// which changed values, added or removed keys and added or removed sections are applied line by line.
    /// </returns>
    /// <remarks>
    /// Since 1.21.0-beta.1, deleting a section also removes the comment block directly above its header.
    /// A blank line separates a preamble from the header.
    /// See <see cref="UpdateString(string, NodelistProject, CanOpenWriteOptions?)"/> for the rules.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="cpj"/> is <see langword="null"/>.</exception>
    /// <exception cref="CpjWriteException">
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, NodelistProject cpj)
        => UpdateString(originalText, cpj, options: null);

    /// <summary>
    /// Updates an existing CPJ text in place: the result is <paramref name="originalText"/> with
    /// only the lines changed that carry a difference of <paramref name="cpj"/>, instead of a
    /// regenerated file.
    /// </summary>
    /// <param name="originalText">The text as it was read, with its comments, spelling and line endings.</param>
    /// <param name="cpj">The model, usually the one read from <paramref name="originalText"/> and then edited.</param>
    /// <param name="options">
    /// Write options. <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> validates <paramref name="cpj"/>
    /// exactly as <see cref="WriteToString(NodelistProject, CanOpenWriteOptions?)"/> does.
    /// <see cref="CanOpenWriteOptions.Encoding"/> does not apply to a string.
    /// <see cref="CanOpenWriteOptions.NewLine"/> is used only to end the lines of a text that has no
    /// line ending of its own; otherwise inserted lines take the line ending of the line they follow.
    /// </param>
    /// <returns>
    /// <paramref name="originalText"/> itself when cpj carries no difference to the text; otherwise the updated text.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The text is read with the defaults of <see cref="FormatCanOpenOperations{TModel}.ReadString"/> and written
    /// back in canonical form; the same is done for <paramref name="cpj"/>. Only the semantic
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
    /// <exception cref="ArgumentNullException"><paramref name="originalText"/> or <paramref name="cpj"/> is <see langword="null"/>.</exception>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    /// <exception cref="EdsParseException"><paramref name="originalText"/> is rejected by the reader (the exception <c>ReadString</c> throws).</exception>
    /// <exception cref="CpjWriteException">
    /// The updated text would not carry the model: read and written canonically it differs from the canonical text of the model
    /// (the message names the first differing section or key). Some changes cannot be expressed as line edits of a given text,
    /// for example one that needs a section the text spells like another of its sections. <c>WriteToString</c> writes the model
    /// in canonical form in that case. The check is skipped when the model carries no difference to the text.
    /// </exception>
    public string UpdateString(string originalText, NodelistProject cpj, CanOpenWriteOptions? options)
    {
        return UpdateIniText(
            originalText,
            cpj,
            options,
            nameof(cpj),
            Writers.IniNameAliases.None,
            static (message, inner) => new CpjWriteException(message, inner!));
    }
}
