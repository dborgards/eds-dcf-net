namespace EdsDcfNet.Validation;

using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;

/// <summary>Reusable offline schema check for CiA 1311-1 XDD and XDC documents.</summary>
public sealed class CanOpenFdSchema
{
    private readonly XmlSchemaSet _schemas = new() { XmlResolver = null };

    private CanOpenFdSchema(string directory)
    {
        // Load dependencies first. Only these filenames in the caller's trusted directory
        // are ever opened. Neither schemaLocation nor a document URI selects a resource.
        var files = new Dictionary<string, XmlSchema>(StringComparer.Ordinal);
        const string entry = "CANopenFD_Base.xsd";
        foreach (var file in new[] { "CommonElements.xsd", "ISO15745ProfileContainer.xsd",
            "ProfileBody_Device_CANopenFD.xsd", "ProfileBody_Network_CANopenFD.xsd", entry })
        {
            using var stream = File.OpenRead(Path.Combine(directory, file));
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            });
            // Read only returns null when the callback handles a schema error.
            // Fail throws for every diagnostic, including warnings.
            var schema = XmlSchema.Read(reader, Fail)!;
            if (schema.TargetNamespace != CanOpenFdReader.Ns.NamespaceName)
                throw new XmlSchemaException("Unexpected CANopen FD target namespace in " + file);
            foreach (XmlSchemaExternal reference in schema.Includes)
            {
                if (reference is not XmlSchemaInclude || reference.SchemaLocation == null
                    || !files.TryGetValue(reference.SchemaLocation, out var included))
                    throw new XmlSchemaException("Unsupported schema dependency in " + file);
                reference.Schema = included;
            }
            files.Add(file, schema);
        }

        _schemas.ValidationEventHandler += Fail;
        _schemas.Add(files[entry]);
        _schemas.Compile();
        if (!_schemas.GlobalElements.Contains(new XmlQualifiedName("ISO15745ProfileContainer", CanOpenFdReader.Ns.NamespaceName)))
            throw new XmlSchemaException("Missing CANopen FD root declaration.");

        static void Fail(object? sender, ValidationEventArgs args) => throw args.Exception;
    }

    /// <summary>Compiles the five CiA 1311-1 Annex A files in a trusted local directory.</summary>
    /// <param name="directory">Directory containing the five local XSD files.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> is null.</exception>
    /// <exception cref="ArgumentException">The directory path is invalid.</exception>
    /// <exception cref="IOException">A directory or file is missing or a file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to a schema file is denied.</exception>
    /// <exception cref="XmlException">A schema file contains malformed XML or a prohibited DTD.</exception>
    /// <exception cref="XmlSchemaException">A schema is invalid, uses an unexpected namespace,
    /// references an unsupported dependency or lacks the FD root declaration.</exception>
    public static CanOpenFdSchema Load(string directory) => new(Path.GetFullPath(directory));

    /// <summary>Checks XML independently of legacy parsing or device semantics.</summary>
    /// <exception cref="EdsParseException">The XML is malformed or fails schema validation.</exception>
    public void Validate(string xml)
    {
#if NETSTANDARD2_0
        if (xml == null)
            throw new ArgumentNullException(nameof(xml));
#else
        ArgumentNullException.ThrowIfNull(xml);
#endif
        Check(SecureXmlParser.ParseDocument(xml, "CANopen FD", "Invalid CANopen FD XML."));
    }

    internal void Check(XDocument document)
    {
        if (document.Root?.Name != CanOpenFdReader.Ns + "ISO15745ProfileContainer")
            throw new EdsParseException("Expected a CANopen FD ISO15745ProfileContainer.");
        document.Validate(_schemas, (_, e) =>
            throw new EdsParseException("CANopen FD schema validation failed: " + e.Message, e.Exception));
    }
}
