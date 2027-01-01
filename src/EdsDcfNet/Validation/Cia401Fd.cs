namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;

/// <summary>Generic I/O requirements from CiA 401-B 1.0 and 401-F 1.0 §§8.1–8.2 and Annex A.</summary>
internal static class Cia401Fd
{
    internal static void Check(uint flags, byte slot, Dictionary<ushort, CanOpenObject> objects, bool factory,
        Func<CanOpenSubObject, uint?> read, Action<ushort, byte?, string> report)
    {
        if ((flags & 15) == 0 || (flags & 0x70) != 0 || flags >> 8 is >= 8 and <= 128)
            report(0x1000, slot, "Invalid CiA 401-F I/O selection or reserved function bits.");

        var offset = (slot - 1) * 0x800;
        Io(1, 0x1800, 0x6000);
        Io(2, 0x1400, 0x6200);
        Io(4, 0x1801, 0x6401);
        Io(8, 0x1401, 0x6411);

        if ((flags & 4) != 0)
        {
            var enable = (ushort)(0x64A3 + offset);
            if (!objects.TryGetValue(enable, out var item) || item.ObjectType != 7 || item.DataType.GetValueOrDefault() != 5)
                report(enable, null, "CiA 401-B §6.6.24 requires an UNSIGNED8 analog input global interrupt enable.");
        }

        void Io(uint mask, ushort communication, int target)
        {
            if ((flags & mask) == 0)
                return;
            var address = (ushort)(target + offset);
            var input = mask is 1 or 4;
            var type = mask <= 2 ? CanOpenDataType.Unsigned8 : CanOpenDataType.Integer16;
            uint? available = null;
            if (!objects.TryGetValue(address, out var channels))
                report(address, null, "Missing required CiA 401-B I/O array.");
            else
            {
                if (channels.ObjectType != CanOpenObjectType.Array || channels.DataType.GetValueOrDefault() != type)
                    report(address, null, "Unexpected CiA 401-B I/O array type.");
                var entries = channels.SubObjects;
                if (entries.TryGetValue(0, out var count))
                {
                    if (count.DataType != CanOpenDataType.Unsigned8 ||
                        count.FdAccess is not { Usdo: UsdoAccess.ReadOnly, Pdo: ProcessDataAccess.None })
                        report(address, 0, "CiA 401-F requires a read-only UNSIGNED8 count without PDO access.");
                    available = read(count);
                }
                if (available is not (>= 1 and <= 254))
                    report(address, 0, "CiA 401-B requires 1 to 254 digital groups or analog channels.");
                else
                {
                    var usdo = input ? UsdoAccess.ReadOnly : UsdoAccess.ReadWrite;
                    var pdo = input ? ProcessDataAccess.Transmit : ProcessDataAccess.Receive;
                    for (byte key = 1; key <= available; key++)
                    {
                        if (!entries.TryGetValue(key, out var entry) || entry.DataType != type ||
                            entry.FdAccess?.Usdo != usdo || entry.FdAccess.Pdo != pdo)
                            report(address, key, "Missing CiA 401-F I/O element or incorrect type or USDO/PDO access.");
                    }
                    foreach (var key in entries.Keys)
                        if (key > available && key != 255)
                            report(address, key, "CiA 401-B I/O element exceeds the declared highest sub-index.");
                }
            }

            // Manufacturer mapping changes the PDO contract, not the I/O objects.
            if ((flags & 0x80) != 0)
                return;
            communication += (ushort)((slot - 1) * 0x40);
            if (!objects.ContainsKey(communication))
                report(communication, null, "Missing CiA 401-F default PDO communication object.");
            var mapping = (ushort)(communication + 0x200);
            if (!objects.TryGetValue(mapping, out var map))
            {
                report(mapping, null, "Missing CiA 401-F default PDO mapping object.");
                return;
            }
            if (!factory)
                return;
            var width = mask <= 2 ? 8u : 16u;
            var active = map.SubObjects.TryGetValue(0, out var length)
                ? CanOpenFdPdoLayout.Number(length.DefaultValue) : null;
            if (active is null or 0 || active > 512 / width)
            {
                report(mapping, 0, "Invalid CiA 401-F default mapping count.");
                return;
            }
            for (byte key = 1; key <= active; key++)
            {
                var expected = ((uint)address << 16) | ((uint)key << 8) | width;
                if (!map.SubObjects.TryGetValue(key, out var entry) || CanOpenFdPdoLayout.Number(entry.DefaultValue) != expected)
                    report(mapping, key, FormattableString.Invariant($"Expected CiA 401-F default mapping 0x{expected:X8}."));
                else if (key > available)
                    report(mapping, key, "CiA 401-F default mapping exceeds the declared I/O count.");
            }
        }
    }
}
