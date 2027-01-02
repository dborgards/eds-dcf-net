namespace EdsDcfNet;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;

/// <summary>
/// XDC-focused read/write operations for CiA 311 XML Device Configurations.
/// Access via <see cref="CanOpenFile.Xdc"/>.
/// </summary>
/// <remarks>
/// The file attributes follow the same rules as <see cref="XddCanOpenOperations"/>. The required
/// <c>deviceCommissioning</c> attributes <c>nodeName</c>, <c>actualBaudRate</c> and <c>networkName</c>
/// are always written (an empty string is schema-valid). <see cref="DeviceCommissioning.Baudrate"/> of
/// <c>0</c> without a preserved read value gives an empty <c>actualBaudRate</c>, which a validated
/// write rejects.
/// </remarks>
public sealed class XdcCanOpenOperations : FormatCanOpenOperations<DeviceConfigurationFile>
{
    internal static XdcCanOpenOperations Instance { get; } = new();

    /// <summary>
    /// Reports known cross-format omissions and reductions before writing XDC.
    /// This read-only check neither serializes nor validates the model.
    /// </summary>
    /// <param name="xdc">The model to write, including any data retained from another format.</param>
    /// <returns>One diagnostic per affected field, section or subtree. An empty list
    /// does not guarantee a lossless lexical round trip.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance API exposed via CanOpenFile.Xdc.")]
    public IReadOnlyList<WriteDiagnostic> GetWriteDiagnostics(DeviceConfigurationFile xdc)
    {
        ThrowIfNull(xdc, nameof(xdc));
        return FormatWriteDiagnostics.ForXml(xdc, xdc.ApplicationProcess);
    }

    private XdcCanOpenOperations()
        : base(
            (model, options) => CanOpenWriteGuard.EnsureValidForXmlWrite(model, options, XmlWriteRules.Apply),
            (filePath, maxInputSize) => new XdcReader().ReadFile(filePath, maxInputSize),
            (filePath, maxInputSize, cancellationToken) =>
                new XdcReader().ReadFileAsync(filePath, maxInputSize, cancellationToken),
            (content, maxInputSize) => new XdcReader().ReadString(content, maxInputSize),
            (stream, maxInputSize) => new XdcReader().ReadStream(stream, maxInputSize),
            (stream, maxInputSize, cancellationToken) =>
                new XdcReader().ReadStreamAsync(stream, maxInputSize, cancellationToken),
            (xdc, filePath) => new XdcWriter().WriteFile(xdc, filePath),
            (xdc, stream) => new XdcWriter().WriteStream(xdc, stream),
            (xdc, filePath, cancellationToken) =>
                new XdcWriter().WriteFileAsync(xdc, filePath, cancellationToken),
            (xdc, stream, cancellationToken) =>
                new XdcWriter().WriteStreamAsync(xdc, stream, cancellationToken),
            xdc => new XdcWriter().GenerateString(xdc),
            (model, options, cancellationToken) => CanOpenWriteGuard.EnsureValidForXmlWriteAsync(
                model,
                options,
                XmlWriteRules.Apply,
                cancellationToken))
    {
    }

    /// <summary>
    /// Writes an XDC to disk.
    /// </summary>
    public override void WriteFile(DeviceConfigurationFile xdc, string filePath)
        => base.WriteFile(xdc, filePath);

    /// <summary>
    /// Writes an XDC to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteFile(DeviceConfigurationFile xdc, string filePath, CanOpenWriteOptions? options)
        => base.WriteFile(xdc, filePath, options);

    /// <summary>
    /// Writes an XDC to a stream. The stream is not disposed.
    /// </summary>
    public override void WriteStream(DeviceConfigurationFile xdc, Stream stream)
        => base.WriteStream(xdc, stream);

    /// <summary>
    /// Writes an XDC to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override void WriteStream(DeviceConfigurationFile xdc, Stream stream, CanOpenWriteOptions? options)
        => base.WriteStream(xdc, stream, options);

    /// <summary>
    /// Writes an XDC to disk asynchronously.
    /// </summary>
    public override Task WriteFileAsync(
        DeviceConfigurationFile xdc,
        string filePath,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(xdc, filePath, cancellationToken);

    /// <summary>
    /// Writes an XDC to disk asynchronously.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteFileAsync(
        DeviceConfigurationFile xdc,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteFileAsync(xdc, filePath, options, cancellationToken);

    /// <summary>
    /// Writes an XDC to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public override Task WriteStreamAsync(
        DeviceConfigurationFile xdc,
        Stream stream,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(xdc, stream, cancellationToken);

    /// <summary>
    /// Writes an XDC to a stream asynchronously. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override Task WriteStreamAsync(
        DeviceConfigurationFile xdc,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => base.WriteStreamAsync(xdc, stream, options, cancellationToken);

    /// <summary>
    /// Serializes an XDC to a string.
    /// </summary>
    public override string WriteToString(DeviceConfigurationFile xdc)
        => base.WriteToString(xdc);

    /// <summary>
    /// Serializes an XDC to a string.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public override string WriteToString(DeviceConfigurationFile xdc, CanOpenWriteOptions? options)
        => base.WriteToString(xdc, options);

    /// <summary>Applies changes to the original XDC text, retaining untouched XML verbatim.</summary>
    public string UpdateString(string originalText, DeviceConfigurationFile xdc)
        => UpdateString(originalText, xdc, options: null);

    /// <summary>
    /// Updates the source text of a XDC model. An unchanged model returns the same string.
    /// Attribute edits retain their quotes. New attributes go at the end of the start tag.
    /// New children precede the next surviving sibling in writer order, or go at the end.
    /// Removed elements lose their own markup. The caller handles encoding and the byte-order mark.
    /// </summary>
    /// <param name="originalText">Decoded XML accepted by the default reader.</param>
    /// <param name="xdc">The edited model.</param>
    /// <param name="options">Write validation and fallback line ending for new content.</param>
    /// <exception cref="ArgumentNullException">The text or model is null.</exception>
    /// <exception cref="EdsParseException">The original XML cannot be read.</exception>
    /// <exception cref="ModelValidationException">Requested validation failed.</exception>
    /// <exception cref="XdcWriteException">Writing failed, identity edits conflict,
    /// or the result cannot reproduce the canonical model, edited access types or default values.</exception>
    public string UpdateString(string originalText, DeviceConfigurationFile xdc, CanOpenWriteOptions? options)
        => UpdateXmlText(this, originalText, xdc, options, nameof(xdc), XdcReader.ReadString,
            static (message, inner) => new XdcWriteException(message, inner!));

    /// <summary>
    /// Imports a CANopen FD XDC and emits normalized XML with an explicit embedded file name.
    /// Inspect the returned losses before saving. This does not resolve node-relative values
    /// or validate the communication profile.
    /// </summary>
    /// <param name="originalText">Source FD XML, including supported legacy conventions.</param>
    /// <param name="fileName">A conforming XDC file name without a directory.</param>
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

    private CanOpenFdExport Canonicalize(CanOpenReadResult<DeviceConfigurationFile> input, string fileName)
        => CanOpenFdExportWriter.Export(input, fileName,
            model => WriteToString(model), static message => new XdcWriteException(message));

    /// <summary>
    /// Applies targeted edits to a CANopen FD XDC while retaining existing legacy names,
    /// dummy declarations, absent creation dates, 256-entry objects and untouched source text.
    /// The result can still be non-conformant.
    /// </summary>
    /// <param name="originalText">The unmodified XML.</param>
    /// <param name="xdc">The edited model read from that XML.</param>
    /// <exception cref="XdcWriteException">The document is not FD or the edit cannot be verified.</exception>
    public string UpdateCompatibleString(string originalText, DeviceConfigurationFile xdc)
        => UpdateXmlText(this, originalText, xdc, null, nameof(xdc), XdcReader.ReadString,
            static (message, inner) => new XdcWriteException(message, inner!), compatibleFd: true);
}
