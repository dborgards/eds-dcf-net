namespace EdsDcfNet.Diagnostics;

/// <summary>How the target format represents a piece of source data.</summary>
public enum WriteDiagnosticKind
{
    /// <summary>The target has no corresponding field.</summary>
    Omitted,

    /// <summary>The target keeps only a less specific representation.</summary>
    Reduced
}

/// <summary>A known cross-format loss reported by a format entry point's GetWriteDiagnostics method.</summary>
public sealed class WriteDiagnostic
{
    internal WriteDiagnostic(WriteDiagnosticKind kind, string path, string message)
    {
        Kind = kind;
        Path = path;
        Message = message;
    }

    /// <summary>The type of loss.</summary>
    public WriteDiagnosticKind Kind { get; }

    /// <summary>Model path or location of retained XML. List positions are zero-based.</summary>
    public string Path { get; }

    /// <summary>Explanation suitable for display. Use the kind and path for programmatic decisions.</summary>
    public string Message { get; }
}
