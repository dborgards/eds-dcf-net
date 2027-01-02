namespace EdsDcfNet.Mcp.Tests;

using System.IO.Pipelines;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

/// <summary>The server over the protocol, with an in-memory transport.</summary>
public sealed class ServerTests : IAsyncLifetime
{
    private readonly Pipe _clientToServer = new();
    private readonly Pipe _serverToClient = new();
    private IHost? _host;
    private McpClient? _client;

    private McpClient Client => _client ?? throw new InvalidOperationException("Not initialised.");

    public async ValueTask InitializeAsync()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [] });
        builder.Services
            .AddEdsDcfMcpServer()
            .WithStreamServerTransport(_clientToServer.Reader.AsStream(), _serverToClient.Writer.AsStream());
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);

        _client = await McpClient.CreateAsync(
            new StreamClientTransport(_clientToServer.Writer.AsStream(), _serverToClient.Reader.AsStream()),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }

        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CanOpenFd_DeclaredRoles(bool compatible)
    {
        var result = await Client.CallToolAsync("validate_file", new Dictionary<string, object?>
        {
            ["path"] = TestFiles.Fixture("CanOpenFd/Probe.xdc"), ["fdCompatibility"] = compatible,
            ["fdRoles"] = "time,emcy-producer,sync-producer,nmt-manager"
        }, cancellationToken: TestContext.Current.CancellationToken);
        result.StructuredContent!.Value.GetProperty("errors").GetInt32().Should().Be(6);
    }

    [Fact]
    public async Task CanOpenFd_StrictReaderAndSchemaAreOptIn()
    {
        using var files = new TestFiles();
        var path = TestFiles.Fixture("CanOpenFd/Probe.xdc");
        var bad = files.Write("header.xdc", File.ReadAllText(path).Replace("<ProfileName>Counter</ProfileName>", ""));
        async Task<CallToolResult> Validate(string input, bool strict = false, bool schema = false, bool compatible = false)
            => await Client.CallToolAsync("validate_file", new Dictionary<string, object?>
            {
                ["path"] = input, ["fdStrict"] = strict, ["fdSchema"] = schema, ["fdCompatibility"] = compatible
            }, cancellationToken: TestContext.Current.CancellationToken);

        (await Validate(bad)).StructuredContent!.Value.GetProperty("valid").GetBoolean().Should().BeTrue();
        var wide = files.Write("wide.xdc", "");
        File.WriteAllText(wide, File.ReadAllText(path), System.Text.Encoding.Unicode);
        (await Validate(wide)).StructuredContent!.Value.GetProperty("valid").GetBoolean().Should().BeTrue();
        var encoding = (await Validate(wide, strict: true)).StructuredContent!.Value.GetProperty("findings")[0];
        encoding.GetProperty("code").GetString().Should().Be("LIB002");
        encoding.GetProperty("message").GetString().Should().Contain("UTF-8");
        var strictResult = (await Validate(path, strict: true)).StructuredContent!.Value;
        strictResult.GetProperty("valid").GetBoolean().Should().BeTrue();
        strictResult.GetProperty("note").GetString().Should().Contain("applied to FD XML");
        var failure = (await Validate(bad, strict: true)).StructuredContent!.Value.GetProperty("findings")[0];
        failure.GetProperty("code").GetString().Should().Be("LIB002");
        failure.GetProperty("message").GetString().Should().Contain("ProfileName");
        (await Validate(path, strict: true, compatible: true)).IsError.Should().BeTrue();

        var previous = Environment.GetEnvironmentVariable("CIA1311_DIR");
        try
        {
            if (!string.IsNullOrWhiteSpace(previous))
                (await Validate(path, schema: true)).StructuredContent!.Value.GetProperty("valid").GetBoolean().Should().BeTrue();
            Environment.SetEnvironmentVariable("CIA1311_DIR", null);
            foreach (var classic in new[] { "sample_device.eds", "full_features.dcf", "sample_device.xdd", "minimal.xdc" })
            {
                var file = TestFiles.Fixture(classic);
                var baseline = (await Validate(file)).StructuredContent!.Value;
                foreach (var response in new[] { await Validate(file, strict: true), await Validate(file, schema: true) })
                {
                    response.IsError.Should().NotBeTrue();
                    var report = response.StructuredContent!.Value;
                    report.GetProperty("note").GetString().Should().Contain("skipped for classic input");
                    report.GetProperty("findings").GetRawText().Should().Be(baseline.GetProperty("findings").GetRawText());
                }
            }
            (await Validate(path, schema: true)).IsError.Should().BeTrue();
            Environment.SetEnvironmentVariable("CIA1311_DIR", Path.GetDirectoryName(bad));
            (await Validate(path, schema: true)).IsError.Should().BeTrue();
            foreach (var name in new[] { "CommonElements", "ISO15745ProfileContainer", "ProfileBody_Device_CANopenFD",
                "ProfileBody_Network_CANopenFD", "CANopenFD_Base" })
            {
                var rule = name == "CANopenFD_Base" ? "<xs:element name='ISO15745ProfileContainer' type='xs:string'/>" : "";
                files.Write(name + ".xsd", $"<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='http://www.canopenfd.org/xml/1.0'>{rule}</xs:schema>");
            }
            var failed = (await Validate(path, schema: true)).StructuredContent!.Value;
            failed.GetProperty("note").GetString().Should().Contain("requested for FD XML");
            var item = failed.GetProperty("findings")[0];
            item.GetProperty("code").GetString().Should().Be("LIB002");
            item.GetProperty("message").GetString().Should().Contain("schema validation failed");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CIA1311_DIR", previous);
        }
    }

    [Theory]
    [InlineData("Encoder.xdc", "0x60040020", "0x65010020", "0x1A00:01")]
    [InlineData("Slope.xdc", "0x60200010", "0x60100010", "0x1A00:02")]
    [InlineData("Valve.xdc", "0x63000110", "0x63010110", "0x1600:02")]
    [InlineData("HydraulicDrive.xdc", "0x65000120", "0x65010120", "0x1600:02")]
    [InlineData("Axes.xdc", "0x68400010", "0x60400010", "0x1600:02")]
    [InlineData("Inverter.xdc", "0x60440010", "0x60430010", "0x1A00:03")]
    [InlineData("Gateway.xdc", "0x00000180", "0x00000181", "0x0060")]
    [InlineData("GatewayDual.xdc", "actualValue=\"3\"", "actualValue=\"4\"", "0x6410:01")]
    public async Task CanOpenFd_ProfileMapping(string file, string original, string wrong, string location)
    {
        using var files = new TestFiles();
        var path = TestFiles.Fixture("CanOpenFd/" + file);
        var broken = files.Write("broken.xdc", File.ReadAllText(path).Replace(original, wrong));
        foreach (var input in new[] { path, broken })
        {
            var result = await Client.CallToolAsync("validate_file", new Dictionary<string, object?>
            {
                ["path"] = input, ["profiles"] = true
            }, cancellationToken: TestContext.Current.CancellationToken);
            var report = result.StructuredContent!.Value;
            if (input == path)
                report.GetProperty("errors").GetInt32().Should().Be(0);
            else
                report.GetProperty("findings").GetRawText().Should().Contain("FD_PROFILE").And.Contain(location);
        }
    }

    [Fact]
    public async Task CanOpenFd_IoProfile()
    {
        using var files = new TestFiles();
        var path = TestFiles.Fixture("CanOpenFd/Inputs.xdc");
        var xml = File.ReadAllText(path);
        var start = xml.IndexOf("Inputs 1 to 8", StringComparison.Ordinal);
        var invalid = files.Write("broken.xdc", xml[..start] + xml[start..].Replace("accessUSDO=\"ro\"", "accessUSDO=\"rw\""));
        foreach (var input in new[] { path, invalid })
        {
            var result = await Client.CallToolAsync("validate_file", new Dictionary<string, object?>
            {
                ["path"] = input, ["profiles"] = true
            }, cancellationToken: TestContext.Current.CancellationToken);
            var report = result.StructuredContent!.Value;
            report.GetProperty("errors").GetInt32().Should().Be(input == path ? 0 : 1);
            if (input == invalid)
                report.GetProperty("findings")[0].GetProperty("code").GetString().Should().Be("FD_PROFILE");
        }
    }

    [Fact]
    public void Initialize_AnnouncesNameAndInstructions()
    {
        // ServerInfo is nullable: a server may leave it out of its handshake. This one must send it.
        var info = Client.ServerInfo;
        info.Should().NotBeNull();
        info!.Name.Should().Be("edsdcf-mcp");
        info.Version.Should().Be(Program.Version);
        Client.ServerInstructions.Should().Contain("describe_device");
    }

    [Fact]
    public async Task ListTools_ListsEveryToolAsReadOnly()
    {
        var tools = await Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).Should().BeEquivalentTo(
            "validate_file", "explain_rule", "list_rules", "describe_device", "list_objects", "get_object", "explain_pdo_mapping");
        tools.Should().OnlyContain(t => t.ProtocolTool.Annotations!.ReadOnlyHint == true);
        tools.Should().OnlyContain(t => t.ProtocolTool.OutputSchema != null);
    }

    [Fact]
    public async Task CallTool_GetObject_ReturnsStructuredContent()
    {
        var result = await Client.CallToolAsync(
            "get_object",
            new Dictionary<string, object?> { ["path"] = TestFiles.Fixture("sample_device.eds"), ["address"] = "0x1018:01" },
            cancellationToken: TestContext.Current.CancellationToken);

        result.IsError.Should().NotBe(true);
        var content = result.StructuredContent!.Value;
        content.GetProperty("address").GetString().Should().Be("0x1018:01");
        content.GetProperty("dataType").GetString().Should().Be("UNSIGNED32");
    }

    [Theory]
    [InlineData("describe_device", "full_features.dcf")]
    [InlineData("validate_file", "sample_device.xdd")]
    [InlineData("validate_file", "cia402-drive.eds")]
    [InlineData("list_objects", "sample_device.eds")]
    [InlineData("explain_pdo_mapping", "cia402-drive.eds")]
    public async Task CallTool_EveryResultShape_Serializes(string tool, string fixture)
    {
        var result = await Client.CallToolAsync(
            tool,
            new Dictionary<string, object?> { ["path"] = TestFiles.Fixture(fixture) },
            cancellationToken: TestContext.Current.CancellationToken);

        result.IsError.Should().NotBe(true, result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text);
        result.StructuredContent.Should().NotBeNull();
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public async Task ValidateFile_ExposesFdCompatibilityWithoutSuppressingDiagnostics(bool compatible, int errors)
    {
        using var files = new TestFiles();
        var xml = File.ReadAllText(TestFiles.Fixture("CanOpenFd/Probe.xdc")).Replace("nodeID=\"7\"", "nodeID=\"0\"")
            .Replace("actualValue=\"0x187\"", "defaultValue=\"$NODEID+0x180\"");
        var path = files.Write("legacy.xdc", xml);
        var result = await Client.CallToolAsync(
            "validate_file", new Dictionary<string, object?> { ["path"] = path, ["fdCompatibility"] = compatible },
            cancellationToken: TestContext.Current.CancellationToken);

        var report = result.StructuredContent!.Value;
        report.GetProperty("errors").GetInt32().Should().Be(errors);
        report.GetProperty("valid").GetBoolean().Should().Be(compatible);
        report.GetProperty("findings").EnumerateArray().Should().Contain(f =>
            f.GetProperty("code").GetString() == "XDD_LEGACY_ATTRIBUTE" && f.GetProperty("severity").GetString() == "warning");
    }

    [Fact]
    public async Task CallTool_ValidateWithFindings_Serializes()
    {
        using var files = new TestFiles();
        var path = files.Write("bad.eds", TestFiles.CleanEds.Replace("LowLimit=-100", "LowLimit=-40000", StringComparison.Ordinal));

        var result = await Client.CallToolAsync(
            "validate_file", new Dictionary<string, object?> { ["path"] = path }, cancellationToken: TestContext.Current.CancellationToken);

        var finding = result.StructuredContent!.Value.GetProperty("findings")[0];
        finding.GetProperty("code").GetString().Should().Be("VAL001");
        finding.GetProperty("key").GetString().Should().Be("LowLimit");
        finding.GetProperty("value").GetString().Should().Be("-40000");
    }

    [Fact]
    public async Task CallTool_UserError_ReturnsToolErrorWithMessage()
    {
        var result = await Client.CallToolAsync(
            "explain_rule",
            new Dictionary<string, object?> { ["code"] = "NOPE42" },
            cancellationToken: TestContext.Current.CancellationToken);

        result.IsError.Should().BeTrue();
        result.Content.OfType<TextContentBlock>().Single().Text.Should().Contain("Unknown rule code 'NOPE42'");
    }

    [Fact]
    public async Task CallTool_ListRules_ReturnsEveryRule()
    {
        var result = await Client.CallToolAsync(
            "list_rules", new Dictionary<string, object?>(), cancellationToken: TestContext.Current.CancellationToken);

        result.IsError.Should().NotBe(true);
        var text = result.Content.OfType<TextContentBlock>().Single().Text;
        JsonDocument.Parse(text).RootElement.GetArrayLength().Should().Be(EdsDcfNet.Validation.CanOpenValidationRuleCatalog.All.Count);
    }
}
