namespace EdsDcfNet.Compatibility;

using System.Runtime.CompilerServices;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>
/// Compares two revisions of a device description and rates what each change means for those who
/// use the device: is the candidate still compatible with the baseline?
/// </summary>
/// <remarks>
/// <para>
/// The object dictionary and the entries of <c>[DeviceInfo]</c> are compared, on the model, so the
/// order of sections and the notation of numbers do not count. File information, comments, modules,
/// dynamic channels, tools, the commissioning data and entries the library does not interpret are
/// not compared.
/// </para>
/// <para>
/// The result says what can be read from the files. A device can change its behaviour without any
/// change in its description.
/// </para>
/// </remarks>
public static class CanOpenCompatibility
{
    /// <summary>Rates the changes between two device descriptions (EDS or XDD).</summary>
    /// <param name="baseline">The revision that is in use.</param>
    /// <param name="candidate">The revision that is to replace it.</param>
    /// <param name="cancellationToken">Cancels the comparison between two objects.</param>
    /// <returns>One finding for each change: <c>[DeviceInfo]</c> first, then the objects by index and sub-index.</returns>
    public static IReadOnlyList<CompatibilityFinding> Compare(
        ElectronicDataSheet baseline,
        ElectronicDataSheet candidate,
        CancellationToken cancellationToken = default)
        => Compare(NotNull(baseline), NotNull(candidate), false, null, cancellationToken);

    /// <summary>
    /// Rates the changes between two configurations (DCF or XDC). Configured values are compared too,
    /// and the PDOs and COB-IDs are those that are configured. When both state a node-ID, a
    /// <c>$NODEID</c> formula counts with its value for that node.
    /// </summary>
    /// <param name="baseline">The configuration that is in use.</param>
    /// <param name="candidate">The configuration that is to replace it.</param>
    /// <param name="cancellationToken">Cancels the comparison between two objects.</param>
    /// <returns>One finding for each change: <c>[DeviceInfo]</c> first, then the objects by index and sub-index.</returns>
    public static IReadOnlyList<CompatibilityFinding> Compare(
        DeviceConfigurationFile baseline,
        DeviceConfigurationFile candidate,
        CancellationToken cancellationToken = default)
        => Compare(NotNull(baseline), NotNull(candidate), true, NodeIdsOf(baseline.DeviceCommissioning, candidate.DeviceCommissioning), cancellationToken);

    private static List<CompatibilityFinding> Compare(
        ICanOpenFileModel baseline,
        ICanOpenFileModel candidate,
        bool configured,
        (byte Before, byte After)? nodeIds,
        CancellationToken cancellationToken)
    {
        var findings = new List<CompatibilityFinding>();
        DeviceInfoCompatibility.Compare(baseline.DeviceInfo, candidate.DeviceInfo, findings);
        new ObjectCompatibility(baseline.ObjectDictionary, candidate.ObjectDictionary, configured, nodeIds, findings).Compare(cancellationToken);
        return findings;
    }

    // Null unless both configurations are for a certain node.
    private static (byte Before, byte After)? NodeIdsOf(DeviceCommissioning before, DeviceCommissioning after)
        => IsStated(before) && IsStated(after) ? (before.NodeId, after.NodeId) : null;

    private static bool IsStated(DeviceCommissioning commissioning)
        => !commissioning.IsNodeIdAssumed && CanOpenNodeId.IsInRange(commissioning.NodeId);

    private static T NotNull<T>(T? model, [CallerArgumentExpression(nameof(model))] string? name = null)
        where T : class
        => model ?? throw new ArgumentNullException(name);
}
