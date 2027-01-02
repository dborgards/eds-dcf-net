namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;

/// <summary>Local integration tests using the same external files as CanOpenFdVendorImportTests.</summary>
public class CanOpenFdVendorValidationTests
{
    [Theory]
    [InlineData("PEAK/Digital1_DR_CiA401.xdd", 47, 20, 9, 4, 18, 5)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Analog1_CiA401.xdd", 22, 8, 9, 4, 5, 6)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Digital1-2_CiA401.xdd", 47, 20, 9, 4, 18, 6)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Evaluation-Board_CiA401.xdd", 47, 20, 9, 4, 18, 6)]
    [InlineData("NXP-SDK/CANopenFDNXPSDK_Mgr.xdd", 8, 3, 5, 2, 0, 6)]
    [InlineData("NXP-SDK/CANopenFD_NXP_SDK_CiA401-BF.xdd", 11, 6, 5, 2, 0, 3)]
    [InlineData("CANopenMagic/Basic FD.xdc", 9, 4, 1, 0, 1, 7)]
    [InlineData("CANopenMagic/Minimal FD.xdc", 1, 0, 0, 0, 1, 6)]
    public void Validate_ReportsOnlyApplicableErrors(string name, int errors, int placeholders, int formulas, int invalidCobIds, int warnings, int accessFindings)
    {
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(root), "Set EDS_DCF_FD_SAMPLES to the legacy FD sample directory.");
        var file = Path.Combine(root!, name);
        IReadOnlyList<ValidationIssue> Check(CanOpenValidationOptions options) =>
            name.EndsWith(".xdc", StringComparison.Ordinal)
                ? CanOpenFile.Validate(CanOpenFile.Xdc.ReadFile(file), options)
                : CanOpenFile.Validate(CanOpenFile.Xdd.ReadFile(file), options);

        // The two CANopen Magic configurations set all four identity entries to zero.
        var zeroEntries = name.StartsWith("CANopenMagic/", StringComparison.Ordinal) ? 4 : 0;
        var strict = Check(CanOpenValidationOptions.Strict);
        strict.Count(i => i.Code == ValidationIssueCodes.FdValue && i.Path.StartsWith("0x1018:", StringComparison.Ordinal))
            .Should().Be(zeroEntries);
        var counters = name.StartsWith("NXP-SDK/", StringComparison.Ordinal) ? 1 : 0;
        strict.Count(i => i.Path == "0x1019" && i.Severity == ValidationSeverity.Error).Should().Be(counters);
        var history = name.EndsWith(".xdd", StringComparison.Ordinal) ? 1 : 0;
        var readOnly = name == "CANopenMagic/Basic FD.xdc" ? 4 : counters;
        var optionalAccess = name switch
        {
            "CANopenMagic/Minimal FD.xdc" => 0,
            "CANopenMagic/Basic FD.xdc" => 11,
            "PEAK/Digital1_DR_CiA401.xdd" => 3,
            "NXP-SDK/CANopenFD_NXP_SDK_CiA401-BF.xdd" => 6,
            _ => 4
        };
        var names = name switch
        {
            "PEAK/Digital1_DR_CiA401.xdd" => 25,
            "PEAK/PCAN-MicroMod-FD-Analog1_CiA401.xdd" => 39,
            "PEAK/PCAN-MicroMod-FD-Digital1-2_CiA401.xdd" => 45,
            "PEAK/PCAN-MicroMod-FD-Evaluation-Board_CiA401.xdd" => 42,
            "NXP-SDK/CANopenFDNXPSDK_Mgr.xdd" => 26,
            "NXP-SDK/CANopenFD_NXP_SDK_CiA401-BF.xdd" => 18,
            _ => 0
        };
        strict.Count(i => i.Code == ValidationIssueCodes.FdAttribute &&
            i.Message.StartsWith("Dictionary name", StringComparison.Ordinal)).Should().Be(names);
        accessFindings += optionalAccess + names;
        var anonymous = name.StartsWith("PEAK/", StringComparison.Ordinal) ? 1 : 0;
        strict.Count(i => i.Code == ValidationIssueCodes.FdType && i.Path == "0x2020").Should().Be(anonymous);
        var dummies = Enumerable.Range(2, 6 * history).Select(i => $"0x{i:X4}").ToArray();
        errors += zeroEntries + counters + history + anonymous + dummies.Length;
        warnings += zeroEntries + counters + history + anonymous + dummies.Length;
        // All eight originals use a legacy internal file name. Keep the
        // earlier semantic counts separate from this additional finding.
        strict.Should().ContainSingle(i => i.Path == "FileInfo.FileName" && i.Severity == ValidationSeverity.Error);
        strict.Count(i => i.Severity == ValidationSeverity.Error).Should().Be(errors + 1 + accessFindings);
        var compatible = Check(new() { FdCompatibility = true });
        foreach (var path in dummies)
        {
            strict.Should().ContainSingle(i => i.Path == path && i.Code == ValidationIssueCodes.FdType &&
                i.Severity == ValidationSeverity.Error);
            compatible.Should().ContainSingle(i => i.Path == path && i.Code == ValidationIssueCodes.FdType &&
                i.Severity == ValidationSeverity.Warning);
        }
        compatible.Count(i => i.Path == "0x1019" && i.Severity == ValidationSeverity.Warning).Should().Be(counters);
        compatible.Count(i => i.Code == ValidationIssueCodes.FdType && i.Path == "0x1031" && i.Severity == ValidationSeverity.Warning)
            .Should().Be(history);
        compatible.Where(i => i.Code == ValidationIssueCodes.FdAttribute && i.Severity == ValidationSeverity.Error)
            .Select(i => i.Path).Should().BeEquivalentTo(readOnly == 4 ? new[] { "0x1011:01", "0x1011:02", "0x1011:03", "0x1011:04" } :
                readOnly == 1 ? new[] { "0x1015" } : Array.Empty<string>());
        compatible.Count(i => i.Severity == ValidationSeverity.Error).Should().Be(errors - placeholders - formulas - warnings + readOnly);
        compatible.Should().ContainSingle(i => i.Path == "FileInfo.FileName" && i.Severity == ValidationSeverity.Warning);
        compatible.Count(i => i.Severity == ValidationSeverity.Warning).Should().Be(warnings + 1 + accessFindings + invalidCobIds - readOnly);
        compatible.Count(i => i.Code == ValidationIssueCodes.FdAttribute &&
            i.Path.StartsWith("0x", StringComparison.Ordinal)).Should().Be(accessFindings);
        compatible.Should().NotContain(i => i.Severity == ValidationSeverity.Error &&
            i.Code != ValidationIssueCodes.FdReserved && i.Code != ValidationIssueCodes.FdAttribute);
        var pdo = compatible.Where(i => i.Code == ValidationIssueCodes.FdPdoParameter).ToList();
        pdo.Select(i => i.Path).Should().BeEquivalentTo(Enumerable.Range(0, invalidCobIds).Select(i => $"0x{0x1800 + i:X4}:01"));
        pdo.Should().NotContain(i => i.Severity != ValidationSeverity.Warning);
        foreach (var issue in pdo)
            issue.Message.Should().Contain("default PDO COB-ID").And.Contain("bit 30").And.Contain("v1.1.0, Table 223")
                .And.Contain("51500100h").And.Contain("v1.0.0 rule unverified");
        foreach (var issue in compatible.Where(i => i.Code == ValidationIssueCodes.FdReserved && i.Severity == ValidationSeverity.Error))
            issue.Message.Should().Contain("v1.1.0, Table A.1");
        compatible.Should().NotContain(i => i.Message.Contains("Only numeric"));

        var profiled = Check(new() { FdCompatibility = true, CheckFdProfiles = true });
        profiled.Where(i => i.Severity == ValidationSeverity.Error).Select(i => (i.Path, i.Code))
            .Should().BeEquivalentTo(compatible.Where(i => i.Severity == ValidationSeverity.Error).Select(i => (i.Path, i.Code)));
        var expectedWarnings = name is "CANopenMagic/Minimal FD.xdc" or "NXP-SDK/CANopenFDNXPSDK_Mgr.xdd" ? 0 : 1;
        profiled.Count(i => i.Code == ValidationIssueCodes.FdProfileUnsupported).Should().Be(expectedWarnings);
        if (name == "CANopenMagic/Basic FD.xdc")
            profiled.Where(i => i.Code == ValidationIssueCodes.FdReserved && i.Severity == ValidationSeverity.Error)
                .Select(i => i.Path).Should().BeEquivalentTo("0x1003", "0x1F50", "0x1F51");
    }
}
