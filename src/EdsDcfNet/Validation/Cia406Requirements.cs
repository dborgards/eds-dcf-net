namespace EdsDcfNet.Validation;

/// <summary>Device type and presence rules shared by the INI checker and FD logical devices.</summary>
internal static class Cia406Requirements
{
    internal static bool ValidDeviceType(uint flags, bool fd)
    {
        var encoder = flags & 255;
        var srdo = (flags >> 11) & 7;
        return encoder is >= 1 and <= 11 && ((flags >> 8) & 7) is 0 or 7
            && (fd ? srdo == 0 : srdo is 0 or 6 or 7) && (flags & 0xC000) == 0;
    }

    internal static HashSet<int> RequiredObjects(uint? type, uint? capabilities, bool fd,
        Func<int, bool> Has, Func<int, uint?> Read)
    {
        var required = new HashSet<int> { 0x6000, 0x6004, 0x6500, 0x6501, 0x6502 };
        // CiA 406-B §1 and Table A.1 include multi-sensor interfaces (type 0Ah)
        // among linear encoders. They need both measuring steps and positions.
        var linear = type is >= 6 and <= 10;
        var rotary = type is >= 1 and <= 5 or 11;
        if (linear) required.Add(0x6005);
        if (type == 10) required.Add(0x6020);
        if (type == 11) required.Add(0x6008);
        if (rotary && Read(0x6502) == 0) required.Add(0x6510);

        // 650Eh is optional for C1 and C2. Never infer a class from optional objects.
        if (capabilities is not { } caps || (caps & 7) is not (2 or 3))
            return required;
        required.UnionWith([0x6002, 0x6003, 0x6504, 0x6506, 0x6507, 0x6508, 0x6509, 0x650A, 0x650B]);
        // CiA 406 v4.1 Tables A.1 and A.3. The FD access table reserves 6200h.
        if (!fd && (linear || rotary)) required.Add(0x6200);
        if (rotary) required.Add(0x6001);
        if (type == 10) required.UnionWith([0x6010, 0x6030, 0x6040, 0x6050]);
        if (Read(0x6504) > 0) required.Add(0x6503);
        if (Read(0x6506) > 0) required.Add(0x6505);
        if ((caps & 7) == 3)
        {
            required.UnionWith([0x600C, 0x6503, 0x6505, 0x650D]);
            if (linear) required.Add(0x6030);
            if (rotary) required.Add(0x6510);
            if (type == 10) required.Add(0x650C);
            if (type == 11) required.Add(0x650F);
            var highResolution = (caps & 8) != 0;
            if (highResolution)
                required.UnionWith([0x6008, 0x6009, 0x600A, 0x600B, 0x6410, 0x6411, 0x6412]);
            if (!fd && (caps & 32) != 0)
            {
                required.UnionWith([0x61FE, 0x61FF]);
                if (Has(0x6120) || Has(0x6121) || Has(0x6100) && !highResolution)
                    required.UnionWith([0x6100, 0x6120, 0x6121]);
                if (Has(0x6122) || Has(0x6123) || Has(0x6100) && highResolution)
                    required.UnionWith([0x6100, 0x6122, 0x6123]);
                if (Has(0x6101) || Has(0x6124) || Has(0x6125)) required.UnionWith([0x6101, 0x6124, 0x6125]);
                if (type == 10) required.UnionWith([0x6102, 0x6126, 0x6127, 0x6128, 0x6129, 0x612A, 0x612B, 0x612C, 0x612D]);
            }
        }
        for (var index = 0x6030; index <= 0x6050; index += 0x10)
            if (Has(index) || required.Contains(index))
                required.Add(index + 1);
        return required;
    }
}
