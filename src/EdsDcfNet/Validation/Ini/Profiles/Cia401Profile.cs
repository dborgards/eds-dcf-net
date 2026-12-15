namespace EdsDcfNet.Validation;

/// <summary>Original executable constraints derived from CiA 312-2 v1.0.0, Tables 2/5/8/11.
/// This catalogue is deliberately separate from the evaluator and from device implementations.</summary>
internal static class Cia401Profile
{
    internal static readonly IReadOnlyList<ProfileObject> Objects = CreateObjects();

    // Function is the I/O bit in the device type's additional information.
    internal static readonly IReadOnlyList<(int Index, int Function, int FirstChannel, byte Width)> Mappings =
        new (int, int, int, byte)[]
        {
            (0x1600, 1, 1, 8), (0x1A00, 0, 1, 8),
            (0x1601, 3, 1, 16), (0x1A01, 2, 1, 16),
            (0x1602, 3, 5, 16), (0x1A02, 2, 5, 16),
            (0x1603, 3, 9, 16), (0x1A03, 2, 9, 16),
        };

    private static List<ProfileObject> CreateObjects()
    {
        var objects = new List<ProfileObject>();
        AddDigital(objects, 0x6000, 0, "ro", null);
        AddDigital(objects, 0x6200, 1, "rw", "0");
        objects.Add(new(0x6005, 0, false, 1, "rw", "1", Mapping: 0));

        AddBits(objects, 0x6020, 0, "ro", null);
        AddBits(objects, 0x6030, 0, "rw", "0");
        AddBits(objects, 0x6038, 0, "rw", "0");
        AddBits(objects, 0x6050, 0, "rw", "1");
        AddBits(objects, 0x6060, 0, "rw", "0");
        AddBits(objects, 0x6070, 0, "rw", "0");
        AddBits(objects, 0x6220, 1, "rw", "0");
        AddBits(objects, 0x6240, 1, "rw", "0");
        AddBits(objects, 0x6250, 1, "rw", "1");
        AddBits(objects, 0x6260, 1, "rw", "0");
        AddBits(objects, 0x6270, 1, "rw", "1");

        for (var n = 0; n < 5; n++)
        {
            ushort? type = n == 4 ? null : new ushort[] { 2, 3, 4, 8 }[n];
            objects.Add(new((ushort)(0x6400 + n), 2, true, type, "ro", null, RequiredMappingThrough: n == 1 ? 12 : 0));
            objects.Add(new((ushort)(0x6410 + n), 3, true, type, "rw", n == 4 ? null : "0", RequiredMappingThrough: n == 1 ? 12 : 0));
        }

        objects.Add(new(0x6421, 2, true, 5, "rw", "7", CountPeer: 0x6401));
        objects.Add(new(0x6422, 2, true, 7, "ro", null));
        objects.Add(new(0x6423, 2, false, 1, "rw", "0"));
        AddRange(objects, 0x6424, 0x6425, 2, 4, "0", 0x6401);
        AddRange(objects, 0x6426, 0x6428, 2, 7, "0", 0x6401);
        AddRange(objects, 0x6429, 0x642E, 2, 8, "0", 0x6401);
        objects.Add(new(0x642F, 2, true, 8, "rw", "1", CountPeer: 0x6401));
        // Table 8 gives UNSIGNED32 here despite signed limits; no limit constraint is inferred.
        objects.Add(new(0x6430, 2, true, 7, "rw", null, CountPeer: 0x6401));
        objects.Add(new(0x6431, 2, true, 4, "rw", "0", CountPeer: 0x6401));
        objects.Add(new(0x6432, 2, true, 4, "rw", "1", CountPeer: 0x6401));
        objects.Add(new(0x6441, 3, true, 8, "rw", "0", CountPeer: 0x6411));
        objects.Add(new(0x6442, 3, true, 8, "rw", "1", CountPeer: 0x6411));
        objects.Add(new(0x6443, 3, true, 5, "rw", "1", CountPeer: 0x6411));
        objects.Add(new(0x6444, 3, true, 4, "rw", "0", CountPeer: 0x6411));
        objects.Add(new(0x6445, 3, true, 8, "rw", "0", CountPeer: 0x6411));
        objects.Add(new(0x6446, 3, true, 4, "rw", "0", CountPeer: 0x6411));
        objects.Add(new(0x6447, 3, true, 4, "rw", "1", CountPeer: 0x6411));
        objects.Add(new(0x6450, 3, true, 7, "rw", null));
        objects.Add(new(0x67FF, -1, false, 7, "ro", null, Mapping: 0));
        return objects;
    }

    private static void AddDigital(List<ProfileObject> objects, int start, int group, string access, string? defaultValue)
    {
        for (var width = 0; width < 3; width++)
        {
            var index = start + (width == 0 ? 0 : width == 1 ? 0x100 : 0x120);
            var type = (ushort)(5 + width);
            var all = width == 0 ? "255" : width == 1 ? "65535" : "4294967295";
            objects.Add(new((ushort)index, group, true, type, access, defaultValue, RequiredMappingThrough: width == 0 ? 1 : 0));
            objects.Add(new((ushort)(index + 2), group, true, type, "rw", "0",
                Mapping: group == 0 && width == 2 ? 0 : null, CountPeer: (ushort)index));
            if (group == 0)
                objects.Add(new((ushort)(index + 3), group, true, type, "rw", "0", CountPeer: (ushort)index));
            objects.Add(new((ushort)(index + 6), group, true, type, "rw", all, CountPeer: (ushort)index));
            objects.Add(new((ushort)(index + 7), group, true, type, "rw", "0", CountPeer: (ushort)index));
            objects.Add(new((ushort)(index + 8), group, true, type, "rw", group == 0 ? "0" : all, CountPeer: (ushort)index));
        }
    }

    private static void AddBits(List<ProfileObject> objects, int start, int group, string access, string? defaultValue)
    {
        for (var n = 0; n < 8; n++)
            objects.Add(new((ushort)(start + n), group, true, 1, access, defaultValue, MaximumCount: 128));
    }

    private static void AddRange(List<ProfileObject> objects, int first, int last, int group, ushort type, string value, ushort peer)
    {
        for (var index = first; index <= last; index++)
            objects.Add(new((ushort)index, group, true, type, "rw", value, CountPeer: peer));
    }
}

internal sealed record ProfileObject(
    ushort Index, int Function, bool IsArray, ushort? DataType, string Access, string? Default,
    int RequiredMappingThrough = 0, int? Mapping = null, int MaximumCount = 254, ushort? CountPeer = null);
