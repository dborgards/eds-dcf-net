namespace EdsDcfNet.Tests;

using EdsDcfNet.Diagnostics;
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
            CanOpenFile.Xdc.ReadString, CanOpenFile.Validate, null);
        result.Xml.Should().BeNull();
        result.Blockers.Should().ContainSingle().Which.Stage.Should().Be(CanOpenFdExportStage.Syntax);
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
}
