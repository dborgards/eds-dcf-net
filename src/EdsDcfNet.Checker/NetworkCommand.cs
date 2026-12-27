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

        var ignoreCase = OperatingSystem.IsWindows();
        var files = CreateInputSet(ignoreCase);
        var seen = CreateInputSet(ignoreCase);
        var visitedDirectories = new HashSet<string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var errors = new List<string>();
        var nodes = new List<Source>();
        foreach (var path in args.Where(a => a != "--json"))
        {
            try
            {
                if (Directory.Exists(path))
                {
                    CollectDirectory(path, files, seen, visitedDirectories, errors);
                }
                else if (Supported(path))
                {
                    AddConfiguration(path, files, seen, errors);
                }
                else if (IsBrokenLink(path))
                {
                    errors.Add(path + ": broken symbolic link.");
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

    /// <summary>
    /// Recursively collects DCF and XDC files under <paramref name="root"/>.
    /// Symbolic links to files and directories are followed. Directories already
    /// visited through another path are skipped so cycles cannot loop forever.
    /// Broken links and unreadable entries are recorded in <paramref name="errors"/>.
    /// </summary>
    private static void CollectDirectory(
        string root,
        SortedSet<string> files,
        SortedSet<string> seen,
        HashSet<string> visitedDirectories,
        List<string> errors)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            string identity;
            try
            {
                identity = CanonicalDirectory(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                errors.Add(directory + ": " + ex.Message);
                continue;
            }

            if (!visitedDirectories.Add(identity))
            {
                continue;
            }

            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(directory + ": " + ex.Message);
                continue;
            }

            try
            {
                foreach (var entry in entries)
                {
                    CollectEntry(entry, pending, files, seen, errors);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(directory + ": " + ex.Message);
            }
        }
    }

    private static void CollectEntry(
        string entry,
        Stack<string> pending,
        SortedSet<string> files,
        SortedSet<string> seen,
        List<string> errors)
    {
        try
        {
            if (Directory.Exists(entry))
            {
                pending.Push(entry);
                return;
            }

            if (Supported(entry))
            {
                AddConfiguration(entry, files, seen, errors);
                return;
            }

            if (IsBrokenLink(entry))
            {
                errors.Add(entry + ": broken symbolic link.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            errors.Add(entry + ": " + ex.Message);
        }
    }

    private static void AddConfiguration(string path, SortedSet<string> files, SortedSet<string> seen, List<string> errors)
    {
        var full = Path.GetFullPath(path);
        string identity;
        try
        {
            identity = CanonicalFile(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            errors.Add(full + ": " + ex.Message);
            return;
        }

        // Keep each unreadable or dangling path so the later read still reports it.
        if (!File.Exists(identity) && !Directory.Exists(identity))
        {
            identity = full;
        }

        if (seen.Add(identity))
        {
            files.Add(full);
        }
    }

    private static string CanonicalDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        var info = new DirectoryInfo(full);
        var resolved = info.ResolveLinkTarget(returnFinalTarget: true);
        if (resolved is not null)
        {
            return CanonicalDirectory(resolved.FullName);
        }

        return info.Parent is null
            ? full
            : Path.Combine(CanonicalDirectory(info.Parent.FullName), info.Name);
    }

    private static string CanonicalFile(string path)
    {
        var full = Path.GetFullPath(path);
        var resolved = new FileInfo(full).ResolveLinkTarget(returnFinalTarget: true);
        var target = Path.GetFullPath(resolved?.FullName ?? full);
        var directory = Path.GetDirectoryName(target);
        var fileName = Path.GetFileName(target);
        return directory is null ? target : Path.Combine(CanonicalDirectory(directory), fileName);
    }

    private static bool IsBrokenLink(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) == 0)
            {
                return false;
            }

            if (Directory.Exists(path))
            {
                return false;
            }

            var resolved = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true);
            if (resolved is null)
            {
                return false;
            }

            return !File.Exists(resolved.FullName) && !Directory.Exists(resolved.FullName);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A dangling or looping reparse point is treated as broken so the scan reports it.
            return true;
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
