namespace EdsDcfNet.Diagnostics;

/// <summary>Normalized FD XML, the import diagnostics and the known losses in the export.</summary>
/// <remarks>Schema validity and device semantics require separate validation.</remarks>
public sealed record CanOpenFdExport(string Xml, IReadOnlyList<ParseDiagnostic> ImportDiagnostics,
    IReadOnlyList<WriteDiagnostic> Losses);
