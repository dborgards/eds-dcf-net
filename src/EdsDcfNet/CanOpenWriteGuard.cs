namespace EdsDcfNet;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;

/// <summary>
/// Shared pre-write validation for format-specific operations entry points.
/// </summary>
internal static class CanOpenWriteGuard
{
    internal static void EnsureValidForWrite<T>(T model, CanOpenWriteOptions? options)
        => EnsureValidForWrite(model, options, formatRules: null);

    internal static void EnsureValidForWrite<T>(
        T model,
        CanOpenWriteOptions? options,
        Action<object, List<ValidationIssue>>? formatRules)
    {
        if (!ShouldValidateBeforeWrite(options))
            return;

        ValidateKnownModel(model, options!.ValidationOptions, formatRules, options.AllowWarnings);
    }

    internal static Task EnsureValidForWriteAsync<T>(
        T model,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
        => EnsureValidForWriteAsync(model, options, formatRules: null, cancellationToken);

    internal static Task EnsureValidForWriteAsync<T>(
        T model,
        CanOpenWriteOptions? options,
        Action<object, List<ValidationIssue>>? formatRules,
        CancellationToken cancellationToken)
    {
        if (!ShouldValidateBeforeWrite(options))
            return Task.CompletedTask;

        return ValidateKnownModelAsync(model, options!.ValidationOptions, formatRules, options.AllowWarnings, cancellationToken);
    }

    internal static void EnsureValidForXmlWrite<T>(
        T model,
        CanOpenWriteOptions? options,
        Action<object, List<ValidationIssue>>? formatRules)
    {
        if (!ShouldValidateBeforeWrite(options))
            return;

        ValidateKnownModel(model, XmlValidationOptions(options!.ValidationOptions), formatRules, options.AllowWarnings);
    }

    internal static Task EnsureValidForXmlWriteAsync<T>(
        T model,
        CanOpenWriteOptions? options,
        Action<object, List<ValidationIssue>>? formatRules,
        CancellationToken cancellationToken)
    {
        if (!ShouldValidateBeforeWrite(options))
            return Task.CompletedTask;

        return ValidateKnownModelAsync(
            model,
            XmlValidationOptions(options!.ValidationOptions),
            formatRules,
            options.AllowWarnings,
            cancellationToken);
    }

    internal static bool ShouldValidateBeforeWrite(CanOpenWriteOptions? options) =>
        options?.ValidateBeforeWrite == true;

    internal static CanOpenValidationOptions? XmlValidationOptions(CanOpenValidationOptions? options)
    {
        options ??= CanOpenValidationOptions.Default;
        return new CanOpenValidationOptions
        {
            WritingXml = true,
            FdRoles = options.FdRoles,
            FdCompatibility = options.FdCompatibility,
            CheckFdProfiles = options.CheckFdProfiles,
            FdProfileOverride = options.FdProfileOverride,
            CheckSubNumberCount = options.CheckSubNumberCount,
            CheckValueRanges = options.CheckValueRanges,
            RequireMandatoryEntries = options.RequireMandatoryEntries,
            CheckObjectListRanges = options.CheckObjectListRanges,
        };
    }

    private static void ValidateKnownModel<T>(
        T model,
        CanOpenValidationOptions? validationOptions,
        Action<object, List<ValidationIssue>>? formatRules,
        bool allowWarnings)
    {
        ThrowIfNull(model, nameof(model));

        var shared = ValidateShared(model!, validationOptions);
        ApplyFormatRules(model!, shared, formatRules, allowWarnings);
    }

    private static Task ValidateKnownModelAsync<T>(
        T model,
        CanOpenValidationOptions? validationOptions,
        Action<object, List<ValidationIssue>>? formatRules,
        bool allowWarnings,
        CancellationToken cancellationToken)
    {
        ThrowIfNull(model, nameof(model));
        EnsureSupportedModel(model);

        return ValidateAndApplyAsync(model, validationOptions, formatRules, allowWarnings, cancellationToken);
    }

    private static async Task ValidateAndApplyAsync<T>(
        T model,
        CanOpenValidationOptions? validationOptions,
        Action<object, List<ValidationIssue>>? formatRules,
        bool allowWarnings,
        CancellationToken cancellationToken)
    {
        var shared = await ValidateSharedAsync(model!, validationOptions, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        ApplyFormatRules(model!, shared, formatRules, allowWarnings);
    }

    private static IReadOnlyList<ValidationIssue> ValidateShared<T>(T model, CanOpenValidationOptions? options)
    {
        return model switch
        {
            ElectronicDataSheet eds => CanOpenFile.Validate(eds, options),
            DeviceConfigurationFile dcf => CanOpenFile.Validate(dcf, options),
            NodelistProject cpj => CanOpenFile.Validate(cpj),
            _ => throw new ArgumentException(
                "Unsupported model type: " + model!.GetType().Name,
                nameof(model))
        };
    }

    private static Task<IReadOnlyList<ValidationIssue>> ValidateSharedAsync(
        object model,
        CanOpenValidationOptions? options,
        CancellationToken cancellationToken)
    {
        return model switch
        {
            ElectronicDataSheet eds => CanOpenFile.ValidateAsync(eds, options, cancellationToken),
            DeviceConfigurationFile dcf => CanOpenFile.ValidateAsync(dcf, options, cancellationToken),
            NodelistProject cpj => CanOpenFile.ValidateAsync(cpj, cancellationToken),
            _ => throw new ArgumentException(
                "Unsupported model type: " + model.GetType().Name,
                nameof(model))
        };
    }

    private static void ApplyFormatRules(
        object model,
        IReadOnlyList<ValidationIssue> shared,
        Action<object, List<ValidationIssue>>? formatRules,
        bool allowWarnings)
    {
        var issues = new List<ValidationIssue>(shared);
        formatRules?.Invoke(model, issues);

        // With AllowWarnings only errors block the write, and the exception lists just those.
        if (allowWarnings)
            issues.RemoveAll(issue => issue.Severity == ValidationSeverity.Warning);

        if (issues.Count > 0)
            throw new ModelValidationException(issues);
    }

    private static void EnsureSupportedModel(object? model)
    {
        if (model is ElectronicDataSheet or DeviceConfigurationFile or NodelistProject)
            return;

        throw new ArgumentException(
            "Unsupported model type: " + model!.GetType().Name,
            nameof(model));
    }

    private static void ThrowIfNull(object? value, string paramName)
    {
        if (value is null)
            throw new ArgumentNullException(paramName);
    }
}
