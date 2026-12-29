namespace EdsDcfNet.Tests.Parsers;

using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

/// <summary>
/// Ordered section storage and the plain-dictionary fallback used when a caller
/// builds sections without <see cref="IniParser"/>.
/// </summary>
public class IniSectionDictionaryTests
{
    [Fact]
    public void Set_UpdatesAnExistingKey_WithoutChangingInsertionOrder()
    {
        var section = new IniSectionDictionary();

        section.Set("Group", "First");
        section.Set("group", "Second");
        section.Set("Lang-Bemerkung", "Hinweis");

        section.Count.Should().Be(2);
        section.EntriesInOrder().Should().Equal(
            new KeyValuePair<string, string>("Group", "Second"),
            new KeyValuePair<string, string>("Lang-Bemerkung", "Hinweis"));
    }

    [Fact]
    public void LineOf_FollowsTheLastOccurrenceAndLaterKeys()
    {
        var section = new IniSectionDictionary();
        section.Set("A", "1", 2);
        section.LineOf("a").Should().Be(2);

        section.Set("a", "2", 5);
        section.Set("B", "1", 6);
        section.Set("C", "1");

        section.LineOf("A").Should().Be(5);
        section.LineOf("b").Should().Be(6);
        section.LineOf("C").Should().BeNull("no line was given");
        section.LineOf("D").Should().BeNull();
    }

    [Fact]
    public void LineOf_KeyWithoutALine_IsNull()
    {
        var section = new IniSectionDictionary();
        section.Set("A", "1");

        section.LineOf("a").Should().BeNull("no line was given");
    }

    [Fact]
    public void LineOf_SectionWithManyKeys_FindsEveryLine()
    {
        var section = new IniSectionDictionary();
        for (var i = 1; i <= 100; i++)
            section.Set("Key" + i, "1", i);

        section.LineOf("key1").Should().Be(1);
        section.LineOf("KEY100").Should().Be(100);
        section.LineOf("Key101").Should().BeNull();
    }

    [Fact]
    public void SubIndexesOf_KnowsExactlyTheSectionsTheReaderLooksUp()
    {
        var sections = new IniSectionsDictionary();
        foreach (var name in new[]
        {
            "2000", "2000sub0", "2000SUBff", "2000subA", "ABCsub1", "abcSub2", "0sub0",
            "2000sub01", "02000sub1", "2000sub100", "2000sub", "sub1", "10000sub1", "2000sub 1", "+200sub1", "2000sub1Name",
        })
        {
            sections.Set(name, new IniSectionDictionary());
        }

        sections.SubIndexesOf(0x2000).Should().BeEquivalentTo(new byte[] { 0, 0xFF, 0xA });
        sections.SubIndexesOf(0xABC).Should().BeEquivalentTo(new byte[] { 1, 2 });
        sections.SubIndexesOf(0).Should().BeEquivalentTo(new byte[] { 0 });
        sections.SubIndexesOf(0x200).Should().BeEmpty();
        sections.SubIndexesOf(0x1000).Should().BeEmpty();
    }

    [Fact]
    public void ReadString_SubObjectsWithGapsUpToTheLastSubIndex_AreAllRead()
    {
        var eds = new EdsReader().ReadString("""
            [DeviceInfo]
            VendorName=Test
            [ManufacturerObjects]
            SupportedObjects=2
            1=0x2000
            2=0x2001
            [2000]
            ParameterName=Gaps
            ObjectType=0x9
            SubNumber=3
            [2000subFF]
            ParameterName=Last
            [2000sub0]
            ParameterName=Count
            [2000sub4]
            ParameterName=Four
            [2001]
            ParameterName=Compact
            ObjectType=0x8
            DataType=0x5
            CompactSubObj=3
            [2001sub2]
            ParameterName=Explicit
            [2001sub9]
            ParameterName=Beyond
            """);

        var objects = eds.ObjectDictionary.Objects;
        objects[0x2000].SubObjects.Keys.Should().Equal(0, 4, 0xFF);
        objects[0x2001].SubObjects.Keys.Should().Equal(0, 1, 2, 3, 9);
        objects[0x2001].SubObjects[2].ParameterName.Should().Be("Explicit");
    }

    [Fact]
    public void ReadString_ReaderDerivedOutsideTheLibrary_IsAskedForEverySubIndex()
    {
        var reader = new AskingReader();

        reader.ReadString("""
            [DeviceInfo]
            VendorName=Test
            [ManufacturerObjects]
            SupportedObjects=1
            1=0x2000
            [2000]
            ParameterName=Record
            ObjectType=0x9
            SubNumber=1
            [2000sub1]
            ParameterName=One
            """);

        reader.Asked.Should().Equal(Enumerable.Range(0, 256));
    }

    private sealed class AskingReader : EdsReader
    {
        public List<int> Asked { get; } = new();

        protected override CanOpenSubObject? ParseSubObject(
            Dictionary<string, Dictionary<string, string>> sections, ushort index, byte subIndex)
        {
            Asked.Add(subIndex);
            return base.ParseSubObject(sections, index, subIndex);
        }
    }

    [Fact]
    public void ParseObjectDictionary_PlainSectionDictionary_StillCapturesUnknownKeys()
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["MandatoryObjects"] = Section(("SupportedObjects", "1"), ("1", "0x2000")),
            ["2000"] = Section(
                ("ParameterName", "Vendor Object"),
                ("Group", "Motion"),
                ("ObjectType", "0x7"),
                ("SubNumber", "1")),
            ["2000sub1"] = Section(
                ("ParameterName", "Vendor Sub"),
                ("Lang-Bemerkung", "SubHinweis"))
        };

        var dictionary = new PlainSectionReader().Parse(sections);
        var obj = dictionary.Objects[0x2000];

        obj.ParameterName.Should().Be("Vendor Object");
        obj.RemainingEntries.Keys.Should().Equal("Group");
        obj.RemainingEntries["Group"].Should().Be("Motion");
        obj.SubObjects[1].ParameterName.Should().Be("Vendor Sub");
        obj.SubObjects[1].RemainingEntries.Keys.Should().Equal("Lang-Bemerkung");
        obj.SubObjects[1].RemainingEntries["Lang-Bemerkung"].Should().Be("SubHinweis");
    }

    private static Dictionary<string, string> Section(params (string Key, string Value)[] pairs)
    {
        var section = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in pairs)
            section[key] = value;
        return section;
    }

    private sealed class PlainSectionReader : CanOpenReaderBase
    {
        protected override string[] KnownSectionNames => Array.Empty<string>();

        public ObjectDictionary Parse(Dictionary<string, Dictionary<string, string>> sections)
            => ParseObjectDictionary(sections);
    }
}
