namespace EdsDcfNet.Tests;

using System.Globalization;
using System.Text.RegularExpressions;
using EdsDcfNet.Validation;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public class CanOpenDeviceProfilesTests
{
    private static readonly string[] Fixtures =
    {
        "cia401-digital.eds", "cia401-missing-input.eds", "cia402-drive.eds", "cia404-measurement.eds",
        "cia406-encoder.eds", "cia408-valve.eds", "cia410-inclinometer.eds", "cia450-pump.eds",
    };

    public static TheoryData<string> FixtureNames => new(Fixtures);

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void DescribeString_AnyObjectRemoved_MissingObjectsAgreeWithFindings(string fixture)
    {
        var text = File.ReadAllText(PathOf(fixture));
        var indices = Regex.Matches(text, @"^\[([0-9A-Fa-f]{4})\]", RegexOptions.Multiline)
            .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();

        AssertAgreement(text);
        foreach (var index in indices)
            AssertAgreement(text.Replace("[" + index + "]", "[Removed" + index + "]"));
    }

    [Theory]
    [InlineData(401, 0x1F)]
    [InlineData(402, 0x7F)]
    [InlineData(404, 0x7FF)]
    [InlineData(406, 0x1F)]
    [InlineData(408, 0x1F)]
    [InlineData(410, 0x7FF)]
    [InlineData(450, 0x3FF)]
    public void DescribeString_AnyFunctionBits_MissingObjectsAgreeWithFindings(int profile, int lastFunctions)
    {
        for (var functions = 0; functions <= lastFunctions; functions++)
            AssertAgreement(Device(TypeOf(profile, functions)));
    }

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void DescribeString_ProfileObjects_AreOrderedAndStateTheirPresence(string fixture)
    {
        var text = File.ReadAllText(PathOf(fixture));

        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds).Objects;

        objects.Select(o => o.Index).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        objects.Should().Contain(o => o.Requirement == CanOpenProfileRequirement.Required)
            .And.Contain(o => o.Requirement == CanOpenProfileRequirement.Optional)
            .And.OnlyContain(o => o.IsPresent == text.Contains("[" + Hex(o.Index) + "]", StringComparison.OrdinalIgnoreCase))
            .And.OnlyContain(o => fixture.Contains(o.Profile.ToString(CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void DescribeString_DeclaredInputs_RequireInputsAndLeaveOutOtherFunctions()
    {
        var objects = Describe(Device("0x00010191", Array("6000", 5, "ro"))).Objects;

        Find(objects, 0x6000).Should().BeEquivalentTo(
            new { Profile = 401, Requirement = CanOpenProfileRequirement.Required, IsPresent = true });
        Find(objects, 0x6002).Should().BeEquivalentTo(
            new { Profile = 401, Requirement = CanOpenProfileRequirement.Optional, IsPresent = false });
        objects.Should().NotContain(o => o.Index == 0x6200 || o.Index == 0x6401);
    }

    [Fact]
    public void DescribeString_ObjectOfUndeclaredFunction_IsListedWhenPresent()
    {
        var objects = Describe(Device("0x00010191", Array("6000", 5, "ro"), Array("6206", 5, "rw"))).Objects;

        Find(objects, 0x6206).IsPresent.Should().BeTrue();
        Find(objects, 0x6200).Should().BeEquivalentTo(
            new { Requirement = CanOpenProfileRequirement.Required, IsPresent = false });
    }

    [Fact]
    public void DescribeString_SecondLogicalDevice_AddsItsOffsetAndProfile()
    {
        var objects = Describe(Device("0xFFFF0191",
            Scalar("67FF", 7, "ro", "0x00010191", 0), Scalar("6FFF", 7, "ro", "0x00020192", 0))).Objects;

        Find(objects, 0x6000).Profile.Should().Be(401);
        Find(objects, 0x6840).Should().BeEquivalentTo(
            new { Profile = 402, Requirement = CanOpenProfileRequirement.Required, IsPresent = false });
    }

    [Fact]
    public void DescribeString_MissingCia404Representation_NamesTheAlternatives()
    {
        var described = Enumerable.Range(1, 0x7F)
            .SelectMany(functions => Describe(Device(TypeOf(404, functions))).Objects)
            .Where(o => o.Alternatives.Count > 0).ToArray();

        described.Should().NotBeEmpty();
        described.Should().OnlyContain(o => !o.IsPresent && o.Requirement == CanOpenProfileRequirement.Required
            && o.Alternatives.Count == 3
            && o.Alternatives.All(a => a != o.Index && (a & 0xFFF) == (o.Index & 0xFFF)));
    }

    [Fact]
    public void DescribeString_MissingCia404Representation_DoesNotListAlternativesAsOptional()
    {
        for (var functions = 1; functions <= 0x7F; functions++)
        {
            var objects = Describe(Device(TypeOf(404, functions))).Objects;
            var alternatives = objects.SelectMany(o => o.Alternatives).ToArray();

            objects.Select(o => o.Index).Should().NotIntersectWith(alternatives);
        }
    }

    [Theory]
    [InlineData(1, new[] { 0x6001, 0x6510, 0x650F }, new[] { 0x6005, 0x6010, 0x6020, 0x6102, 0x6126, 0x650C })]
    [InlineData(11, new[] { 0x6001, 0x6510, 0x650F }, new[] { 0x6005, 0x6010, 0x6020, 0x6102, 0x6129, 0x650C })]
    [InlineData(6, new[] { 0x6005 }, new[] { 0x6001, 0x6510, 0x650F, 0x6010, 0x6020, 0x650C })]
    [InlineData(10, new[] { 0x6005, 0x6010, 0x6020, 0x6102, 0x6126, 0x650C }, new[] { 0x6001, 0x6510, 0x650F })]
    [InlineData(0, new[] { 0x6001, 0x6005, 0x6010, 0x650C, 0x650F, 0x6510 }, new int[0])]
    public void DescribeString_EncoderType_LeavesOutObjectsOfOtherTypes(int encoder, int[] listed, int[] leftOut)
        => AssertListed(TypeOf(406, encoder), listed.Append(0x6030).Append(0x612A).ToArray(), leftOut);

    [Theory]
    [InlineData(0x2080, new[] { 0x6300, 0x6308 }, new[] { 0x6380, 0x640D, 0x6700, 0x6780, 0x6480, 0x6501 })]
    [InlineData(0x2200, new[] { 0x6300, 0x6380, 0x640D }, new[] { 0x6700, 0x6780, 0x6600 })]
    [InlineData(0x2800, new[] { 0x6700, 0x6381 }, new[] { 0x6301, 0x640E, 0x6781 })]
    [InlineData(0x6002, new[] { 0x6500, 0x6501 }, new[] { 0x6480, 0x6581, 0x6601, 0x6300 })]
    [InlineData(0x6010, new[] { 0x6600, 0x6601 }, new[] { 0x6500, 0x6581 })]
    [InlineData(0x6020, new[] { 0x6480, 0x6500, 0x6580, 0x6600 }, new[] { 0x6300 })]
    [InlineData(0x2082, new[] { 0x6300 }, new[] { 0x6500, 0x6501 })]
    public void DescribeString_Cia408Capabilities_LeaveOutObjectsOfOtherControlModes(int functions, int[] listed, int[] leftOut)
        => AssertListed(TypeOf(408, functions), listed.Append(0x6043).ToArray(), leftOut);

    [Fact]
    public void DescribeString_ObjectOfOtherEncoderTypeOrControlMode_IsListedWhenPresent()
    {
        Find(Describe(Device(TypeOf(406, 1), Array("6005", 7, "rw"))).Objects, 0x6005).IsPresent.Should().BeTrue();
        Find(Describe(Device(TypeOf(408, 0x2080), Array("6780", 4, "rw"))).Objects, 0x6780).IsPresent.Should().BeTrue();
    }

    [Fact]
    public void DescribeString_PresentCia404Representation_IsRequiredWithoutAlternatives()
    {
        var missing = Enumerable.Range(1, 0x7F)
            .Select(functions => (Type: TypeOf(404, functions), Description: Describe(Device(TypeOf(404, functions)))))
            .First(d => d.Description.Objects.Any(o => o.Alternatives.Count > 0));
        var open = missing.Description.Objects.First(o => o.Alternatives.Count > 0);
        var chosen = open.Alternatives[1];

        var objects = Describe(Device(missing.Type, Array(Hex(chosen), 4, "ro"))).Objects;

        Find(objects, chosen).Should().BeEquivalentTo(
            new { Requirement = CanOpenProfileRequirement.Required, IsPresent = true });
        Find(objects, chosen).Alternatives.Should().BeEmpty();
        objects.Should().NotContain(o => o.Index == open.Index && o.Requirement == CanOpenProfileRequirement.Required);
    }

    [Fact]
    public void DescribeString_Dcf_UsesTheConfiguredDeviceType()
    {
        var text = Device("0x00010191").Replace("DefaultValue=0x00010191", "DefaultValue=0x00010191\nParameterValue=0x00020191");

        Describe(text).Objects.Should().Contain(o => o.Index == 0x6000).And.NotContain(o => o.Index == 0x6200);
        CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Dcf).Objects
            .Should().Contain(o => o.Index == 0x6200).And.NotContain(o => o.Index == 0x6000);
    }

    [Fact]
    public void DescribeString_ProfileOverride_ReplacesTheDeclaredProfile()
    {
        var description = CanOpenDeviceProfiles.DescribeString(Device("0x00010191"), CanOpenIniFormat.Eds, 408);

        description.Objects.Should().NotBeEmpty().And.OnlyContain(o => o.Profile == 408);
    }

    [Theory]
    [InlineData("0x00000000")]
    [InlineData("0x000101A2")]
    [InlineData("unreadable")]
    public void DescribeString_NoRuleSet_IsEmptyAndIncomplete(string type)
    {
        var description = Describe(Device(type));

        description.Objects.Should().BeEmpty();
        description.IsComplete.Should().BeFalse();
    }

    [Fact]
    public void DescribeString_EmptyText_IsEmptyAndIncomplete()
        => Describe("").Should().BeEquivalentTo(new { Objects = System.Array.Empty<object>(), IsComplete = false });

    [Fact]
    public void DescribeString_UnknownFunctions_RuleNothingOut()
    {
        var description = CanOpenDeviceProfiles.DescribeString("[DeviceInfo]\n", CanOpenIniFormat.Eds, 401);

        description.IsComplete.Should().BeFalse();
        description.Objects.Should().Contain(o => o.Index == 0x6000).And.Contain(o => o.Index == 0x6411)
            .And.OnlyContain(o => o.Requirement == CanOpenProfileRequirement.Optional);
    }

    [Fact]
    public void DescribeString_UnknownCia404Functions_ListEveryFunction()
        => CanOpenDeviceProfiles.DescribeString("[DeviceInfo]\n", CanOpenIniFormat.Eds, 404).Objects
            .Should().Contain(o => o.Index == 0x6000).And.Contain(o => o.Index == 0x6600);

    [Fact]
    public void DescribeString_UnknownFunctionsWithDependentObject_RequirementReplacesOption()
    {
        var text = Array("6206", 5, "rw");

        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds, 401).Objects;

        Find(objects, 0x6200).Requirement.Should().Be(CanOpenProfileRequirement.Required);
        Find(objects, 0x6000).Requirement.Should().Be(CanOpenProfileRequirement.Optional);
    }

    [Fact]
    public void DescribeString_ObjectRequiredByTwoProfiles_NamesTheFirst()
    {
        var objects = Describe(Device("0xFFFF0198", Scalar("67FF", 7, "ro", "0x20800198", 0),
            Scalar("6FFF", 7, "ro", "0x00010196", 0), Scalar("6D0E", 6, "ro", "3", 0))).Objects;

        Find(objects, 0x1018).Should().BeEquivalentTo(
            new { Profile = 408, Requirement = CanOpenProfileRequirement.Required, IsPresent = false });
        Find(objects, 0x1017).Profile.Should().Be(406);
    }

    [Fact]
    public void DescribeString_FdEncoder_LeavesOutSafetyObjects()
    {
        var text = "[1000]\nParameterName=Device type\nObjectType=8\nSubNumber=2\n"
            + Scalar("1000sub0", 5, "ro", "1", 0) + Scalar("1000sub1", 7, "ro", "0x00010196", 0);

        var objects = Describe(text).Objects;

        objects.Should().Contain(o => o.Index == 0x6004).And.Contain(o => o.Index == 0x6001)
            .And.NotContain(o => o.Index >= 0x6100 && o.Index <= 0x61FF);
    }

    [Fact]
    public void Supported_EveryProfileNumber_AgreesWithTheRuleSets()
    {
        var checkedProfiles = Enumerable.Range(300, 300).Where(profile => !CanOpenIniValidator
            .ValidateString(Device(TypeOf(profile, 1)), CanOpenIniFormat.Eds, "profile.eds",
                new CanOpenIniValidationOptions { IncludeProfileValidation = true })
            .Any(i => i.Message.Contains("has no implemented static rule set", StringComparison.Ordinal)));

        CanOpenDeviceProfiles.Supported.Select(p => (int)p).Should().Equal(checkedProfiles);
    }

    [Fact]
    public void DescribeFile_ExistingFile_EqualsDescribeString()
    {
        var path = PathOf("cia402-drive.eds");

        CanOpenDeviceProfiles.DescribeFile(path, CanOpenIniFormat.Eds)
            .Should().BeEquivalentTo(Describe(File.ReadAllText(path)));
    }

    [Fact]
    public void Describe_NullInput_Throws()
    {
        FluentActions.Invoking(() => CanOpenDeviceProfiles.DescribeString(null!, CanOpenIniFormat.Eds))
            .Should().Throw<ArgumentNullException>().WithParameterName("text");
        FluentActions.Invoking(() => CanOpenDeviceProfiles.DescribeFile(null!, CanOpenIniFormat.Eds))
            .Should().Throw<ArgumentNullException>().WithParameterName("filePath");
    }

    [Fact]
    public void DescribeString_UnknownFormat_Throws()
        => FluentActions.Invoking(() => CanOpenDeviceProfiles.DescribeString("", (CanOpenIniFormat)99))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("format");

    [Fact]
    public void DescribeString_CancelledToken_Throws()
        => FluentActions.Invoking(() => CanOpenDeviceProfiles.DescribeString(
                Device("0x00010191"), CanOpenIniFormat.Eds, cancellationToken: new CancellationToken(true)))
            .Should().Throw<OperationCanceledException>();

    private static void AssertListed(string type, int[] listed, int[] leftOut)
    {
        var indices = Describe(Device(type)).Objects.Select(o => (int)o.Index).ToArray();

        indices.Should().Contain(listed);
        if (leftOut.Length > 0)
            indices.Should().NotContain(leftOut);
    }

    private static void AssertAgreement(string text)
    {
        var findings = Check(text);
        var reported = findings.Select(f => Regex.Match(f.Message, "^Required profile object ([0-9A-F]+)h is missing"))
            .Where(m => m.Success).Select(m => Convert.ToUInt16(m.Groups[1].Value, 16)).Distinct();

        var description = Describe(text);

        description.Objects.Where(o => o.Requirement == CanOpenProfileRequirement.Required && !o.IsPresent && o.Alternatives.Count == 0)
            .Select(o => o.Index).Should().BeEquivalentTo(reported);
        description.IsComplete.Should().Be(!findings.Any(f => f.Code == "PRF004"));
    }

    private static CanOpenProfileDescription Describe(string text)
        => CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds);

    private static CanOpenProfileObject Find(IReadOnlyList<CanOpenProfileObject> objects, int index)
        => objects.Single(o => o.Index == index);

    private static string TypeOf(int profile, int functions)
        => "0x" + ((functions << 16) | profile).ToString("X8", CultureInfo.InvariantCulture);

    private static string Hex(int index) => index.ToString("X4", CultureInfo.InvariantCulture);

    private static string PathOf(string fixture)
        => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", fixture);
}
