namespace EdsDcfNet.Writers;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>Checks edits that can disappear when a model is projected onto CiA 311 XML.</summary>
internal static class XmlUpdateRules
{
    // Only UpdateString has a baseline that distinguishes an edited mirror from an edited list.
    internal static DeviceInfo? Identity(DeviceInfo original, DeviceInfo edited,
        Func<string, Exception?, WriteException> failure)
    {
        var baseline = edited.XmlIdentityBaseline ?? (original.OrderCode, original.RevisionNumber);
        var orderChanged = baseline.OrderCode != edited.OrderCode;
        var revisionChanged = baseline.RevisionNumber != edited.RevisionNumber;
        if (!orderChanged && !revisionChanged)
            return null;

        var result = ModelCloner.CloneDeviceInfo(edited);
        if (orderChanged && result.OrderNumbers.Count > 0)
        {
            var first = result.OrderNumbers[0];
            if (first.Value.Trim() != edited.OrderCode)
            {
                if (first.Value.Trim() != baseline.OrderCode)
                    throw failure("DeviceInfo.OrderCode conflicts with the edited first order number.", null);
                first.Value = edited.OrderCode;
            }
        }

        if (revisionChanged && result.Versions.Count > 0)
        {
            var firmware = result.Versions.Where(v => v.Type == DeviceVersionType.Firmware).ToArray();
            if (firmware.Length == 0)
            {
                result.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware,
                    Value = edited.RevisionNumber.ToString(CultureInfo.InvariantCulture) });
            }
            else
            {
                if (firmware.Length != 1 || !uint.TryParse(firmware[0].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var value))
                    throw failure("DeviceInfo.RevisionNumber requires a single numeric FW version. Edit DeviceInfo.Versions directly.", null);
                if (value != edited.RevisionNumber)
                {
                    if (value != baseline.RevisionNumber)
                        throw failure("DeviceInfo.RevisionNumber conflicts with the edited FW version.", null);
                    firmware[0].Value = edited.RevisionNumber.ToString(CultureInfo.InvariantCulture);
                }
            }
        }
        return result;
    }

    internal static void Verify(ICanOpenFileModel original, ICanOpenFileModel edited, ICanOpenFileModel actual,
        Func<string, Exception?, WriteException> failure)
    {
        var baseline = edited.DeviceInfo.XmlIdentityBaseline ?? (original.DeviceInfo.OrderCode, original.DeviceInfo.RevisionNumber);
        if (edited.DeviceInfo.OrderCode != baseline.OrderCode &&
            edited.DeviceInfo.OrderCode != actual.DeviceInfo.OrderCode)
            throw failure("Cannot preserve the edited DeviceInfo.OrderCode in XML.", null);
        if (edited.DeviceInfo.RevisionNumber != baseline.RevisionNumber &&
            edited.DeviceInfo.RevisionNumber != actual.DeviceInfo.RevisionNumber)
            throw failure("Cannot preserve the edited DeviceInfo.RevisionNumber in XML.", null);

        foreach (var (index, obj) in edited.ObjectDictionary.Objects)
        {
            original.ObjectDictionary.Objects.TryGetValue(index, out var previous);
            actual.ObjectDictionary.Objects.TryGetValue(index, out var saved);
            Check(index, null, previous?.AccessType, obj.AccessType, obj.AccessTypeSpecified, saved?.AccessType,
                previous?.DefaultValue, obj.DefaultValue, saved?.DefaultValue);
            foreach (var (subIndex, sub) in obj.SubObjects)
            {
                CanOpenSubObject? oldSub = null, savedSub = null;
                previous?.SubObjects.TryGetValue(subIndex, out oldSub);
                saved?.SubObjects.TryGetValue(subIndex, out savedSub);
                Check(index, subIndex, oldSub?.AccessType, sub.AccessType, sub.AccessTypeSpecified, savedSub?.AccessType,
                    oldSub?.DefaultValue, sub.DefaultValue, savedSub?.DefaultValue);
            }
        }

        void Check(ushort index, byte? sub, AccessType? oldAccess, AccessType access, bool accessSpecified,
            AccessType? savedAccess, string? oldDefault, string? defaultValue, string? savedDefault)
        {
            // INI readers set the access without marking it explicit. An assignment (or
            // an XML access attribute) must still survive the read in its own right.
            var projected = !accessSpecified && access is AccessType.ReadWriteInput or AccessType.ReadWriteOutput
                && oldAccess == AccessType.ReadWrite && savedAccess == AccessType.ReadWrite;
            if (oldAccess != access && access != savedAccess && !projected)
                Fail(nameof(CanOpenObject.AccessType));
            if (!SameDefault(oldDefault, defaultValue) && !SameDefault(defaultValue, savedDefault))
                Fail(nameof(CanOpenObject.DefaultValue));

            void Fail(string property)
            {
                var address = sub.HasValue ? FormattableString.Invariant($"0x{index:X4}:{sub:X2}")
                    : FormattableString.Invariant($"0x{index:X4}");
                throw failure($"Cannot preserve {property} of {address} in XML. Check the object and its referenced parameter.", null);
            }
        }
    }

    // INI reads a missing DefaultValue as an empty string. XML omits it.
    private static bool SameDefault(string? first, string? second)
        => (first ?? string.Empty) == (second ?? string.Empty);
}
