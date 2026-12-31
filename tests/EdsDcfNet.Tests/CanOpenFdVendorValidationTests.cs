namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;

/// <summary>Local integration tests using the same external files as CanOpenFdVendorImportTests.</summary>
public class CanOpenFdVendorValidationTests
{
    [Theory]
    [InlineData("PEAK/Digital1_DR_CiA401.xdd", 47, 20, 9, 4)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Analog1_CiA401.xdd", 22, 8, 9, 4)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Digital1-2_CiA401.xdd", 47, 20, 9, 4)]
    [InlineData("PEAK/PCAN-MicroMod-FD-Evaluation-Board_CiA401.xdd", 47, 20, 9, 4)]
    [InlineData("NXP-SDK/CANopenFDNXPSDK_Mgr.xdd", 8, 3, 5, 2)]
    [InlineData("NXP-SDK/CANopenFD_NXP_SDK_CiA401-BF.xdd", 11, 6, 5, 2)]
    [InlineData("CANopenMagic/Basic FD.xdc", 9, 4, 1, 0)]
    [InlineData("CANopenMagic/Minimal FD.xdc", 1, 0, 0, 0)]
    public void Validate_ReportsOnlyApplicableErrors(string name, int errors, int placeholders, int formulas, int invalidCobIds)
    {
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(root), "Set EDS_DCF_FD_SAMPLES to the legacy FD sample directory.");
        var file = Path.Combine(root!, name);
        IReadOnlyList<ValidationIssue> Check(CanOpenValidationOptions options) =>
            name.EndsWith(".xdc", StringComparison.Ordinal)
                ? CanOpenFile.Validate(CanOpenFile.Xdc.ReadFile(file), options)
                : CanOpenFile.Validate(CanOpenFile.Xdd.ReadFile(file), options);

        var strict = Check(CanOpenValidationOptions.Strict);
        strict.Count(i => i.Severity == ValidationSeverity.Error).Should().Be(errors);
        var compatible = Check(new() { FdCompatibility = true });
        compatible.Count(i => i.Severity == ValidationSeverity.Error).Should().Be(errors - placeholders - formulas + invalidCobIds);
        compatible.Count(i => i.Code == ValidationIssueCodes.FdPdoParameter).Should().Be(invalidCobIds);
        compatible.Should().NotContain(i => i.Message.Contains("Only numeric"));
    }
}
