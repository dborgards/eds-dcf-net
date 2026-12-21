namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;

/// <summary>
/// <c>UpdateString</c> on texts that spell a section or key in a way the reader accepts and the canonical
/// writer renames (<c>[DeviceCommissioning]</c>, <c>Dummy1</c>, <c>[M01SubExt06100]</c>). The line of the
/// text is found by its canonical name, edited in its own spelling, and removed when the model drops it.
/// </summary>
public class UpdateStringSpellingTests
{
    private const string Head =
        "[DeviceInfo]\nVendorName=Vendor\n\n" +
        "[MandatoryObjects]\nSupportedObjects=1\n1=0x1000\n\n" +
        "[1000]\nParameterName=Device type\nObjectType=0x7\nDataType=0x0007\nAccessType=ro\nDefaultValue=0\nPDOMapping=0\n\n";

    private static string[] Lines(string text) => text.Split('\n');

    private static (string[] Removed, string[] Inserted) Diff(string before, string after)
    {
        var a = Lines(before).ToList();
        var b = Lines(after).ToList();
        var removed = a.Except(b).ToArray();
        var inserted = b.Except(a).ToArray();
        return (removed, inserted);
    }

    // ---------------------------------------------------------------- [DeviceCommissioning]

    private const string CommonCommissioning =
        "[DeviceCommissioning]\nNodeID=5\nNodeName=Old\nBaudrate=250\n\n";

    [Fact]
    public void Dcf_CommonCommissioningSpelling_ChangedField_ChangesExactlyThatLine()
    {
        var text = Head + CommonCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeName = "New";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        result.Should().Be(text.Replace("NodeName=Old", "NodeName=New"));
        result.Should().NotContain("DeviceComissioning");
    }

    [Fact]
    public void Dcf_CommonCommissioningSpelling_AddedField_IsInsertedIntoTheExistingSection()
    {
        var text = Head + CommonCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NetworkName = "Net";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        Lines(result).Count(l => l.StartsWith("[Device", StringComparison.Ordinal)).Should().Be(2);
        Diff(text, result).Inserted.Should().Contain("NetworkName=Net");
        CanOpenFile.Dcf.ReadString(result).DeviceCommissioning.NetworkName.Should().Be("Net");
    }

    [Fact]
    public void Dcf_CommonCommissioningSpelling_Cleared_RemovesTheSection()
    {
        var text = Head + CommonCommissioning + "[DummyUsage]\nDummy0001=0\n";
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning = new DeviceCommissioning();

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        result.Should().Be(Head + "[DummyUsage]\nDummy0001=0\n");
    }

    [Fact]
    public void Dcf_BothCommissioningSpellings_EditsTheNormativeSectionAndKeepsTheOther()
    {
        var text = Head + "[DeviceComissioning]\nNodeID=5\nNodeName=Old\n\n[DeviceCommissioning]\nNodeID=9\nNodeName=Other\n";
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeName = "New";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        result.Should().Be(text.Replace("NodeName=Old", "NodeName=New"));
    }

    [Fact]
    public void Eds_DeviceCommissioningSection_IsAnOrdinaryAdditionalSection_AndIsNotRenamed()
    {
        var text = Head + "[DeviceCommissioning]\nNodeID=5\n";
        var eds = CanOpenFile.Eds.ReadString(text);
        eds.DeviceInfo.VendorName = "Changed";

        var result = CanOpenFile.Eds.UpdateString(text, eds);

        result.Should().Be(text.Replace("VendorName=Vendor", "VendorName=Changed"));
    }

    // ---------------------------------------------------------------- [DummyUsage] keys

    private const string DummyText = Head + "[DummyUsage]\nDummy1=1\nDummy0002=1\nDummy00a=0\n";

    [Fact]
    public void Eds_DummyUsageSpelledWithoutLeadingZeros_RemovedEntry_LeavesNoLine()
    {
        var eds = CanOpenFile.Eds.ReadString(DummyText);
        eds.ObjectDictionary.DummyUsage.Remove(1);

        var result = CanOpenFile.Eds.UpdateString(DummyText, eds);

        result.Should().Be(DummyText.Replace("Dummy1=1\n", string.Empty));
        CanOpenFile.Eds.ReadString(result).ObjectDictionary.DummyUsage.Should().NotContainKey(1);
    }

    [Fact]
    public void Eds_DummyUsageSpelledWithoutLeadingZeros_ChangedEntry_KeepsTheTextsSpelling()
    {
        var eds = CanOpenFile.Eds.ReadString(DummyText);
        eds.ObjectDictionary.DummyUsage[1] = false;
        eds.ObjectDictionary.DummyUsage[0xA] = true;

        var result = CanOpenFile.Eds.UpdateString(DummyText, eds);

        result.Should().Be(DummyText.Replace("Dummy1=1", "Dummy1=0").Replace("Dummy00a=0", "Dummy00a=1"));
    }

    [Fact]
    public void Eds_DummyUsageSpelledWithoutLeadingZeros_AddedEntry_IsInsertedCanonically()
    {
        var eds = CanOpenFile.Eds.ReadString(DummyText);
        eds.ObjectDictionary.DummyUsage[3] = true;

        var result = CanOpenFile.Eds.UpdateString(DummyText, eds);

        Diff(DummyText, result).Inserted.Should().Equal("Dummy0003=1");
        Diff(DummyText, result).Removed.Should().BeEmpty();
    }

    [Fact]
    public void Eds_DummyUsageTwoSpellingsOfOneIndex_LastOneWins_AndRemovalDeletesBoth()
    {
        var text = Head + "[DummyUsage]\nDummy1=1\nDummy0002=1\nDummy0001=0\n";
        var eds = CanOpenFile.Eds.ReadString(text);
        eds.ObjectDictionary.DummyUsage[1].Should().BeFalse();

        eds.ObjectDictionary.DummyUsage[1] = true;
        var changed = CanOpenFile.Eds.UpdateString(text, eds);
        changed.Should().Be(text.Replace("Dummy0001=0", "Dummy0001=1"));

        eds.ObjectDictionary.DummyUsage.Remove(1);
        var removed = CanOpenFile.Eds.UpdateString(text, eds);
        removed.Should().Be(Head + "[DummyUsage]\nDummy0002=1\n");
    }

    [Fact]
    public void Dcf_DummyUsageSpelledWithoutLeadingZeros_RemovedEntry_LeavesNoLine()
    {
        var text = Head + "[DeviceComissioning]\nNodeID=5\n\n[DummyUsage]\nDummy1=1\nDummy2=1\n";
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.ObjectDictionary.DummyUsage.Remove(1);

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        result.Should().Be(text.Replace("Dummy1=1\n", string.Empty));
    }

    // ---------------------------------------------------------------- module sections

    private const string ModuleText =
        Head + "[SupportedModules]\nNrOfEntries=1\n\n" +
        "[M1ModuleInfo]\nProductName=M\nProductVersion=1\nProductRevision=0\nOrderCode=O\n\n" +
        "[M1FixedObjects]\nNrOfEntries=1\n1=0x6000\n\n" +
        "[M01Fixed06000]\nParameterName=Fixed\nObjectType=0x7\nDataType=0x5\nAccessType=ro\n\n" +
        "[M1SubExtends]\nNrOfEntries=1\n1=0x6100\n\n" +
        "[M001SubExt006100]\nParameterName=Ext\nDataType=0x5\nAccessType=ro\nCount=1\n";

    [Fact]
    public void Eds_ModuleSectionsWithLeadingZeros_ChangedValue_ChangesExactlyThatLine()
    {
        var eds = CanOpenFile.Eds.ReadString(ModuleText);
        eds.SupportedModules[0].SubExtensionDefinitions[0x6100].ParameterName = "Renamed";
        eds.SupportedModules[0].FixedObjectDefinitions[0x6000].ParameterName = "Moved";

        var result = CanOpenFile.Eds.UpdateString(ModuleText, eds);

        result.Should().Be(ModuleText.Replace("ParameterName=Ext", "ParameterName=Renamed").Replace("ParameterName=Fixed", "ParameterName=Moved"));
    }

    [Fact]
    public void Eds_ModuleSectionsWithLeadingZeros_RemovedDefinitions_LeaveNoSection()
    {
        var eds = CanOpenFile.Eds.ReadString(ModuleText);
        eds.SupportedModules[0].SubExtensionDefinitions.Remove(0x6100);
        eds.SupportedModules[0].SubExtends.Clear();
        eds.SupportedModules[0].FixedObjectDefinitions.Remove(0x6000);
        eds.SupportedModules[0].FixedObjects.Clear();

        var result = CanOpenFile.Eds.UpdateString(ModuleText, eds);

        result.Should().NotContain("SubExt").And.NotContain("Fixed0");
        CanOpenFile.Eds.ReadString(result).SupportedModules[0].SubExtensionDefinitions.Should().BeEmpty();
    }

    [Fact]
    public void Dcf_ModuleSectionsWithLeadingZeros_ChangedValue_ChangesExactlyThatLine()
    {
        var text = Head + "[DeviceComissioning]\nNodeID=5\n\n" + ModuleText.Substring(Head.Length);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.SupportedModules[0].SubExtensionDefinitions[0x6100].ParameterName = "Renamed";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        result.Should().Be(text.Replace("ParameterName=Ext", "ParameterName=Renamed"));
    }

    // ---------------------------------------------------------------- spellings the reader does not alias

    [Fact]
    public void Eds_SubObjectSectionWithLeadingZero_IsKeptAsItIs_WhenAnotherValueChanges()
    {
        // The reader loads [1000sub1] only; [1000sub01] is an additional section and stays as written.
        var text = Head + "[1000sub01]\nParameterName=Odd\n";
        var eds = CanOpenFile.Eds.ReadString(text);
        eds.DeviceInfo.VendorName = "Changed";

        var result = CanOpenFile.Eds.UpdateString(text, eds);

        result.Should().Be(text.Replace("VendorName=Vendor", "VendorName=Changed"));
    }

    [Fact]
    public void Cpj_TopologySectionWithLeadingZero_KeepsItsName_WhenANodeChanges()
    {
        var text = "[Topology01]\nNetName=Net\nNodes=0x1\nNode1Present=0x01\nNode1Name=Old\n";
        var cpj = CanOpenFile.Cpj.ReadString(text);
        cpj.Networks[0].Nodes[1].Name = "New";

        var result = CanOpenFile.Cpj.UpdateString(text, cpj);

        result.Should().Be(text.Replace("Node1Name=Old", "Node1Name=New"));
    }

    // ---------------------------------------------------------------- the final check

    [Fact]
    public void Dcf_ChangeThatCannotBeAppliedInPlace_ThrowsDcfWriteException()
    {
        // The text has [DeviceCommissioning]; the model adds an additional section of that very name next to
        // the commissioning data. In place both would be one section, which the reader reads as commissioning.
        var text = Head + CommonCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.AdditionalSections["DeviceCommissioning"] = new Dictionary<string, string> { ["Vendor"] = "x" };

        var act = () => CanOpenFile.Dcf.UpdateString(text, dcf);

        act.Should().Throw<DcfWriteException>()
            .WithMessage("*could not be applied to the text in place*")
            .WithMessage("*WriteToString*canonical form*");
    }

    // ---------------------------------------------------------------- NodeID outside 1..127

    private const string OutOfRangeCommissioning =
        "[DeviceComissioning]\nNodeID=200\nNodeName=Old\nBaudrate=250\n\n";

    [Fact]
    public void Dcf_OutOfRangeNodeIdInText_UnchangedModel_ReturnsOriginal()
    {
        var text = Head + OutOfRangeCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);

        // The writer refuses this model in a new file; the text already has the value.
        Action write = () => CanOpenFile.Dcf.WriteToString(dcf);
        write.Should().Throw<DcfWriteException>();

        CanOpenFile.Dcf.UpdateString(text, dcf).Should().BeSameAs(text);
    }

    [Fact]
    public void Dcf_OutOfRangeNodeIdInText_OtherFieldChanged_ChangesExactlyThatLine()
    {
        var text = Head + OutOfRangeCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeName = "New";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        var (removed, inserted) = Diff(text, result);
        removed.Should().Equal("NodeName=Old");
        inserted.Should().Equal("NodeName=New");
    }

    [Fact]
    public void Dcf_OutOfRangeNodeIdInText_Corrected_ChangesExactlyThatLine()
    {
        var text = Head + OutOfRangeCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeId = 5;

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        var (removed, inserted) = Diff(text, result);
        removed.Should().Equal("NodeID=200");
        inserted.Should().Equal("NodeID=5");
        CanOpenFile.Dcf.ReadString(result).DeviceCommissioning.NodeId.Should().Be(5);
    }

    [Fact]
    public void Dcf_OutOfRangeNodeIdInText_ChangedToAnotherOutOfRangeValue_Throws()
    {
        var text = Head + OutOfRangeCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeId = 201;

        Action update = () => CanOpenFile.Dcf.UpdateString(text, dcf);

        update.Should().Throw<DcfWriteException>().WithMessage("*NodeId 201*");
    }

    [Fact]
    public void Dcf_ValidNodeIdInText_ChangedToOutOfRangeValue_Throws()
    {
        var text = Head + CommonCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeId = 200;

        Action update = () => CanOpenFile.Dcf.UpdateString(text, dcf);

        update.Should().Throw<DcfWriteException>();
    }

    [Fact]
    public void Dcf_OutOfRangeNodeIdInText_TheAllowanceEndsWithTheCall()
    {
        var text = Head + OutOfRangeCommissioning;
        var dcf = CanOpenFile.Dcf.ReadString(text);
        CanOpenFile.Dcf.UpdateString(text, dcf);

        Action write = () => CanOpenFile.Dcf.WriteToString(dcf);

        write.Should().Throw<DcfWriteException>();
    }

    // ---------------------------------------------------------------- commissioning read as omitted

    [Theory]
    [InlineData("DeviceCommissioning")]
    [InlineData("DeviceComissioning")]
    public void Dcf_CommissioningSectionReadAsOmitted_Edited_UpdatesTheExistingSection(string sectionName)
    {
        // NodeID 0 with nothing else is the omitted state: the writer leaves the section out of
        // the canonical text of the model that was read.
        var text = Head + "[" + sectionName + "]\nNodeID=0\n\n";
        var dcf = CanOpenFile.Dcf.ReadString(text);
        CanOpenFile.Dcf.UpdateString(text, dcf).Should().BeSameAs(text);
        dcf.DeviceCommissioning.NodeId = 5;
        dcf.DeviceCommissioning.NodeName = "Drive";

        var result = CanOpenFile.Dcf.UpdateString(text, dcf);

        Lines(result).Count(l => l.StartsWith("[DeviceCom", StringComparison.Ordinal)).Should().Be(1);
        result.Should().Contain("[" + sectionName + "]\nNodeID=5\n");
        var read = CanOpenFile.Dcf.ReadString(result).DeviceCommissioning;
        read.NodeId.Should().Be(5);
        read.NodeName.Should().Be("Drive");
    }
}
