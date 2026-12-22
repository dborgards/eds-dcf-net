namespace EdsDcfNet.Validation;

/// <summary>Whether a device profile requires an object of a device description.</summary>
public enum CanOpenProfileRequirement
{
    /// <summary>The profile defines the object, and nothing the file declares makes it mandatory.</summary>
    Optional,

    /// <summary>The profile requires the object for what the file declares.</summary>
    Required,
}

/// <summary>An object a device profile requires or allows in a device description.</summary>
public sealed class CanOpenProfileObject
{
    internal CanOpenProfileObject(ushort index, ushort profile, CanOpenProfileRequirement requirement, bool isPresent,
        IReadOnlyList<ushort> alternatives)
    {
        Index = index;
        Profile = profile;
        Requirement = requirement;
        IsPresent = isPresent;
        Alternatives = alternatives;
    }

    /// <summary>Gets the object index, including the offset of the logical device it belongs to.</summary>
    public ushort Index { get; }

    /// <summary>Gets the number of the profile, for example 402.</summary>
    public ushort Profile { get; }

    /// <summary>Gets whether the profile requires the object or only allows it.</summary>
    public CanOpenProfileRequirement Requirement { get; }

    /// <summary>Gets a value indicating whether the file has a section for the object.</summary>
    public bool IsPresent { get; }

    /// <summary>
    /// Gets the indices that satisfy the requirement in place of <see cref="Index"/>. Only a missing
    /// CiA 404 object that can be described in several numeric representations has them; empty otherwise.
    /// </summary>
    public IReadOnlyList<ushort> Alternatives { get; }
}

/// <summary>The objects the device profiles of a file require or allow.</summary>
public sealed class CanOpenProfileDescription
{
    internal CanOpenProfileDescription(IReadOnlyList<CanOpenProfileObject> objects, bool isComplete)
    {
        Objects = objects;
        IsComplete = isComplete;
    }

    /// <summary>
    /// Gets the required and the optional objects, by index. Empty when the file names no profile
    /// that has a rule set.
    /// </summary>
    public IReadOnlyList<CanOpenProfileObject> Objects { get; }

    /// <summary>
    /// Gets a value indicating whether the file says enough to determine every requirement.
    /// <see langword="false"/> exactly when profile validation reports <c>PRF004</c>; then
    /// <see cref="Objects"/> holds what is certain.
    /// </summary>
    public bool IsComplete { get; }
}
