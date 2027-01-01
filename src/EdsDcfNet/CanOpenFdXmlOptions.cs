namespace EdsDcfNet;

using EdsDcfNet.Validation;

/// <summary>CANopen FD XDD/XDC read options.</summary>
public sealed class CanOpenFdReadOptions : CanOpenFileOptions
{
    /// <summary>Limit strict reading and schema checks to CANopen FD XML in mixed XDD/XDC batches.
    /// The default keeps strict reading and explicit schema selection applicable to every XML input.</summary>
    public bool ApplyToFdOnly { get; init; }

    /// <summary>Optional local Annex A schema. Checks the original XML before legacy normalization.</summary>
    public CanOpenFdSchema? Schema { get; init; }

    /// <summary>Load the schema on the first applicable XML document when <see cref="Schema"/>
    /// is absent. With <see cref="ApplyToFdOnly"/>, classic input never triggers this loader.</summary>
    public Lazy<CanOpenFdSchema>? DeferredSchema { get; init; }
}

/// <summary>CANopen FD XDD/XDC write options.</summary>
public sealed class CanOpenFdWriteOptions : CanOpenWriteOptions
{
    /// <summary>Optional local Annex A schema. Checks the output independently of model validation.</summary>
    public CanOpenFdSchema? Schema { get; init; }
}
