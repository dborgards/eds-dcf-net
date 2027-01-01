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
/// classic dynamic channels, tools, commissioning data and uninterpreted entries are excluded.
/// For two FD descriptions, the comparison includes network variable channels, units
/// and modification flags.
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

    /// <summary>
    /// Rates the changes between two device descriptions for one node that uses the device: what do
    /// they mean for this configuration?
    /// </summary>
    /// <remarks>
    /// The changes are those of <see cref="Compare(ElectronicDataSheet, ElectronicDataSheet, CancellationToken)"/>;
    /// the rating depends on the values the configuration sets, on its PDOs and SRDOs, its node-ID
    /// and its bit rate. If the node-ID is missing or assumed, formula-dependent frame usage
    /// conservatively includes all possible node-IDs. What a control program does by SDO is in no file: the loss of an object that
    /// the configuration does not use is therefore to be reviewed.
    /// </remarks>
    /// <param name="baseline">The revision the configuration was made for.</param>
    /// <param name="candidate">The revision that is to replace it.</param>
    /// <param name="configuration">The configuration of the node (DCF or XDC).</param>
    /// <param name="cancellationToken">Cancels the comparison between two objects.</param>
    /// <returns>One finding for each change: <c>[DeviceInfo]</c> first, then the objects by index and sub-index.</returns>
    public static IReadOnlyList<CompatibilityFinding> CompareFor(
        ElectronicDataSheet baseline,
        ElectronicDataSheet candidate,
        DeviceConfigurationFile configuration,
        CancellationToken cancellationToken = default)
    {
        var node = NotNull(configuration).DeviceCommissioning;
        var before = Configured(NotNull(baseline));
        var after = Configured(NotNull(candidate));
        var usage = new ConfigurationUsage(before.ObjectDictionary, after.ObjectDictionary, node, before.DeviceInfo.Fd, cancellationToken);
        var findings = Compare(before, after, true, NodeIdsOf(node, node), cancellationToken, usage);
        return findings.ConvertAll(usage.Rate);

        DeviceConfigurationFile Configured(ElectronicDataSheet device) => new()
        {
            DeviceInfo = device.DeviceInfo,
            ObjectDictionary = ConfigurationUsage.Configure(device.ObjectDictionary, baseline.ObjectDictionary, configuration.ObjectDictionary),
        };
    }

    private static List<CompatibilityFinding> Compare(
        ICanOpenFileModel baseline,
        ICanOpenFileModel candidate,
        bool configured,
        (byte Before, byte After)? nodeIds,
        CancellationToken cancellationToken,
        ConfigurationUsage? usage = null)
    {
        var findings = new List<CompatibilityFinding>();
        DeviceInfoCompatibility.Compare(baseline.DeviceInfo, candidate.DeviceInfo, findings);
        new ObjectCompatibility(baseline.ObjectDictionary, candidate.ObjectDictionary, configured, nodeIds, findings, usage).Compare(cancellationToken);
        return findings;
    }

    // Null unless both configurations are for a certain node.
    private static (byte Before, byte After)? NodeIdsOf(DeviceCommissioning before, DeviceCommissioning after)
        => IsStated(before) && IsStated(after) ? (before.NodeId, after.NodeId) : null;

    internal static bool IsStated(DeviceCommissioning commissioning)
        => !commissioning.IsNodeIdAssumed && CanOpenNodeId.IsInRange(commissioning.NodeId);

    private static T NotNull<T>(T? model, [CallerArgumentExpression(nameof(model))] string? name = null)
        where T : class
        => model ?? throw new ArgumentNullException(name);
}
