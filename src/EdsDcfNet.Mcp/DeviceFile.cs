namespace EdsDcfNet.Mcp;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using ModelContextProtocol;

/// <summary>The file formats the server reads, detected from the file extension.</summary>
public enum DeviceFileFormat
{
    /// <summary>CiA 306 Electronic Data Sheet (<c>.eds</c>).</summary>
    Eds,

    /// <summary>CiA 306 Device Configuration File (<c>.dcf</c>).</summary>
    Dcf,

    /// <summary>CiA 311 XML Device Description (<c>.xdd</c>).</summary>
    Xdd,

    /// <summary>CiA 311 XML Device Configuration (<c>.xdc</c>).</summary>
    Xdc,
}

/// <summary>A device description or configuration read from disk.</summary>
/// <param name="Path">Full path of the file.</param>
/// <param name="Format">Format detected from the extension.</param>
/// <param name="DeviceInfo">The <c>[DeviceInfo]</c> data.</param>
/// <param name="ObjectDictionary">The object dictionary.</param>
/// <param name="Commissioning">Commissioning data; only configurations (DCF, XDC) have it.</param>
/// <param name="Model">The <see cref="ElectronicDataSheet"/> or <see cref="DeviceConfigurationFile"/> read.</param>
public sealed record DeviceFile(
    string Path,
    DeviceFileFormat Format,
    DeviceInfo DeviceInfo,
    ObjectDictionary ObjectDictionary,
    DeviceCommissioning? Commissioning,
    object Model)
{
    /// <summary>Runs the EdsDcfNet model validator on the file read.</summary>
    public IReadOnlyList<ValidationIssue> ValidateModel() => ValidateModel(CanOpenValidationOptions.Default);

    internal IReadOnlyList<ValidationIssue> ValidateModel(CanOpenValidationOptions options) =>
        Model is ElectronicDataSheet eds ? CanOpenFile.Validate(eds, options) : CanOpenFile.Validate((DeviceConfigurationFile)Model, options);

    /// <summary>The configured node-ID, when the file is a configuration that states a valid one (1..127).</summary>
    public byte? NodeId => Commissioning is { NodeId: >= 1 and <= 127, IsNodeIdAssumed: false } c ? c.NodeId : null;

    /// <summary>Detects the format of <paramref name="path"/> from its extension.</summary>
    /// <exception cref="McpException">The extension is not .eds, .dcf, .xdd or .xdc.</exception>
    public static DeviceFileFormat DetectFormat(string path) =>
        System.IO.Path.GetExtension(path).ToUpperInvariant() switch
        {
            ".EDS" => DeviceFileFormat.Eds,
            ".DCF" => DeviceFileFormat.Dcf,
            ".XDD" => DeviceFileFormat.Xdd,
            ".XDC" => DeviceFileFormat.Xdc,
            _ => throw new McpException(
                "Unsupported file '" + path + "'. Expected a .eds, .dcf, .xdd or .xdc file."),
        };

    /// <summary>Returns the full path of an existing file.</summary>
    /// <exception cref="McpException">The path is empty or the file does not exist.</exception>
    public static string ResolveExisting(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new McpException("A file path is required.");
        }

        var full = System.IO.Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw new McpException("File not found: " + full);
        }

        return full;
    }

    /// <summary>Reads a device file. Reader errors are reported as <see cref="McpException"/>.</summary>
    public static DeviceFile Load(string path) => Load(path, null);

    internal static DeviceFile Load(string path, List<ParseDiagnostic>? xmlDiagnostics, CanOpenFdReadOptions? read = null)
    {
        var full = ResolveExisting(path);
        var format = DetectFormat(full);
        try
        {
            switch (format)
            {
                case DeviceFileFormat.Eds:
                case DeviceFileFormat.Xdd:
                    var eds = format == DeviceFileFormat.Eds ? CanOpenFile.Eds.ReadFile(full) : ReadXml(CanOpenFile.Xdd.ReadFileWithDiagnostics(full, read));
                    return new DeviceFile(full, format, eds.DeviceInfo, eds.ObjectDictionary, null, eds);
                default:
                    var dcf = format == DeviceFileFormat.Dcf ? CanOpenFile.Dcf.ReadFile(full) : ReadXml(CanOpenFile.Xdc.ReadFileWithDiagnostics(full, read));
                    return new DeviceFile(full, format, dcf.DeviceInfo, dcf.ObjectDictionary, dcf.DeviceCommissioning, dcf);
            }
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Xml.XmlException)
        {
            throw new McpException("Cannot read '" + full + "': " + ex.Message, ex);
        }

        T ReadXml<T>(CanOpenReadResult<T> result)
        {
            xmlDiagnostics?.AddRange(result.Diagnostics);
            return result.Model;
        }
    }
}
