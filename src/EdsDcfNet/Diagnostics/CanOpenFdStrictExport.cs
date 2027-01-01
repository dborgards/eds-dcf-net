namespace EdsDcfNet.Diagnostics;

/// <summary>Step that prevented strict FD XML export.</summary>
public enum CanOpenFdExportStage
{
    /// <summary>The source could not be imported.</summary>
    Import,
    /// <summary>The imported model could not be written as canonical FD XML.</summary>
    Canonicalization,
    /// <summary>The strict reader rejected the candidate.</summary>
    Syntax,
    /// <summary>The supplied offline schema rejected the candidate.</summary>
    Schema,
    /// <summary>The exported model failed conformance checks.</summary>
    Model
}

/// <summary>A blocking diagnostic with the original code and path where available.</summary>
public sealed record CanOpenFdExportBlocker(CanOpenFdExportStage Stage, string Message,
    string? Path = null, string? Code = null);

/// <summary>Strict FD export result. Xml is null if any step failed. Review losses even on success.</summary>
/// <remarks>Schema validity is checked only when a schema was supplied. Optional device profile
/// checks and external reference resolution are outside this operation.</remarks>
public sealed record CanOpenFdStrictExport(string? Xml, IReadOnlyList<ParseDiagnostic> ImportDiagnostics,
    IReadOnlyList<WriteDiagnostic> Losses, IReadOnlyList<CanOpenFdExportBlocker> Blockers);
