namespace EdsDcfNet.Validation;

using System.Globalization;
using static ProfileCheckContext;

/// <summary>Selects logical devices, then delegates to the selected profile's rules.</summary>
internal sealed class ProfileChecker
{
    private readonly ProfileCheckContext _context;
    private readonly Cia401ProfileChecker _cia401;
    private readonly Cia402ProfileChecker _cia402;
    private readonly Cia408ProfileChecker _cia408;

    internal ProfileChecker(string file, RawIniDocument document, bool isDcf, List<IniValidationIssue> issues, CancellationToken token)
    {
        _context = new(file, document, isDcf, issues, token);
        _cia401 = new(_context);
        _cia402 = new(_context);
        _cia408 = new(_context);
    }

    internal void Run(ushort? profileOverride)
    {
        _context.Token.ThrowIfCancellationRequested();
        _context.ReadObjectLists();
        var root = _context.Document.Get("1000");
        var type = Number(_context.Value(root));
        if (type is null)
        {
            _context.Add("PRF004", root, _context.ValueKey(root), "Cannot determine the device profile/function bits from 1000h.");
            if (profileOverride is { } forced)
            {
                CheckDevice(forced, null, 0, root);
                if (forced == 401)
                    _cia401.CheckNode();
            }
            return;
        }

        if (!IsMultiple(type.Value))
        {
            Select(type.Value, profileOverride, 0, root);
            if ((profileOverride ?? (ushort)type.Value) == 401)
                _cia401.CheckNode();
            return;
        }

        var found = 0;
        var gap = false;
        var onlyIo = true;
        for (var slot = 0; slot < 8; slot++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var section = _context.Document.Get(Hex(0x67FF + slot * 0x800));
            if (section is null)
            {
                if (slot == 0)
                    _context.Add("PRF001", root, _context.ValueKey(root), "Multiple-device declaration requires 67FFh.");
                gap = true;
                continue;
            }

            if (gap)
                _context.Add("PRF003", section, null, "Logical-device descriptions are not contiguous.");
            var logicalType = Number(_context.Value(section));
            if (logicalType is null || IsMultiple(logicalType.Value))
            {
                _context.Add("PRF004", section, _context.ValueKey(section), "Cannot determine this logical device's function bits.");
                continue;
            }

            found++;
            onlyIo &= (profileOverride ?? (ushort)logicalType.Value) == 401;
            if (slot == 0 && (logicalType.Value & 0xFFFF) != (type.Value & 0xFFFF))
                _context.Add("PRF003", section, _context.ValueKey(section), "The first logical device disagrees with the profile number in 1000h.");
            Select(logicalType.Value, profileOverride, slot * 0x800, section);
        }

        // 1029h is node-wide. Its sub-index 2 has different meanings in 401 and 408.
        if (onlyIo && found > 0)
            _cia401.CheckNode();
        if (found == 0)
            _context.Add("PRF004", root, _context.ValueKey(root), "No usable logical-device profile description was found.");
        else if (found == 1)
            _context.Add("PRF003", root, _context.ValueKey(root), "Multiple-device declaration describes only one usable logical device.");
    }

    // CiA 402-2 §7.1 also permits the legacy 0FFFh marker for drives.
    private static bool IsMultiple(uint type) => type >> 16 == 0xFFFF || type == 0x0FFF0192;

    private void Select(uint type, ushort? profileOverride, int offset, RawSection? source)
    {
        var declared = (ushort)(type & 0xFFFF);
        if (profileOverride.HasValue && profileOverride != declared)
            _context.Add("PRF003", source, _context.ValueKey(source), "The explicit profile override differs from the declared profile number.");
        CheckDevice(profileOverride ?? declared, type >> 16, offset, source);
    }

    private void CheckDevice(ushort profile, uint? functions, int offset, RawSection? source)
    {
        switch (profile)
        {
            case 401: _cia401.Check(functions, offset, source); break;
            case 402: _cia402.Check(functions, offset, source); break;
            case 408: _cia408.Check(functions, offset, source); break;
            default:
                _context.Add("PRF004", source, _context.ValueKey(source), string.Format(CultureInfo.InvariantCulture,
                    "Profile {0} has no implemented static rule set; it was not checked.", profile));
                break;
        }
    }
}
