namespace EdsDcfNet.Validation;

internal sealed partial class FdProfilePdo
{
    // CiA 408-F Table 2, 408-B §6.3 and the conditional process records.
    internal void Hydraulic(uint flags, Func<int, uint?> read, bool factory, bool modular)
    {
        var resolution = (flags >> 13) & 3;
        if ((flags & 0x8000) != 0 || resolution == 0)
        {
            report(0x1000, slot, "Reserved CiA 408-F resolution or device type bit.");
            return;
        }

        Scalar(0x6040, 6);
        Scalar(0x6041, 6);
        Scalar(0x6042, 2);
        // Table 2 ties the additional control/status pair to wide support.
        if (resolution != 1)
        {
            Scalar(0x6044, 7);
            Scalar(0x6045, 7);
        }
        if (resolution != 1 && (flags & 1) != 0)
            Process(0x6480, true);
        if ((flags & 0x1000) != 0)
        {
            Process(0x6780, true);
            Process(0x6781, true);
        }

        // 6043h is optional. Vendor modes have no predefined PDO layout.
        if (!objects.ContainsKey(Address(0x6043)))
            return;
        Scalar(0x6043, 2);
        if (read(0x6043) is not { } mode || mode is 0 or > 127)
            return;
        if (mode > 15 || !Cia408ProfileChecker.SupportsMode(flags, resolution, (int)mode))
        {
            report(Address(0x6043), null, "Reserved or unsupported CiA 408-B control mode for the declared functions.");
            return;
        }

        var wide = resolution == 2 || mode is >= 6 and <= 12;
        switch (mode)
        {
            case 1 or 2:
                Process(wide ? 0x6308 : 0x6300, wide);
                if (mode == 2) Process(wide ? 0x6309 : 0x6301, wide);
                break;
            case 3 or 4:
                Process(wide ? 0x6388 : 0x6380, wide);
                if (wide || mode == 4) Process(wide ? 0x6389 : 0x6381, wide);
                break;
            case 5 when !wide:
                Scalar(0x640D, 7);
                Process(0x640E, false);
                break;
            case 7 or 8 or 9:
                Process(0x6500 + ((int)mode - 7) * 0x80, true);
                break;
            case >= 13:
                Process(wide ? 0x6708 : 0x6700, wide);
                Process(wide ? 0x6709 : 0x6701, wide);
                break;
        }

        if (factory)
        {
            CheckMaps(0x1600, false);
            if (!modular)
                CheckMaps(0x1A00, true);
        }

        void Scalar(int index, ushort type)
        {
            var address = Address(index);
            if (!objects.TryGetValue(address, out var item) || item.ObjectType != 7 || item.DataType.GetValueOrDefault() != type)
                report(address, null, "Missing or incorrectly typed CiA 408-B application variable.");
        }

        void Process(int index, bool wideValue)
        {
            var address = Address(index);
            // CiA 1301 Table 53 allocates complex types in 40h steps.
            var type = Address(wideValue ? 0x85 : 0x84);
            if (!objects.TryGetValue(address, out var item) || item.ObjectType != 9 || item.DataType.GetValueOrDefault() != type)
                report(address, null, "Missing or incorrectly typed CiA 408-B process record.");
            else if (!item.SubObjects.TryGetValue(1, out var value) || value.DataType != (wideValue ? 4 : 3))
                report(address, 1, "Expected the CiA 408-B signed process value.");
        }

        // Tables 5 and 24. PDO numbers are vendor assigned. Recognize mapping 1
        // or a complete predefined family set before checking order and widths.
        void CheckMaps(int first, bool transmit)
        {
            var expected = Cia408PdoMappings.Layout((int)mode, wide, 0, transmit);
            for (var index = first; index < first + 64; index++)
            {
                if (!objects.TryGetValue(Address(index), out var map) || Number(map, 0) is not { } count ||
                    count != 1 && count != expected.Length)
                    continue;
                const uint family = 0xFFFE0000;
                var seen = 0;
                for (byte key = 1; key <= count; key++)
                    for (var i = 0; i < count; i++)
                        if ((Number(map, key).GetValueOrDefault() & family) == (Adjust(expected[i]) & family))
                            seen |= 1 << i;
                if (seen == (1 << (int)count) - 1)
                    Factory(index, "CiA 408-F", count == 1 ? [expected[0]] : expected);
            }
        }
    }
}
