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

        Require(0x6040);
        Require(0x6041);
        Require(0x6042);
        // Table 2 ties the additional control/status pair to wide support.
        if (resolution != 1)
        {
            Require(0x6044);
            Require(0x6045);
        }
        if (resolution != 1 && (flags & 1) != 0)
            Require(0x6480);
        if ((flags & 0x1000) != 0)
        {
            Require(0x6780);
            Require(0x6781);
        }

        // 6043h is optional. Vendor modes have no predefined PDO layout.
        if (!objects.ContainsKey(Address(0x6043)))
            return;
        Require(0x6043);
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
                Require(wide ? 0x6308 : 0x6300);
                if (mode == 2) Require(wide ? 0x6309 : 0x6301);
                break;
            case 3 or 4:
                Require(wide ? 0x6388 : 0x6380);
                if (wide || mode == 4) Require(wide ? 0x6389 : 0x6381);
                break;
            case 5 when !wide:
                Require(0x640D);
                Require(0x640E);
                break;
            case 7 or 8 or 9:
                Require(0x6500 + ((int)mode - 7) * 0x80);
                break;
            case >= 13:
                Require(wide ? 0x6708 : 0x6700);
                Require(wide ? 0x6709 : 0x6701);
                break;
        }

        if (factory)
        {
            CheckMaps(0x1600, false);
            if (!modular)
                CheckMaps(0x1A00, true);
        }

        void Require(int index)
        {
            var address = Address(index);
            if (!objects.ContainsKey(address))
                report(address, null, "Missing CiA 408-B application object.");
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
