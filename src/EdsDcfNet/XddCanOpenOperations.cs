namespace EdsDcfNet;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;

/// <summary>
/// XDD-focused read/write operations for CiA 311 XML Device Descriptions.
/// Access via <see cref="CanOpenFile.Xdd"/>.
/// </summary>
/// <remarks>
/// The default write is tolerant. <c>fileCreationDate</c> (required by the schema) is written only
/// for a valid <see cref="EdsFileInfo.CreationDate"/>, so a model without one produces a document that
/// is not schema-valid, as does an empty object dictionary. A date or time that is not valid is omitted.
/// With <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> these cases throw
/// <see cref="ModelValidationException"/>. <see cref="EdsFileInfo.CreationTime"/> and
/// <see cref="EdsFileInfo.ModificationTime"/> are written as <c>xsd:time</c>: an <c>xsd:time</c> value
/// unchanged, the EDS form <c>hh:mmAM/PM</c> converted to <c>HH:mm:ss</c>.
/// </remarks>
public sealed class XddCanOpenOperations : FormatCanOpenOperations<ElectronicDataSheet>
{
    internal static XddCanOpenOperations Instance { get; } = new();

    /// <summary>
    /// Reports known cross-format omissions and reductions before writing XDD.
    /// This read-only check neither serializes nor validates the model.
    /// </summary>
    /// <param name="xdd">The model to write, including any data retained from another format.</param>
    /// <returns>One diagnostic per affected field, section or subtree. An empty list
    /// does not guarantee a lossless lexical round trip.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance API exposed via CanOpenFile.Xdd.")]
    public IReadOnlyList<WriteDiagnostic> GetWriteDiagnostics(ElectronicDataSheet xdd)
    {
        ThrowIfNull(xdd, nameof(xdd));
        return FormatWriteDiagnostics.ForXml(xdd, xdd.ApplicationProcess);
    }

    private XddCanOpenOperations()
        : base(
            (model, options) => CanOpenWriteGuard.EnsureValidForXmlWrite(model, options, XmlWriteRules.Apply),
            (filePath, maxInputSize) => new XddReader().ReadFile(filePath, maxInputSize),
            (filePath, maxInputSize, cancellationToken) =>
                new XddReader().ReadFileAsync(filePath, maxInputSize, cancellationToken),
            (content, maxInputSize) => new XddReader().ReadString(content, maxInputSize),
            (stream, maxInputSize) => new XddReader().ReadStream(stream, maxInputSize),
            (stream, maxInputSize, cancellationToken) =>
                new XddReader().ReadStreamAsync(stream, maxInputSize, cancellationToken),
            (xdd, filePath) => new XddWriter().WriteFile(xdd, filePath),
            (xdd, stream) => new XddWriter().WriteStream(xdd, stream),
            (xdd, filePath, cancellationToken) =>
                new XddWriter().WriteFileAsync(xdd, filePath, cancellationToken),
            (xdd, stream, cancellationToken) =>
                new XddWriter().WriteStreamAsync(xdd, stream, cancellationToken),
            xdd => new XddWriter().GenerateString(xdd),
            (model, options, cancellationToken) => CanOpenWriteGuard.EnsureValidForXmlWriteAsync(
                model,
                options,
                XmlWriteRules.Apply,
                cancellationToken))
    {
    }

    /// <summary>
    /// Writes an XDD to disk.
    /// </summary>
    public override void WriteFile(ElectronicDataSheet xdd, string filePath)
        => base.WriteFile(xdd, filePath);

    /// <summary>
    /// Writes an XDD to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteFile(ElectronicDataSheet xdd, string filePath, CanOpenWriteOptions? options)
        => base.WriteFile(xdd, filePath, options);

    /// <summary>
    /// Writes an XDD to a stream. The stream is not disposed.
    /// </summary>
    public override void WriteStream(ElectronicDataSheet xdd, Stream stream)
        => base.WriteStream(xdd, stream);

    /// <summary>
    /// Writes an XDD to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteStream(ElectronicDataSheet xdd, Stream stream, CanOpenWriteOptions? options)
        => base.WriteStream(xdd, stream, options);

    /// <summary>
    /// Writes an XDD to disk asynchronously.
    /// </summary>
    public override Task WriteFileAsync(
        ElectronicDataSheet xdd,
        string filePath,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(xdd, filePath, cancellationToken);

    /// <summary>
    /// Writes an XDD to disk asynchronously.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteFileAsync(
        ElectronicDataSheet xdd,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(xdd, filePath, options, cancellationToken);

    /// <summary>
    /// Writes an XDD to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public override Task WriteStreamAsync(
        ElectronicDataSheet xdd,
        Stream stream,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(xdd, stream, cancellationToken);

    /// <summary>
    /// Writes an XDD to a stream asynchronously. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteStreamAsync(
        ElectronicDataSheet xdd,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(xdd, stream, options, cancellationToken);

    /// <summary>
    /// Serializes an XDD to a string.
    /// </summary>
    public override string WriteToString(ElectronicDataSheet xdd)
        => base.WriteToString(xdd);

    /// <summary>
    /// Serializes an XDD to a string.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override string WriteToString(ElectronicDataSheet xdd, CanOpenWriteOptions? options)
        => base.WriteToString(xdd, options);

    /// <summary>Applies changes to the original XDD text, retaining untouched XML verbatim.</summary>
    public string UpdateString(string originalText, ElectronicDataSheet xdd)
        => UpdateString(originalText, xdd, options: null);

    /// <summary>
    /// Updates the source text of a XDD model. An unchanged model returns the same string.
    /// Attribute edits retain their quotes. New attributes go at the end of the start tag.
    /// New children precede the next surviving sibling in writer order, or go at the end.
    /// Removed elements lose their own markup. The caller handles encoding and the byte-order mark.
    /// </summary>
    /// <param name="originalText">Decoded XML accepted by the default reader.</param>
    /// <param name="xdd">The edited model.</param>
    /// <param name="options">Write validation and fallback line ending for new content.</param>
    /// <exception cref="ArgumentNullException">The text or model is null.</exception>
    /// <exception cref="EdsParseException">The original XML cannot be read.</exception>
    /// <exception cref="ModelValidationException">Requested validation failed.</exception>
    /// <exception cref="XddWriteException">Writing failed, identity edits conflict,
    /// or the result cannot reproduce the canonical model, edited access types or default values.</exception>
    public string UpdateString(string originalText, ElectronicDataSheet xdd, CanOpenWriteOptions? options)
        => UpdateXmlText(this, originalText, xdd, options, nameof(xdd), XddReader.ReadString,
            static (message, inner) => new XddWriteException(message, inner!));

    /// <summary>
    /// Imports a CANopen FD XDD and emits normalized XML with an explicit embedded file name.
    /// Inspect the returned losses before saving. This does not resolve node-relative values
    /// or validate the communication profile.
    /// </summary>
    /// <param name="originalText">Source FD XML, including supported legacy conventions.</param>
    /// <param name="fileName">A conforming XDD file name without a directory.</param>
    public CanOpenFdExport ExportCanonicalString(string originalText, string fileName)
        => Canonicalize(ReadStringWithDiagnostics(originalText), fileName);

    /// <summary>Attempts canonical FD export and returns XML only after strict re-import,
    /// model validation and any requested offline schema check. Inspect losses before saving.</summary>
    /// <param name="originalText">Source FD XML, including supported legacy conventions.</param>
    /// <param name="fileName">The embedded file name without a directory.</param>
    /// <param name="schema">Optional offline CiA 1311-1 Annex A schema.</param>
    public CanOpenFdStrictExport ExportStrictString(string originalText, string fileName, CanOpenFdSchema? schema = null)
        => ExportStrictString(originalText, fileName, schema, CanOpenValidationOptions.Strict);

    /// <summary>Performs strict FD export with extra device profile and service-role checks.
    /// Errors block XML output. Inspect <see cref="CanOpenFdStrictExport.ModelWarnings"/> for incomplete profile coverage.</summary>
    /// <param name="originalText">Source FD XML, including supported legacy conventions.</param>
    /// <param name="fileName">The embedded file name without a directory.</param>
    /// <param name="schema">Optional offline CiA 1311-1 Annex A schema, or null.</param>
    /// <param name="validationOptions">Select CheckFdProfiles, FdProfileOverride and FdRoles.
    /// Classic validation switches have no effect on FD XML.</param>
    /// <exception cref="ArgumentException">Compatibility mode, a zero profile override or undefined roles were requested.</exception>
    public CanOpenFdStrictExport ExportStrictString(string originalText, string fileName,
        CanOpenFdSchema? schema, CanOpenValidationOptions validationOptions)
        => CanOpenFdExportWriter.ExportStrict(() => ReadStringWithDiagnostics(originalText),
            input => Canonicalize(input, fileName), ReadString, CanOpenFile.Validate, schema, validationOptions);

    private CanOpenFdExport Canonicalize(CanOpenReadResult<ElectronicDataSheet> input, string fileName)
        => CanOpenFdExportWriter.Export(input, fileName,
            model => WriteToString(model), static message => new XddWriteException(message));

    /// <summary>
    /// Applies targeted edits to a CANopen FD XDD while retaining existing legacy names,
    /// dummy declarations, absent creation dates, 256-entry objects and untouched source text.
    /// The result can still be non-conformant.
    /// </summary>
    /// <param name="originalText">The unmodified XML.</param>
    /// <param name="xdd">The edited model read from that XML.</param>
    /// <exception cref="XddWriteException">The document is not FD or the edit cannot be verified.</exception>
    public string UpdateCompatibleString(string originalText, ElectronicDataSheet xdd)
        => UpdateXmlText(this, originalText, xdd, null, nameof(xdd), XddReader.ReadString,
            static (message, inner) => new XddWriteException(message, inner!), compatibleFd: true);
}
