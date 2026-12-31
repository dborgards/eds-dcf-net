namespace EdsDcfNet.Tests.Infrastructure;

using System.Xml;
using System.Xml.Schema;

/// <summary>
/// Validates XDD/XDC documents against the normative CiA 311 v1.1.0 schema kept
/// under <c>Fixtures/Schemas/cia-311</c> (see the NOTICE.md there for origin
/// and the two documented changes against the delivered files).
/// </summary>
/// <remarks>
/// The schemas declare <c>elementFormDefault="unqualified"</c>: globally
/// declared elements (for example <c>ISO15745ProfileContainer</c>,
/// <c>DeviceIdentity</c>, <c>CANopenObjectList</c>) belong to
/// <see cref="TargetNamespace"/>, locally declared ones (for example
/// <c>ProfileHeader</c>, <c>ProfileBody</c>, <c>CANopenObject</c>) to no
/// namespace. A document that qualifies every element is as invalid as one
/// that qualifies none.
/// </remarks>
internal static class Cia311Schema
{
    internal const string TargetNamespace = "http://www.canopen.org/xml/1.1";

    internal const string NetworkProfileSchemaFile = "ProfileBody_Network_CANopen.xsd";

    internal static readonly string SchemaDirectory = Path.Combine("Fixtures", "Schemas", "cia-311");

    // Both profile-body schemas include ISO15745ProfileContainer.xsd and
    // CommonElements.xsd; XmlSchemaSet de-duplicates those by source URI.
    private static readonly string[] EntryFiles =
    {
        "ProfileBody_Device_CANopen.xsd",
        NetworkProfileSchemaFile,
    };

    private static readonly Lazy<XmlSchemaSet> Compiled = new(() => XmlSchemaFixture.Compile(SchemaDirectory, EntryFiles));

    /// <summary>The compiled schema set; compiles once per test run.</summary>
    internal static XmlSchemaSet SchemaSet => Compiled.Value;

    /// <summary>
    /// Validates an XML document given as text and returns every schema error
    /// and warning. An empty list means the document is schema-valid.
    /// </summary>
    internal static IReadOnlyList<string> Validate(string xml)
    {
        using var text = new StringReader(xml);
        return XmlSchemaFixture.Validate(SchemaSet, settings => XmlReader.Create(text, settings));
    }

    /// <summary>
    /// Validates an XML file and returns every schema error and warning. The
    /// file is decoded by the XML reader, so a BOM or declared encoding applies.
    /// </summary>
    internal static IReadOnlyList<string> ValidateFile(string path)
        => XmlSchemaFixture.Validate(SchemaSet, settings => XmlReader.Create(path, settings));
}
