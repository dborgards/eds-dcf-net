namespace EdsDcfNet;

using EdsDcfNet.Validation;

/// <summary>CANopen FD XDD/XDC read options.</summary>
public sealed class CanOpenFdReadOptions : CanOpenFileOptions
{
    /// <summary>Optional local Annex A schema. Checks the original XML before legacy normalization.</summary>
    public CanOpenFdSchema? Schema { get; init; }
}

/// <summary>CANopen FD XDD/XDC write options.</summary>
public sealed class CanOpenFdWriteOptions : CanOpenWriteOptions
{
    /// <summary>Optional local Annex A schema. Checks the output independently of model validation.</summary>
    public CanOpenFdSchema? Schema { get; init; }
}
