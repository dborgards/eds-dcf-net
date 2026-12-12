namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia408ProfileTests
{
    [Theory]
    [InlineData(CanOpenIniFormat.Eds)]
    [InlineData(CanOpenIniFormat.Dcf)]
    public void ValidateString_Valve16Core_AcceptsProfileWithout401Requirements(CanOpenIniFormat format)
        => Check(Text(Core()), format).Should().BeEmpty();

    [Theory]
    [InlineData("6040")]
    [InlineData("6041")]
    [InlineData("6042")]
    [InlineData("1018sub2")]
    [InlineData("1018sub3")]
    public void ValidateString_MissingCoreEntry_ReportsSourceAndRequirement(string section)
    {
        var entries = Core();
        entries.Remove(section);
        var issue = Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF001").Which;
        issue.Message.Should().Contain(section[..4]);
        issue.File.Should().Be("profile.eds");
        issue.Line.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData("6040", "ObjectType", "8")]
    [InlineData("6040", "DataType", "7")]
    [InlineData("6040", "AccessType", "ro")]
    [InlineData("6040", "PDOMapping", "0")]
    [InlineData("6040", "DefaultValue", "1")]
    [InlineData("6041", "AccessType", "rw")]
    [InlineData("6041", "PDOMapping", "0")]
    [InlineData("6042", "DataType", "5")]
    [InlineData("6042", "AccessType", "const")]
    [InlineData("6043", "AccessType", "wo")]
    [InlineData("6040", "SRDOMapping", "1")]
    [InlineData("6041", "SRDOMapping", "true")]
    public void ValidateString_WrongCoreAttribute_ReportsExactKey(string section, string key, string value)
    {
        var entries = Core();
        Set(entries, section, key, value);
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF002" && i.Section == section && i.Key == key && i.Line > 0);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData("0x0")]
    public void ValidateString_ExplicitSrdoDenial_IsAccepted(string value)
    {
        var entries = Core();
        Set(entries, "6040", "SRDOMapping", value);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_OptionalDefaultsAndMapping_AreNotInvented()
    {
        var entries = Core();
        Set(entries, "6040", "DefaultValue", null);
        Set(entries, "6040", "ObjectType", null);
        Set(entries, "6042", "DefaultValue", "2"); // ro: no fixed default, Table 81.
        Set(entries, "6042", "PDOMapping", null);
        Set(entries, "6041", "DefaultValue", "123"); // no specified factory default.
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6042", "AccessType", "rw");
        Check(Text(entries)).Should().ContainSingle().Which.Key.Should().Be("DefaultValue");
        Set(entries, "6042", "DefaultValue", "1");
        Set(entries, "6042", "ParameterValue", "2");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0xA0800198", "PRF003")]
    [InlineData("0x00800198", "PRF004")]
    public void ValidateString_ReservedDeviceTypeFields_ReportUnusableDeclaration(string type, string code)
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", type);
        Check(Text(entries)).Should().Contain(i => i.Code == code && i.Section == "1000");
    }

    [Fact]
    public void ValidateString_DriveBitsAtValve16_AreDontCare()
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", "0x20FF0198");
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x40800198", "6308", 4)]
    [InlineData("0x60800198", "6300", 3)]
    public void ValidateString_WideResolution_Requires32BitWordPair(string type, string record, int dataType)
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", type);
        Drop(entries, "6300");
        Record(entries, record, dataType, "rw", "0");
        Check(Text(entries)).Where(i => i.Code == "PRF001").Should().HaveCount(2);
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_OptionalCoreObjects_AreCheckedWhenPresent()
    {
        var entries = Core();
        Add(entries, "604E", 6, "ro", null, 1);
        Add(entries, "604F", 2, "rw", "0", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "604E", "DataType", "5");
        Set(entries, "604F", "DefaultValue", "1");
        Check(Text(entries)).Count(i => i.Code == "PRF002").Should().Be(2);
    }

    [Theory]
    [InlineData("16")]
    [InlineData("127")]
    [InlineData("2")]
    public void ValidateString_InvalidLocalSource_ReportsReservedValue(string value)
    {
        var entries = Core();
        Add(entries, "604F", 2, "ro", value, 0);
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF003" && i.Section == "604F");
    }

    [Fact]
    public void ValidateString_ErrorBehavior_IsOptionalButItsEntriesAreRequired()
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nSubNumber=3\n";
        Add(entries, "1029sub0", 5, "ro", "2", 0);
        Add(entries, "1029sub1", 5, "rw", "1", 0);
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF001");
        Add(entries, "1029sub2", 5, "rw", "1", 0);
        Set(entries, "1029sub2", "ParameterValue", "2");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Set(entries, "1029sub2", "ParameterValue", "3");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Code.Should().Be("PRF003");
        Set(entries, "1029sub1", "DefaultValue", "0");
        Check(Text(entries)).Should().ContainSingle().Which.Code.Should().Be("PRF002");
    }

    [Fact]
    public void ValidateString_ProfileOverrideWithoutIdentity_StillChecksPresentAttributes()
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", "invalid");
        Set(entries, "6040", "DataType", "5");
        var issues = CanOpenIniValidator.ValidateString(Text(entries), CanOpenIniFormat.Eds, null,
            new CanOpenIniValidationOptions { ProfileNumberOverride = 408 });
        issues.Should().Contain(i => i.Code == "PRF004").And.Contain(i => i.Code == "PRF002" && i.Section == "6040");
    }

    internal static Dictionary<string, string> Core()
    {
        var entries = new Dictionary<string, string>();
        Add(entries, "1000", 7, "ro", "0x20800198", 0);
        entries["1018"] = "[1018]\nObjectType=9\nSubNumber=4\n";
        Add(entries, "1018sub0", 5, "ro", "3", 0);
        for (var sub = 1; sub <= 3; sub++) Add(entries, "1018sub" + sub.ToString(CultureInfo.InvariantCulture), 7, "ro", "0", 0);
        Add(entries, "6040", 6, "rw", "0", 1);
        Add(entries, "6041", 6, "ro", null, 1);
        Add(entries, "6042", 2, "ro", "1", 0);
        Add(entries, "6043", 2, "ro", "1", 0);
        Record(entries, "6300", 3, "rw", "0");
        return entries;
    }

    internal static void Record(Dictionary<string, string> entries, string index, int type, string access, string? value)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=2\n";
        Add(entries, index + "sub0", 5, "ro", "1", 0);
        Add(entries, index + "sub1", type, access, value, access == "ro" ? 1 : 0);
    }

    internal static void Add(Dictionary<string, string> entries, string section, int type, string access, string? value, int mapping)
        => entries[section] = Scalar(section, type, access, value, mapping);

    internal static void Set(Dictionary<string, string> entries, string section, string key, string? value)
    {
        var lines = entries[section].Split('\n').Where(line => !line.StartsWith(key + "=", StringComparison.Ordinal));
        entries[section] = string.Join("\n", lines) + (value is null ? "" : key + "=" + value + "\n");
    }

    internal static void Drop(Dictionary<string, string> entries, string index)
    {
        foreach (var key in entries.Keys.Where(key => key == index || key.StartsWith(index + "sub", StringComparison.Ordinal)).ToArray())
            entries.Remove(key);
    }

    internal static string Text(Dictionary<string, string> entries)
        => string.Join("\n", entries.Values) + "\n[OptionalObjects]\nSupportedObjects="
            + entries.Keys.Count(k => k.Length == 4 && k != "1000" && k != "1018").ToString(CultureInfo.InvariantCulture) + "\n"
            + string.Join("\n", entries.Keys.Where(k => k.Length == 4 && k != "1000" && k != "1018")
                .Select((key, index) => (index + 1).ToString(CultureInfo.InvariantCulture) + "=0x" + key));
}
