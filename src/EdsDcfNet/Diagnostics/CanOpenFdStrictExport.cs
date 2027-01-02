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
/// <param name="Stage">Step that failed.</param>
/// <param name="Message">Description of the failure.</param>
/// <param name="Path">Optional diagnostic location. This may be an object path or, for malformed
/// XML, a source location such as <c>line 121, position 9</c>. Treat it as display text.</param>
/// <param name="Code">Original diagnostic code, if available.</param>
public sealed record CanOpenFdExportBlocker(CanOpenFdExportStage Stage, string Message,
    string? Path = null, string? Code = null);

/// <summary>Strict FD export result. Xml is null if any step failed. Review losses even on success.</summary>
/// <remarks>Schema validity is checked only when a schema was supplied. Device profile and role
/// checks are opt-in. External references are never resolved.</remarks>
public sealed record CanOpenFdStrictExport(string? Xml, IReadOnlyList<ParseDiagnostic> ImportDiagnostics,
    IReadOnlyList<WriteDiagnostic> Losses, IReadOnlyList<CanOpenFdExportBlocker> Blockers)
{
    /// <summary>Non-blocking findings from validation of the exported model, including unsupported profile editions.</summary>
    public IReadOnlyList<Validation.ValidationIssue> ModelWarnings { get; internal init; } = Array.Empty<Validation.ValidationIssue>();
}
