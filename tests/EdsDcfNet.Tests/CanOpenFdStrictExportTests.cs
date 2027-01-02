namespace EdsDcfNet.Tests;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using EdsDcfNet.Writers;
using static CanOpenFdReaderTests;
using static CanOpenFdSyntaxTests;

public class CanOpenFdStrictExportTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SuccessfulExport_IsStrictlyReadableAndIdempotent(bool configured)
    {
        var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
        var schema = string.IsNullOrWhiteSpace(directory) ? null : CanOpenFdSchema.Load(directory!);
        var options = new CanOpenFdReadOptions { StrictParsing = true, Schema = schema };
        CanOpenFdStrictExport Export(string text) => configured
            ? CanOpenFile.Xdc.ExportStrictString(text, "Out.xdc", schema)
            : CanOpenFile.Xdd.ExportStrictString(text, "1234ABCD_Out.xdd", schema);
        var original = (configured ? Probe : Description).Replace("baseClock=", "clockVal=");
        var result = Export(original);
        result.ImportDiagnostics.Should().NotBeEmpty();
        result.Blockers.Should().BeEmpty();
        result.Xml.Should().NotBeNull();
        var issues = configured
            ? CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(result.Xml!, options))
            : CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(result.Xml!, options));
        issues.Should().BeEmpty();
        var again = Export(result.Xml!);
        again.Xml.Should().Be(result.Xml);
        again.Losses.Should().BeEmpty();
        again.ImportDiagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData(8, "0")]
    [InlineData(7, "$NODEID+0x200")]
    [InlineData(10, "file:two words")]
    [InlineData(9, "Gerät")]
    public void RetainedLiteral_ReportsSyntaxAndModelPath(ushort type, string value)
    {
        var xml = AddLiteral(Description, type, "defaultValue", value);
        var result = CanOpenFile.Xdd.ExportStrictString(xml, "1234ABCD_Probe.xdd");
        result.Xml.Should().BeNull();
        result.Blockers.Should().Contain(b => b.Stage == CanOpenFdExportStage.Syntax);
        result.Blockers.Should().Contain(b => b.Stage == CanOpenFdExportStage.Model &&
            b.Path == "0x2005" && b.Code == ValidationIssueCodes.FdValue);
        CanOpenFile.Xdd.ExportCanonicalString(xml, "1234ABCD_Probe.xdd").Xml.Should().Contain(value);
    }

    [Fact]
    public void SemanticErrors_BlockAnOtherwiseReadableCandidateAndPreserveLosses()
    {
        var xml = Probe.Replace("0x187", "0x40000180").Replace("baseClock=", "clockVal=")
            .Replace("</ApplicationLayers>", "<dummyUsage><dummy entry='Dummy0001=1'/></dummyUsage></ApplicationLayers>");
        var result = CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc");
        result.ImportDiagnostics.Should().NotBeEmpty();
        result.Losses.Should().ContainSingle().Which.Path.Should().Be("dummyUsage/Dummy0001");
        result.Xml.Should().BeNull();
        result.Blockers.Should().ContainSingle().Which.Stage.Should().Be(CanOpenFdExportStage.Model);
        result.Blockers[0].Path.Should().Be("0x1800:01");
        result.Blockers[0].Message.Should().Contain("bit 30").And.Contain("Restricted");
    }

    [Fact]
    public void UnreadableCandidate_CannotEscapeEvenIfDiagnosticReadFails()
    {
        // Simulate a writer producing invalid XML. Neither reader can supply a model.
        var result = CanOpenFdExportWriter.ExportStrict(() => CanOpenFile.Xdc.ReadStringWithDiagnostics(Probe),
            input => new("<bad", input.Diagnostics, Array.Empty<WriteDiagnostic>()),
            CanOpenFile.Xdc.ReadString, CanOpenFile.Validate, null, CanOpenValidationOptions.Strict);
        result.Xml.Should().BeNull();
        result.Blockers.Should().ContainSingle().Which.Stage.Should().Be(CanOpenFdExportStage.Syntax);
    }

    [Fact]
    public void ZeroVendor_BlocksStrictExportEvenWhenIdentityMatches()
    {
        var input = Probe.Replace("0x1234ABCD", "0x00000000");
        var result = CanOpenFile.Xdc.ExportStrictString(input, "Probe.xdc");
        result.Xml.Should().BeNull();
        var issue = result.Blockers.Should().ContainSingle().Which;
        issue.Stage.Should().Be(CanOpenFdExportStage.Model);
        issue.Path.Should().Be("0x1018:01");
        issue.Code.Should().Be(ValidationIssueCodes.FdValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MalformedInput_ReportsTagAndSourcePosition(bool configured)
    {
        const string input = "<root>\n<start>\n</wrong>\n</root>";
        var export = configured ? CanOpenFile.Xdc.ExportStrictString(input, "Probe.xdc")
            : CanOpenFile.Xdd.ExportStrictString(input, "1234ABCD_Probe.xdd");
        export.Xml.Should().BeNull();
        var blocker = export.Blockers.Should().ContainSingle().Which;
        blocker.Stage.Should().Be(CanOpenFdExportStage.Import);
        blocker.Message.Should().Contain("start").And.Contain("wrong");
        blocker.Path.Should().Be("line 3, position 3");
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(5, "ProfileBody")]
    public void XmlDetails_PreserveExistingPathWithoutInventingCoordinates(int line, string? section)
    {
        var cause = new System.Xml.XmlException("Invalid tag", null, line, 0);
        var failure = new EdsParseException("Bad input.", cause) { SectionName = section };
        var export = CanOpenFdExportWriter.ExportStrict<EdsDcfNet.Models.DeviceConfigurationFile>(
            () => throw failure, _ => throw new InvalidOperationException(),
            CanOpenFile.Xdc.ReadString, CanOpenFile.Validate, null, CanOpenValidationOptions.Strict);
        var issue = export.Blockers.Should().ContainSingle().Which;
        issue.Message.Should().Contain("Invalid tag");
        issue.Path.Should().Be(section);
    }

    [Fact]
    public void UnusableInputs_DistinguishImportAndWriterFailure()
    {
        var malformed = CanOpenFile.Xdd.ExportStrictString("<broken", "1234ABCD_Test.xdd");
        malformed.Xml.Should().BeNull();
        malformed.Blockers.Should().ContainSingle().Which.Stage.Should().Be(CanOpenFdExportStage.Import);
        var blocked = CanOpenFile.Xdc.ExportStrictString(Probe.Replace("baseClock=", "clockVal="), "bad name.xdc");
        blocked.Xml.Should().BeNull();
        blocked.ImportDiagnostics.Should().NotBeEmpty();
        blocked.Blockers.Should().ContainSingle().Which.Stage.Should().Be(CanOpenFdExportStage.Canonicalization);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StrictExport_AdditionalRolesKeepCoreChecksAndDiagnostics(bool configured)
    {
        var input = configured ? Probe : Description;
        CanOpenFdStrictExport Export(string text, CanOpenValidationOptions options) => configured
            ? CanOpenFile.Xdc.ExportStrictString(text, "Probe.xdc", null, options)
            : CanOpenFile.Xdd.ExportStrictString(text, "1234ABCD_Probe.xdd", null, options);

        Export(input, new()).Xml.Should().NotBeNull();
        var roles = new CanOpenValidationOptions { FdRoles = CanOpenFdRoles.Time | CanOpenFdRoles.EmcyProducer };
        var failed = Export(input.Replace("Error register", "Bad_Name"), roles);
        failed.Xml.Should().BeNull();
        failed.Blockers.Should().OnlyContain(b => b.Stage == CanOpenFdExportStage.Model);
        failed.Blockers.Should().ContainSingle(b => b.Code == "FD_ATTRIBUTE" && b.Path == "0x1001");
        foreach (var path in new[] { "0x1012", "0x1014" })
            failed.Blockers.Should().ContainSingle(b => b.Code == "FD_MANDATORY" && b.Path == path);

        var unsupported = Export(input, new() { FdProfileOverride = 406 });
        unsupported.Xml.Should().NotBeNull();
        unsupported.ModelWarnings.Should().Contain(i => i.Code == "FD_PROFILE_UNSUPPORTED" && i.Severity == ValidationSeverity.Warning);
        Assert.Throws<ArgumentException>(() => Export(input, new() { FdCompatibility = true }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Export(input, new() { FdRoles = (CanOpenFdRoles)32 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Export(input, new() { FdProfileOverride = 0 }));
        Assert.Throws<ArgumentNullException>(() => Export(input, null!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StrictExport_ProfileChecksAreExplicitAndCombineWithSchema(bool configured)
    {
        var good = FdDictionaryMatrix.Positive(configured);
        var bad = FdDictionaryMatrix.Mutations(good).Single(c => c.Id == 56).Xml;
        var name = FdDictionaryMatrix.Name(configured);
        var options = new CanOpenValidationOptions { CheckFdProfiles = true };
        CanOpenFdStrictExport Export(string text, CanOpenFdSchema? schema) => configured
            ? CanOpenFile.Xdc.ExportStrictString(text, name, schema, options)
            : CanOpenFile.Xdd.ExportStrictString(text, name, schema, options);

        var ordinary = configured ? CanOpenFile.Xdc.ExportStrictString(bad, name, null)
            : CanOpenFile.Xdd.ExportStrictString(bad, name, null);
        ordinary.Xml.Should().NotBeNull();
        Check(null);
        if (Environment.GetEnvironmentVariable("CIA1311_DIR") is { Length: > 0 } dir)
            Check(CanOpenFdSchema.Load(dir));

        void Check(CanOpenFdSchema? schema)
        {
            Export(good, schema).Xml.Should().NotBeNull();
            var failed = Export(bad, schema);
            failed.Xml.Should().BeNull();
            var issue = failed.Blockers.Should().ContainSingle().Which;
            issue.Stage.Should().Be(CanOpenFdExportStage.Model);
            issue.Code.Should().Be("FD_PROFILE");
            issue.Path.Should().Be("0x6000");
        }
    }
}
