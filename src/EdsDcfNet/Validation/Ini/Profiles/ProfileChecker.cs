namespace EdsDcfNet.Validation;

using System.Globalization;
using static ProfileCheckContext;

/// <summary>Selects logical devices, then delegates to the selected profile's rules.</summary>
internal sealed class ProfileChecker
{
    private readonly ProfileCheckContext _context;
    private readonly Cia401ProfileChecker _cia401;
    private readonly Cia402ProfileChecker _cia402;
    private readonly Cia404ProfileChecker _cia404;
    private readonly Cia406ProfileChecker _cia406;
    private readonly Cia408ProfileChecker _cia408;
    private readonly Cia410ProfileChecker _cia410;
    private readonly Cia450ProfileChecker _cia450;

    internal ProfileChecker(string file, RawIniDocument document, bool isDcf, List<IniValidationIssue> issues, CancellationToken token,
        ProfileDescription? description = null)
    {
        _context = new(file, document, isDcf, issues, token, description);
        _cia401 = new(_context);
        _cia402 = new(_context);
        _cia404 = new(_context);
        _cia406 = new(_context);
        _cia408 = new(_context);
        _cia410 = new(_context);
        _cia450 = new(_context);
    }

    internal void Run(ushort? profileOverride)
    {
        _context.Token.ThrowIfCancellationRequested();
        _context.ReadObjectLists();
        var root = _context.Document.Get("1000");
        var type = Number(_context.Value(root));
        if (type is null && root is not null && CheckFdDevices(root, profileOverride))
            return;
        if (type is null && profileOverride is null && ReportFdCoverage(root))
            return;
        if (type is null)
        {
            _context.Add("PRF004.device-type-unreadable", root, _context.ValueKey(root), "Cannot determine the device profile/function bits from 1000h.");
            if (profileOverride is { } forced)
            {
                CheckDevice(forced, null, 0, root);
                CheckNode(forced);
            }
            return;
        }

        if (!IsMultiple(type.Value))
        {
            Select(type.Value, profileOverride, 0, root);
            CheckNode(profileOverride ?? (ushort)type.Value);
            return;
        }

        var found = 0;
        var gap = false;
        ushort? commonProfile = null;
        for (var slot = 0; slot < 8; slot++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var section = _context.Document.Get(Hex(0x67FF + slot * 0x800));
            if (section is null)
            {
                if (slot == 0)
                    _context.Add("PRF001.logical-description-missing", root, _context.ValueKey(root), "Multiple-device declaration requires 67FFh.");
                gap = true;
                continue;
            }

            if (gap)
                _context.Add("PRF003.logical-description-gap", section, null, "Logical-device descriptions are not contiguous.");
            var logicalType = Number(_context.Value(section));
            if (logicalType is null || IsMultiple(logicalType.Value))
            {
                _context.Add("PRF004.logical-functions-unreadable", section, _context.ValueKey(section), "Cannot determine this logical device's function bits.");
                continue;
            }

            var selected = profileOverride ?? (ushort)logicalType.Value;
            if (found == 0) commonProfile = selected;
            else if (commonProfile != selected) commonProfile = null;
            found++;
            if (slot == 0 && (logicalType.Value & 0xFFFF) != (type.Value & 0xFFFF))
                _context.Add("PRF003.first-profile-mismatch", section, _context.ValueKey(section), "The first logical device disagrees with the profile number in 1000h.");
            Select(logicalType.Value, profileOverride, slot * 0x800, section);
        }

        if (commonProfile.HasValue)
            CheckNode(commonProfile.Value);
        if (found == 0)
            _context.Add("PRF004.no-usable-logical-device", root, _context.ValueKey(root), "No usable logical-device profile description was found.");
        else if (found == 1)
            _context.Add("PRF003.single-logical-device", root, _context.ValueKey(root), "Multiple-device declaration describes only one usable logical device.");
    }

    // Node-wide objects such as 1029h have different meanings in different profiles.
    private void CheckNode(ushort profile)
    {
        if (profile == 401) _cia401.CheckNode();
        if (profile == 404) _cia404.CheckNode();
        if (profile == 406) _cia406.CheckNode();
        if (profile == 410) _cia410.CheckNode();
        if (profile == 450) _cia450.CheckNode();
    }

    // Table 4 of CiA 406-F and of 410-F describes the logical devices directly in 1000h.
    private bool CheckFdDevices(RawSection root, ushort? profileOverride)
    {
        if (profileOverride is not (null or 406 or 410) || _context.Document.Get("1000sub0") is not { } count)
            return false;
        var configured = ConfiguredValues(_context, root);
        var leading = profileOverride;
        if (leading is null)
        {
            if (_context.Document.Get("1000sub1") is not { } member)
                return false;
            var (section, key) = _context.EffectiveMember(configured, 1, member);
            leading = (ushort?)(Number(section.GetValue(key)) & 0xFFF);
            if (leading is not (406 or 410))
                return false;
        }

        var first = leading.Value;
        var name = FdName(first);
        var checks = new ProfileObjectChecks(_context, name);
        checks.Value(count, new(5, "ro|const", Srdo: false));
        var countKey = _context.ValueKey(count);
        // A DCF override controls the device list, but the declared factory count must also be valid.
        if (countKey == "ParameterValue" && count.Get("DefaultValue") is not null)
            CheckFdDeviceCount(count, "DefaultValue", name);
        var devices = CheckFdDeviceCount(count, countKey, name);
        var sameProfile = true;
        for (var sub = 1; sub <= 8; sub++)
        {
            _context.Token.ThrowIfCancellationRequested();
            var member = _context.Document.Get("1000sub" + Hex(sub));
            if (member is null)
            {
                if (sub == 1 || sub <= devices)
                    _context.Add("PRF001.fd-description-missing", root, null, "Missing 1000h device description at sub-index " + Hex(sub) + ".");
                continue;
            }
            if (sub > devices)
                _context.Add("PRF003.fd-description-excess", member, null, "Device description exceeds the number of logical devices.");
            checks.Value(member, new(7, "ro|const", Srdo: false));
            var (owner, valueKey) = _context.EffectiveMember(configured, (byte)sub, member);
            var value = Number(owner.GetValue(valueKey));
            var profile = profileOverride ?? (ushort?)(value & 0xFFF);
            if (value is not { } type || profile is not (406 or 410))
            {
                sameProfile = false;
                _context.Add("PRF004.fd-encoder-unresolved", owner, valueKey, "Unable to check this CANopen FD logical device as an encoder or inclinometer.");
                continue;
            }

            var offset = (sub - 1) * 0x800;
            var selected = profile.Value;
            if (selected != first)
                sameProfile = false;
            if (selected == 406)
            {
                if ((type & 0xFFFF) != 406)
                    _context.Add("PRF003.fd-encoder-declaration", owner, valueKey, "CiA 406-F requires profile 406 with specific function zero.");
                _cia406.Check(type >> 16, offset, member, fdDeclaration: (owner, valueKey));
            }
            else
            {
                if ((type & 0xFFFF) != 410)
                    _context.Add("PRF003.fd-inclinometer-declaration", owner, valueKey, "CiA 410-F requires profile 410 with specific function zero.");
                _cia410.Check(type >> 16, offset, member, fdDeclaration: (owner, valueKey));
            }
        }
        if (sameProfile) CheckNode(first);
        return true;
    }

    private static string FdName(ushort profile) => profile == 410 ? "CiA 410-F" : "CiA 406-F";

    private uint? CheckFdDeviceCount(RawSection count, string key, string name)
    {
        var devices = Number(count.GetValue(key));
        if (devices is null or < 1 or > 8)
            _context.Add("PRF003.fd-device-count", count, key, name + " requires 1 to 8 logical devices.");
        return devices;
    }

    // A CANopen FD device list is readable even when its first profile has no FD rule set.
    private bool ReportFdCoverage(RawSection? root)
    {
        if (root is null || _context.Document.Get("1000sub0") is null || _context.Document.Get("1000sub1") is not { } first)
            return false;
        var (section, key) = _context.EffectiveMember(ConfiguredValues(_context, root), 1, first);
        if ((Number(section.GetValue(key)) & 0xFFF) is not { } profile || profile == 0)
            return false;
        _context.Add("PRF004.profile-unsupported", section, key, string.Format(CultureInfo.InvariantCulture,
            "Profile {0} has no implemented CANopen FD rule set; the logical devices in 1000h were not checked.", profile));
        return true;
    }

    // CiA 402-2 §7.1 also permits the legacy 0FFFh marker for drives.
    private static bool IsMultiple(uint type) => type >> 16 == 0xFFFF || type == 0x0FFF0192;

    private void Select(uint type, ushort? profileOverride, int offset, RawSection? source)
    {
        var declared = (ushort)(type & 0xFFFF);
        if (profileOverride.HasValue && profileOverride != declared)
            _context.Add("PRF003.profile-override-mismatch", source, _context.ValueKey(source), "The explicit profile override differs from the declared profile number.");
        CheckDevice(profileOverride ?? declared, type >> 16, offset, source);
    }

    private void CheckDevice(ushort profile, uint? functions, int offset, RawSection? source)
    {
        switch (profile)
        {
            case 401: _cia401.Check(functions, offset, source); break;
            case 402: _cia402.Check(functions, offset, source); break;
            case 404: _cia404.Check(functions, offset, source); break;
            case 406: _cia406.Check(functions, offset, source); break;
            case 408: _cia408.Check(functions, offset, source); break;
            case 410: _cia410.Check(functions, offset, source); break;
            case 450: _cia450.Check(functions, offset, source); break;
            default:
                _context.Add("PRF004.profile-unsupported", source, _context.ValueKey(source), string.Format(CultureInfo.InvariantCulture,
                    "Profile {0} has no implemented static rule set; it was not checked.", profile));
                break;
        }
    }
}
