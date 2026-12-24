namespace EdsDcfNet.Validation;

/// <summary>Options for <see cref="CanOpenIniValidator"/>.</summary>
public sealed class CanOpenIniValidationOptions
{
    /// <summary>
    /// Gets whether to check supported device-profile declarations in EDS/DCF source text.
    /// Default <see langword="false"/>; this does not change model or validated-write rules.
    /// </summary>
    public bool IncludeProfileValidation { get; init; }

    /// <summary>
    /// Gets an explicit profile number to check instead of the detected number. A value enables
    /// profile validation even when <see cref="IncludeProfileValidation"/> is false.
    /// The declared function bits are retained and a conflicting declaration is reported.
    /// </summary>
    public ushort? ProfileNumberOverride { get; init; }

    /// <summary>Gets options without overrides; validation reports what the overloads without options report.</summary>
    public static CanOpenIniValidationOptions Default { get; } = new();

    /// <summary>
    /// Gets per-rule severity overrides, keyed by rule id (case-insensitive). A value replaces the
    /// severity of every issue of that rule; <see langword="null"/> turns the rule off.
    /// An id that no issue uses has no effect.
    /// </summary>
    public IReadOnlyDictionary<string, IniValidationSeverity?> SeverityOverrides { get; init; } =
        new Dictionary<string, IniValidationSeverity?>();

    /// <summary>
    /// Gets a value indicating whether the file is also loaded with the EdsDcfNet reader and its
    /// <see cref="Diagnostics.ParseDiagnostic"/>s are reported with their own code
    /// (for example <c>INVALID_NODE_ID</c>). A diagnostic without a code is reported as
    /// <c>LIB001</c>, a reader that throws as <c>LIB002</c>. Reader errors stay errors; warnings
    /// and infos become warnings. Default <see langword="false"/>.
    /// </summary>
    public bool IncludeReaderDiagnostics { get; init; }

    /// <summary>
    /// Gets a value indicating whether the loaded model is also checked by
    /// <see cref="CanOpenModelValidator"/> with default options. Issues use
    /// <see cref="ValidationIssue.Code"/>, or <c>LIB003</c> when they have none. Issues on
    /// <c>ObjectDictionary.*</c> paths are not reported: the raw rules cover the object
    /// dictionary in more detail and with line numbers. A reader that throws is reported as
    /// <c>LIB002</c>. Default <see langword="false"/>.
    /// </summary>
    public bool IncludeModelValidation { get; init; }

    /// <summary>
    /// Gets the EDS a DCF is based on. When set, a DCF is also checked against it (rules
    /// <c>REF001</c> to <c>REF009</c>): objects the EDS does not have, other types, access, defaults
    /// and limits, configured values outside the limits of the EDS, another device, revision or
    /// baud rate. It has no effect on an EDS. A DCF the reader cannot load is reported as
    /// <c>LIB002</c>. Default <see langword="null"/>: no such check.
    /// </summary>
    /// <remarks><c>LastEDS</c> of the DCF is not followed; finding the file is up to the caller.</remarks>
    public Models.ElectronicDataSheet? DataSheet { get; init; }

    /// <summary>Gets the name of <see cref="DataSheet"/> in messages, for example its file name.</summary>
    public string? DataSheetName { get; init; }
}
