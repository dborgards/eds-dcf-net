namespace EdsDcfNet.Tests.Integration;

using System.Text;
using System.Text.RegularExpressions;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

/// <summary>
/// <c>UpdateString</c> of the INI format entry points: an unchanged model gives back the text, a
/// changed model changes only the lines that carry the change.
/// </summary>
public class UpdateStringTests
{
    private static readonly string[] RoundTripFiles =
    {
        "lf.eds", "crlf.eds", "mixed-endings.eds", "cr-only.eds", "utf8-no-bom.eds", "utf8-bom.eds",
        "latin1.eds", "utf16le-bom.eds", "comments.eds", "unknown-section.eds", "formatting.eds",
        "lf.dcf", "crlf.dcf", "comments.dcf",
    };

    public static IEnumerable<object[]> RoundTripCorpus()
        => RoundTripFiles.Select(f => new object[] { f });

    private static string LoadText(string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine("Fixtures", "RoundTrip", file));
        return IniTextDecoder.Decode(bytes);
    }

    private static bool IsDcf(string file) => file.EndsWith(".dcf", StringComparison.Ordinal);

    // ---------------------------------------------------------------- corpus: unchanged

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void UpdateString_RoundTripCorpus_UnchangedModel_ReturnsTheTextByteForByte(string file)
    {
        var text = LoadText(file);

        var result = IsDcf(file)
            ? CanOpenFile.Dcf.UpdateString(text, CanOpenFile.Dcf.ReadString(text))
            : CanOpenFile.Eds.UpdateString(text, CanOpenFile.Eds.ReadString(text));

        result.Should().Be(text);
    }

    // ---------------------------------------------------------------- corpus: one value changed

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void UpdateString_RoundTripCorpus_ChangedProductName_ChangesExactlyThatLine(string file)
    {
        var text = LoadText(file);
        string result;
        string canonicalExpected;
        string canonicalActual;
        if (IsDcf(file))
        {
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.DeviceInfo.ProductName = "Changed Product";
            result = CanOpenFile.Dcf.UpdateString(text, dcf);
            canonicalExpected = CanOpenFile.Dcf.WriteToString(dcf);
            canonicalActual = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(result));
        }
        else
        {
            var eds = CanOpenFile.Eds.ReadString(text);
            eds.DeviceInfo.ProductName = "Changed Product";
            result = CanOpenFile.Eds.UpdateString(text, eds);
            canonicalExpected = CanOpenFile.Eds.WriteToString(eds);
            canonicalActual = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(result));
        }

        var before = SplitLines(text);
        var after = SplitLines(result);
        after.Should().HaveSameCount(before);
        var differing = Enumerable.Range(0, before.Count).Where(i => before[i] != after[i]).ToList();
        differing.Should().ContainSingle();
        before[differing[0]].Should().MatchRegex(@"^\s*(?i:ProductName)\s*=");
        after[differing[0]].Should().Contain("Changed Product");
        canonicalActual.Should().Be(canonicalExpected);
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void UpdateString_RoundTripCorpus_ChangedObjectDefaultValue_ChangesExactlyThatLine(string file)
    {
        var text = LoadText(file);
        string result;
        if (IsDcf(file))
        {
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.ObjectDictionary.Objects[0x1017].DefaultValue = "1234";
            result = CanOpenFile.Dcf.UpdateString(text, dcf);
            CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(result)).Should().Be(CanOpenFile.Dcf.WriteToString(dcf));
        }
        else
        {
            var eds = CanOpenFile.Eds.ReadString(text);
            eds.ObjectDictionary.Objects[0x1017].DefaultValue = "1234";
            result = CanOpenFile.Eds.UpdateString(text, eds);
            CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(result)).Should().Be(CanOpenFile.Eds.WriteToString(eds));
        }

        var before = SplitLines(text);
        var after = SplitLines(result);
        after.Should().HaveSameCount(before);
        var differing = Enumerable.Range(0, before.Count).Where(i => before[i] != after[i]).ToList();
        differing.Should().ContainSingle();
        before[differing[0]].Should().MatchRegex(@"^\s*(?i:DefaultValue)\s*=");
        after[differing[0]].Should().Contain("1234");
    }

    [Theory]
    [InlineData("lf.dcf")]
    [InlineData("crlf.dcf")]
    [InlineData("comments.dcf")]
    public void UpdateString_Dcf_ChangedParameterValueAndNodeId_ChangesExactlyThoseLines(string file)
    {
        var text = LoadText(file);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.ObjectDictionary.Objects[0x1017].ParameterValue = "750";
        dcf.DeviceCommissioning.NodeId = 9;

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        var before = SplitLines(text);
        var after = SplitLines(result);
        after.Should().HaveSameCount(before);
        var differing = Enumerable.Range(0, before.Count).Where(i => before[i] != after[i]).ToList();
        differing.Should().HaveCount(2);
        differing.Select(i => before[i].Trim()).Should().BeEquivalentTo(new[] { "ParameterValue=500", "NodeID=5" });
        differing.Select(i => after[i].Trim()).Should().BeEquivalentTo(new[] { "ParameterValue=750", "NodeID=9" });
        CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(result)).Should().Be(CanOpenFile.Dcf.WriteToString(dcf));
    }

    // ---------------------------------------------------------------- corpus: object added / removed

    [Theory]
    [InlineData("SubNumber=2")]
    [InlineData("CompactSubObj=2")]
    [InlineData("SubNumber=2\nCompactSubObj=2")]
    public void UpdateString_ReplaceScalarWithEmptyArray_RemovesOldCounts(string counts)
    {
        var text = LoadText("lf.eds") + "\n" + counts + "\n";
        var eds = CanOpenFile.Eds.ReadString(text);
        eds.ObjectDictionary.Objects[0x2000] = new CanOpenObject
        {
            Index = 0x2000, ObjectType = 8, ParameterName = "Array"
        };
        var result = CanOpenFile.Eds.UpdateString(text, eds);
        result[result.IndexOf("[2000]", StringComparison.Ordinal)..].Should()
            .NotContain("SubNumber").And.NotContain("CompactSubObj");
        CanOpenFile.Eds.ReadString(result).ObjectDictionary.Objects[0x2000].SubObjects.Should().BeEmpty();
    }

    [Fact]
    public void UpdateString_SubExtensionWithoutObjectType_UsesImplicitVar()
    {
        var text = LoadText("lf.eds") + "\n[SupportedModules]\nNrOfEntries=1\n[M1ModuleInfo]\nProductName=Module\n" +
            "[M1SubExtends]\nNrOfEntries=1\n1=0x6100\n[M01SubExt06100]\nParameterName=Value\n" +
            "ObjectType=8\nLowLimit=1\nHighLimit=9\nDefaultValue=7\nCount=1\n";
        var eds = CanOpenFile.Eds.ReadString(text);
        var extension = eds.SupportedModules[0].SubExtensionDefinitions[0x6100];
        extension.ObjectType = null;
        extension.LowLimit = extension.HighLimit = extension.DefaultValue = null;
        var result = CanOpenFile.Eds.UpdateString(text, eds);
        result[result.IndexOf("[M01SubExt06100]", StringComparison.Ordinal)..].Should()
            .NotContain("ObjectType").And.NotContain("LowLimit").And.NotContain("HighLimit").And.NotContain("DefaultValue");
    }

    [Theory]
    [InlineData("lf.eds", "0x8")]
    [InlineData("lf.dcf", "0x8")]
    [InlineData("lf.eds", "0x9")]
    [InlineData("lf.dcf", "0x9")]
    [InlineData("lf.eds", "0x6")]
    [InlineData("lf.eds", "0x2")]
    [InlineData("lf.dcf", "0x2")]
    public void UpdateString_ReplaceObject_RemovesNewlyWritableValuesAbsentFromReplacement(string file, string type)
    {
        var source = LoadText(file);
        var text = source[..source.IndexOf("[2000]", StringComparison.Ordinal)] +
            "[2000]\nParameterName=Table\nObjectType=" + type +
            "\n; vendor note\nDefaultValue=7\nlowLIMIT=0\nLowLimit = 1\nHighLimit=9\n" +
            (type == "0x2" ? "" : "SubNumber=1\n\n[2000sub0]\nParameterName=Count\nObjectType=7\nDataType=5\n");
        var variable = new CanOpenObject { Index = 0x2000, ParameterName = "Value", ObjectType = 7, DataType = 5 };
        string updated;
        if (IsDcf(file))
        {
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.ObjectDictionary.Objects[0x2000] = variable;
            updated = CanOpenFile.Dcf.UpdateString(text, dcf);
        }
        else
        {
            var eds = CanOpenFile.Eds.ReadString(text);
            eds.ObjectDictionary.Objects[0x2000] = variable;
            updated = CanOpenFile.Eds.UpdateString(text, eds);
        }

        updated[updated.IndexOf("[2000]", StringComparison.Ordinal)..].Should()
            .Contain("; vendor note\n").And.Contain("ParameterName=Value")
            .And.NotContainEquivalentOf("LowLimit").And.NotContain("DefaultValue")
            .And.NotContain("HighLimit").And.NotContain("[2000sub0]");
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void UpdateString_RoundTripCorpus_AddedObject_AddsSectionAndListLines(string file)
    {
        var text = LoadText(file);
        var added = new CanOpenObject
        {
            Index = 0x2001,
            ParameterName = "Added Item",
            ObjectType = 0x7,
            DataType = 0x0005,
            AccessType = AccessType.ReadWrite,
            DefaultValue = "7",
        };

        string result;
        string expectedCanonical;
        string actualCanonical;
        if (IsDcf(file))
        {
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.ObjectDictionary.Objects[0x2001] = added;
            dcf.ObjectDictionary.ManufacturerObjects.Add(0x2001);
            result = CanOpenFile.Dcf.UpdateString(text, dcf);
            expectedCanonical = CanOpenFile.Dcf.WriteToString(dcf);
            actualCanonical = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(result));
        }
        else
        {
            var eds = CanOpenFile.Eds.ReadString(text);
            eds.ObjectDictionary.Objects[0x2001] = added;
            eds.ObjectDictionary.ManufacturerObjects.Add(0x2001);
            result = CanOpenFile.Eds.UpdateString(text, eds);
            expectedCanonical = CanOpenFile.Eds.WriteToString(eds);
            actualCanonical = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(result));
        }

        var (removed, inserted) = Diff(SplitLines(text), SplitLines(result));
        DropTerminatorOnlyChanges(removed, inserted, text);

        // Only the list count changes in the old text; everything else is new.
        removed.Select(l => l.Trim()).Should().OnlyContain(l => Regex.IsMatch(l, @"^(?i:SupportedObjects)\s*=\s*1$"));
        inserted.Select(l => l.Trim()).Should().Contain(new[] { "[2001]", "ParameterName=Added Item", "2=0x2001" });
        inserted.Select(l => l.Trim()).Should().Contain(l => Regex.IsMatch(l, @"^SupportedObjects\s*=\s*2$"));
        inserted.Select(l => l.Trim()).Where(l => l.Length > 0).Should().OnlyContain(l => IsAddedObjectLine(l));
        actualCanonical.Should().Be(expectedCanonical);
    }

    private static bool IsAddedObjectLine(string line)
        => line == "[2001]"
           || line.StartsWith("ParameterName=Added Item", StringComparison.Ordinal)
           || line == "ObjectType=0x7" || line == "DataType=0x5" || line == "AccessType=rw"
           || line == "DefaultValue=7" || line == "PDOMapping=0" || line == "2=0x2001"
           || Regex.IsMatch(line, @"^SupportedObjects\s*=\s*2$");

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void UpdateString_RoundTripCorpus_RemovedObject_RemovesSectionAndListLines(string file)
    {
        var text = LoadText(file);
        string result;
        string expectedCanonical;
        string actualCanonical;
        if (IsDcf(file))
        {
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.ObjectDictionary.Objects.Remove(0x6000);
            dcf.ObjectDictionary.OptionalObjects.Remove(0x6000);
            result = CanOpenFile.Dcf.UpdateString(text, dcf);
            expectedCanonical = CanOpenFile.Dcf.WriteToString(dcf);
            actualCanonical = CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(result));
        }
        else
        {
            var eds = CanOpenFile.Eds.ReadString(text);
            eds.ObjectDictionary.Objects.Remove(0x6000);
            eds.ObjectDictionary.OptionalObjects.Remove(0x6000);
            result = CanOpenFile.Eds.UpdateString(text, eds);
            expectedCanonical = CanOpenFile.Eds.WriteToString(eds);
            actualCanonical = CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(result));
        }

        var (removed, inserted) = Diff(SplitLines(text), SplitLines(result));

        removed.Select(l => l.Trim()).Should().Contain("[6000]");
        removed.Select(l => l.Trim()).Should().Contain(l => Regex.IsMatch(l, @"^(?i:ParameterName)\s*=\s*Status Word$"));
        // What is not the section and not list bookkeeping must not be touched.
        removed.Select(l => l.Trim()).Where(l => l.Length > 0).Should().OnlyContain(l =>
            l == "[6000]" || Regex.IsMatch(l, @"^(?i:ParameterName|ObjectType|DataType|AccessType|PDOMapping|SupportedObjects)\s*=") || Regex.IsMatch(l, @"^\d+\s*=\s*0x[0-9A-Fa-f]+$"));
        inserted.Select(l => l.Trim()).Where(l => l.Length > 0).Should().OnlyContain(l =>
            Regex.IsMatch(l, @"^(?i:SupportedObjects)\s*=\s*2$") || Regex.IsMatch(l, @"^\d+\s*=\s*0x[0-9A-Fa-f]+$"));
        actualCanonical.Should().Be(expectedCanonical);
        result.Should().NotContain("[6000]");
    }

    // ---------------------------------------------------------------- inline: all formats

    private const string EdsText =
        "; my edit\r\n[FileInfo]\r\nFileName=x.eds\r\n\r\n[DeviceInfo]\r\nVendorName = Acme\r\nVendorNumber=0x00000001\r\n\r\n[MandatoryObjects]\r\nSupportedObjects=0\r\n";

    [Fact]
    public void UpdateString_Eds_UnchangedModel_ReturnsTheSameInstance()
    {
        var eds = CanOpenFile.Eds.ReadString(EdsText);

        CanOpenFile.Eds.UpdateString(EdsText, eds).Should().BeSameAs(EdsText);
    }

    [Fact]
    public void UpdateString_Eds_ChangedVendorName_KeepsSpellingAndComment()
    {
        var eds = CanOpenFile.Eds.ReadString(EdsText);
        eds.DeviceInfo.VendorName = "Beta";

        var result = CanOpenFile.Eds.UpdateString(EdsText, eds);

        result.Should().Be(EdsText.Replace("VendorName = Acme", "VendorName = Beta"));
    }

    [Fact]
    public void UpdateString_Eds_DefaultOmittedByFile_ChangedInModel_IsInserted()
    {
        var eds = CanOpenFile.Eds.ReadString(EdsText);
        eds.DeviceInfo.OrderCode = "ORD-1";

        var result = CanOpenFile.Eds.UpdateString(EdsText, eds);

        result.Should().Contain("OrderCode=ORD-1\r\n");
        CanOpenFile.Eds.ReadString(result).DeviceInfo.OrderCode.Should().Be("ORD-1");
    }

    [Fact]
    public void UpdateString_Eds_WithOptions_ValidatesLikeWriteToString()
    {
        var eds = CanOpenFile.Eds.ReadString(EdsText);
        eds.DeviceInfo.GroupMessaging = true;
        eds.ObjectDictionary.MandatoryObjects.Add(0x9999); // listed, but no such object
        var options = CanOpenWriteOptions.Validated;

        var act = () => CanOpenFile.Eds.UpdateString(EdsText, eds, options);

        act.Should().Throw<ModelValidationException>();
    }

    [Fact]
    public void UpdateString_Eds_NewLineOption_DoesNotChangeTheLineEndingsOfTheText()
    {
        var eds = CanOpenFile.Eds.ReadString(EdsText);
        eds.DeviceInfo.OrderCode = "ORD-1";

        var result = CanOpenFile.Eds.UpdateString(EdsText, eds, new CanOpenWriteOptions { NewLine = "\n" });

        result.Should().Contain("OrderCode=ORD-1\r\n");
        result.Replace("\r\n", string.Empty).Should().NotContain("\n");
    }

    [Fact]
    public void UpdateString_Eds_RejectedOriginal_ThrowsReaderException()
    {
        var eds = new ElectronicDataSheet();

        var act = () => CanOpenFile.Eds.UpdateString("key=outside any section\n", eds);

        act.Should().Throw<EdsParseException>();
    }

    [Fact]
    public void UpdateString_Eds_LeadingByteOrderMarkCharacter_IsRejectedLikeTheReader()
    {
        var text = "\uFEFF[FileInfo]\r\nFileName=x.eds\r\n" + EdsText.Substring(EdsText.IndexOf("[DeviceInfo]", StringComparison.Ordinal));
        var read = () => CanOpenFile.Eds.ReadString(text);
        var eds = CanOpenFile.Eds.ReadString(EdsText);

        var act = () => CanOpenFile.Eds.UpdateString(text, eds);

        read.Should().Throw<EdsParseException>();
        act.Should().Throw<EdsParseException>();
    }

    [Fact]
    public void UpdateString_Eds_NullArguments_ThrowArgumentNullException()
    {
        var eds = new ElectronicDataSheet();

        var nullText = () => CanOpenFile.Eds.UpdateString(null!, eds);
        var nullModel = () => CanOpenFile.Eds.UpdateString("[FileInfo]\n", null!);
        var nullModelWithOptions = () => CanOpenFile.Eds.UpdateString("[FileInfo]\n", null!, null);

        nullText.Should().Throw<ArgumentNullException>().WithParameterName("originalText");
        nullModel.Should().Throw<ArgumentNullException>().WithParameterName("eds");
        nullModelWithOptions.Should().Throw<ArgumentNullException>().WithParameterName("eds");
    }

    [Fact]
    public void UpdateString_Dcf_NullArguments_ThrowArgumentNullException()
    {
        var nullText = () => CanOpenFile.Dcf.UpdateString(null!, new DeviceConfigurationFile());
        var nullModel = () => CanOpenFile.Dcf.UpdateString("[FileInfo]\n", null!);

        nullText.Should().Throw<ArgumentNullException>().WithParameterName("originalText");
        nullModel.Should().Throw<ArgumentNullException>().WithParameterName("dcf");
    }

    [Fact]
    public void UpdateString_Dcf_WithOptions_ChangedNodeName_ChangesOnlyThatLine()
    {
        var text = File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", "crlf.dcf"));
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeName = "Renamed";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf, CanOpenWriteOptions.Default);

        result.Should().Be(text.Replace("NodeName=Valve 5", "NodeName=Renamed"));
    }

    private const string CpjText =
        "; project\n[Topology]\nNetName=Net A\nNodes=0x01\nNode1Present=0x01\nNode1Name=Drive\nNode1DCFName=drive.dcf\nEDSBaseName=/eds/\n";

    [Fact]
    public void UpdateString_Cpj_UnchangedModel_ReturnsTheSameInstance()
    {
        var cpj = CanOpenFile.Cpj.ReadString(CpjText);

        CanOpenFile.Cpj.UpdateString(CpjText, cpj).Should().BeSameAs(CpjText);
    }

    [Fact]
    public void UpdateString_Cpj_ChangedNodeName_ChangesOnlyThatLine()
    {
        var cpj = CanOpenFile.Cpj.ReadString(CpjText);
        cpj.Networks[0].Nodes[1].Name = "Pump";

        var result = CanOpenFile.Cpj.UpdateString(CpjText, cpj);

        result.Should().Be(CpjText.Replace("Node1Name=Drive", "Node1Name=Pump"));
    }

    [Fact]
    public void UpdateString_Cpj_AddedNode_InsertsLinesAndKeepsTheRest()
    {
        var cpj = CanOpenFile.Cpj.ReadString(CpjText);
        cpj.Networks[0].Nodes[2] = new NetworkNode { NodeId = 2, Present = true, Name = "Pump", DcfFileName = "pump.dcf" };

        var result = CanOpenFile.Cpj.UpdateString(CpjText, cpj, null);

        result.Should().StartWith("; project\n[Topology]\n");
        result.Should().Contain("Node2Name=Pump\n").And.Contain("Node2DCFName=pump.dcf\n");
        CanOpenFile.Cpj.WriteToString(CanOpenFile.Cpj.ReadString(result)).Should().Be(CanOpenFile.Cpj.WriteToString(cpj));
    }

    [Fact]
    public void UpdateString_Cpj_NullArguments_ThrowArgumentNullException()
    {
        var nullText = () => CanOpenFile.Cpj.UpdateString(null!, new NodelistProject());
        var nullModel = () => CanOpenFile.Cpj.UpdateString("[Topology]\n", null!);

        nullText.Should().Throw<ArgumentNullException>().WithParameterName("originalText");
        nullModel.Should().Throw<ArgumentNullException>().WithParameterName("cpj");
    }

    // ---------------------------------------------------------------- property: existing fixtures

    public static IEnumerable<object[]> ExistingIniFixtures()
    {
        var root = "Fixtures";
        foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                     .Where(p => p.EndsWith(".eds", StringComparison.OrdinalIgnoreCase)
                              || p.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase)
                              || p.EndsWith(".cpj", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            yield return new object[] { path.Replace('\\', '/') };
        }
    }

    [Theory]
    [MemberData(nameof(ExistingIniFixtures))]
    public void UpdateString_ExistingFixture_UnchangedModel_ReturnsTheTextUnchanged(string path)
    {
        var text = IniTextDecoder.Decode(File.ReadAllBytes(path));

        string result;
        if (path.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase))
        {
            result = CanOpenFile.Dcf.UpdateString(text, CanOpenFile.Dcf.ReadString(text));
        }
        else if (path.EndsWith(".cpj", StringComparison.OrdinalIgnoreCase))
        {
            result = CanOpenFile.Cpj.UpdateString(text, CanOpenFile.Cpj.ReadString(text));
        }
        else
        {
            result = CanOpenFile.Eds.UpdateString(text, CanOpenFile.Eds.ReadString(text));
        }

        result.Should().Be(text);
    }

    // ---------------------------------------------------------------- helpers

    // Lines with their own terminator (CRLF, LF, CR as IniParser splits them).
    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\r' && text[i] != '\n')
                continue;

            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            lines.Add(text.Substring(start, i + 1 - start));
            start = i + 1;
        }

        if (start < text.Length)
            lines.Add(text.Substring(start));

        return lines;
    }

    // A text without final line ending that gets lines appended ends its former last line (same content).
    private static void DropTerminatorOnlyChanges(List<string> removed, List<string> inserted, string text)
    {
        if (text.Length == 0 || text[text.Length - 1] is '\r' or '\n')
            return;

        var last = SplitLines(text).Last();
        removed.Remove(last);
        inserted.Remove(last + inserted.FirstOrDefault(l => l.StartsWith(last, StringComparison.Ordinal) && l.Length > last.Length)?.Substring(last.Length));
    }

    // Lines only in the first / only in the second sequence (longest common subsequence).
    private static (List<string> Removed, List<string> Inserted) Diff(List<string> before, List<string> after)
    {
        var table = new int[before.Count + 1, after.Count + 1];
        for (var i = before.Count - 1; i >= 0; i--)
        {
            for (var j = after.Count - 1; j >= 0; j--)
            {
                table[i, j] = before[i] == after[j]
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        var removed = new List<string>();
        var inserted = new List<string>();
        int a = 0, b = 0;
        while (a < before.Count && b < after.Count)
        {
            if (before[a] == after[b])
            {
                a++;
                b++;
            }
            else if (table[a + 1, b] >= table[a, b + 1])
            {
                removed.Add(before[a++]);
            }
            else
            {
                inserted.Add(after[b++]);
            }
        }

        while (a < before.Count)
            removed.Add(before[a++]);
        while (b < after.Count)
            inserted.Add(after[b++]);

        return (removed, inserted);
    }
}
