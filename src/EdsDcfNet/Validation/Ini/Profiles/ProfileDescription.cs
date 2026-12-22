namespace EdsDcfNet.Validation;

/// <summary>
/// Collects which objects the profile rules require or allow while they run, so that a description
/// and the findings come from one evaluation.
/// </summary>
internal sealed class ProfileDescription(RawIniDocument document)
{
    private static readonly IReadOnlyList<ushort> None = Array.Empty<ushort>();
    private readonly SortedDictionary<int, CanOpenProfileObject> _objects = new();
    private readonly HashSet<int> _alternatives = new();

    internal IReadOnlyList<CanOpenProfileObject> Objects => _objects.Values.ToList();

    // The first profile that requires an object names it. A requirement replaces an option.
    internal void Require(ushort profile, int index, IReadOnlyList<ushort>? alternatives = null)
    {
        if (!_objects.TryGetValue(index, out var known) || known.Requirement == CanOpenProfileRequirement.Optional)
            Set(profile, index, CanOpenProfileRequirement.Required, alternatives ?? None);
        foreach (var alternative in alternatives ?? None)
            _alternatives.Add(alternative);
    }

    // The alternatives of a missing object are named by its requirement only.
    internal void Allow(ushort profile, int index)
    {
        if (!_objects.ContainsKey(index) && !_alternatives.Contains(index))
            Set(profile, index, CanOpenProfileRequirement.Optional, None);
    }

    private void Set(ushort profile, int index, CanOpenProfileRequirement requirement, IReadOnlyList<ushort> alternatives)
        => _objects[index] = new((ushort)index, profile, requirement,
            document.Get(ProfileCheckContext.Hex(index)) is not null, alternatives);
}
