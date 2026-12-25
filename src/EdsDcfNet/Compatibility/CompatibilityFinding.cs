namespace EdsDcfNet.Compatibility;

using System.Globalization;

/// <summary>What a change between two revisions of a device description means for those who use the device.</summary>
public enum CompatibilityImpact
{
    /// <summary>Text for people, or something that does not change what the device does on the bus.</summary>
    Editorial,

    /// <summary>The device can do more than before; whatever worked keeps working.</summary>
    Extension,

    /// <summary>It depends on the use of the device whether the change matters.</summary>
    Review,

    /// <summary>Something that worked with the baseline no longer works.</summary>
    Breaking,
}

/// <summary>Who is affected by a change.</summary>
[Flags]
public enum CompatibilityAudience
{
    /// <summary>Nobody in particular.</summary>
    None = 0,

    /// <summary>The program of the controller that talks to the device.</summary>
    ControlProgram = 1,

    /// <summary>Configurations that exist already, such as the DCF of a machine.</summary>
    ExistingConfigurations = 2,

    /// <summary>Whoever puts a machine with the device into operation.</summary>
    Commissioning = 4,

    /// <summary>Whoever replaces or diagnoses the device in the field.</summary>
    Service = 8,

    /// <summary>The manufacturer, who maintains the description and its documentation.</summary>
    Manufacturer = 16,
}

/// <summary>One rule that rates a change.</summary>
/// <param name="Id">Stable rule code, for example <c>CMP006</c>.</param>
/// <param name="Impact">What the change means. A rule always has the same impact.</param>
/// <param name="Title">Short name of the change.</param>
/// <param name="Reason">One sentence on why the change is rated as it is.</param>
/// <param name="Affected">Who is affected.</param>
public sealed record CompatibilityRule(
    string Id,
    CompatibilityImpact Impact,
    string Title,
    string Reason,
    CompatibilityAudience Affected);

/// <summary>One rated change between a baseline and a candidate.</summary>
/// <param name="Rule">The rule that rates the change.</param>
/// <param name="Index">Index of the object; <see langword="null"/> for an entry of <c>[DeviceInfo]</c> or <c>[DummyUsage]</c>.</param>
/// <param name="SubIndex">Sub-index; <see langword="null"/> for the object itself.</param>
/// <param name="Name">Name of the object, from the candidate when it has the object; the section for its entries.</param>
/// <param name="Attribute">
/// The attribute that changed, as an EDS spells it, or <c>ObjectList</c> for the list an object is in;
/// <see langword="null"/> when an object or sub-object was added or removed.
/// </param>
/// <param name="Baseline">What the baseline says; empty when it says nothing.</param>
/// <param name="Candidate">What the candidate says; empty when it says nothing.</param>
public sealed record CompatibilityFinding(
    CompatibilityRule Rule,
    ushort? Index,
    byte? SubIndex,
    string Name,
    string? Attribute,
    string Baseline,
    string Candidate)
{
    /// <summary>What the change means.</summary>
    public CompatibilityImpact Impact => Rule.Impact;

    /// <summary><c>0x1018</c> or <c>0x1018:01</c>; empty for an entry of a section that is no object.</summary>
    public string Address
        => Index is null ? string.Empty
            : SubIndex is null ? string.Format(CultureInfo.InvariantCulture, "0x{0:X4}", Index)
            : string.Format(CultureInfo.InvariantCulture, "0x{0:X4}:{1:X2}", Index, SubIndex);

    /// <summary>The change without its rating, for example <c>DataType UNSIGNED16 -> UNSIGNED32</c>.</summary>
    public string Change
        => Attribute is null
            ? Rule.Title
            : Attribute + " " + Shown(Baseline) + " -> " + Shown(Candidate);

    /// <summary>Formats the finding as a single line.</summary>
    public string ToDisplayString()
        => Impact.ToString().ToLowerInvariant() + " " + Rule.Id + " "
            + (Index is null ? "[" + Name + "]" : Address + " " + Name) + ": " + Change + ". " + Rule.Reason;

    private static string Shown(string value) => value.Length > 0 ? value : "(none)";
}
