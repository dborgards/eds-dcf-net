namespace EdsDcfNet.Tests.Infrastructure;

using System.Globalization;
using System.Xml;
using System.Xml.Schema;

/// <summary>Compiles local schema fixtures and validates documents against one protocol at a time.</summary>
internal static class XmlSchemaFixture
{
    internal static List<string> Validate(XmlSchemaSet schemas, Func<XmlReaderSettings, XmlReader> createReader)
    {
        var problems = new List<string>();
        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            Schemas = schemas,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        // Without this flag an element with no matching declaration (for
        // example a root element outside the target namespace) is only a
        // warning and the document would pass silently.
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) => problems.Add(Describe(e));

        using var reader = createReader(settings);
        while (reader.Read())
        {
        }

        return problems;
    }

    internal static XmlSchemaSet Compile(string schemaDirectory, params string[] entryFiles)
    {
        var directory = Path.GetFullPath(schemaDirectory);
        var problems = new List<string>();
        var set = new XmlSchemaSet { XmlResolver = new DirectoryBoundResolver(directory) };
        set.ValidationEventHandler += (_, e) => problems.Add(Describe(e));

        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        foreach (var file in entryFiles)
        {
            using var reader = XmlReader.Create(Path.Combine(directory, file), readerSettings);
            set.Add(null, reader);
        }

        set.Compile();

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                "Schema set did not compile cleanly: " + string.Join(" | ", problems));
        }

        return set;
    }

    private static string Describe(ValidationEventArgs e)
        => string.Format(
            CultureInfo.InvariantCulture,
            "{0} ({1},{2}): {3}",
            e.Severity,
            e.Exception?.LineNumber ?? 0,
            e.Exception?.LinePosition ?? 0,
            e.Message);

    /// <summary>
    /// Resolves <c>xsd:include</c> targets only inside the schema fixture
    /// directory, so schema loading can never reach the network or other files.
    /// </summary>
    private sealed class DirectoryBoundResolver : XmlUrlResolver
    {
        private readonly string _directoryPrefix;

        internal DirectoryBoundResolver(string directory)
        {
            _directoryPrefix = directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (!absoluteUri.IsFile || absoluteUri.IsUnc ||
                !Path.GetFullPath(absoluteUri.LocalPath).StartsWith(_directoryPrefix, StringComparison.Ordinal))
            {
                throw new XmlException("Schema reference outside the fixture directory: " + absoluteUri);
            }

            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }
    }
}
