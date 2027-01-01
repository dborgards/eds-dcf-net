namespace EdsDcfNet;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;
using static EdsDcfNet.Parsers.CanOpenFdReader;

/// <summary>Converts between CiA 1311 descriptions and configurations without changing the source model.</summary>
public static class CanOpenFdConverter
{
    /// <summary>Creates an FD configuration with an explicitly selected advertised bitrate index.</summary>
    /// <exception cref="ArgumentNullException">The description or file name is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The node ID is outside 1–127.</exception>
    /// <exception cref="ArgumentException">The model is classic, the XDC name is invalid or the bitrate is unadvertised.</exception>
    /// <exception cref="XdcWriteException">The model cannot be represented in a new FD configuration.</exception>
    public static DeviceConfigurationFile Commission(ElectronicDataSheet description, string fileName,
        byte nodeId, byte bitrateIndex, byte networkId = 1)
    {
        var fd = RequireFd(description);
        ValidateName(fileName, description.DeviceInfo, true);
        if (!CanOpenNodeId.IsInRange(nodeId))
            throw new ArgumentOutOfRangeException(nameof(nodeId));
        if (!fd.Bitrates.Any(rate => CanOpenFdBitrate.Matches(rate.Index, bitrateIndex)))
            throw new ArgumentException("Select an advertised FD bitrate index.", nameof(bitrateIndex));

        var result = new DeviceConfigurationFile
        {
            DeviceCommissioning = new() { NodeId = nodeId, FdBitrateIndex = bitrateIndex, NetNumber = networkId }
        };
        Copy(description, result, fileName);
        try
        {
            result.DeviceInfo.Fd!.Source = CanOpenFdWriter.Build(result, result.DeviceCommissioning);
        }
        catch (XddWriteException ex)
        {
            throw XdcWriter.ToXdcException(ex);
        }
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
    /// <exception cref="ArgumentNullException">The configuration or file name is null.</exception>
    /// <exception cref="ArgumentException">The model is classic or the XDD name is invalid for this vendor.</exception>
    /// <exception cref="InvalidOperationException">Configuration data would be discarded without consent.</exception>
    /// <exception cref="XddWriteException">The model cannot be represented in a new FD description.</exception>
    public static ElectronicDataSheet ToDescription(DeviceConfigurationFile configuration, string fileName,
        bool discardConfiguration = false)
    {
        var losses = GetDescriptionLosses(configuration);
        ValidateName(fileName, configuration.DeviceInfo, false);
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

    private static void ValidateName(string fileName, DeviceInfo info, bool configured)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(fileName);
#else
        if (fileName == null)
            throw new ArgumentNullException(nameof(fileName));
#endif
        if (!CanOpenFdWriter.IsValidFileName(fileName, info, configured))
            throw new ArgumentException(configured
                ? "Expected an .xdc file name starting with a letter or digit and containing only letters, digits, hyphens or underscores."
                : "Expected an .xdd file name containing the eight-digit vendor ID.", nameof(fileName));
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
        // Both conversion directions build a fresh XML template. Its entries
        // can include a pending scalar label absent from the source ordinals.
        target.DeviceInfo.Fd!.Translations = null;
        target.ObjectDictionary = ModelCloner.CloneObjectDictionary(source.ObjectDictionary);
    }
}
