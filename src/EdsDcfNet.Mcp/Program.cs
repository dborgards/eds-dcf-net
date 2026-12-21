namespace EdsDcfNet.Mcp;

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// edsdcf-mcp — a Model Context Protocol server over stdio that lets AI assistants read,
/// validate and explain CANopen EDS, DCF, XDD and XDC files with EdsDcfNet.
/// </summary>
public static class Program
{
    /// <summary>Server name announced to clients.</summary>
    public const string ServerName = "edsdcf-mcp";

    private const string Usage =
        """
        edsdcf-mcp - Model Context Protocol server for CANopen EDS/DCF/XDD/XDC files

        Usage:
          edsdcf-mcp            Serve MCP over stdin/stdout (started by an MCP client).
          edsdcf-mcp --version  Print the version and exit.
          edsdcf-mcp --help     Show this help.

        Tools: validate_file, explain_rule, list_rules, describe_device, list_objects,
               get_object, explain_pdo_mapping. All tools only read files.
        """;

    /// <summary>Version without build metadata.</summary>
    public static string Version { get; } = ReadVersion();

    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0)
        {
            switch (args[0])
            {
                case "--version":
                    Console.WriteLine(Version);
                    return 0;
                case "-h" or "--help" or "/?":
                    Console.WriteLine(Usage);
                    return 0;
                default:
                    Console.Error.WriteLine("Unknown argument '" + args[0] + "'.");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [] });

        // stdout carries the protocol: every log line goes to stderr.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        builder.Services.AddEdsDcfMcpServer().WithStdioServerTransport();
        await builder.Build().RunAsync().ConfigureAwait(false);
        return 0;
    }

    /// <summary>Registers the server with its name, version and tools; the caller adds a transport.</summary>
    public static IMcpServerBuilder AddEdsDcfMcpServer(this IServiceCollection services) =>
        services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new() { Name = ServerName, Version = Version };
                options.ServerInstructions =
                    "Tools for CANopen device description (EDS, XDD) and configuration (DCF, XDC) files. " +
                    "Pass file paths on this machine. Start with describe_device, use validate_file to find problems " +
                    "and explain_rule for a finding's code. Object addresses are hexadecimal, for example 0x1018:01.";
            })
            .WithTools([typeof(DeviceTools)]);

    private static string ReadVersion()
    {
        var version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? version[..plus] : version;
    }
}
