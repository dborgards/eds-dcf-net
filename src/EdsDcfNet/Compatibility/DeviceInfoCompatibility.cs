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
        Text("VendorName", before.VendorName, after.VendorName);
        Text("ProductName", before.ProductName, after.ProductName);
        Text("OrderCode", before.OrderCode, after.OrderCode);
        Number("VendorNumber", before.VendorNumber, after.VendorNumber, CompatibilityRules.IdentityChanged);
        Number("ProductNumber", before.ProductNumber, after.ProductNumber, CompatibilityRules.IdentityChanged);
        Number("RevisionNumber", before.RevisionNumber, after.RevisionNumber, CompatibilityRules.RevisionChanged);

        foreach (var (name, read) in Features)
        {
            var had = read(before);
            if (had != read(after))
            {
                Add(had ? CompatibilityRules.FeatureLost : CompatibilityRules.FeatureGained, name, had ? "1" : "0", had ? "0" : "1");
            }
        }

        Number("NrOfRXPDO", before.NrOfRxPdo, after.NrOfRxPdo, LessIsLost(before.NrOfRxPdo, after.NrOfRxPdo));
        Number("NrOfTXPDO", before.NrOfTxPdo, after.NrOfTxPdo, LessIsLost(before.NrOfTxPdo, after.NrOfTxPdo));

        // The smallest object that can be mapped, in bits; 0 stands for a mapping that cannot be changed.
        Number("Granularity", before.Granularity, after.Granularity, LessIsLost(Fineness(before.Granularity), Fineness(after.Granularity)));
        Number("DynamicChannelsSupported", before.DynamicChannelsSupported, after.DynamicChannelsSupported, CompatibilityRules.FeatureChanged);
        Number("CompactPDO", before.CompactPdo, after.CompactPdo, CompatibilityRules.FeatureChanged);

        void Text(string name, string? first, string? second)
        {
            var left = first?.Trim() ?? string.Empty;
            var right = second?.Trim() ?? string.Empty;
            if (!string.Equals(left, right, StringComparison.Ordinal))
            {
                Add(CompatibilityRules.TextChanged, name, left, right);
            }
        }

        void Number(string name, uint first, uint second, CompatibilityRule rule)
        {
            if (first != second)
            {
                Add(rule, name, first.ToString(CultureInfo.InvariantCulture), second.ToString(CultureInfo.InvariantCulture));
            }
        }

        void Add(CompatibilityRule rule, string name, string first, string second)
            => findings.Add(new CompatibilityFinding(rule, null, null, "DeviceInfo", name, first, second));
    }

    private static CompatibilityRule LessIsLost(int before, int after)
        => after < before ? CompatibilityRules.FeatureLost : CompatibilityRules.FeatureGained;

    private static int Fineness(byte granularity) => granularity == 0 ? 0 : 256 - granularity;
}
