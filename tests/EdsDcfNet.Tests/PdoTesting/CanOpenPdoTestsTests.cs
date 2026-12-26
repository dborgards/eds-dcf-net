namespace EdsDcfNet.Tests.PdoTesting;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;

public class CanOpenPdoTestsTests
{
    private const string Studio = """
        {
          "pdoTests": 1,
          "tests": [
            {
              "name": "Größe",
              "pdo": "TPDO1",
              "frame": "00 80 FF",
              "expected": [
                { "object": "0x2000:00", "value": "32768" },
                { "object": "0x2001:00", "value": "-1" }
              ]
            }
          ]
        }
        """;

    // TPDO1 maps the objects one after the other. A data type of 0 is one the file does not say.
    private static ElectronicDataSheet Device(params (ushort Index, ushort DataType, byte Bits)[] objects)
    {
        var device = new ElectronicDataSheet();
        var mapping = Entry(0x1A00, objects.Length.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < objects.Length; i++)
        {
            var (index, dataType, bits) = objects[i];
            Add(mapping, (byte)(i + 1), string.Format(CultureInfo.InvariantCulture, "0x{0:X4}00{1:X2}", index, bits));
            if (dataType != 0)
                device.ObjectDictionary.Objects[index] = new CanOpenObject { Index = index, DataType = dataType };
        }

        device.ObjectDictionary.Objects[0x1A00] = mapping;
        return device;
    }

    private static CanOpenObject Entry(ushort index, string count)
    {
        var mapping = new CanOpenObject { Index = index };
        Add(mapping, 0, count);
        return mapping;
    }

    private static void Add(CanOpenObject mapping, byte subIndex, string? value)
        => mapping.SubObjects[subIndex] = new CanOpenSubObject { SubIndex = subIndex, DefaultValue = value };

    private static PdoTestCase Case(byte[] frame, params (ushort Index, string Value)[] expected)
        => new("Case", PdoDirection.Transmit, 1, frame, expected.Select(e => new PdoExpectation(e.Index, 0, e.Value)).ToList());

    private static PdoTestResult Run(ElectronicDataSheet device, PdoTestCase test)
        => CanOpenPdoTests.Run(device, new[] { test }).Should().ContainSingle().Subject;

    private static string? ActualOf(ushort dataType, byte bits, params byte[] frame)
        => Run(Device((0x2000, dataType, bits)), Case(frame, (0x2000, "no number"))).Deviations.Single().Actual;

    private static bool Passes(ushort dataType, byte bits, string expected, params byte[] frame)
        => Run(Device((0x2000, dataType, bits)), Case(frame, (0x2000, expected))).Passed;

    [Fact]
    public void Parse_FileOfTheStudio_ReadsTheTestCases()
    {
        var test = CanOpenPdoTests.Parse(Studio).Should().ContainSingle().Subject;

        test.Name.Should().Be("Größe");
        test.PdoName.Should().Be("TPDO1");
        test.MappingIndex.Should().Be(0x1A00);
        test.Frame.Should().Equal(0x00, 0x80, 0xFF);
        test.Expected.Should().Equal(new PdoExpectation(0x2000, 0, "32768"), new PdoExpectation(0x2001, 0, "-1"));
        test.Expected[0].Address.Should().Be("0x2000:00");
    }

    [Theory]
    [InlineData("TPDO512", "00 80 FF", "0x2001:00")]
    [InlineData("tpdo 1", "0080FF", "0x2001:0")]
    [InlineData("TPDO1", "0x00, 0x80, 0xFF", "0x2001:00")]
    [InlineData("TPDO1", "0-80-ff", "0X2001:00")]
    public void Parse_WrittenByHand_AcceptsOtherSpellings(string pdo, string frame, string address)
    {
        var test = CanOpenPdoTests.Parse(One(pdo, frame, address)).Single();

        test.Direction.Should().Be(PdoDirection.Transmit);
        test.Frame.Should().Equal(0x00, 0x80, 0xFF);
        test.Expected.Single().Address.Should().Be("0x2001:00");
    }

    [Fact]
    public void Parse_ReceivePdo_HasItsMappingParameter()
    {
        var test = CanOpenPdoTests.Parse(One("rpdo12", "00", "0x2001:00")).Single();

        test.PdoName.Should().Be("RPDO12");
        test.MappingIndex.Should().Be(0x160B);
    }

    private static string One(string pdo, string frame, string address)
        => "{\"pdoTests\":1,\"tests\":[{\"name\":\"a\",\"pdo\":\"" + pdo + "\",\"frame\":\"" + frame + "\",\"expected\":[{\"object\":\"" + address + "\",\"value\":\"1\"}]}]}";

    [Theory]
    [InlineData("", "*JSON*")]
    [InlineData("[]", "The file must be a JSON object.")]
    [InlineData("{}", "The file has no 'pdoTests'.")]
    [InlineData("""{"pdoTests":"1","tests":[]}""", "'pdoTests' must be the number 1.")]
    [InlineData("""{"pdoTests":2,"tests":[]}""", "'pdoTests' is 2, only version 1 is supported.")]
    [InlineData("""{"pdoTests":1,"tests":[],"more":1}""", "Unknown property 'more'.")]
    [InlineData("""{"pdoTests":1,"tests":null}""", "'tests' must be an array.")]
    [InlineData("""{"pdoTests":1,"tests":[null]}""", "A test case must be a JSON object.")]
    [InlineData("""{"pdoTests":1,"tests":[{"name":1,"pdo":"TPDO1","frame":"00","expected":[]}]}""", "'name' must be a string.")]
    [InlineData("""{"pdoTests":1,"tests":[{"name":"a","pdo":"TPDO1","frame":"00","expected":[]}]}""", "The test case 'a' expects no value.")]
    [InlineData("""{"pdoTests":1,"tests":[{"name":"a","pdo":"TPDO1","frame":"00","expected":[null]}]}""", "An expected value must be a JSON object.")]
    public void Parse_AnythingElse_IsRefused(string json, string message)
        => FluentActions.Invoking(() => CanOpenPdoTests.Parse(json)).Should().Throw<FormatException>().WithMessage(message);

    [Theory]
    [InlineData("PDO1", "00", "0x2000:00", "'PDO1' is no PDO*")]
    [InlineData("TPDO0", "00", "0x2000:00", "'TPDO0' is no PDO*")]
    [InlineData("TPDO513", "00", "0x2000:00", "'TPDO513' is no PDO*")]
    [InlineData("TPDO1\uFF12", "00", "0x2000:00", "*is no PDO*")]
    [InlineData("TPDO1", "", "0x2000:00", "'' is no frame*")]
    [InlineData("TPDO1", "x", "0x2000:00", "'x' is no frame*")]
    [InlineData("TPDO1", "010", "0x2000:00", "'010' is no frame*")]
    [InlineData("TPDO1", "181 01", "0x2000:00", "'181 01' is no frame*")]
    [InlineData("TPDO1", "01 02 03 04 05 06 07 08 09", "0x2000:00", "*more than 8 bytes.")]
    [InlineData("TPDO1", "00", "2000", "'2000' is no object*")]
    public void Parse_UnreadableText_SaysWhichOne(string pdo, string frame, string address, string message)
        => FluentActions.Invoking(() => CanOpenPdoTests.Parse(One(pdo, frame, address))).Should().Throw<FormatException>().WithMessage(message);

    [Fact]
    public void LoadFile_FileBesideTheDevice_IsRead()
    {
        var device = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".v1.eds");
        var path = CanOpenPdoTests.PathFor(device);
        path.Should().Be(device.Substring(0, device.Length - 4) + CanOpenPdoTests.FileExtension);
        File.WriteAllText(path, Studio);
        try
        {
            CanOpenPdoTests.LoadFile(path).Single().Name.Should().Be("Größe");
        }
        finally
        {
            File.Delete(path);
        }

        FluentActions.Invoking(() => CanOpenPdoTests.LoadFile(path)).Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void PublicMembers_NullArgument_Throw()
    {
        var none = Array.Empty<PdoTestCase>();

        FluentActions.Invoking(() => CanOpenPdoTests.PathFor(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.LoadFile(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.Parse(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.Run((ElectronicDataSheet)null!, none)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.Run((DeviceConfigurationFile)null!, none)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.Run(new ElectronicDataSheet(), null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => CanOpenPdoTests.Run(new DeviceConfigurationFile(), null!)).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Run_SameDescription_Passes()
    {
        var test = CanOpenPdoTests.Parse(Studio).Single();

        Run(Device((0x2000, CanOpenDataType.Unsigned16, 16), (0x2001, CanOpenDataType.Integer8, 8)), test).Passed.Should().BeTrue();
        Run(Device((0x2000, CanOpenDataType.Unsigned16, 16), (0x2001, CanOpenDataType.Integer8, 8), (0x2002, CanOpenDataType.Unsigned8, 8)), test)
            .Passed.Should().BeTrue("an object that was added does not fail a test case");
    }

    [Fact]
    public void Run_ChangedDescription_NamesWhatDiffers()
    {
        var test = CanOpenPdoTests.Parse(Studio).Single();

        var type = Run(Device((0x2000, CanOpenDataType.Integer16, 16), (0x2001, CanOpenDataType.Integer8, 8)), test);
        type.Passed.Should().BeFalse();
        type.Deviations.Should().Equal(new PdoDeviation(test.Expected[0], 1, "-32768"));
        type.Deviations[0].ToDisplayString().Should().Be("0x2000:00 expected 32768, got -32768");

        Run(Device((0x2001, CanOpenDataType.Integer8, 8), (0x2000, CanOpenDataType.Unsigned16, 16)), test)
            .Deviations.Should().Equal(new PdoDeviation(test.Expected[0], 2, "65408"), new PdoDeviation(test.Expected[1], 1, "0"));

        Run(Device((0x2000, CanOpenDataType.Unsigned16, 16)), test)
            .Deviations.Single().ToDisplayString().Should().Be("0x2001:00 expected -1, but the PDO does not carry the object");

        Run(Device((0x2000, CanOpenDataType.Unsigned16, 16), (0x0005, 0, 8), (0x2001, CanOpenDataType.Integer8, 8)), test)
            .Deviations.Single().ToDisplayString().Should().Be("0x2001:00 expected -1, but the frame ends before it");
    }

    [Fact]
    public void Run_ObjectMappedTwice_IsToldApartByItsOrder()
    {
        var device = Device((0x2000, CanOpenDataType.Unsigned8, 8), (0x2000, CanOpenDataType.Unsigned8, 8));

        Run(device, Case(new byte[] { 1, 2 }, (0x2000, "1"), (0x2000, "2"))).Passed.Should().BeTrue();
        Run(device, Case(new byte[] { 1, 2 }, (0x2000, "2"), (0x2000, "1"))).Deviations.Should().HaveCount(2);
        Run(device, Case(new byte[] { 1, 2 }, (0x2000, "1"), (0x2000, "2"), (0x2000, "2"))).Deviations.Single().MappingSubIndex.Should().BeNull();
    }

    [Fact]
    public void Run_NothingExpected_DoesNotPass()
        => Run(Device((0x2000, CanOpenDataType.Unsigned8, 8)), Case(new byte[] { 1 })).Passed.Should().BeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("65")]
    [InlineData("254")]
    [InlineData("3")]
    [InlineData("x")]
    public void Run_CountThatDescribesNoFrame_PdoIsMissing(string? count)
    {
        var device = Device((0x2000, CanOpenDataType.Unsigned8, 8), (0x2001, CanOpenDataType.Unsigned8, 8));
        device.ObjectDictionary.Objects[0x1A00].SubObjects[0].DefaultValue = count;

        var result = Run(device, Case(new byte[] { 1 }, (0x2000, "1")));

        (result.IsPdoMissing, result.Passed, result.Deviations.Count).Should().Be((true, false, 0));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0x20010000")]
    [InlineData("0x20010039")]
    [InlineData("$NODEID+0x20010008")]
    public void Run_EntryWithoutPlace_PdoIsMissing(string entry)
    {
        var device = Device((0x2000, CanOpenDataType.Unsigned8, 8), (0x2001, CanOpenDataType.Unsigned8, 8));
        device.ObjectDictionary.Objects[0x1A00].SubObjects[2].DefaultValue = entry;

        Run(device, Case(new byte[] { 1 }, (0x2000, "1"))).IsPdoMissing.Should().BeTrue();
    }

    [Theory]
    [InlineData(PdoDirection.Transmit, 2)]
    [InlineData(PdoDirection.Receive, 1)]
    [InlineData(PdoDirection.Receive, 513)]
    [InlineData(PdoDirection.Transmit, 513)]
    [InlineData(PdoDirection.Receive, 0)]
    public void Run_PdoThatIsNotThere_IsMissing(PdoDirection direction, int number)
        => Run(Device((0x2000, CanOpenDataType.Unsigned8, 8)), Case(new byte[] { 1 }, (0x2000, "1")) with { Direction = direction, Number = number })
            .IsPdoMissing.Should().BeTrue();

    [Fact]
    public void Run_Configuration_UsesTheConfiguredMappingAndNode()
    {
        var device = new DeviceConfigurationFile { DeviceCommissioning = new DeviceCommissioning { NodeId = 8 } };
        var mapping = Entry(0x1600, "1");
        Add(mapping, 1, "0x20000008");
        Add(mapping, 2, null);
        mapping.SubObjects[0].ParameterValue = "2";
        mapping.SubObjects[1].ParameterValue = " ";
        mapping.SubObjects[2].ParameterValue = "$NODEID+0x20010000";
        device.ObjectDictionary.Objects[0x1600] = mapping;
        var test = Case(new byte[] { 1, 2 }, (0x2001, "2")) with { Direction = PdoDirection.Receive };

        CanOpenPdoTests.Run(device, new[] { test }).Single().Passed.Should().BeTrue();

        device.DeviceCommissioning.NodeId = 0;
        CanOpenPdoTests.Run(device, new[] { test }).Single().IsPdoMissing.Should().BeTrue();
        device.DeviceCommissioning.NodeId = 8;
        device.DeviceCommissioning.IsNodeIdAssumed = true;
        CanOpenPdoTests.Run(device, new[] { test }).Single().IsPdoMissing.Should().BeTrue();
    }

    [Fact]
    public void Run_SubObjects_HaveTheirOwnDataType()
    {
        var device = Device((0x2000, CanOpenDataType.Unsigned8, 8));
        var record = device.ObjectDictionary.Objects[0x2000];
        record.SubObjects[1] = new CanOpenSubObject { SubIndex = 1, DataType = CanOpenDataType.Integer8 };
        var test = Case(new byte[] { 0xFF }) with { Expected = new[] { new PdoExpectation(0x2000, 1, "-1") } };
        var entry = device.ObjectDictionary.Objects[0x1A00].SubObjects[1];

        entry.DefaultValue = "0x20000108";
        Run(device, test).Passed.Should().BeTrue();

        entry.DefaultValue = "0x20000208";
        Run(device, test with { Expected = new[] { new PdoExpectation(0x2000, 2, "-1") } }).Deviations.Single().Actual.Should().Be("0xFF");

        record.SubObjects.Clear();
        entry.DefaultValue = "0x20000108";
        Run(device, test).Deviations.Single().Actual.Should().Be("0xFF", "a VAR has no sub-index 1");
    }

    [Fact]
    public void Run_BitsAcrossBytes_StartAtTheLowestBit()
    {
        var device = Device((0x2000, CanOpenDataType.Boolean, 1), (0x2001, CanOpenDataType.Unsigned8, 7), (0x2002, CanOpenDataType.Integer16, 12));

        Run(device, Case(new byte[] { 0x03, 0xFE, 0x0F }, (0x2000, "1"), (0x2001, "1"), (0x2002, "-2"))).Passed.Should().BeTrue();
    }

    [Fact]
    public void Run_Integers_AtMaxValue()
    {
        byte[] ones = { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
        byte[] lowest = { 0, 0, 0, 0, 0, 0, 0, 0x80 };

        ActualOf(CanOpenDataType.Unsigned64, 64, ones).Should().Be("18446744073709551615");
        ActualOf(CanOpenDataType.Integer64, 64, ones).Should().Be("-1");
        ActualOf(CanOpenDataType.Integer64, 64, lowest).Should().Be("-9223372036854775808");
        ActualOf(CanOpenDataType.Boolean, 1, 1).Should().Be("1");
        ActualOf(0, 12, 0xBC, 0x0A).Should().Be("0xABC");
        Passes(CanOpenDataType.Unsigned64, 64, "0xFFFFFFFFFFFFFFFF", ones).Should().BeTrue();
        Passes(CanOpenDataType.Unsigned64, 64, "0x1FFFFFFFFFFFFFFFF", ones).Should().BeFalse();
    }

    [Theory]
    [InlineData("10", true)]
    [InlineData(" +10 ", true)]
    [InlineData("010", true)]
    [InlineData("0x0A", true)]
    [InlineData("0X0a", true)]
    [InlineData("8", false)]
    [InlineData("0x", false)]
    [InlineData("0xG", false)]
    [InlineData("10.0", false)]
    [InlineData("", false)]
    public void Run_ExpectedInteger_IsDecimalOrAPattern(string expected, bool passes)
        => Passes(CanOpenDataType.Unsigned8, 8, expected, 10).Should().Be(passes);

    [Fact]
    public void Run_SignedPattern_IsTheBits()
    {
        Passes(CanOpenDataType.Integer8, 8, "0xFF", 0xFF).Should().BeTrue();
        Passes(CanOpenDataType.Integer8, 8, "255", 0xFF).Should().BeFalse();
    }

    [Theory]
    [InlineData("2.5", true)]
    [InlineData("2,5", true)]
    [InlineData("0x40200000", true)]
    [InlineData("2.6", false)]
    [InlineData("2", false)]
    [InlineData("1e99", false)]
    [InlineData("x", false)]
    public void Run_Real32_IsComparedAsNumber(string expected, bool passes)
        => Passes(CanOpenDataType.Real32, 32, expected, 0x00, 0x00, 0x20, 0x40).Should().Be(passes);

    [Theory]
    [InlineData("9007199254740993", false)]
    [InlineData("9007199254740992", true)]
    [InlineData("9007199254740992.0", true)]
    [InlineData("0x4340000000000000", true)]
    public void Run_Real64_IsNotRoundedIntoAMatch(string expected, bool passes)
        => Passes(CanOpenDataType.Real64, 64, expected, 0, 0, 0, 0, 0, 0, 0x40, 0x43).Should().Be(passes);

    [Theory]
    [InlineData("0x80000000", true)]
    [InlineData("0x00000000", false)]
    [InlineData("0", true)]
    [InlineData("0.0", true)]
    [InlineData("0x180000000", false)]
    public void Run_Real32SignedZero_HexMatchesExactBits(string expected, bool passes)
        => Passes(CanOpenDataType.Real32, 32, expected, 0, 0, 0, 0x80).Should().Be(passes);

    [Theory]
    [InlineData("0x8000000000000000", true)]
    [InlineData("0x0000000000000000", false)]
    [InlineData("0", true)]
    [InlineData("0.0", true)]
    [InlineData("0x18000000000000000", false)]
    public void Run_Real64SignedZero_HexMatchesExactBits(string expected, bool passes)
        => Passes(CanOpenDataType.Real64, 64, expected, 0, 0, 0, 0, 0, 0, 0, 0x80).Should().Be(passes);

    [Theory]
    [InlineData("0x7FC00001", true)]
    [InlineData("0x7FC00002", false)]
    [InlineData("NaN", true)]
    public void Run_Real32NaN_HexMatchesExactPayload(string expected, bool passes)
        => Passes(CanOpenDataType.Real32, 32, expected, 1, 0, 0xC0, 0x7F).Should().Be(passes);

    [Theory]
    [InlineData("0x7FF8000000000001", true)]
    [InlineData("0x7FF8000000000002", false)]
    [InlineData("NaN", true)]
    public void Run_Real64NaN_HexMatchesExactPayload(string expected, bool passes)
        => Passes(CanOpenDataType.Real64, 64, expected, 1, 0, 0, 0, 0, 0, 0xF8, 0x7F).Should().Be(passes);

    [Fact]
    public void Run_RealValues_AreWrittenExactly()
    {
        ActualOf(CanOpenDataType.Real32, 32, 0xA3, 0x79, 0xEB, 0x4C).Should().Be("123456792");
        ActualOf(CanOpenDataType.Real32, 32, 0x00, 0x00, 0x20, 0x40).Should().Be("2.5");
        ActualOf(CanOpenDataType.Real64, 64, 0, 0, 0, 0, 0, 0, 0x04, 0x40).Should().Be("2.5");
        ActualOf(CanOpenDataType.Real32, 32, 0x00, 0x00, 0x80, 0x7F).Should().Be("Infinity");
        ActualOf(CanOpenDataType.Real32, 32, 0x00, 0x00, 0xC0, 0x7F).Should().Be("NaN");
        ActualOf(CanOpenDataType.Real32, 16, 0x01, 0x00).Should().Be("0x0001", "a REAL32 in 16 bits is no number");
        ActualOf(CanOpenDataType.Real64, 32, 0x01, 0, 0, 0).Should().Be("0x00000001");
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(-1e-300)]
    [InlineData(double.Epsilon)]
    [InlineData(0.84551240822557006)] // "R" loses its last digit on .NET Framework
    public void Run_ActualReal64_IsAcceptedAsExpectedValue(double real)
    {
        var frame = BitConverter.GetBytes(real);

        Passes(CanOpenDataType.Real64, 64, ActualOf(CanOpenDataType.Real64, 64, frame)!, frame).Should().BeTrue();
    }

    [Fact]
    public void Run_RealThatIsNoNumber_MatchesItself()
    {
        Passes(CanOpenDataType.Real32, 32, "NaN", 0x00, 0x00, 0xC0, 0x7F).Should().BeTrue();
        Passes(CanOpenDataType.Real32, 32, "Infinity", 0x00, 0x00, 0x80, 0x7F).Should().BeTrue();
        Passes(CanOpenDataType.Real32, 32, "1e99", 0x00, 0x00, 0x80, 0x7F).Should().BeFalse("a number that is too large is not infinite");
        Passes(CanOpenDataType.Real32, 32, "0", 0x00, 0x00, 0xC0, 0x7F).Should().BeFalse();
    }

    [Fact]
    public void Run_IntegerThatBecameReal_StillMeansTheSameNumber()
    {
        Passes(CanOpenDataType.Real32, 32, "16777216", 0, 0, 0x80, 0x4B).Should().BeTrue();
        Passes(CanOpenDataType.Real32, 32, "16777217", 0, 0, 0x80, 0x4B).Should().BeFalse();
    }
}
