namespace EdsDcfNet.Mcp.Tests;

using AwesomeAssertions;
using Xunit;

/// <summary>Command-line arguments of <c>edsdcf-mcp</c>.</summary>
[Collection("McpConsole")]
public sealed class ProgramTests
{
    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("/?")]
    public async Task Main_Help_PrintsUsage(string arg)
    {
        var (exitCode, stdout, _) = await Run(arg);

        exitCode.Should().Be(0);
        stdout.Should().Contain("Usage:").And.Contain("explain_pdo_mapping");
    }

    [Fact]
    public async Task Main_Version_PrintsVersionWithoutBuildMetadata()
    {
        var (exitCode, stdout, _) = await Run("--version");

        exitCode.Should().Be(0);
        stdout.Trim().Should().Be(Program.Version);
        Program.Version.Should().NotContain("+");
    }

    [Fact]
    public async Task Main_UnknownArgument_ReturnsTwo()
    {
        var (exitCode, _, stderr) = await Run("--bogus");

        exitCode.Should().Be(2);
        stderr.Should().Contain("Unknown argument '--bogus'.");
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> Run(params string[] args)
    {
        var (oldOut, oldErr) = (Console.Out, Console.Error);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        Console.SetOut(stdout);
        Console.SetError(stderr);
        try
        {
            var exitCode = await Program.Main(args);
            return (exitCode, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(oldOut);
            Console.SetError(oldErr);
        }
    }
}
