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

    private static StringComparer ComparerFor(bool ignoreCase) =>
        ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    internal static SortedSet<string> CreateInputSet(bool ignoreCase) => new(ComparerFor(ignoreCase));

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
            try
            {
                if (Directory.Exists(path))
                {
                    inputs.CollectDirectory(path, errors);
                }
                else if (Supported(path))
                {
                    inputs.AddConfiguration(path);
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

    internal sealed class NetworkInputs
    {
        // Canonical paths already carry the stored spelling, so identities stay
        // case-preserving. Case-sensitive Windows folders such as Nodes and nodes
        // must remain distinct, while case-insensitive aliases collapse earlier.
        private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _directories = new(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _verifiedDirectories = new(StringComparer.Ordinal);

        internal SortedSet<string> Files { get; } = CreateInputSet(ignoreCase: false);

        internal void CollectDirectory(string root, List<string> errors)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.TryPop(out var directory))
            {
                try
                {
                    var identity = CanonicalDirectory(directory, out var verified);
                    if (!_visited.Add(FallbackIdentity(identity, verified, OperatingSystem.IsWindows(), TryFileKey)))
                    {
                        continue;
                    }

                    // Enumerating the target also preserves the real spelling of every child.
                    foreach (var entry in Directory.EnumerateFileSystemEntries(identity))
                    {
                        try
                        {
                            if (Directory.Exists(entry))
                            {
                                pending.Push(entry);
                            }
                            else if (Supported(entry))
                            {
                                AddConfiguration(entry, enumerated: true);
                            }
                            else if (IsBrokenLink(entry))
                            {
                                errors.Add(entry + ": broken symbolic link.");
                            }
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                        {
                            errors.Add(entry + ": " + ex.Message);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    errors.Add(directory + ": " + ex.Message);
                }
            }
        }

        internal void AddConfiguration(string path, bool enumerated = false)
        {
            var file = new FileInfo(path);
            var target = file.ResolveLinkTarget(returnFinalTarget: true);
            var resolved = target?.FullName ?? file.FullName;
            if (!File.Exists(resolved))
            {
                // Keep the broken alias for the diagnostic produced when reading it.
                Files.Add(file.FullName);
                return;
            }

            string identity;
            bool verified;
            if (enumerated && target is null)
            {
                identity = resolved;
                verified = true;
            }
            else
            {
                identity = StoredPath(resolved, out verified);
            }

            if (_seen.Add(FallbackIdentity(identity, verified, OperatingSystem.IsWindows(), TryFileKey)))
            {
                // Group converted copies by their target stem, regardless of discovery order.
                // A link may also supply the format of an extensionless payload.
                Files.Add(Supported(identity) ? identity : file.FullName);
            }
        }

        private string CanonicalDirectory(string path, out bool verified)
        {
            var directory = new DirectoryInfo(path);
            var full = Path.TrimEndingDirectorySeparator(directory.FullName);
            // Windows drive and share roots are not entries that can be resolved as links.
            // GetFullPath keeps the caller's drive-letter casing, so normalize roots
            // before they become ordinal identities.
            if (directory.Parent is null)
            {
                verified = true;
                return NormalizeVolumeRoot(full, OperatingSystem.IsWindows());
            }

            if (!_directories.TryGetValue(full, out var identity))
            {
                var target = directory.ResolveLinkTarget(returnFinalTarget: true);
                // On Windows Directory.Exists can be true for a dangling directory link.
                if (target is { Exists: false })
                {
                    throw new IOException("broken symbolic link.");
                }

                identity = target is null ? StoredPath(full, out verified) : CanonicalDirectory(target.FullName, out verified);
                _directories.Add(full, identity);
                _verifiedDirectories.Add(full, verified);
            }
            else
            {
                verified = _verifiedDirectories[full];
            }

            return identity;
        }

        private string StoredPath(string path, out bool verified)
        {
            var directory = CanonicalDirectory(Path.GetDirectoryName(path)!, out var parentVerified);
            var name = Path.GetFileName(path);
            // Case sensitivity belongs to a volume or even a directory, not an OS.
            // Prefer exact names so distinct files on case-sensitive mounts survive.
            var stored = StoredName(name, Names, out var nameVerified);
            verified = parentVerified && nameVerified;
            return Path.Combine(directory, stored);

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
            verified = true;
            return MatchName(name, readNames());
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

    private static string MatchName(string name, IEnumerable<string> names)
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

        return match ?? name;
    }

    private static bool IsBrokenLink(string path)
    {
        // Callers already handle directories and capture I/O errors, including link loops.
        try
        {
            return new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true) is { Exists: false };
        }
        catch (IOException)
        {
            // On Windows a dangling directory link can fail during resolution itself.
            return new FileInfo(path).LinkTarget is not null;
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
