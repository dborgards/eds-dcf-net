namespace EdsDcfNet.Tests.Writers;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;
using EdsDcfNet.Writers;

/// <summary>
/// The final check of <c>UpdateString</c> compares a text read and written again with the canonical text
/// of the model. That is only free of false alarms when the writer is a fixpoint on what it reads:
/// <c>Write(Read(Write(Read(f))))</c> equals <c>Write(Read(f))</c> for every file the reader accepts.
/// </summary>
public class WriterFixpointTests
{
    private readonly ITestOutputHelper _output;

    public WriterFixpointTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> IniFixtures()
        => Directory.EnumerateFiles("Fixtures", "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".eds", StringComparison.OrdinalIgnoreCase)
                        || f.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(IniFixtures))]
    public void Writer_IsAFixpoint_OnEveryFixtureTheReaderAccepts(string path)
    {
        var text = IniTextDecoder.Decode(File.ReadAllBytes(path));
        var isDcf = path.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase);

        string once;
        string twice;
        try
        {
            if (isDcf)
            {
                once = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(text));
                twice = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(once));
            }
            else
            {
                once = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(text));
                twice = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(once));
            }
        }
        catch (EdsParseException ex)
        {
            _output.WriteLine("not accepted by the reader, skipped: " + path + ": " + ex.Message);
            return;
        }

        IniTextUpdater.FirstDifference(once, twice).Should().BeNull("the writer is a fixpoint on " + path);
    }

    [Fact]
    public void Fixtures_AreMeasured()
        => IniFixtures().Should().NotBeEmpty();

    [Fact]
    public void Writer_IsAFixpoint_OnTextsWithSpellingsTheReaderRenames()
    {
        const string head =
            "[DeviceInfo]\nVendorName=V\n\n[MandatoryObjects]\nSupportedObjects=1\n1=0x1000\n\n" +
            "[1000]\nParameterName=Device type\nObjectType=0x7\nDataType=0x0007\nAccessType=ro\n\n";
        const string modules =
            "[SupportedModules]\nNrOfEntries=1\n[M1ModuleInfo]\nProductName=M\nProductVersion=1\nProductRevision=0\nOrderCode=O\n" +
            "[M1FixedObjects]\nNrOfEntries=1\n1=0x6000\n[M01Fixed06000]\nParameterName=F\nObjectType=0x7\nDataType=0x5\nAccessType=ro\n" +
            "[M1SubExtends]\nNrOfEntries=1\n1=0x6100\n[M001SubExt006100]\nParameterName=E\nDataType=0x5\nAccessType=ro\nCount=1\n";
        var eds = head + "[DummyUsage]\nDummy1=1\nDummy0002=0\nDummy0001=0\n" + modules;
        var dcf = head + "[DeviceCommissioning]\nNodeID=5\nNodeName=N\n\n[DummyUsage]\nDummy1=1\n" + modules;

        var edsOnce = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(eds));
        var dcfOnce = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(dcf));

        IniTextUpdater.FirstDifference(edsOnce, CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(edsOnce))).Should().BeNull();
        IniTextUpdater.FirstDifference(dcfOnce, CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(dcfOnce))).Should().BeNull();
    }
}
