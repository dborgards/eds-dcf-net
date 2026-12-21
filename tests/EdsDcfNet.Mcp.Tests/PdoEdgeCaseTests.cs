namespace EdsDcfNet.Mcp.Tests;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using EdsDcfNet.Models;
using Xunit;

/// <summary>Edge cases of <c>explain_pdo_mapping</c> on generated files.</summary>
public sealed class PdoEdgeCaseTests : IDisposable
{
    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    [Theory]
    [InlineData("0", "0 = synchronous, acyclic (sent on SYNC after an event)")]
    [InlineData("240", "240 = synchronous, cyclic every 240 SYNC")]
    [InlineData("241", "241 = reserved")]
    [InlineData("252", "252 = RTR-only, synchronous")]
    [InlineData("253", "253 = RTR-only, event-driven")]
    [InlineData("255", "255 = event-driven (device profile / application profile specific)")]
    [InlineData("256", "256 = out of range (UNSIGNED8)")]
    [InlineData("abc", "abc")]
    public void TransmissionType_IsExplained(string value, string expected)
    {
        var pdo = Single(Communication(0x1800, "0x181", value, inhibit: "0", timer: "0") + Mapping(0x1A00, "1", "0x10010008"));

        pdo.TransmissionType.Should().Be(expected);
        pdo.InhibitTime.Should().Be("0 = no inhibit time");
        pdo.EventTimer.Should().Be("0 = no event timer");
    }

    [Fact]
    public void Timers_NotIntegers_AreLeftOut()
    {
        var pdo = Single(Communication(0x1400, "0x201", "0", inhibit: "soon", timer: "later") + Mapping(0x1600, "1", "0x10010008"));

        pdo.TransmissionType.Should().Be("0 = synchronous (received data takes effect at the next SYNC)");
        pdo.InhibitTime.Should().BeNull();
        pdo.EventTimer.Should().BeNull();
    }

    [Fact]
    public void CobId_ExtendedFrame_IsDecoded()
    {
        var pdo = Single(Communication(0x1800, "0x20000181", "255") + Mapping(0x1A00, "1", "0x10010008"));

        pdo.CanId.Should().Be("0x00000181 (29-bit)");
        pdo.Enabled.Should().BeTrue();
        pdo.Notes.Should().BeEmpty();
    }

    [Fact]
    public void CobId_HighBitsWithoutExtendedFlag_IsReported()
    {
        var pdo = Single(Communication(0x1800, "0x00012181", "255") + Mapping(0x1A00, "1", "0x10010008"));

        pdo.Notes.Should().Contain(n => n.Contains("bits 11..28", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, "COB-ID (sub-index 01) has no value.")]
    [InlineData("0xZZ", "'0xZZ' is not a valid integer*")]
    public void CobId_MissingOrInvalid_IsReported(string? cobId, string note)
    {
        var pdo = Single(Communication(0x1800, cobId, "255") + Mapping(0x1A00, "1", "0x10010008"));

        pdo.CanId.Should().BeNull();
        pdo.Notes.Should().Contain(n => Matches(n, note));
    }

    [Fact]
    public void MissingObjects_AreReported()
    {
        var report = Report(Communication(0x1801, "0x281", "255") + Mapping(0x1A02, "1", "0x10010008"), "transmit");

        report.Pdos.Select(p => p.Name).Should().Equal("TPDO2", "TPDO3");
        report.Pdos[0].MappingIndex.Should().BeNull();
        report.Pdos[0].Notes.Should().Contain("No mapping parameter object.");
        report.Pdos[1].CommunicationIndex.Should().BeNull();
        report.Pdos[1].Notes.Should().Contain(n => n.StartsWith("No communication parameter object", StringComparison.Ordinal));
    }

    [Fact]
    public void EmptyMapping_IsReported()
    {
        var pdo = Single(Communication(0x1800, "0x181", "255") + Mapping(0x1A00, "0"));

        pdo.Entries.Should().BeEmpty();
        pdo.Notes.Should().Contain(n => n.StartsWith("Mapping is empty", StringComparison.Ordinal));
    }

    [Fact]
    public void MappingWithoutCount_UsesHighestSubIndex()
    {
        var pdo = Single(Communication(0x1800, "0x181", "255") + Mapping(0x1A00, null, "0x10010008", "0x10010008"));

        pdo.Entries.Should().HaveCount(2);
        pdo.TotalBits.Should().Be(16);
        pdo.Notes.Should().Contain("0x1A00:00 has no value; the 2 defined mapping entries are listed instead.");
    }

    [Fact]
    public void MappingWithInvalidCount_IsReported()
    {
        var pdo = Single(Communication(0x1800, "0x181", "255") + Mapping(0x1A00, "65", "0x10010008"));

        pdo.Entries.Should().ContainSingle();
        pdo.Notes.Should().Contain("0x1A00:00 ('65') is not a valid count 0..64; the 1 defined mapping entries are listed instead.");
    }

    [Fact]
    public void DummyEntry_WrongLengthOrSubIndex_IsReported()
    {
        var pdo = Single(
            Communication(0x1400, "0x201", "255") +
            Mapping(0x1600, "3", "0x00050010", "0x00050108", "0x00090008") +
            "\n[DummyUsage]\nDummy0005=1\nDummy0009=1\n");

        pdo.Notes.Should().Equal(
            "0x0005:00: dummy entry of UNSIGNED8 is 8 bits, but the mapping says 16 bits.",
            "0x0005:01: a dummy entry must use sub-index 00.");
        pdo.Entries[2].Name.Should().Be("dummy entry (VISIBLE_STRING)");
    }

    [Fact]
    public void DummyEntry_Real32_IsRecognised()
    {
        var pdo = Single(
            Communication(0x1400, "0x201", "255") +
            Mapping(0x1600, "1", "0x00080020") +
            "\n[DummyUsage]\nDummy0008=1\n");

        pdo.Entries.Single().Name.Should().Be("dummy entry (REAL32)");
        pdo.Notes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(PdoMappingMode.Tpdo, false, "may only be mapped into a transmit PDO")]
    [InlineData(PdoMappingMode.Rpdo, true, "may only be mapped into a receive PDO")]
    public void DirectionalMappingMode_WrongDirection_IsReported(PdoMappingMode mode, bool transmit, string note)
    {
        var od = new ObjectDictionary();
        od.Objects[0x6000] = new CanOpenObject { Index = 0x6000, ParameterName = "Value", DataType = 0x0005, AccessType = AccessType.ReadWrite, PdoMappingMode = mode };
        var communication = (ushort)(transmit ? 0x1800 : 0x1400);
        var mapping = (ushort)(transmit ? 0x1A00 : 0x1600);
        od.Objects[communication] = Record(communication, ("0x181", 1));
        od.Objects[mapping] = Record(mapping, ("1", 0), ("0x60000008", 1));

        var pdo = PdoExplainer.Explain(od, transmit, nodeId: null).Single();

        pdo.Notes.Should().ContainSingle().Which.Should().Contain(note);
    }

    [Fact]
    public void ParameterValue_WinsOverDefaultValue()
    {
        var od = new ObjectDictionary();
        od.Objects[0x1800] = Record(0x1800, ("0x181", 1));
        od.Objects[0x1800].SubObjects[1].ParameterValue = "0x80000185";
        od.Objects[0x1A00] = Record(0x1A00, ("0", 0));

        var pdo = PdoExplainer.Explain(od, transmit: true, nodeId: null).Single();

        pdo.CobId.Should().Be("0x80000185");
        pdo.CanId.Should().Be("0x185 (11-bit)");
        pdo.Enabled.Should().BeFalse();
    }

    private static CanOpenObject Record(ushort index, params (string Value, byte Sub)[] subs)
    {
        var obj = new CanOpenObject { Index = index, ParameterName = "PDO", ObjectType = 0x9 };
        foreach (var (value, sub) in subs)
        {
            obj.SubObjects[sub] = new CanOpenSubObject { SubIndex = sub, ParameterName = "Entry", DataType = 0x0007, DefaultValue = value };
        }

        return obj;
    }

    [Fact]
    public void MappingEntries_MissingOrInvalid_AreReported()
    {
        var pdo = Single(Communication(0x1800, "0x181", "255") + Mapping(0x1A00, "3", "nonsense", null, "0x10010008"));

        pdo.Entries.Select(e => e.Target).Should().Equal("0x1001:00");
        pdo.Notes.Should().Contain(n => n.StartsWith("0x1A00:01: 'nonsense' is not a valid integer", StringComparison.Ordinal));
        pdo.Notes.Should().Contain("Mapping entry 0x1A00:02 has no value in the file.");
    }

    [Fact]
    public void Targets_SubIndexWriteOnlyAndDummy_AreChecked()
    {
        var pdo = Single(
            Communication(0x1800, "0x181", "255") +
            Mapping(0x1A00, "4", "0x10180120", "0x10180520", "0x30000008", "0x00060010") +
            Var(0x3000, null, "Command", "0x0005", "wo", "0", pdo: true));

        pdo.Entries[0].Name.Should().Be("Identity object / Vendor-ID");
        pdo.Entries[0].DataType.Should().Be("UNSIGNED32");
        pdo.Entries[1].Name.Should().Be("Identity object");
        pdo.Entries[1].DataType.Should().BeNull();
        pdo.Entries[3].Name.Should().Be("dummy entry (UNSIGNED16)");
        pdo.Notes.Should().Contain("0x1018:05: the mapped sub-index is not defined in this file.");
        pdo.Notes.Should().Contain(n => n.Contains("write-only but mapped into a transmit PDO", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.Contains("dummy mapping of 0x0006 is not declared", StringComparison.Ordinal));
        pdo.Notes.Should().Contain("0x0006:00: dummy entry in a transmit PDO.");
    }

    [Fact]
    public void Targets_ProcessInputInReceivePdo_IsReported()
    {
        var pdo = Single(
            Communication(0x1400, "0x201", "255") +
            Mapping(0x1600, "1", "0x30000008") +
            Var(0x3000, null, "Input", "0x0005", "rwr", "0", pdo: true));

        pdo.Notes.Should().ContainSingle().Which.Should().Contain("rwr (process input) but mapped into a receive PDO");
    }

    [Fact]
    public void ListObjects_NamesEveryObjectType()
    {
        var path = _files.Write("types.eds", TestFiles.CleanEds + WithObjectList(
            Object(0x3000, "Domain", "0x2", "0x000F") +
            Object(0x3001, "Array", "0x8", "0x0005") +
            Object(0x3002, "Odd", "0x3", "0x0005") +
            Object(0x3003, "Null", "0x0", "0x0005") +
            Object(0x3004, "Deftype", "0x5", "0x0007") +
            Object(0x3005, "Defstruct", "0x6", "0x0040")));

        var objects = DeviceTools.ListObjects(path, from: "0x3000").Objects;

        objects.Select(o => o.ObjectType).Should().Equal("DOMAIN", "ARRAY", "0x03", "NULL", "DEFTYPE", "DEFSTRUCT");
        objects[5].DataType.Should().Be("0x0040", "a type that is not a standard type is shown by its index");
    }

    [Fact]
    public void Targets_ConstStringAndUntyped_AreChecked()
    {
        var pdo = Single(
            Communication(0x1400, "0x201", "255") +
            Mapping(0x1600, "3", "0x30000008", "0x30010008", "0x30020008") +
            Var(0x3000, null, "Constant", "0x0005", "const", "1", pdo: true) +
            Var(0x3001, null, "Name", "0x0009", "rw", "abc", pdo: true) +
            string.Format(CultureInfo.InvariantCulture, "\n[3002]\nParameterName=Untyped\nObjectType=0x7\nAccessType=rw\nPDOMapping=1\n"));

        pdo.Notes.Should().ContainSingle().Which.Should().Contain("0x3000:00 (Constant) is read-only but mapped into a receive PDO");
        pdo.Entries[1].DataType.Should().Be("VISIBLE_STRING");
        pdo.Entries[2].DataType.Should().BeNull();
    }

    private PdoInfo Single(string sections) => Report(sections, "both").Pdos.Should().ContainSingle().Which;

    private PdoReport Report(string sections, string direction) =>
        DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.CleanEds + WithObjectList(sections)), direction);

    /// <summary>Appends an [OptionalObjects] list naming every object section, so the reader loads them.</summary>
    private static string WithObjectList(string sections)
    {
        var indexes = Regex.Matches(sections, @"^\[([0-9A-F]{4})\]", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value)
            .ToList();
        var sb = new StringBuilder(sections);
        sb.Append(CultureInfo.InvariantCulture, $"\n[OptionalObjects]\nSupportedObjects={indexes.Count}\n");
        for (var i = 0; i < indexes.Count; i++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{i + 1}=0x{indexes[i]}\n");
        }

        return sb.ToString();
    }

    private static bool Matches(string text, string pattern) =>
        pattern.EndsWith('*') ? text.StartsWith(pattern[..^1], StringComparison.Ordinal) : text == pattern;

    private static string Communication(int index, string? cobId, string type, string? inhibit = null, string? timer = null)
    {
        var sb = new StringBuilder();
        sb.Append(Header(index, "PDO communication parameter", "0x9", 6));
        sb.Append(Var(index, 0, "Highest sub-index supported", "0x0005", "const", "5"));
        if (cobId is not null)
        {
            sb.Append(Var(index, 1, "COB-ID", "0x0007", "rw", cobId));
        }

        sb.Append(Var(index, 2, "Transmission type", "0x0005", "rw", type));
        if (inhibit is not null)
        {
            sb.Append(Var(index, 3, "Inhibit time", "0x0006", "rw", inhibit));
        }

        if (timer is not null)
        {
            sb.Append(Var(index, 5, "Event timer", "0x0006", "rw", timer));
        }

        return sb.ToString();
    }

    private static string Mapping(int index, string? count, params string?[] entries)
    {
        var sb = new StringBuilder(Header(index, "PDO mapping parameter", "0x9", entries.Length + 1));
        if (count is not null)
        {
            sb.Append(Var(index, 0, "Number of mapped objects", "0x0005", "rw", count));
        }

        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i] is { } entry)
            {
                sb.Append(Var(index, i + 1, "Mapping entry", "0x0007", "rw", entry));
            }
        }

        return sb.ToString();
    }

    private static string Header(int index, string name, string objectType, int subNumber) => string.Format(
        CultureInfo.InvariantCulture,
        "\n[{0:X4}]\nParameterName={1}\nObjectType={2}\nSubNumber={3}\n",
        index, name, objectType, subNumber);

    private static string Object(int index, string name, string objectType, string dataType) => string.Format(
        CultureInfo.InvariantCulture,
        "\n[{0:X4}]\nParameterName={1}\nObjectType={2}\nDataType={3}\nAccessType=rw\n",
        index, name, objectType, dataType);

    private static string Var(int index, int? sub, string name, string dataType, string access, string value, bool pdo = false) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "\n[{0:X4}{1}]\nParameterName={2}\nObjectType=0x7\nDataType={3}\nAccessType={4}\nDefaultValue={5}\nPDOMapping={6}\n",
            index,
            sub is { } s ? "sub" + s.ToString("X", CultureInfo.InvariantCulture) : string.Empty,
            name,
            dataType,
            access,
            value,
            pdo ? 1 : 0);
}
