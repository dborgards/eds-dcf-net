namespace EdsDcfNet;

using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Converts between CiA 1311 descriptions and configurations without changing the source model.</summary>
public static class CanOpenFdConverter
{
    /// <summary>Creates an FD configuration with an explicitly selected advertised bitrate index.</summary>
    public static DeviceConfigurationFile Commission(ElectronicDataSheet description, string fileName,
        byte nodeId, byte bitrateIndex, byte networkId = 1)
    {
        var fd = RequireFd(description);
        if (!CanOpenNodeId.IsInRange(nodeId))
            throw new ArgumentOutOfRangeException(nameof(nodeId));
        if (!fd.Bitrates.Any(rate => CanOpenFdBitrate.Matches(rate.Index, bitrateIndex)))
            throw new ArgumentException("Select an advertised FD bitrate index.", nameof(bitrateIndex));

        var result = new DeviceConfigurationFile
        {
            DeviceCommissioning = new() { NodeId = nodeId, FdBitrateIndex = bitrateIndex, NetNumber = networkId }
        };
        Copy(description, result, fileName);
        result.DeviceInfo.Fd!.Source = CanOpenFdWriter.Build(result, result.DeviceCommissioning);
        return result;
    }

    /// <summary>Lists commissioning and configured object fields that cannot be carried into an XDD.</summary>
    public static IReadOnlyList<string> GetDescriptionLosses(DeviceConfigurationFile configuration)
    {
        var fd = RequireFd(configuration);
        var losses = new List<string>();
        var node = configuration.DeviceCommissioning;
        if (node.FdBitrateIndex.HasValue || !DeviceCommissioningSemantics.IsOmitted(node)
            || node.RemainingEntries.Count != 0 || fd.Source != null &&
            Body(fd.Source, Network).Element(Ns + "NetworkManagement")?.Element(Ns + "deviceCommissioning") != null)
            losses.Add(nameof(configuration.DeviceCommissioning));
        foreach (var (index, obj) in configuration.ObjectDictionary.Objects)
        {
            Add($"0x{index:X4}", obj.ParameterValue, obj.Denotation, obj.ParamRefd);
            foreach (var (key, sub) in obj.SubObjects)
                Add($"0x{index:X4}:{key:X2}", sub.ParameterValue, sub.Denotation, sub.ParamRefd);
        }
        return losses.AsReadOnly();

        void Add(string path, string? value, string? denotation, string? reference)
        {
            if (value != null)
                losses.Add(path + ".actualValue");
            if (denotation != null)
                losses.Add(path + ".denotation");
            if (reference != null)
                losses.Add(path + ".paramRefd");
        }
    }

    /// <summary>Creates a description. Removing commissioning and actual values requires explicit consent.</summary>
    public static ElectronicDataSheet ToDescription(DeviceConfigurationFile configuration, string fileName,
        bool discardConfiguration = false)
    {
        var losses = GetDescriptionLosses(configuration);
        if (!discardConfiguration && losses.Count != 0)
            throw new InvalidOperationException("XDD conversion would discard " + string.Join(", ", losses));

        var result = new ElectronicDataSheet();
        Copy(configuration, result, fileName);
        foreach (var obj in result.ObjectDictionary.Objects.Values)
        {
            obj.ParameterValue = obj.Denotation = obj.ParamRefd = null;
            foreach (var sub in obj.SubObjects.Values)
                sub.ParameterValue = sub.Denotation = sub.ParamRefd = null;
        }
        // Replace the retained XML as well, so later commissioning cannot revive old settings.
        result.DeviceInfo.Fd!.Source = CanOpenFdWriter.Build(result, null);
        return result;
    }

    private static CanOpenFdProfile RequireFd(ICanOpenFileModel model)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(model);
#else
        if (model == null)
            throw new ArgumentNullException(nameof(model));
#endif
        return model.DeviceInfo.Fd ?? throw new ArgumentException("Expected a CANopen FD model.", nameof(model));
    }

    private static void Copy(ICanOpenFileModel source, ICanOpenFileModel target, string fileName)
    {
        var info = source.FileInfo;
        target.FileInfo = new()
        {
            FileName = fileName, FileVersion = info.FileVersion,
            FileRevision = info.FileRevision, EdsVersion = info.EdsVersion, Description = info.Description,
            CreationDateLexical = info.CreationDateLexical, ModificationDateLexical = info.ModificationDateLexical,
            CreationDate = info.CreationDate, CreationTime = info.CreationTime, CreatedBy = info.CreatedBy,
            ModificationDate = info.ModificationDate, ModificationTime = info.ModificationTime,
            ModifiedBy = info.ModifiedBy, LastEds = info.LastEds
        };
        ModelCloner.CopyFileVersionText(info, target.FileInfo);
        ModelCloner.CopyFileInfoRemainingEntries(info, target.FileInfo);
        target.DeviceInfo = ModelCloner.CloneDeviceInfo(source.DeviceInfo);
        target.ObjectDictionary = ModelCloner.CloneObjectDictionary(source.ObjectDictionary);
    }
}
