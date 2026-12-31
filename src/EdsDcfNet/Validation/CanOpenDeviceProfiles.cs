namespace EdsDcfNet.Validation;

/// <summary>
/// Tells which objects the device profile of an EDS or DCF requires, which it allows, and which of
/// them the file has.
/// </summary>
/// <remarks>
/// The answer comes from the rules that <see cref="CanOpenIniValidationOptions.IncludeProfileValidation"/>
/// runs: every object reported as <c>PRF001.object-missing</c> is in the description as required and
/// not present, and no other object with a single index is. Sub-indices are not described.
/// </remarks>
public static class CanOpenDeviceProfiles
{
    /// <summary>Gets the numbers of the profiles that have a rule set, in ascending order.</summary>
    public static IReadOnlyList<ushort> Supported { get; } = Array.AsReadOnly(new ushort[] { 401, 402, 404, 406, 408, 410, 450 });

    /// <summary>Describes the profile objects of EDS or DCF source text.</summary>
    /// <param name="text">Complete INI source text.</param>
    /// <param name="format">INI dialect of the text.</param>
    /// <param name="profileNumberOverride">
    /// A profile number to use instead of the declared one, like
    /// <see cref="CanOpenIniValidationOptions.ProfileNumberOverride"/>.
    /// </param>
    /// <param name="cancellationToken">Token observed while scanning and evaluating the input.</param>
    /// <returns>The required and optional objects for the declared device type and capabilities.</returns>
    public static CanOpenProfileDescription DescribeString(
        string text,
        CanOpenIniFormat format,
        ushort? profileNumberOverride = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(text);
        using var reader = new StringReader(text);
        return Describe(reader, "<memory>", format, profileNumberOverride, cancellationToken);
    }

    /// <summary>Describes the profile objects of an EDS or DCF file.</summary>
    /// <param name="filePath">Path of the file to read.</param>
    /// <param name="format">INI dialect of the file; it is not inferred from the extension.</param>
    /// <param name="profileNumberOverride">
    /// A profile number to use instead of the declared one, like
    /// <see cref="CanOpenIniValidationOptions.ProfileNumberOverride"/>.
    /// </param>
    /// <param name="cancellationToken">Token observed while scanning and evaluating the input.</param>
    /// <returns>The required and optional objects for the declared device type and capabilities.</returns>
    public static CanOpenProfileDescription DescribeFile(
        string filePath,
        CanOpenIniFormat format,
        ushort? profileNumberOverride = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(filePath);
        using var reader = File.OpenText(filePath);
        return Describe(reader, filePath, format, profileNumberOverride, cancellationToken);
    }

    private static CanOpenProfileDescription Describe(
        TextReader reader, string sourceName, CanOpenIniFormat format, ushort? profileNumberOverride, CancellationToken cancellationToken)
    {
        if (format is not (CanOpenIniFormat.Eds or CanOpenIniFormat.Dcf))
            throw new ArgumentOutOfRangeException(nameof(format));

        var findings = new List<IniValidationIssue>();
        var document = RawIniDocument.Parse(reader, sourceName, findings, cancellationToken);
        findings.Clear();
        var description = new ProfileDescription(document);
        new ProfileChecker(sourceName, document, format == CanOpenIniFormat.Dcf, findings, cancellationToken, description)
            .Run(profileNumberOverride);
        return new(description.Objects, !findings.Any(f => f.Code == "PRF004"));
    }

    private static void ThrowIfNull(
        object? value,
        [System.Runtime.CompilerServices.CallerArgumentExpression("value")] string parameterName = "")
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(value, parameterName);
#else
        if (value is null)
            throw new ArgumentNullException(parameterName);
#endif
    }
}
