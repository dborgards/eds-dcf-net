namespace EdsDcfNet.Parsers;

using System.Diagnostics.CodeAnalysis;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;

/// <summary>
/// Reader for CiA 311 XDD (XML Device Description) files.
/// </summary>
public class XddReader : IFileReader<ElectronicDataSheet>
{
    /// <summary>
    /// Reads an XDD file from the specified path.
    /// </summary>
    /// <param name="filePath">Path to the XDD file</param>
    /// <param name="maxInputSize">Maximum file size in bytes.</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist</exception>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public ElectronicDataSheet ReadFile(
        string filePath,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"XDD file not found: {filePath}", filePath);

        SecureXmlParser.EnsureFileWithinSizeLimit(filePath, "XDD", maxInputSize);
        // Bounded stream read enforces MaxInputSize while loading (guards TOCTOU
        // if the file grows after the FileInfo.Length pre-check).
        using var stream = SecureXmlParser.OpenFileWithSizeLimit(filePath, "XDD", maxInputSize, useAsync: false);
        var content = SecureXmlParser.ReadDocumentFromStreamWithLimit(stream, "XDD", maxInputSize);
        return ParseXddDocument(content);
    }

    /// <summary>
    /// Reads an XDD file from a stream.
    /// </summary>
    /// <param name="stream">Readable stream containing XDD content.</param>
    /// <param name="maxInputSize">Maximum decoded content length in characters.</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public ElectronicDataSheet ReadStream(
        Stream stream,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
    {
        var content = SecureXmlParser.ReadDocumentFromStreamWithLimit(stream, "XDD", maxInputSize);
        return ParseXddDocument(content);
    }

    /// <summary>
    /// Reads an XDD file from the specified path asynchronously.
    /// </summary>
    /// <param name="filePath">Path to the XDD file</param>
    /// <param name="cancellationToken">Cancellation token for aborting file I/O</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist</exception>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public Task<ElectronicDataSheet> ReadFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
        => ReadFileAsync(filePath, ReaderDefaults.DefaultMaxInputSize, cancellationToken);

    /// <summary>
    /// Reads an XDD file from the specified path asynchronously.
    /// </summary>
    /// <param name="filePath">Path to the XDD file</param>
    /// <param name="maxInputSize">Maximum file size in bytes.</param>
    /// <param name="cancellationToken">Cancellation token for aborting file I/O</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist</exception>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public async Task<ElectronicDataSheet> ReadFileAsync(
        string filePath,
        long maxInputSize,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"XDD file not found: {filePath}", filePath);

        SecureXmlParser.EnsureFileWithinSizeLimit(filePath, "XDD", maxInputSize);
        // Bounded stream read enforces MaxInputSize while loading (guards TOCTOU
        // if the file grows after the FileInfo.Length pre-check).
        using var stream = SecureXmlParser.OpenFileWithSizeLimit(filePath, "XDD", maxInputSize, useAsync: true);
        var content = await SecureXmlParser.ReadDocumentFromStreamWithLimitAsync(
            stream,
            "XDD",
            maxInputSize,
            cancellationToken).ConfigureAwait(false);
        return ParseXddDocument(content);
    }

    /// <summary>
    /// Reads an XDD file from a stream asynchronously.
    /// </summary>
    /// <param name="stream">Readable stream containing XDD content.</param>
    /// <param name="cancellationToken">Cancellation token for aborting stream I/O</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public Task<ElectronicDataSheet> ReadStreamAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
        => ReadStreamAsync(stream, ReaderDefaults.DefaultMaxInputSize, cancellationToken);

    /// <summary>
    /// Reads an XDD file from a stream asynchronously.
    /// </summary>
    /// <param name="stream">Readable stream containing XDD content.</param>
    /// <param name="maxInputSize">Maximum decoded content length in characters.</param>
    /// <param name="cancellationToken">Cancellation token for aborting stream I/O</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    public async Task<ElectronicDataSheet> ReadStreamAsync(
        Stream stream,
        long maxInputSize,
        CancellationToken cancellationToken = default)
    {
        var content = await SecureXmlParser.ReadDocumentFromStreamWithLimitAsync(
            stream,
            "XDD",
            maxInputSize,
            cancellationToken).ConfigureAwait(false);
        return ParseXddDocument(content);
    }

    /// <summary>
    /// Reads an XDD from a string.
    /// </summary>
    /// <param name="content">XDD file content as string</param>
    /// <param name="maxInputSize">Maximum decoded content length in characters.</param>
    /// <returns>Parsed ElectronicDataSheet object</returns>
    /// <exception cref="EdsParseException">Thrown when the XDD content is invalid</exception>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Public API — instance method for consistency with EdsReader pattern.")]
    public ElectronicDataSheet ReadString(
        string content,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
    {
        return ReadString(content, maxInputSize, out _);
    }

    /// <summary>Also returns the parsed tree used for text updates. FD models retain it as their XML template.</summary>
    internal static ElectronicDataSheet ReadString(string content, long maxInputSize, out XDocument document)
    {
        document = SecureXmlParser.ParseDocument(content, "XDD", "Failed to parse XDD XML content.", maxInputSize);
        return ParseXddDocument(document);
    }

    private static ElectronicDataSheet ParseXddDocument(XDocument document)
    {
        using var classic = ClassicParsingScope(document);
        return ParseDocument(document, includeActualValues: false).Model;
    }

    // Keep this scope around the entire read, including XDC commissioning.
    internal static IDisposable? ClassicParsingScope(XDocument document)
        => FileEncodingScope.CurrentFdOptions?.ApplyToFdOnly == true
            && document.Root is { } root && root.Name.NamespaceName != XddParsingPrimitives.FdNamespace
            ? StrictParsingScope.Enter(false) : null;

    /// <summary>
    /// Parses an XDocument into an ElectronicDataSheet.
    /// </summary>
    /// <param name="doc">The XDocument to parse</param>
    /// <param name="includeActualValues">If true, actualValue attributes are mapped to ParameterValue</param>
    /// <returns>The model and the same network body for XDC commissioning.</returns>
    internal static (ElectronicDataSheet Model, XElement NetworkBody) ParseDocument(XDocument doc, bool includeActualValues)
    {
        var root = doc.Root;
        if (root == null)
            throw new EdsParseException("XDD document has no root element.");
        var fd = root.Name.NamespaceName == XddParsingPrimitives.FdNamespace;
        var options = FileEncodingScope.CurrentFdOptions;
        if (fd || options?.ApplyToFdOnly != true)
        {
            if (options?.Schema is { } schema)
                schema.Check(doc);
            else if (options?.DeferredSchema is { } deferred)
                (deferred.Value ?? throw new InvalidOperationException("The FD schema loader returned null.")).Check(doc);
        }
        if (fd)
            return CanOpenFdReader.Parse(doc, includeActualValues);

        var profiles = root.Elements()
            .Where(e => e.Name.LocalName == "ISO15745Profile")
            .ToList();

        XElement? deviceProfileBody = null;
        XElement? commNetProfileBody = null;

        foreach (var profile in profiles)
        {
            foreach (var profileBody in profile.Elements().Where(e => e.Name.LocalName == "ProfileBody"))
            {
                var xsiType = XddParsingPrimitives.ProfileBodyType(profileBody);
                if (xsiType == XddNames.DeviceProfileBodyType)
                {
                    if (deviceProfileBody != null)
                    {
                        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
                            Diagnostics.ParseSeverity.Warning,
                            Diagnostics.ParseDiagnosticCodes.XddDuplicateDeviceProfile,
                            path: "ISO15745Profile/ProfileBody",
                            message: "XDD document contains more than one ProfileBody_Device_CANopen; the last occurrence is used."));

                        if (StrictParsingScope.IsEnabled)
                        {
                            throw new EdsParseException(
                                "XDD document contains more than one ProfileBody_Device_CANopen.")
                            {
                                Code = Diagnostics.ParseDiagnosticCodes.XddDuplicateDeviceProfile
                            };
                        }
                    }

                    deviceProfileBody = profileBody;
                }
                else if (xsiType == XddNames.NetworkProfileBodyType)
                {
                    if (commNetProfileBody != null)
                    {
                        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
                            Diagnostics.ParseSeverity.Warning,
                            Diagnostics.ParseDiagnosticCodes.XddDuplicateCommNetProfile,
                            path: "ISO15745Profile/ProfileBody",
                            message: "XDD document contains more than one ProfileBody_CommunicationNetwork_CANopen; the last occurrence is used."));

                        if (StrictParsingScope.IsEnabled)
                        {
                            throw new EdsParseException(
                                "XDD document contains more than one ProfileBody_CommunicationNetwork_CANopen.")
                            {
                                Code = Diagnostics.ParseDiagnosticCodes.XddDuplicateCommNetProfile
                            };
                        }
                    }

                    commNetProfileBody = profileBody;
                }
            }
        }

        if (commNetProfileBody == null)
            throw new EdsParseException("XDD document does not contain a CommunicationNetwork ProfileBody.");

        var eds = new ElectronicDataSheet
        {
            // Only comments with the identifier written by this library; see XddRootComments.
            Comments = Utilities.XddRootComments.Read(doc)
        };

        // Parse FileInfo from device profile body (preferred) or comm-net body
        var fileInfoSource = deviceProfileBody ?? commNetProfileBody;
        eds.FileInfo = XddDeviceProfileParser.ParseFileInfo(fileInfoSource);

        // Parse DeviceIdentity from device profile body
        if (deviceProfileBody != null)
        {
            eds.DeviceInfo = XddDeviceProfileParser.ParseDeviceIdentity(deviceProfileBody);
            eds.ApplicationProcess = XddApplicationProcessParser.ParseApplicationProcess(deviceProfileBody);
        }

        // Parse communication features and object dictionary from comm-net profile body
        XddCommNetProfileParser.ParseCommNetProfile(commNetProfileBody, eds, includeActualValues);

        // Everything the model does not represent is kept for the XDD/XDC writers.
        eds.XddPreserved = XddPreservedContentReader.Read(doc, deviceProfileBody, commNetProfileBody, eds, includeActualValues);

        return (eds, commNetProfileBody);
    }
}
