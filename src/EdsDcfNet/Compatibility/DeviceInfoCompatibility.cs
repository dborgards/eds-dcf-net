namespace EdsDcfNet.Compatibility;

using System.Globalization;
using EdsDcfNet.Models;

/// <summary>Rates the changes of <c>[DeviceInfo]</c>.</summary>
internal static class DeviceInfoCompatibility
{
    private static readonly (string Name, Func<DeviceInfo, bool> Read)[] Features =
    {
        ("BaudRate_10", d => d.SupportedBaudRates.BaudRate10),
        ("BaudRate_20", d => d.SupportedBaudRates.BaudRate20),
        ("BaudRate_50", d => d.SupportedBaudRates.BaudRate50),
        ("BaudRate_100", d => d.SupportedBaudRates.BaudRate100),
        ("BaudRate_125", d => d.SupportedBaudRates.BaudRate125),
        ("BaudRate_250", d => d.SupportedBaudRates.BaudRate250),
        ("BaudRate_500", d => d.SupportedBaudRates.BaudRate500),
        ("BaudRate_800", d => d.SupportedBaudRates.BaudRate800),
        ("BaudRate_1000", d => d.SupportedBaudRates.BaudRate1000),
        ("AutoBaudRate", d => d.SupportedBaudRates.AutoBaudRate),
        ("FdMasterCapable", d => d.Fd?.MasterCapable == true),
        ("SimpleBootUpMaster", d => d.SimpleBootUpMaster),
        ("SimpleBootUpSlave", d => d.SimpleBootUpSlave),
        ("GroupMessaging", d => d.GroupMessaging),
        ("LSS_Supported", d => d.LssSupported),
        ("CANopenSafetySupported", d => d.CANopenSafetySupported),
        ("SelfStartingDevice", d => d.SelfStartingDevice),
        ("SDORequestingDevice", d => d.SdoRequestingDevice),
        ("FlyingMaster", d => d.FlyingMaster),
        ("SDOManager", d => d.SdoManager),
        ("ConfigurationManager", d => d.ConfigurationManager),
        ("LayerSettingServiceMaster", d => d.LayerSettingServiceMaster),
    };

    public static void Compare(DeviceInfo before, DeviceInfo after, List<CompatibilityFinding> findings)
    {
        Different("Protocol", before.Protocol.ToString(), after.Protocol.ToString(), CompatibilityRules.FeatureLost);
        var previous = before.Fd?.Bitrates ?? new();
        var current = after.Fd?.Bitrates ?? new();
        foreach (var rate in previous)
            if (!Has(current, rate))
                Add(CompatibilityRules.FeatureLost, "FdBitrate_" + rate.Index, Describe(rate), "");
        foreach (var rate in current)
            if (!Has(previous, rate))
                Add(CompatibilityRules.FeatureGained, "FdBitrate_" + rate.Index, "", Describe(rate));

        static bool Has(List<CanOpenFdBitrate> list, CanOpenFdBitrate rate)
            => list.Exists(r => r.BaseClock == rate.BaseClock && string.Equals(r.Index, rate.Index, StringComparison.OrdinalIgnoreCase));

        static string Describe(CanOpenFdBitrate rate)
            => rate.Index + "@" + rate.BaseClock.ToString(CultureInfo.InvariantCulture) + " " + rate.Info;

        Text("VendorName", before.VendorName, after.VendorName);
        Text("ProductName", before.ProductName, after.ProductName);
        Text("OrderCode", before.OrderCode, after.OrderCode);
        Number("VendorNumber", before.VendorNumber, after.VendorNumber, CompatibilityRules.IdentityChanged);
        Number("ProductNumber", before.ProductNumber, after.ProductNumber, CompatibilityRules.IdentityChanged);
        Different("RevisionNumber", Revision(before), Revision(after), CompatibilityRules.RevisionChanged);

        foreach (var (name, read) in Features)
        {
            var had = read(before);
            if (had != read(after))
            {
                Add(had ? CompatibilityRules.FeatureLost : CompatibilityRules.FeatureGained, name, had ? "1" : "0", had ? "0" : "1");
            }
        }

        if (before.Fd != null && after.Fd != null)
        {
            var oldSessions = before.Fd.MaxParallelSessionsUsdo;
            var newSessions = after.Fd.MaxParallelSessionsUsdo;
            Number("MaxParallelSessionsUSDO", oldSessions, newSessions, LessIsLost(oldSessions, newSessions));
        }

        Number("NrOfRXPDO", before.NrOfRxPdo, after.NrOfRxPdo, LessIsLost(before.NrOfRxPdo, after.NrOfRxPdo));
        Number("NrOfTXPDO", before.NrOfTxPdo, after.NrOfTxPdo, LessIsLost(before.NrOfTxPdo, after.NrOfTxPdo));

        Number("Granularity", before.Granularity, after.Granularity, GranularityChange(before, after));
        Number("DynamicChannelsSupported", before.DynamicChannelsSupported, after.DynamicChannelsSupported, CompatibilityRules.FeatureChanged);
        Number("CompactPDO", before.CompactPdo, after.CompactPdo, CompatibilityRules.FeatureChanged);

        // A start index identifies a channel in a valid file. Keep duplicates
        // visible and deterministic even if an input has overlapping ranges.
        if (before.Fd != null && after.Fd != null)
        {
            var oldChannels = before.Fd.Channels.ToLookup(c => c.StartIndex, DescribeChannel);
            var newChannels = after.Fd.Channels.ToLookup(c => c.StartIndex, DescribeChannel);
            foreach (var start in oldChannels.Select(g => g.Key).Union(newChannels.Select(g => g.Key)).OrderBy(i => i))
                Different("networkVariableChannel_" + start.ToString("X4", CultureInfo.InvariantCulture),
                    Group(oldChannels[start]), Group(newChannels[start]), CompatibilityRules.FeatureChanged);
        }

        static string Group(IEnumerable<string> channels) => string.Join(" | ", channels.OrderBy(c => c, StringComparer.Ordinal));

        static string DescribeChannel(CanOpenFdChannel c)
        {
            string usdo = c.Access.Usdo switch
            {
                UsdoAccess.ReadOnly => "ro", UsdoAccess.ReadWrite => "rw", UsdoAccess.WriteOnly => "wo",
                UsdoAccess.None => "no", _ => c.Access.Usdo.ToString()!
            };
            var range = FormattableString.Invariant($"{c.StartIndex:X4}-{c.EndIndex:X4} dataType={c.DataType:X4}");
            var layout = FormattableString.Invariant($"maxNumber={c.MaxNumber} addressOffset={c.AddressOffset:X8} byteAlignment={c.ByteAlignment}");
            return $"{range} {layout} accessUSDO={usdo} accessPDO={Direction(c.Access.Pdo, false)} accessSRDO={Direction(c.Access.Srdo, true)}";

            static string Direction(ProcessDataAccess? access, bool safety) => access switch
            {
                ProcessDataAccess.Transmit => safety ? "tx" : "t",
                ProcessDataAccess.Receive => safety ? "rx" : "r",
                ProcessDataAccess.Both => safety ? "trx" : "tr",
                ProcessDataAccess.None => "no",
                _ => access.ToString()!
            };
        }

        void Text(string name, string? first, string? second)
            => Different(name, first?.Trim() ?? string.Empty, second?.Trim() ?? string.Empty, CompatibilityRules.TextChanged);

        void Number(string name, uint first, uint second, CompatibilityRule rule)
            => Different(name, first.ToString(CultureInfo.InvariantCulture), second.ToString(CultureInfo.InvariantCulture), rule);

        void Different(string name, string first, string second, CompatibilityRule rule)
        {
            if (!string.Equals(first, second, StringComparison.Ordinal))
            {
                Add(rule, name, first, second);
            }
        }

        void Add(CompatibilityRule rule, string name, string first, string second)
            => findings.Add(new CompatibilityFinding(rule, null, null, "DeviceInfo", name, first, second));
    }

    // XDD and XDC can state firmware versions that are no number (1.2), which RevisionNumber cannot hold.
    private static string Revision(DeviceInfo info)
    {
        var versions = info.Versions.Where(v => v.Type == DeviceVersionType.Firmware).Select(v => v.Value.Trim()).ToArray();
        if (versions.Length == 0)
        {
            return info.RevisionNumber.ToString(CultureInfo.InvariantCulture);
        }

        if (versions.Length > 1 || !uint.TryParse(versions[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return string.Join(", ", versions);
        }

        // The list is what counts, unless the number was changed after reading: UpdateString then writes the number.
        var edited = info.XmlIdentityBaseline is { } read && read.RevisionNumber != info.RevisionNumber;
        return (edited ? info.RevisionNumber : number).ToString(CultureInfo.InvariantCulture);
    }

    private static CompatibilityRule LessIsLost(int before, int after)
        => after < before ? CompatibilityRules.FeatureLost : CompatibilityRules.FeatureGained;

    private static CompatibilityRule GranularityChange(DeviceInfo before, DeviceInfo after)
    {
        var first = before.Granularity;
        var second = after.Granularity;
        if (before.Fd != null && after.Fd != null)
        {
            if (!CanOpenFdProfile.IsValidGranularity(first) || !CanOpenFdProfile.IsValidGranularity(second))
                return CompatibilityRules.FeatureChanged;

            // Eight can mean one byte or eight bytes. Only fixed mapping (0)
            // has a definite ordering against either interpretation.
            if (first != 0 && second != 0 && (first == 8 || second == 8))
                return CompatibilityRules.FeatureChanged;

            first = Bits(first);
            second = Bits(second);
            if (first == second)
                return CompatibilityRules.FeatureChanged;
        }

        return LessIsLost(Fineness(first), Fineness(second));

        static byte Bits(byte value) => value < 8 ? (byte)(value * 8) : value;
        static int Fineness(byte value) => value == 0 ? 0 : 256 - value;
    }
}
