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

    [Fact]
    public void Initialize_AnnouncesNameAndInstructions()
    {
        Client.ServerInfo.Name.Should().Be("edsdcf-mcp");
        Client.ServerInfo.Version.Should().Be(Program.Version);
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
