namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;

/// <summary>Profile PDOs use 64 pairs per logical device and an independent application stride.</summary>
internal sealed partial class FdProfilePdo(
    Dictionary<ushort, CanOpenObject> objects, byte slot, Action<ushort, byte?, string> report)
{
    private ushort Address(int index) => (ushort)(index + (slot - 1) * (index < 0x2000 ? 0x40 : 0x800));

    private bool Present(int map) => objects.ContainsKey(Address(map)) || objects.ContainsKey(Address(map - 0x200));

    // The profile constrains factory entries. Generic PDO validation checks target
    // existence, direction, width and any configured remapping independently.
    private void Factory(int map, string profile, uint[] expected, uint[]? alternatives = null, Action<ushort, byte, string>? reportOverride = null)
    {
        var comm = Address(map - 0x200);
        var index = Address(map);
        if (!objects.ContainsKey(comm))
            report(comm, null, $"Missing {profile} PDO communication record.");
        if (!objects.TryGetValue(index, out var item))
        {
            report(index, null, $"Missing {profile} PDO mapping record.");
            return;
        }
        if (reportOverride != null && item.SubObjects.TryGetValue(0, out var count) &&
            !string.IsNullOrWhiteSpace(count.ParameterValue) && CanOpenFdPdoLayout.Number(count.ParameterValue).GetValueOrDefault() != expected.Length)
            reportOverride(index, 0, "Configured CiA 402-6 fixed count differs from the required size.");
        if (Number(item, 0).GetValueOrDefault() != expected.Length)
        {
            report(index, 0, FormattableString.Invariant($"Expected {expected.Length} active {profile} factory entries."));
            return;
        }
        for (byte key = 1; key <= expected.Length; key++)
        {
            var actual = Number(item, key);
            if (reportOverride != null && item.SubObjects.TryGetValue(key, out var sub) &&
                !string.IsNullOrWhiteSpace(sub.ParameterValue) && CanOpenFdPdoLayout.Number(sub.ParameterValue) != actual)
                reportOverride(index, key, "Configured CiA 402-6 fixed entry differs from its factory value.");
            var target = Adjust(expected[key - 1]);
            if (actual == target)
                continue;
            if (alternatives != null && alternatives[key - 1] != 0 && actual == Adjust(alternatives[key - 1]))
                continue;
            report(index, key, FormattableString.Invariant($"Invalid {profile} factory entry. Expected 0x{target:X8}."));
        }
    }

    private uint Adjust(uint entry) => entry < 0x60000000 ? entry : entry + ((uint)(slot - 1) << 27);

    private static uint? Number(CanOpenObject item, byte key) => item.SubObjects.TryGetValue(key, out var sub)
        ? CanOpenFdPdoLayout.Number(sub.DefaultValue) : null;

    // CiA 402-6 1.0, Table 1 and §§8.5.2–8.5.4.
    internal void Drive(uint flags, Func<int, uint?> read, bool factory, bool checkExtraModes,
        byte lastAxis, Func<byte, bool> otherDevice,
        Action<ushort, byte, string>? reportOverride)
    {
        var kind = flags & 255;
        if (kind is not (0x61 or 0x62 or 0x64 or 0x66))
        {
            report(0x1000, slot, "Invalid CiA 402-6 drive type or mapping selection.");
            return;
        }

        var axisCount = 0;
        if (kind == 0x66 || checkExtraModes)
        {
            // Application modes exist independently of the active PDO entries.
            // Stop before a separate logical device owns the next application range.
            for (; axisCount <= 8 - slot; axisCount++)
            {
                if (slot + axisCount > lastAxis && otherDevice((byte)(slot + axisCount)))
                    break;
                Mode(axisCount);
            }
            if (!factory)
                return;
            foreach (var first in new[] { 0x1600, 0x1A00 })
            {
                var control = first == 0x1600 ? 0x60400010u : 0x60410010u;
                Axes(first, control);
                if (Present(first + 1))
                    Axes(first + 1, control, first == 0x1600 ? 0x607A0020u : 0x60640020u);
                if (Present(first + 2))
                    Axes(first + 2, control, first == 0x1600 ? 0x60FF0020u : 0x606C0020u);
            }
            return;
        }

        Mode(0);
        if (!factory)
            return;
        if (kind == 0x61)
        {
            Factory(0x1600, "CiA 402-6", [0x61020020, 0x60400010, 0x60420010], reportOverride: reportOverride);
            Factory(0x1A00, "CiA 402-6", [0x61030020, 0x60410010, 0x60440010, 0x60430010], reportOverride: reportOverride);
            return;
        }

        Factory(0x1600, "CiA 402-6",
            [0x61020020, 0x60400010, 0x60600008, 0x607A0020, 0x60FF0020, 0x60710010, 0x60FE0120, 0x60720010],
            [0, 0, 0x00050008, 0x00070020, 0x00070020, 0x00060010, 0x00070020, 0x00060010], reportOverride: reportOverride);
        Factory(0x1A00, "CiA 402-6",
            [0x61030020, 0x60410010, 0x60610008, 0x60640020, 0x606C0020, 0x60770010, 0x60FD0020],
            [0, 0, 0x61040008, 0x61060020, 0x61060020, 0x61050010, 0x61060020], reportOverride: reportOverride);

        void RequireModes(int axis)
        {
            // CiA 402-2 Table 60. Each axis has its own supported-mode mask.
            var mask = Address(0x6502 + axis * 0x800);
            if (!objects.TryGetValue(mask, out var item) || item.ObjectType != 7 || item.DataType != 7)
                report(mask, null, "CiA 402-2 requires a supported drive modes variable of type UNSIGNED32.");
        }

        void Mode(int axis)
        {
            var index = 0x6060 + axis * 0x800;
            if (slot + axis <= lastAxis || objects.ContainsKey(Address(index)))
                RequireModes(axis);
            // CiA 402-2 §9.4.12. Zero selects no mode. Negative modes are vendor defined.
            if (read(index) is not { } mode || mode is 0 or > 127)
                return;
            if (mode is 5 or > 16)
            {
                report(Address(index), null, "Reserved CiA 402-2 operating mode.");
                return;
            }
            // Table 59 assigns bit 4 to homing with additional feedback (mode 14).
            var bit = mode switch { 14 => 4, 15 => 13, 16 => 14, _ => (int)mode - 1 };
            if (read(0x6502 + axis * 0x800) is { } mask && (mask & (1u << bit)) == 0)
                report(Address(index), null, "CiA 402 operating mode is not supported by 6502h.");
        }

        void Axes(int map, params uint[] pattern)
        {
            var address = Address(map);
            if (!objects.TryGetValue(address, out var item))
            {
                report(address, null, "Missing CiA 402-6 multi-axis mapping.");
                return;
            }
            var count = Number(item, 0).GetValueOrDefault();
            if (count == 0 || count % pattern.Length != 0 || count > axisCount * pattern.Length)
            {
                report(address, 0, "Expected complete CiA 402-6 axis groups within this logical device’s application ranges.");
                return;
            }
            for (var axis = 0; axis < count / pattern.Length; axis++)
                RequireModes(axis);
            var entries = new uint[count];
            for (var i = 0; i < entries.Length; i++)
            {
                var axis = i / pattern.Length;
                entries[i] = pattern[i % pattern.Length] + ((uint)axis << 27);
            }
            Factory(map, "CiA 402-6", entries);
        }
    }
}
