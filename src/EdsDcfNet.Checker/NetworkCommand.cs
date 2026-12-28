namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using Microsoft.Win32.SafeHandles;

internal static class NetworkCommand
{
    private sealed record Source(string Path, ConfiguredNetworkNode Node);
    private sealed record Place(string File, byte NodeId, ushort? BitRate, string? Address = null);
    private sealed record Conflict(ulong Network, string Kind, string Value, Place[] Places);

    internal static SortedDictionary<string, string> CreateInputMap(bool ignoreCase) =>
        new(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public static int Run(string[] args)
    {
        const string usage = "Usage: edsdcf-check network [--json] <directory|file>... (.dcf, .xdc)";
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine(usage);
            return 0;
        }

        var inputs = new NetworkInputs();
        var files = inputs.Files;
        var errors = new List<string>();
        var nodes = new List<Source>();
        foreach (var path in args.Where(a => a != "--json"))
        {
            inputs.Collect(path, errors);
        }

        if (files.Count == 0)
        {
            errors.Add("No configurations found. " + usage);
        }

        foreach (var (file, target) in files)
        {
            try
            {
                var model = IsDcf(file) ? CanOpenFile.Dcf.ReadFile(target) : CanOpenFile.Xdc.ReadFile(target);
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

    internal sealed class NetworkInputs
    {
        // Canonical paths already carry the stored spelling, so identities stay
        // case-preserving. Case-sensitive Windows folders such as Nodes and nodes
        // must remain distinct, while case-insensitive aliases collapse earlier.
        private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Path, bool Verified)> _directories = new(StringComparer.Ordinal);

        // Key = report name and format, value = path to open. Only an extensionless
        // or otherwise unrecognised target needs the link's name to select a reader.
        internal SortedDictionary<string, string> Files { get; } = CreateInputMap(ignoreCase: false);

        internal void Collect(string root, List<string> errors) =>
            Collect(root, errors, Directory.EnumerateFileSystemEntries);

        internal void Collect(string root, List<string> errors, Func<string, IEnumerable<string>> enumerateEntries)
        {
            var pending = new Stack<(string Input, string Target)>();
            Visit(root, enumerated: false);
            while (pending.TryPop(out var directory))
            {
                try
                {
                    var (identity, verified) = CanonicalDirectory(directory.Target);
                    if (!_visited.Add(FallbackIdentity(identity, verified, OperatingSystem.IsWindows(), TryFileKey)))
                    {
                        continue;
                    }

                    foreach (var entry in enumerateEntries(identity))
                    {
                        Visit(entry, enumerated: true, parentVerified: verified);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    errors.Add(directory.Input + ": " + ex.Message);
                }
            }

            void Visit(string path, bool enumerated, bool parentVerified = true)
            {
                try
                {
                    // Enumeration already supplies a resolved parent and the stored leaf name.
                    var input = enumerated
                        ? NetworkInputPath.FromDirectoryEntry(path)
                        : NetworkInputPath.Resolve(path);
                    if (input.IsDirectory)
                    {
                        pending.Push((path, input.Target));
                    }
                    else if (!input.Exists && (input.IsLink || enumerated || Supported(path)))
                    {
                        errors.Add(path + (input.IsLink ? ": broken symbolic link." : ": file not found."));
                    }
                    else if (Supported(path))
                    {
                        AddConfiguration(input, enumerated, parentVerified);
                    }
                    else if (!enumerated)
                    {
                        errors.Add("Expected a DCF, XDC or directory: " + path);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    errors.Add(path + ": " + ex.Message);
                }
            }
        }

        private void AddConfiguration(NetworkInputPath input, bool enumerated, bool parentVerified)
        {
            var (identity, verified) = enumerated && !input.IsLink
                ? (input.Target, parentVerified)
                : StoredPath(input.Target);
            if (_seen.Add(FallbackIdentity(identity, verified, OperatingSystem.IsWindows(), TryFileKey)))
            {
                // Group converted copies by their target stem, regardless of discovery order.
                Files.Add(Supported(identity) ? identity : input.Entry, identity);
            }
        }

        // Only resolved paths reach this cache. It recovers stored casing, never link targets.
        private (string Path, bool Verified) CanonicalDirectory(string path)
        {
            if (Path.GetDirectoryName(path) is null)
            {
                return (NormalizeVolumeRoot(path, OperatingSystem.IsWindows()), true);
            }

            if (!_directories.TryGetValue(path, out var identity))
            {
                identity = StoredPath(path);
                _directories.Add(path, identity);
            }

            return identity;
        }

        private (string Path, bool Verified) StoredPath(string path)
        {
            var (directory, parentVerified) = CanonicalDirectory(Path.GetDirectoryName(path)!);
            var name = Path.GetFileName(path);
            // Case sensitivity belongs to a volume or even a directory, not an OS.
            // Prefer exact names so distinct files on case-sensitive mounts survive.
            var stored = StoredName(name, Names, out var nameVerified);
            return (Path.Combine(directory, stored), parentVerified && nameVerified);

            IEnumerable<string> Names() => Directory.EnumerateFileSystemEntries(directory, name, new EnumerationOptions
            {
                MatchCasing = MatchCasing.CaseInsensitive,
                MatchType = MatchType.Simple,
                AttributesToSkip = 0,
                IgnoreInaccessible = true,
            }).Select(entry => Path.GetFileName(entry));
        }
    }

    internal static string NormalizeVolumeRoot(string full, bool windows)
    {
        if (!windows)
        {
            return full;
        }

        if (full.Length >= 2 && char.IsAsciiLetter(full[0]) && full[1] == ':')
        {
            return char.ToUpperInvariant(full[0]) + full[1..];
        }

        const string extended = @"\\?\";
        const string extendedUnc = @"\\?\UNC\";
        if (full.StartsWith(extendedUnc, StringComparison.OrdinalIgnoreCase))
        {
            return extendedUnc + full[extendedUnc.Length..].ToUpperInvariant();
        }

        if (full.StartsWith(extended, StringComparison.OrdinalIgnoreCase) &&
            full.Length >= 6 &&
            char.IsAsciiLetter(full[4]) &&
            full[5] == ':')
        {
            return extended + char.ToUpperInvariant(full[4]) + full[5..];
        }

        // Share roots are case-insensitive even when a child directory is not.
        if (full.StartsWith(@"\\", StringComparison.Ordinal) &&
            !full.StartsWith(extended, StringComparison.OrdinalIgnoreCase))
        {
            return full.ToUpperInvariant();
        }

        return full;
    }

    internal static string StoredName(string name, Func<IEnumerable<string>> readNames) =>
        StoredName(name, readNames, out _);

    internal static string StoredName(string name, Func<IEnumerable<string>> readNames, out bool verified)
    {
        try
        {
            var match = MatchName(name, readNames());
            // IgnoreInaccessible can yield no names instead of throwing.
            verified = match is not null;
            return match ?? name;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Recovering spelling is optional. A parent can permit traversal but deny listing.
            verified = false;
            return name;
        }
    }

    /// <summary>
    /// When the stored spelling could not be read, Windows case aliases still need one
    /// identity. A file key keeps case-sensitive siblings distinct; if the key is missing,
    /// the unverified path is folded so a case-insensitive folder cannot count twice.
    /// </summary>
    internal static string FallbackIdentity(string path, bool verified, bool windows, Func<string, string?> tryFileKey)
    {
        if (verified || !windows)
        {
            return path;
        }

        return tryFileKey(path) ?? path.ToUpperInvariant();
    }

    internal static string? TryFileKey(string path) => WindowsFileKey(path);

    private static string? WindowsFileKey(string path)
    {
        const uint shareAll = 0x00000007;
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000;
        using var handle = CreateFile(path, 0, shareAll, IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
        if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var info))
        {
            return null;
        }

        return info.VolumeSerialNumber.ToString("X8", CultureInfo.InvariantCulture) + ":" +
               info.FileIndexHigh.ToString("X8", CultureInfo.InvariantCulture) +
               info.FileIndexLow.ToString("X8", CultureInfo.InvariantCulture);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out ByHandleFileInformation lpFileInformation);

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public uint CreationTimeLow;
        public uint CreationTimeHigh;
        public uint LastAccessTimeLow;
        public uint LastAccessTimeHigh;
        public uint LastWriteTimeLow;
        public uint LastWriteTimeHigh;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    private static string? MatchName(string name, IEnumerable<string> names)
    {
        string? match = null;
        foreach (var candidate in names)
        {
            if (candidate == name)
            {
                return candidate;
            }

            if (StringComparer.OrdinalIgnoreCase.Equals(candidate, name))
            {
                match = candidate;
            }
        }

        return match;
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
