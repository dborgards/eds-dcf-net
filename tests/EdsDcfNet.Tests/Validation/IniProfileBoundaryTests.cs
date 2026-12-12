namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniProfileBoundaryTests
{
    [Fact]
    public void ValidateFile_ProfileFixtures_AreCleanOrReportTheIntendedDefect()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles");
        var options = new CanOpenIniValidationOptions { IncludeProfileValidation = true, IncludeReaderDiagnostics = true, IncludeModelValidation = true };
        CanOpenIniValidator.ValidateFile(Path.Combine(directory, "cia401-digital.eds"), CanOpenIniFormat.Eds, options)
            .Should().BeEmpty();
        CanOpenIniValidator.ValidateFile(Path.Combine(directory, "cia401-missing-input.eds"), CanOpenIniFormat.Eds, options)
            .Should().ContainSingle().Which.Code.Should().Be("PRF001");
    }

    [Fact]
    public void ValidateString_ValidProfile_RoundTripsThroughValidatedEdsAndDcfWriters()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia401-digital.eds");
        var eds = CanOpenFile.Eds.ReadFile(path);
        var rewritten = CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated);
        Check(rewritten).Should().BeEmpty();
        CanOpenFile.Eds.ReadString(rewritten).ObjectDictionary.Should().NotBeNull();
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 17, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc));
        var configured = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);
        Check(configured, CanOpenIniFormat.Dcf).Should().BeEmpty();
        CanOpenFile.Dcf.ReadString(configured).ObjectDictionary.Should().NotBeNull();
    }

    [Theory]
    [InlineData("6002", 5, "0", "0x00010191", "6000", 5, "ro")]
    [InlineData("6006", 5, "255", "0x00010191", "6000", 5, "ro")]
    [InlineData("6106", 6, "65535", "0x00010191", "6000", 5, "ro")]
    [InlineData("6126", 7, "4294967295", "0x00010191", "6000", 5, "ro")]
    [InlineData("6257", 1, "1", "0x00020191", "6200", 5, "rw")]
    [InlineData("6328", 7, "4294967295", "0x00020191", "6200", 5, "rw")]
    [InlineData("6442", 8, "1.0", "0x00080191", "6411", 3, "rw")]
    [InlineData("6447", 4, "1", "0x00080191", "6411", 3, "rw")]
    public void ValidateString_OptionalObjectVectors_AcceptCorrectAndRejectWrongDefaults(
        string index, int type, string expected, string device, string primary, int primaryType, string primaryAccess)
    {
        var good = Device(device, Array(primary, primaryType, primaryAccess, primaryAccess == "rw" ? "0" : null),
            Array(index, type, "rw", expected));
        Check(good).Should().BeEmpty();
        var wrong = Device(device, Array(primary, primaryType, primaryAccess, primaryAccess == "rw" ? "0" : null),
            Array(index, type, "rw", "17"));
        Check(wrong).Should().Contain(i => i.Code == "PRF002" && i.Key == "DefaultValue");
    }

    [Theory]
    [InlineData("true")]
    [InlineData("0x1")]
    [InlineData("1")]
    public void ValidateString_BooleanDefaultSpellings_CompareSemanticValue(string value)
        => Check(Device("0x00010191", Array("6000", 5, "ro"), Scalar("6005", 1, "rw", value, 0))).Should().BeEmpty();

    [Fact]
    public void ValidateString_ProfileObjectWrongList_ReportsListing()
        => Check(Device("0x00010191", Array("6000", 5, "ro")).Replace("OptionalObjects", "MandatoryObjects"))
            .Should().Contain(i => i.Code == "PRF002" && i.Message.Contains("OptionalObjects", StringComparison.Ordinal));

    [Fact]
    public void ValidateString_MissingRequiredSubIndices_AreReported()
    {
        Check(Device("0x00010191", "[6000]\nObjectType=8\nSubNumber=0\n"))
            .Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("sub-index 0", StringComparison.Ordinal))
            .And.Contain(i => i.Code == "PRF001" && i.Message.Contains("sub-index 1", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("255")]
    public void ValidateString_ArrayCountOutsideProfileBounds_ReportsCoherence(string count)
        => Check(Device("0x00010191", Array("6000", 5, "ro").Replace("DefaultValue=1", "DefaultValue=" + count)))
            .Should().Contain(i => i.Code == "PRF003");

    [Fact]
    public void ValidateString_ChannelCounts_AtMaxValue()
    {
        Check(Device("0x00010191", Array("6000", 5, "ro", count: 254))).Should().BeEmpty();
        Check(Device("0x00010191", Array("6000", 5, "ro"), Array("6020", 1, "ro", count: 128))).Should().BeEmpty();
        Check(Device("0x00010191", Array("6000", 5, "ro"), Array("6020", 1, "ro", count: 129)))
            .Should().Contain(i => i.Code == "PRF003" && i.Section == "6020sub0");
    }

    [Fact]
    public void ValidateString_AnalogueMapping_RequiresFirstTwelveEntriesOnly()
    {
        var inputs = Array("6401", 3, "ro", count: 13);
        var entry13 = Scalar("6401subD", 3, "ro", null, 1);
        inputs = inputs.Replace(entry13, entry13.Replace("PDOMapping=1", "PDOMapping=0"));
        Check(Device("0x00040191", inputs, Scalar("6423", 1, "rw", "0", 0))).Should().BeEmpty();

        var entry12 = Scalar("6401subC", 3, "ro", null, 1);
        inputs = inputs.Replace(entry12, entry12.Replace("PDOMapping=1", "PDOMapping=0"));
        Check(Device("0x00040191", inputs, Scalar("6423", 1, "rw", "0", 0)))
            .Should().ContainSingle(i => i.Code == "PRF002" && i.Key == "PDOMapping").Which.Section.Should().Be("6401subC");
    }

    [Fact]
    public void ValidateString_LogicalDeviceOffset_AtMaxValue()
    {
        var objects = new List<string>();
        for (var slot = 0; slot < 8; slot++)
        {
            objects.Add(Scalar((0x67FF + slot * 0x800).ToString("X", CultureInfo.InvariantCulture), 7, "ro", "0x00010191", 0));
            objects.Add(Array((0x6000 + slot * 0x800).ToString("X", CultureInfo.InvariantCulture), 5, "ro"));
        }

        Check(Device("0xFFFF0191", objects.ToArray())).Should().BeEmpty();
        objects.RemoveAt(objects.Count - 1);
        Check(Device("0xFFFF0191", objects.ToArray()))
            .Should().ContainSingle(i => i.Code == "PRF001").Which.Message.Should().Contain("9800");
    }

    [Fact]
    public void ValidateString_OptionalBlockWithoutPrimary_ReportsMissingPrimary()
        => Check(Device("0x00020191", Array("6200", 5, "rw", "0"), Array("6002", 5, "rw", "0")))
            .Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("6000", StringComparison.Ordinal));

    [Fact]
    public void ValidateString_EmptyOrPartialDescription_IsExplicitlyUnresolved()
    {
        Check("").Should().ContainSingle(i => i.Code == "PRF004");
        Check("[1000]\nDefaultValue=$NODEID+401\n").Should().ContainSingle(i => i.Code == "PRF004");
        Check(Device("0xFFFF0191")).Should().Contain(i => i.Code == "PRF001");
    }

    [Fact]
    public void ValidateString_LogicalDeviceGapAndMalformedType_AreExplicit()
    {
        Check(Device("0xFFFF0191", Scalar("6FFF", 7, "ro", "bad", 0)))
            .Should().Contain(i => i.Code == "PRF003").And.Contain(i => i.Code == "PRF004");
        Check(Device("0xFFFF0191", Scalar("67FF", 7, "ro", "0xFFFF0191", 0)))
            .Should().Contain(i => i.Code == "PRF004");
    }

    [Fact]
    public void ValidateString_FirstLogicalProfileMismatch_ReportsCoherence()
        => Check(Device("0xFFFF0191", Scalar("67FF", 7, "ro", "408", 0)))
            .Should().Contain(i => i.Code == "PRF003");

    [Fact]
    public void ValidateString_MultipleMarkerWithOnlyOneDevice_ReportsCoherence()
        => Check(Device("0xFFFF0191", Scalar("67FF", 7, "ro", "0x00010191", 0), Array("6000", 5, "ro")))
            .Should().Contain(i => i.Code == "PRF003");

    [Fact]
    public void ValidateString_DcfDeviceType_UsesConfiguredValue()
    {
        var text = Device("402") + "\n[1000]\nParameterValue=0x00010191\n";
        Check(text, CanOpenIniFormat.Dcf).Should().Contain(i => i.Code == "PRF001");
        Check(text).Should().Contain(i => i.Code == "PRF004").And.NotContain(i => i.Code == "PRF001");
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("$NODEID+1")]
    [InlineData("4294967296")]
    public void ValidateString_InvalidFixedDefault_DoesNotAbortThePass(string value)
        => Check(Device("0x00020191", Array("6200", 5, "rw", value)))
            .Should().Contain(i => i.Code == "PRF002" && i.Key == "DefaultValue");

    [Theory]
    [InlineData(CanOpenIniFormat.Eds)]
    [InlineData(CanOpenIniFormat.Dcf)]
    public void ValidateString_OmittedDefault_IsNotAnIncorrectDefault(CanOpenIniFormat format)
    {
        Check(Device("0x00020191", Array("6200", 5, "rw")), format).Should().BeEmpty();
        Check(Device("0x00010191", Array("6000", 5, "ro"), Scalar("6005", 1, "rw", null, 0)), format).Should().BeEmpty();
        const string compact = "[6200]\nObjectType=8\nCompactSubObj=1\nDataType=5\nAccessType=rw\nPDOMapping=1\n";
        Check(Device("0x00020191", compact), format).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_EmptyExplicitDefault_IsStillInvalid()
        => Check(Device("0x00020191", Array("6200", 5, "rw", "")))
            .Should().ContainSingle(i => i.Code == "PRF002" && i.Key == "DefaultValue");

    [Fact]
    public void ValidateString_ManufacturerSpecificDataType_IsNotInvented()
        => Check(Device("0x00080191", Array("6411", 3, "rw", "0"), Array("6414", 6, "rw", "9"))).Should().BeEmpty();

    [Fact]
    public void ValidateString_InputPolarity32Bit_IsNotPdoMappableInTheSelectedBaseline()
    {
        // CiA 312-2 v1.0.0 Table 2 fixes 6122h mapping to 0; adjacent arrays allow 0 or 1.
        var polarity = Array("6122", 7, "rw", "0");
        Check(Device("0x00010191", Array("6000", 5, "ro"), polarity))
            .Should().Contain(i => i.Code == "PRF002" && i.Key == "PDOMapping");
        Check(Device("0x00010191", Array("6000", 5, "ro"), polarity.Replace("PDOMapping=1", "PDOMapping=0")))
            .Should().BeEmpty();
    }

    [Fact]
    public void ProfileChecker_CancelledToken_IsObservedAtItsBoundary()
    {
        var issues = new List<IniValidationIssue>();
        using var reader = new StringReader(Device("0x00010191"));
        var document = RawIniDocument.Parse(reader, "profile.eds", issues, CancellationToken.None);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var checker = new ProfileChecker("profile.eds", document, false, issues, cts.Token);
        var act = () => checker.Run(null);
        act.Should().Throw<OperationCanceledException>();
    }
}
