namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Text.Json;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;

internal static class NetworkCommand
{
    private sealed record Source(string Path, ConfiguredNetworkNode Node);
    private sealed record Place(string File, byte NodeId, ushort? BitRate, string? Address = null);
    private sealed record Conflict(ulong Network, string Kind, string Value, Place[] Places);

    internal static SortedSet<string> CreateInputSet(bool ignoreCase) =>
        new(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public static int Run(string[] args)
    {
        const string usage = "Usage: edsdcf-check network [--json] <directory|file>... (.dcf, .xdc)";
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine(usage);
            return 0;
        }

        var files = CreateInputSet(OperatingSystem.IsWindows());
        var errors = new List<string>();
        var nodes = new List<Source>();
        foreach (var path in args.Where(a => a != "--json"))
        {
            try
            {
                if (Directory.Exists(path))
                {
                    CollectConfigurations(path, files, errors);
                }
                else if (Supported(path))
                {
                    files.Add(Path.GetFullPath(path));
                }
                else
                {
                    errors.Add("Expected a DCF, XDC or directory: " + path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                errors.Add(path + ": " + ex.Message);
            }
        }

        if (files.Count == 0)
        {
            errors.Add("No configurations found. " + usage);
        }

        foreach (var file in files)
        {
            try
            {
                var model = IsDcf(file) ? CanOpenFile.Dcf.ReadFile(file) : CanOpenFile.Xdc.ReadFile(file);
                if (ConfiguredNetworkNode.From(model) is { } node)
                {
                    nodes.Add(new Source(file, node));
                }
                else
                {
                    errors.Add(file + ": missing or invalid node-ID.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EdsParseException)
            {
                errors.Add(file + ": " + ex.Message);
            }
        }

        var conflicts = nodes.GroupBy(n => n.Node.NetNumber).OrderBy(g => g.Key)
            .SelectMany(g => Check(g.Key, g)).ToArray();
        if (args.Contains("--json"))
        {
            Console.WriteLine(JsonSerializer.Serialize(new { schemaVersion = 1, nodes, conflicts, errors }, Reports.JsonOptions));
        }
        else
        {
            foreach (var error in errors)
            {
                Console.Error.WriteLine(error);
            }

            Console.WriteLine(FormattableString.Invariant($"{nodes.Count} configurations, {conflicts.Length} conflicts"));
            foreach (var conflict in conflicts)
            {
                Console.WriteLine(FormattableString.Invariant($"Network {conflict.Network}: {conflict.Kind} {conflict.Value}"));
                foreach (var p in conflict.Places)
                {
                    Console.WriteLine(FormattableString.Invariant($"  {p.File} (node {p.NodeId}) {p.Address} {p.BitRate?.ToString(CultureInfo.InvariantCulture)}"));
                }
            }
        }

        return errors.Count > 0 ? 2 : conflicts.Length > 0 ? 1 : 0;
    }

    private static void CollectConfigurations(string root, SortedSet<string> files, List<string> errors)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.TryPop(out var folder))
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if (entry is not DirectoryInfo && !Supported(entry.Name))
                {
                    continue;
                }

                // Never follow directory cycles or silently approve a partial scan.
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    errors.Add("Skipped link during network scan: " + entry.FullName);
                }
                else if (entry is DirectoryInfo directory)
                {
                    pending.Push(directory);
                }
                else
                {
                    files.Add(entry.FullName);
                }
            }
        }
    }

    private static bool IsDcf(string path) => path.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase);
    private static bool Supported(string path) => IsDcf(path) || path.EndsWith(".xdc", StringComparison.OrdinalIgnoreCase);
    private static Place At(Source s) => new(s.Path, s.Node.NodeId, s.Node.BitRate);

    private static IEnumerable<Conflict> Check(ulong network, IEnumerable<Source> group)
    {
        // Keep the larger group of like-format configurations when converted copies coexist.
        var nodes = group.GroupBy(s => (Path.GetFileNameWithoutExtension(s.Path), s.Node.NodeId, s.Node.NodeName))
            .SelectMany(g => g.GroupBy(s => IsDcf(s.Path)).MaxBy(f => f.Count())!).ToArray();
        foreach (var same in nodes.GroupBy(s => s.Node.NodeId).Where(g => g.Count() > 1))
        {
            yield return new(network, "nodeId", same.Key.ToString(CultureInfo.InvariantCulture), same.Select(At).ToArray());
        }

        var rates = nodes.Where(n => n.Node.BitRate.HasValue).ToArray();
        if (rates.Select(n => n.Node.BitRate).Distinct().Skip(1).Any())
        {
            yield return new(network, "bitRate", "kbit/s", rates.Select(At).ToArray());
        }

        var producers = nodes.SelectMany(s => s.Node.Producers.Select(p => (Source: s, Producer: p)));
        foreach (var same in producers.GroupBy(p => (p.Producer.Identifier, p.Producer.Extended)))
        {
            if (same.Select(p => p.Source.Node.NodeId).Distinct().Skip(1).Any())
            {
                var id = "0x" + same.Key.Identifier.ToString(same.Key.Extended ? "X8" : "X3", CultureInfo.InvariantCulture);
                yield return new(network, "canId", id, same.Select(p => At(p.Source) with
                {
                    Address = FormattableString.Invariant($"0x{p.Producer.Index:X4}:{p.Producer.SubIndex:X2}"),
                }).ToArray());
            }
        }
    }
}
