namespace EdsDcfNet.Mcp.Tests;

using AwesomeAssertions;
using EdsDcfNet.Tests;
using EdsDcfNet.Validation;
using ModelContextProtocol;
using Xunit;

/// <summary>The tools called directly, without the protocol.</summary>
public sealed class DeviceToolsTests : IDisposable
{
    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    [Fact]
    public void CanOpenFd_RejectsInvalidRoleList()
    {
        Assert.Throws<McpException>(() => DeviceTools.ValidateFileWithRoles(TestFiles.Fixture("CanOpenFd/Probe.xdc"), fdRoles: "time,"));
    }

    [Fact]
    public void CanOpenFd_ReceiveMappingNamesRecordEntriesAndDummyPadding()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var xml = File.ReadAllText(path)
            .Replace("index=\"1800\"", "index=\"1400\"")
            .Replace("index=\"1A00\"", "index=\"1600\"")
            .Replace("0x20000040", "0x00050008")
            .Replace("0x20010010", "0x20010110")
            .Replace("name=\"Status\" objectType=\"7\"", "name=\"Status\" objectType=\"9\"")
            .Replace("subIndex=\"00\" name=\"Flags\"", "subIndex=\"01\" name=\"Flags\"")
            .Replace("accessPDO=\"t\"", "accessPDO=\"r\"");
        var mapping = DeviceTools.ExplainPdoMapping(_files.Write("receive.xdc", xml), "rx").Pdos.Single();
        mapping.Notes.Should().BeEmpty();
        mapping.Entries.Select(e => e.Name).Should().Equal("dummy", "Flags");
        mapping.Entries.Select(e => e.Raw).Should().Equal("0x00050008", "0x20010110");
        mapping.Entries.Select(e => e.BitOffset).Should().Equal(0, 8);
    }

    [Fact]
    public void CanOpenFd_UsesProcessPermissionsAndOffsetsBeyondTheFirst64Bits()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        DeviceTools.ValidateFile(path).Valid.Should().BeTrue();
        DeviceTools.ValidateFile(path, profile: 406).Findings.Should().Contain(f => f.Code == "FD_PROFILE_UNSUPPORTED");
        DeviceTools.ValidateFile(path, profile: 402).Findings.Should().Contain(f => f.Code == "FD_PROFILE_UNSUPPORTED");
        var pdo = DeviceTools.ExplainPdoMapping(path, "tx").Pdos.Single();
        pdo.TotalBits.Should().Be(80);
        var xml = File.ReadAllText(path);
        var reserved = _files.Write("reserved.xdc", xml.Replace("defaultValue=\"255\"", "defaultValue=\"252\""));
        DeviceTools.ExplainPdoMapping(reserved).Pdos.Single().TransmissionType.Should().Contain("reserved").And.NotContain("RTR");
        var structured = _files.Write("structured.xdc", xml.Replace("accessPDO=\"t\" accessSRDO=\"no\"/>",
            "accessPDO=\"t\" accessSRDO=\"no\"/><CANopenFDDataElement subIndex=\"FF\" name=\"Structure\" dataType=\"07\" modification=\"false\" accessUSDO=\"ro\" accessPDO=\"no\"/>"));
        DeviceTools.GetObject(structured, "0x2001:00").Access.Should().Contain("PDO Transmit");
        DeviceTools.GetObject(structured, "0x2001:FF").Name.Should().Be("Structure");
        DeviceFile.Load(structured).ValidateModel().Should().BeEmpty();
        DeviceTools.ExplainPdoMapping(structured).Pdos.Single().TotalBits.Should().Be(80);
        var bad = _files.Write("invalid.xdc", xml.Replace("0x20010010", "0x20010007"));
        DeviceTools.ExplainPdoMapping(bad).Pdos.Single().Notes.Should().ContainSingle();
        var disabled = _files.Write("disabled.xdc", xml.Replace("name=\"Entries\" dataType=\"05\"", "name=\"Entries\" dataType=\"05\" actualValue=\"0\""));
        DeviceTools.ExplainPdoMapping(disabled).Pdos.Single().Notes.Should().Contain("Mapping disabled.");
        DeviceTools.GetObject(path, "0x2001").Access.Should().Contain("USDO None").And.Contain("PDO Transmit");
        pdo.Entries.Select(e => e.BitOffset).Should().Equal(0, 64);
        pdo.Notes.Should().BeEmpty();
    }

    [Fact]
    public void ValidateFile_CleanEds_IsValid()
    {
        var report = DeviceTools.ValidateFile(_files.Write("clean.eds", TestFiles.CleanEds));

        report.Valid.Should().BeTrue(string.Join("; ", report.Findings.Select(f => f.Code + " " + f.Message)));
        report.Errors.Should().Be(0);
        report.Format.Should().Be("eds");
        report.Note.Should().Contain("profiles=true");
    }

    [Fact]
    public void ValidateFile_BadValue_ReportsLineSectionAndRuleTitle()
    {
        var path = _files.Write("bad.eds", TestFiles.CleanEds.Replace("LowLimit=-100", "LowLimit=-40000", StringComparison.Ordinal));

        var report = DeviceTools.ValidateFile(path);

        report.Valid.Should().BeFalse();
        var finding = report.Findings.Should().Contain(f => f.Code == "VAL001").Which;
        finding.Severity.Should().Be("error");
        finding.Line.Should().BeGreaterThan(0);
        finding.Section.Should().Be("2000");
        finding.Key.Should().Be("LowLimit");
        finding.Rule.Should().Be(CanOpenValidationRuleCatalog.All.Single(r => r.Id == "VAL001").Title);
        report.Findings[0].Severity.Should().Be("error", "errors come first");
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("NodeID=\n", null)]
    [InlineData("NodeID=1\n", 1)]
    public void DescribeDevice_DcfNodeId_IsOnlyOneTheFileStates(string line, int? expected)
    {
        var path = _files.Write("node.dcf", TestFiles.CleanEds + "\n[DeviceComissioning]\n" + line + "Baudrate=250\n");

        DeviceTools.DescribeDevice(path).NodeId.Should().Be(expected);
        DeviceTools.ExplainPdoMapping(path).NodeId.Should().Be(expected);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Baudrate=\n", null)]
    [InlineData("Baudrate=250\n", 250)]
    public void DescribeDevice_DcfBaudrate_IsOnlyOneTheFileStates(string line, int? expected)
    {
        var path = _files.Write("node.dcf", TestFiles.CleanEds + "\n[DeviceComissioning]\nNodeID=1\n" + line);

        DeviceTools.DescribeDevice(path).BaudRateKbit.Should().Be(expected);
    }

    [Fact]
    public void ValidateFile_Dcf_UsesDcfRules()
    {
        var report = DeviceTools.ValidateFile(TestFiles.Fixture("full_features.dcf"));

        report.Format.Should().Be("dcf");
        report.File.Should().EndWith("full_features.dcf");
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, 402)]
    public void ValidateFile_ProfileOptions_EnableProfileChecks(bool profiles, int? profile)
    {
        var report = DeviceTools.ValidateFile(TestFiles.Fixture("cia402-drive.eds"), profiles, profile);

        report.Note.Should().Contain("device profile checks");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void ValidateFile_ProfileOutOfRange_Throws(int profile)
    {
        var act = () => DeviceTools.ValidateFile(TestFiles.Fixture("cia402-drive.eds"), profile: profile);

        act.Should().Throw<McpException>().WithMessage("*1..65535*");
    }

    [Theory]
    [InlineData("sample_device.xdd", "xdd")]
    [InlineData("minimal.xdc", "xdc")]
    public void ValidateFile_XmlFormats_UseModelValidator(string fixture, string format)
    {
        var report = DeviceTools.ValidateFile(TestFiles.Fixture(fixture));

        report.Format.Should().Be(format);
        report.Note.Should().Contain("model validator");
        report.Findings.Should().OnlyContain(f => f.Line == null);
    }

    [Fact]
    public void ToFinding_ReaderErrorWithoutCodeUsesLib001()
    {
        var finding = DeviceTools.ToFinding(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Error, "", "/example", "Invalid value", 4, "bad"));
        finding.Code.Should().Be("LIB001");
        finding.Severity.Should().Be("error");
        finding.Section.Should().Be("/example");
        finding.Value.Should().Be("bad");
        finding.Line.Should().Be(4);
    }

    [Fact]
    public void ValidateFile_ReportsXmlReaderWarningsAlongsideModelIssues()
    {
        var xml = File.ReadAllText(TestFiles.Fixture("sample_device.xdd"))
            .Replace("accessType=\"ro\" defaultValue=\"0x00000191\"", "accessType=\"zz\" defaultValue=\"0x00000191\"")
            .Replace("<vendorName>Example Automation Inc.</vendorName>", "<vendorName>" + new string('V', 300) + "</vendorName>");
        var report = DeviceTools.ValidateFile(_files.Write("warning.xdd", xml));
        report.Note.Should().Contain("reader");
        var warning = report.Findings.Should().ContainSingle(f => f.Code == "XDD_UNKNOWN_ACCESS_TYPE").Which;
        warning.Severity.Should().Be("warning");
        warning.Rule.Should().NotBeNullOrEmpty();
        report.Findings.Should().Contain(f => f.Section == "DeviceInfo.VendorName" && f.Severity == "error");
    }

    [Fact]
    public void ValidateFile_MissingPermissionReportsTheXmlRule()
    {
        var xml = File.ReadAllText(TestFiles.Fixture("CanOpenFd/Probe.xdc")).Replace("accessUSDO=\"no\"", "");
        var report = DeviceTools.ValidateFile(_files.Write("missing.xdc", xml));
        report.Valid.Should().BeFalse();
        var finding = report.Findings.Should().ContainSingle(f => f.Code == "FD_ATTRIBUTE" && f.Section == "0x2001").Which;
        finding.Rule.Should().NotBeNullOrEmpty();
        finding.Message.Should().Contain("accessUSDO");
    }

    [Fact]
    public void ValidateFile_ReportsFdVersionRepair()
    {
        var xml = File.ReadAllText(TestFiles.Fixture("CanOpenFd/Probe.xdc"))
            .Replace("fileVersion=\"1\"", "fileVersion=\"1.2\"");
        var report = DeviceTools.ValidateFile(_files.Write("version.xdc", xml));
        report.Valid.Should().BeTrue();
        report.Findings.Should().Contain(f => f.Code == "XDD_FILE_VERSION_MAJOR_MINOR" && f.Severity == "warning");
    }

    [Fact]
    public void ValidateFile_XddWithModelIssue_ReportsIt()
    {
        var xml = File.ReadAllText(TestFiles.Fixture("sample_device.xdd"));
        var path = _files.Write("long-vendor.xdd", xml.Replace(
            "<vendorName>Example Automation Inc.</vendorName>",
            "<vendorName>" + new string('V', 300) + "</vendorName>",
            StringComparison.Ordinal));

        var report = DeviceTools.ValidateFile(path);

        report.Valid.Should().BeFalse();
        var finding = report.Findings.Should().Contain(f => f.Section == "DeviceInfo.VendorName").Which;
        finding.Severity.Should().Be("error");
        finding.Code.Should().NotBeNullOrEmpty();
        finding.Line.Should().BeNull();
    }

    [Theory]
    [InlineData("locked.eds")]
    [InlineData("locked.xdd")]
    public void ValidateFile_UnreadableFile_ThrowsReadError(string name)
    {
        var path = _files.Write(name, File.ReadAllText(TestFiles.Fixture(Path.GetExtension(name) == ".eds" ? "sample_device.eds" : "sample_device.xdd")));
        using var lockHandle = OperatingSystem.IsWindows()
            ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            : null;
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.None);
        }

        try
        {
            if (CanStillRead(path))
            {
                return; // Running as root: permissions do not stop the read, so there is nothing to observe.
            }

            var act = () => DeviceTools.ValidateFile(path);

            act.Should().Throw<McpException>().WithMessage("Cannot read*");
        }
        finally
        {
            lockHandle?.Dispose();
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }
    }

    private static bool CanStillRead(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Tools_EmptyPath_Throws(string path)
    {
        var act = () => DeviceTools.DescribeDevice(path);

        act.Should().Throw<McpException>().WithMessage("A file path is required.");
    }

    [Fact]
    public void Tools_MissingFile_Throws()
    {
        var act = () => DeviceTools.ValidateFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".eds"));

        act.Should().Throw<McpException>().WithMessage("File not found:*");
    }

    [Fact]
    public void Tools_UnsupportedExtension_Throws()
    {
        var act = () => DeviceTools.DescribeDevice(_files.Write("device.txt", "x"));

        act.Should().Throw<McpException>().WithMessage("Unsupported file*");
    }

    [Fact]
    public void Tools_BrokenXml_ThrowsReadError()
    {
        var act = () => DeviceTools.DescribeDevice(_files.Write("broken.xdd", "<ISO15745ProfileContainer>"));

        act.Should().Throw<McpException>().WithMessage("Cannot read*");
    }

    [Fact]
    public void ExplainRule_KnownCode_ReturnsCatalogEntry()
    {
        var rule = DeviceTools.ExplainRule(" val002 ");

        rule.Code.Should().Be("VAL002");
        rule.DefaultSeverity.Should().Be("error");
        rule.Title.Should().Be("LowLimit is greater than HighLimit");
        rule.SpecReference.Should().Be("CiA 306-1 Table 7");
    }

    [Fact]
    public void ExplainRule_UnknownCode_Throws()
    {
        var act = () => DeviceTools.ExplainRule("NOPE42");

        act.Should().Throw<McpException>().WithMessage("*list_rules*");
    }

    [Fact]
    public void ListRules_ListsTheCatalog()
    {
        var rules = DeviceTools.ListRules();

        rules.Select(r => r.Code).Should().Equal(CanOpenValidationRuleCatalog.All.Select(r => r.Id));
        rules.Should().Contain(r => r.DefaultSeverity == "warning");
    }

    [Fact]
    public void DescribeDevice_Eds_SummarisesDeviceInfo()
    {
        var summary = DeviceTools.DescribeDevice(_files.Write("clean.eds", TestFiles.CleanEds));

        summary.Format.Should().Be("eds");
        summary.VendorName.Should().Be("Vendor");
        summary.VendorNumber.Should().Be("0x00000010");
        summary.ProductNumber.Should().Be("0x00000020");
        summary.RevisionNumber.Should().Be("0x00000030");
        summary.SupportedBaudRatesKbit.Should().Equal(250, 500);
        summary.ObjectCount.Should().Be(4);
        summary.MandatoryObjects.Should().Be(3);
        summary.ManufacturerObjects.Should().Be(1);
        summary.NodeId.Should().BeNull();
        summary.BaudRateKbit.Should().BeNull();
        summary.NodeName.Should().BeNull();
    }

    [Fact]
    public void DescribeDevice_Dcf_IncludesCommissioning()
    {
        var summary = DeviceTools.DescribeDevice(TestFiles.Fixture("full_features.dcf"));

        summary.Format.Should().Be("dcf");
        summary.NodeId.Should().Be(10);
        summary.BaudRateKbit.Should().Be(250);
        summary.NodeName.Should().Be("FullFeatureNode");
    }

    [Fact]
    public void ListObjects_NoFilter_ListsAllInIndexOrder()
    {
        var list = DeviceTools.ListObjects(_files.Write("clean.eds", TestFiles.CleanEds));

        list.Total.Should().Be(4);
        list.Objects.Select(o => o.Index).Should().Equal("0x1000", "0x1001", "0x1018", "0x2000");
        var record = list.Objects[2];
        record.ObjectType.Should().Be("RECORD");
        record.Access.Should().BeNull();
        record.SubIndexCount.Should().Be(2);
        list.Objects[3].DataType.Should().Be("INTEGER16");
        list.Objects[3].Access.Should().Be("rww");
    }

    [Fact]
    public void ListObjects_Filters_ApplyQueryRangeAndLimit()
    {
        var path = _files.Write("clean.eds", TestFiles.CleanEds);

        DeviceTools.ListObjects(path, query: "error").Objects.Select(o => o.Index).Should().Equal("0x1001");
        DeviceTools.ListObjects(path, query: "0x20").Objects.Select(o => o.Index).Should().Equal("0x2000");
        DeviceTools.ListObjects(path, from: "0x1001", to: "1018").Objects.Select(o => o.Index).Should().Equal("0x1001", "0x1018");

        var limited = DeviceTools.ListObjects(path, limit: 1);
        limited.Total.Should().Be(4);
        limited.Objects.Should().ContainSingle();
    }

    [Fact]
    public void GetObject_Record_ReturnsSubIndexes()
    {
        var details = DeviceTools.GetObject(_files.Write("clean.eds", TestFiles.CleanEds), "0x1018");

        details.Address.Should().Be("0x1018");
        details.Name.Should().Be("Identity object");
        details.ObjectType.Should().Be("RECORD");
        details.Access.Should().BeNull();
        details.SubIndexes.Select(s => s.Address).Should().Equal("0x1018:00", "0x1018:01");
        details.SubIndexes[1].DataType.Should().Be("UNSIGNED32");
        details.SubIndexes[1].DefaultValue.Should().Be("0x10");
    }

    [Theory]
    [InlineData("0x1018:01")]
    [InlineData("1018:1")]
    [InlineData("1018sub1")]
    [InlineData(" 0X1018:0x01 ")]
    public void GetObject_SubIndexAddress_ReturnsThatSubIndex(string address)
    {
        var details = DeviceTools.GetObject(_files.Write("clean.eds", TestFiles.CleanEds), address);

        details.Address.Should().Be("0x1018:01");
        details.Name.Should().Be("Vendor-ID");
        details.Access.Should().Be("ro");
        details.SubIndexes.Should().BeEmpty();
    }

    [Fact]
    public void GetObject_Var_ReturnsLimitsAndMappability()
    {
        var details = DeviceTools.GetObject(_files.Write("clean.eds", TestFiles.CleanEds), "2000");

        details.LowLimit.Should().Be("-100");
        details.HighLimit.Should().Be("100");
        details.PdoMappable.Should().BeTrue();
        details.Access.Should().Be("rww");
    }

    [Fact]
    public void GetObject_SubIndexZeroOfVar_ReturnsTheObject()
    {
        var details = DeviceTools.GetObject(_files.Write("clean.eds", TestFiles.CleanEds), "0x2000:00");

        details.Address.Should().Be("0x2000");
        details.Name.Should().Be("Speed setpoint");
    }

    [Theory]
    [InlineData("ro", "ro")]
    [InlineData("wo", "wo")]
    [InlineData("rw", "rw")]
    [InlineData(null, "rw")]
    public void GetObject_Domain_ReturnsAccess(string? accessType, string expected)
    {
        var details = DeviceTools.GetObject(WriteDomainEds(accessType), "0x1F50");

        details.ObjectType.Should().Be("DOMAIN");
        details.Access.Should().Be(expected);
    }

    [Theory]
    [InlineData("ro", "ro")]
    [InlineData("wo", "wo")]
    [InlineData("rw", "rw")]
    [InlineData(null, "rw")]
    public void ListObjects_Domain_ReturnsAccess(string? accessType, string expected)
    {
        var list = DeviceTools.ListObjects(WriteDomainEds(accessType), from: "0x1F50", to: "0x1F50");

        var domain = list.Objects.Should().ContainSingle().Which;
        domain.ObjectType.Should().Be("DOMAIN");
        domain.Access.Should().Be(expected);
    }

    /// <summary>
    /// A clean EDS plus one DOMAIN object. A missing <paramref name="accessType"/> omits
    /// <c>AccessType</c>, so the reader supplies the CiA 306 default <c>rw</c>.
    /// </summary>
    private string WriteDomainEds(string? accessType)
    {
        var access = accessType is null ? string.Empty : "AccessType=" + accessType + "\n";
        return _files.Write(
            "domain.eds",
            TestFiles.CleanEds +
            "\n[OptionalObjects]\nSupportedObjects=1\n1=0x1F50\n\n" +
            "[1F50]\nParameterName=Program data\nObjectType=0x2\nDataType=0x000F\n" +
            access);
    }

    [Theory]
    [InlineData("0x3000", "Object 0x3000 is not defined*")]
    [InlineData("0x1018:05", "Sub-index 0x1018:05 is not defined*")]
    [InlineData("xyz", "'xyz' is not an object index*")]
    [InlineData("0x10000", "*not an object index*")]
    [InlineData("0x", "*not an object index*")]
    [InlineData("0x1018:100", "*no valid sub-index*")]
    public void GetObject_BadAddress_Throws(string address, string message)
    {
        var act = () => DeviceTools.GetObject(_files.Write("clean.eds", TestFiles.CleanEds), address);

        act.Should().Throw<McpException>().WithMessage(message);
    }

    [Fact]
    public void ExplainPdoMapping_Transmit_DecodesEntriesAndReportsProblems()
    {
        var report = DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds), "tx");

        var pdo = report.Pdos.Should().ContainSingle().Which;
        pdo.Name.Should().Be("TPDO1");
        pdo.Direction.Should().Be("transmit");
        pdo.CommunicationIndex.Should().Be("0x1800");
        pdo.MappingIndex.Should().Be("0x1A00");
        pdo.CanId.Should().Be("0x181 (11-bit)");
        pdo.Enabled.Should().BeFalse();
        pdo.TransmissionType.Should().StartWith("254 = event-driven");
        pdo.InhibitTime.Should().Be("25 = 2.5 ms minimum between two transmissions");
        pdo.EventTimer.Should().Be("100 = 100 ms");
        pdo.Entries.Select(e => (e.Target, e.BitOffset, e.BitLength)).Should().Equal(
            ("0x2000:00", 0, 32), ("0x3000:00", 32, 32), ("0x1000:00", 64, 32));
        pdo.Entries[0].Name.Should().Be("Speed setpoint");
        pdo.Entries[0].DataType.Should().Be("INTEGER16");
        pdo.TotalBits.Should().Be(96);
        pdo.Notes.Should().Contain(n => n.Contains("disabled", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.Contains("INTEGER16 with 16 bits", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.StartsWith("0x3000:00: the mapped object is not defined", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.Contains("not PDO-mappable", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.Contains("96 bits", StringComparison.Ordinal));
        pdo.Notes.Should().Contain(n => n.Contains("rww (process output) but mapped into a transmit PDO", StringComparison.Ordinal));
    }

    [Fact]
    public void ExplainPdoMapping_ReceiveWithoutNodeId_KeepsFormula()
    {
        var report = DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds), "receive");

        report.NodeId.Should().BeNull();
        var pdo = report.Pdos.Should().ContainSingle().Which;
        pdo.CobId.Should().Be("$NODEID+0x200");
        pdo.CanId.Should().BeNull();
        pdo.Enabled.Should().BeNull();
        pdo.TransmissionType.Should().Be("1 = synchronous (received data takes effect at the next SYNC)");
        pdo.Notes.Should().Contain(n => n.Contains("depends on the node-ID", StringComparison.Ordinal));
        pdo.Entries.Select(e => e.Target).Should().Equal("0x2000:00", "0x0005:00", "0x1001:00");
        pdo.Entries[1].Name.Should().Be("dummy entry (UNSIGNED8)");
        pdo.Notes.Should().Contain(n => n.Contains("read-only but mapped into a receive PDO", StringComparison.Ordinal));
        pdo.TotalBits.Should().Be(32);
    }

    [Fact]
    public void ExplainPdoMapping_NodeId_ResolvesFormula()
    {
        var report = DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds), "rpdo", nodeId: 5);

        report.NodeId.Should().Be(5);
        report.Pdos[0].CanId.Should().Be("0x205 (11-bit)");
        report.Pdos[0].Enabled.Should().BeTrue();
    }

    [Fact]
    public void ExplainPdoMapping_Both_ListsReceiveBeforeTransmit()
    {
        var report = DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds));

        report.Pdos.Select(p => p.Name).Should().Equal("RPDO1", "TPDO1");
    }

    [Fact]
    public void ExplainPdoMapping_DcfNodeId_IsUsed()
    {
        var report = DeviceTools.ExplainPdoMapping(TestFiles.Fixture("full_features.dcf"));

        report.NodeId.Should().Be(10);
    }

    [Fact]
    public void ExplainPdoMapping_CompactMapping_ExplainsMissingEntries()
    {
        var report = DeviceTools.ExplainPdoMapping(TestFiles.Fixture("sample_device.eds"), "transmit", 1);

        var pdo = report.Pdos.Should().ContainSingle().Which;
        pdo.CanId.Should().Be("0x181 (11-bit)");
        pdo.Entries.Should().BeEmpty();
        pdo.Notes.Should().Contain(n => n.Contains("CompactSubObj", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("both", "RPDO1", "TPDO1")]
    [InlineData("", "RPDO1", "TPDO1")]
    [InlineData("rx", "RPDO1")]
    [InlineData("RPDO", "RPDO1")]
    [InlineData(" Transmit ", "TPDO1")]
    [InlineData("tpdo", "TPDO1")]
    public void ExplainPdoMapping_DirectionAliases_Work(string direction, params string[] names)
    {
        var report = DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds), direction, 1);

        report.Pdos.Select(p => p.Name).Should().Equal(names);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    public void ExplainPdoMapping_DcfWithoutValidNodeId_LeavesNodeIdOpen(int nodeId)
    {
        var dcf = File.ReadAllText(TestFiles.Fixture("full_features.dcf")).Replace("NodeID=10", "NodeID=" + nodeId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        var report = DeviceTools.ExplainPdoMapping(_files.Write("node0.dcf", dcf));

        report.NodeId.Should().BeNull();
    }

    [Fact]
    public void ValidateFile_XdcReaderAbort_IsLib002Finding()
    {
        var xdc = File.ReadAllText(TestFiles.Fixture("minimal.xdc")).Replace("nodeID=\"5\"", "nodeID=\"200\"", StringComparison.Ordinal);

        var report = DeviceTools.ValidateFile(_files.Write("node200.xdc", xdc));

        report.Valid.Should().BeFalse();
        var finding = report.Findings.Should().ContainSingle().Which;
        finding.Code.Should().Be("LIB002");
        finding.Message.Should().Contain("nodeID '200'");
        finding.Rule.Should().Be("The EdsDcfNet reader aborted");
    }

    [Theory]
    [InlineData(null, "LIB003", ValidationSeverity.Warning, "warning")]
    [InlineData("XDD_NOT_IN_CATALOG", "XDD_NOT_IN_CATALOG", ValidationSeverity.Error, "error")]
    public void ToFinding_ModelIssue_MapsCodeAndSeverity(string? code, string expected, ValidationSeverity severity, string text)
    {
        var finding = DeviceTools.ToFinding(new ValidationIssue("DeviceInfo.VendorName", "Too long.", code, severity));

        finding.Code.Should().Be(expected);
        finding.Severity.Should().Be(text);
        finding.Section.Should().Be("DeviceInfo.VendorName");
        (finding.Rule is null).Should().Be(code is not null);
    }

    [Theory]
    [InlineData("sideways", null, "direction must be*")]
    [InlineData("both", 0, "nodeId must be in 1..127.")]
    [InlineData("both", 128, "nodeId must be in 1..127.")]
    public void ExplainPdoMapping_BadArguments_Throw(string direction, int? nodeId, string message)
    {
        var act = () => DeviceTools.ExplainPdoMapping(_files.Write("pdo.eds", TestFiles.PdoEds), direction, nodeId);

        act.Should().Throw<McpException>().WithMessage(message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidateFile_DictionaryMatrix(bool xdc)
    {
        var name = FdDictionaryMatrix.Name(xdc);
        var good = FdDictionaryMatrix.Positive(xdc);
        DeviceTools.ValidateFileWithXmlOptions(_files.Write(name, good), profiles: true, fdStrict: true)
            .Findings.Should().BeEmpty();
        foreach (var (id, xml, code, path) in FdDictionaryMatrix.Mutations(good))
        {
            var result = DeviceTools.ValidateFileWithXmlOptions(_files.Write(name, xml), profiles: true, fdStrict: true);
            result.Valid.Should().BeFalse();
            var finding = result.Findings.Should().ContainSingle("FD-{0}", id).Which;
            finding.Severity.Should().Be("error");
            finding.Code.Should().Be(code);
            finding.Section.Should().Be(path);
            if (id == 55)
                finding.Message.Should().Contain("ProfileName");
        }
    }
}
