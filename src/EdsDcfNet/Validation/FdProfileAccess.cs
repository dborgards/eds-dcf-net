namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using static CanOpenDataType;
using static CanOpenObjectType;
using static EdsDcfNet.Models.ProcessDataAccess;
using static EdsDcfNet.Models.UsdoAccess;

/// <summary>Application declarations within one confirmed profile edition and logical device.</summary>
internal static class FdProfileAccess
{
    private sealed record Rights(UsdoAccess? Service, ProcessDataAccess Process, string Text);
    private static readonly Rights Read = new(ReadOnly, ProcessDataAccess.None, "ro/no");
    private static readonly Rights Write = new(ReadWrite, ProcessDataAccess.None, "rw/no");
    private static readonly Rights Command = new(WriteOnly, ProcessDataAccess.None, "wo/no");
    private static readonly Rights Status = new(ReadOnly, Transmit, "ro/t");
    private static readonly Rights Settings = new(ReadWrite, Transmit, "rw/t");
    private static readonly Rights Control = new(ReadWrite, Both, "rw/tr");
    private static readonly Rights Feedback = new(ReadOnly, Both, "ro/tr");
    private static readonly Rights Output = new(ReadWrite, Receive, "rw/r");
    private static readonly Rights Selectable = new(null, Both, "rw/tr or ro/tr");
    private static readonly Rights Metadata = new(null, ProcessDataAccess.None, "rw/no or ro/no");

    private sealed record Rule(byte Kind, ushort Type, Rights? Access, bool? Variable = null);
    private static readonly Dictionary<int, Rule> Io = IoRules();
    private static readonly Dictionary<int, Rule> Fluid = FluidRules();

    // 401-B §6 defines the shapes. 401-F Annex A supplies access for the data elements.
    private static Dictionary<int, Rule> IoRules()
    {
        var rules = new Dictionary<int, Rule>();
        Add(CanOpenObjectType.Array, Integer16, Output, 0x6411);
        Add(CanOpenObjectType.Array, Integer16, Status, 0x6401);
        Add(CanOpenObjectType.Array, Integer32, Control, 0x6424, 0x6425, 0x6432, 0x6444, 0x6446, 0x6447);
        Add(CanOpenObjectType.Array, Integer32, Output, 0x6412);
        Add(CanOpenObjectType.Array, Integer32, Status, 0x6402);
        Add(CanOpenObjectType.Array, Integer8, Output, 0x6410);
        Add(CanOpenObjectType.Array, Integer8, Status, 0x6400);
        Add(CanOpenObjectType.Array, Real32, Control,
            0x6429, 0x642A, 0x642B, 0x642C, 0x642D, 0x642E, 0x642F, 0x6441, 0x6442, 0x6445);
        Add(CanOpenObjectType.Array, Real32, Output, 0x6413);
        Add(CanOpenObjectType.Array, Real32, Status, 0x6403);
        Add(CanOpenObjectType.Array, Real32, null, 0x6461, 0x6463);
        Add(CanOpenObjectType.Array, Unsigned16, Command, 0x620F);
        Add(CanOpenObjectType.Array, Unsigned16, Control,
            0x6102, 0x6103, 0x6107, 0x6108, 0x6302, 0x6306, 0x6307, 0x6308);
        Add(CanOpenObjectType.Array, Unsigned16, Output, 0x6300);
        Add(CanOpenObjectType.Array, Unsigned16, Status, 0x6100);
        Add(CanOpenObjectType.Array, Unsigned32, Command, 0x630F);
        Add(CanOpenObjectType.Array, Unsigned32, Control,
            0x6122, 0x6123, 0x6127, 0x6128, 0x6326, 0x6327, 0x6328, 0x6422, 0x6426, 0x6427, 0x6428,
            // 401-B Tables 175–176 specify UNSIGNED32 for 6431h, unlike the classic catalogue.
            0x6430, 0x6431, 0x6450);
        Add(CanOpenObjectType.Array, Unsigned32, Output, 0x6320);
        Add(CanOpenObjectType.Array, Unsigned32, Status, 0x6120);
        Add(CanOpenObjectType.Array, Unsigned32, null, 0x6460, 0x6462);
        Add(CanOpenObjectType.Array, Unsigned32, Write, 0x6322);
        Add(CanOpenObjectType.Array, Unsigned64, Command, 0x632F);
        Add(CanOpenObjectType.Array, Unsigned8, Control,
            0x6002, 0x6003, 0x6007, 0x6008, 0x6206, 0x6207, 0x6208, 0x6421, 0x6443, 0x6500);
        Add(CanOpenObjectType.Array, Unsigned8, Feedback, 0x6501);
        Add(CanOpenObjectType.Array, Unsigned8, Output, 0x6200);
        Add(CanOpenObjectType.Array, Unsigned8, Status, 0x6000);
        Add(CanOpenObjectType.Array, Unsigned8, Write, 0x6202);
        Add(Var, Unsigned8, null, 0x6010, 0x64A3);

        // 401-B Tables 19–32 and 79–92 define eight arrays per single-line
        // function. The upper half of each 10h block is outside the group.
        foreach (var first in new[] { 0x6080, 0x6090, 0x60A0, 0x60B0, 0x60C0, 0x6280, 0x6290, 0x62A0, 0x62B0, 0x62C0 })
            Add(CanOpenObjectType.Array, Unsigned8, null, Enumerable.Range(first, 8).ToArray());

        // Manufacturer-specific analog types have defined access but no fixed width.
        Add(CanOpenObjectType.Array, 0, Status, 0x6404);
        Add(CanOpenObjectType.Array, 0, Output, 0x6414);
        return rules;

        void Add(byte kind, ushort type, Rights? rights, params int[] indices)
        {
            foreach (var index in indices)
                rules.Add(index, new(kind, type, rights, true));
        }
    }

    // 408-B §6 and 408-F Table A.2 grouped by object code, value type and rights.
    // The B object code selects :00 (VAR) or :01 (RECORD) when the sub-index columns disagree.
    private static Dictionary<int, Rule> FluidRules()
    {
        var rules = new Dictionary<int, Rule>();
        Add(Record, Integer16, Control,
            0x6120, 0x6121, 0x6122, 0x6123, 0x6124, 0x6125, 0x6128, 0x6129, 0x612B, 0x6228, 0x6229,
            0x622B, 0x6251, 0x6253, 0x6254, 0x6256, 0x6300, 0x6311, 0x6312, 0x6314, 0x6320, 0x6321,
            0x6323, 0x6324, 0x6343, 0x6344, 0x6345, 0x6353, 0x6354, 0x6355, 0x6373, 0x6374, 0x6375,
            0x6380, 0x6391, 0x6394, 0x63A0, 0x63A1, 0x63A3, 0x63D3, 0x63D4, 0x63D5, 0x63F3, 0x63F4,
            0x63F5, 0x6473, 0x6474, 0x6475, 0x6700, 0x6711, 0x6714, 0x6720, 0x6721, 0x6723, 0x6753,
            0x6754, 0x6755, 0x6773, 0x6774, 0x6775);
        Add(Record, Integer16, Status,
            0x6104, 0x6110, 0x6111, 0x6112, 0x6113, 0x6114, 0x6115, 0x6116, 0x6117, 0x6170, 0x6171,
            0x6172, 0x6173, 0x6174, 0x6175, 0x6176, 0x6177, 0x6301, 0x6310, 0x6313, 0x6350, 0x6381,
            0x6390, 0x63D0, 0x640E, 0x6701, 0x6710, 0x6750);
        Add(Record, Integer16, null, 0x6363, 0x6364);
        Add(Record, Integer32, Control,
            0x612C, 0x612D, 0x6130, 0x6131, 0x6133, 0x6134, 0x6140, 0x6141, 0x6142, 0x6144, 0x6220,
            0x6221, 0x6222, 0x6223, 0x6224, 0x6225, 0x622C, 0x622D, 0x6230, 0x6231, 0x6233, 0x6234,
            0x6240, 0x6241, 0x6242, 0x6244, 0x6252, 0x6255, 0x6281, 0x6282, 0x6292, 0x62B1, 0x62B2,
            0x62B3, 0x62C0, 0x62D1, 0x62E0, 0x62E1, 0x6308, 0x6318, 0x631B, 0x631E, 0x6328, 0x6329,
            0x6358, 0x6359, 0x635A, 0x6378, 0x6379, 0x637A, 0x6388, 0x6398, 0x639B, 0x63A8, 0x63A9,
            0x63AA, 0x63D8, 0x63D9, 0x63DA, 0x63F8, 0x63F9, 0x63FA, 0x6478, 0x6479, 0x647A, 0x6480,
            0x6492, 0x6493, 0x6494, 0x64A0, 0x64A1, 0x6500, 0x6510, 0x6512, 0x6513, 0x6514, 0x6520,
            0x6521, 0x6550, 0x6553, 0x6554, 0x6555, 0x6556, 0x6557, 0x6558, 0x6573, 0x6574, 0x6575,
            0x6580, 0x6590, 0x6592, 0x6593, 0x6594, 0x65A0, 0x65A1, 0x65D0, 0x65D3, 0x65D4, 0x65D5,
            0x65D6, 0x65D7, 0x65D8, 0x65F3, 0x65F4, 0x65F5, 0x6600, 0x6610, 0x6612, 0x6613, 0x6614,
            0x6620, 0x6621, 0x6637, 0x6650, 0x6653, 0x6654, 0x6655, 0x6656, 0x6657, 0x6658, 0x6673,
            0x6674, 0x6675, 0x6708, 0x6718, 0x671B, 0x6728, 0x6729, 0x6759, 0x675A, 0x675B, 0x6778,
            0x6779, 0x677A);
        Add(Record, Integer32, Status,
            0x6105, 0x6118, 0x6119, 0x611A, 0x611B, 0x611C, 0x611D, 0x611E, 0x611F, 0x6178, 0x6179,
            0x617A, 0x617B, 0x617C, 0x617D, 0x617E, 0x617F, 0x6204, 0x6210, 0x6211, 0x6212, 0x6213,
            0x6214, 0x6215, 0x6216, 0x6217, 0x6278, 0x6279, 0x627A, 0x627B, 0x627C, 0x627D, 0x627E,
            0x627F, 0x6280, 0x6309, 0x630A, 0x631F, 0x635B, 0x6389, 0x638A, 0x6490, 0x6501, 0x6581,
            0x6601, 0x6709, 0x670A, 0x6758);
        Add(Record, Integer32, null, 0x632A, 0x6780, 0x6781);
        Add(Record, Unsigned16, Control,
            0x6331, 0x6332, 0x6333, 0x6334, 0x6335, 0x6336, 0x6352, 0x6361, 0x6362, 0x6371, 0x6372,
            0x63B1, 0x63B2, 0x63B3, 0x63B4, 0x63B5, 0x63B6, 0x63D2, 0x63F1, 0x63F2, 0x6471, 0x6472,
            0x6731, 0x6732, 0x6733, 0x6734, 0x6735, 0x6736, 0x6752, 0x6771, 0x6772);
        Add(Record, Unsigned32, Control,
            0x6132, 0x6232, 0x6250, 0x6291, 0x6293, 0x6295, 0x62A3, 0x62D2, 0x6338, 0x6339, 0x633A,
            0x633B, 0x633C, 0x633D, 0x6347, 0x63B8, 0x63B9, 0x63BA, 0x63BB, 0x63BC, 0x63BD, 0x64B1,
            0x64B2, 0x64B3, 0x64B4, 0x64B5, 0x64B6, 0x6503, 0x6504, 0x6531, 0x6532, 0x6533, 0x6534,
            0x6535, 0x6536, 0x6552, 0x6571, 0x6572, 0x6583, 0x6584, 0x6585, 0x6586, 0x6587, 0x65B1,
            0x65B2, 0x65B3, 0x65B4, 0x65B5, 0x65B6, 0x65D2, 0x65F1, 0x65F2, 0x6603, 0x6604, 0x6605,
            0x6609, 0x660A, 0x660C, 0x660D, 0x660E, 0x660F, 0x6631, 0x6632, 0x6633, 0x6634, 0x6635,
            0x6636, 0x6638, 0x6639, 0x6652, 0x6671, 0x6672, 0x6738, 0x6739, 0x673A, 0x673B, 0x673C,
            0x673D);
        Add(Record, Unsigned8, Control, 0x6246, 0x6247);
        Add(Record, Unsigned8, Status, 0x6146, 0x6147);
        Add(Var, Integer8, Control,
            0x6102, 0x6103, 0x6145, 0x6202, 0x6203, 0x6245, 0x6290, 0x62A0, 0x62A2, 0x62B0, 0x62D0,
            0x62F0, 0x6330, 0x6340, 0x6342, 0x6346, 0x6351, 0x6360, 0x6370, 0x63B0, 0x63D1, 0x63F0,
            0x6470, 0x64B0, 0x6530, 0x6551, 0x6570, 0x65B0, 0x65D1, 0x65F0, 0x6608, 0x6630, 0x6651,
            0x6670, 0x6730, 0x6751, 0x6770);
        Add(Var, Integer8, Selectable, 0x6042, 0x6043, 0x604F);
        Add(Var, Unsigned16, Control, 0x6040);
        Add(Var, Unsigned16, Settings, 0x6051);
        Add(Var, Unsigned16, Status, 0x6041, 0x604E);
        Add(Var, Unsigned32, Control,
            0x6044, 0x62A1, 0x6322, 0x6341, 0x63A2, 0x640D, 0x6722);
        Add(Var, Unsigned32, Status, 0x6045);
        Add(Var, Unsigned8, Control,
            0x6101, 0x6143, 0x6201, 0x6243, 0x6294, 0x6302, 0x6382, 0x6502, 0x6582, 0x6602, 0x6702);
        Add(Var, Unsigned8, Settings, 0x6056);
        Add(Var, Unsigned8, Status, 0x6100, 0x6200);
        Add(Var, VisibleString, Read, 0x6050, 0x6054, 0x6055, 0x6057);
        Add(Var, VisibleString, Status, 0x6052);
        Add(Var, VisibleString, Write, 0x6053);
        return rules;

        void Add(byte kind, ushort type, Rights? rights, params int[] indices)
        {
            foreach (var index in indices)
                rules.Add(index, new(kind, type, rights, index switch
                {
                    // 408-B Tables 36 and 39 require variable for 6042h/6043h.
                    // 408-F Table A.2 note a restricts USDO access only.
                    >= 0x6040 and <= 0x6045 => true,
                    0x6050 or 0x6052 or 0x6054 or 0x6055 or 0x6057 or 0x6100 or 0x6200 => false,
                    _ => null
                }));
        }
    }

    private static Rule? Lookup(uint profile, uint flags, int index, ushort? declared)
    {
        switch (profile)
        {
            case 401:
                return Io.TryGetValue(index, out var io) ? io : null;
            case 402: // 402-6 §8.4. The predefined constants may themselves be TPDO placeholders (§8.5).
                return index switch
                {
                    0x6102 => new(Var, Unsigned32, Output, true),
                    0x6103 => new(Var, Unsigned32, Status, true),
                    0x6104 => new(Var, Unsigned8, Read, false),
                    0x6105 => new(Var, Unsigned16, Read, false),
                    0x6106 => new(Var, Unsigned32, Read, false),
                    _ => null
                };
            case 408:
                return Fluid.TryGetValue(index, out var fluid) ? fluid : null;
            case 410: // 410-F Table A.1
                if (index == 0x63FE || Cia410Profile.Scalar(index, true) is not { } slope)
                    return null;
                return new(Var, slope.Type, index switch
                {
                    0x6000 => Selectable,
                    0x67FF => Read,
                    _ => slope.Mapping == true ? Status : Write
                }, index is 0x6000 or 0x67FF ? null : true);
            default: // 406-F Table A.1 assigns rights to the members of each composite.
                if (index == 0x61FE)
                    return null;
                if (index is 0x6031 or 0x6041 or 0x6051)
                    return new(Record, Unsigned8, Write, true);
                var linear = (flags & 255) is >= 6 and <= 10;
                if (Cia406Profile.Scalar(index, linear, declared, true) is { } scalar)
                    return new(Var, scalar.Type, scalar.Mapping.GetValueOrDefault() ? Status : scalar.Access == "rw" ? Write : Read,
                        index switch
                        {
                            0x6504 or 0x6506 or 0x6507 or 0x650B or 0x650D or 0x650E => false,
                            0x67FF => null,
                            _ => true
                        });
                if (index is >= 0x6100 and < 0x6200 || Cia406Profile.Channel(index) is not { } channel)
                    return null;
                // 406-B Table 164 says VAR for 650Ch, but Table 165 and 406-F
                // Table A.1 both specify a count and per-channel offsets.
                var rights = index switch
                {
                    0x6301 or 0x6302 => Control,
                    0x6401 or 0x6402 or 0x6411 or 0x6412 or 0x650A or 0x650C or 0x650F => Read,
                    _ => channel.Mapping.GetValueOrDefault() ? Status : Write
                };
                return new(CanOpenObjectType.Array, channel.Type, rights, index != 0x650A);
        }
    }

    internal static void Check(uint profile, uint flags, byte slot, Dictionary<ushort, CanOpenObject> objects,
        Action<ushort, byte?, string> report)
    {
        var offset = (slot - 1) * 0x800;
        foreach (var (address, item) in objects)
        {
            var index = address - offset;
            if (index is < 0x6000 or > 0x67FF)
                continue;
            if (profile == 406 && index == 0x6200)
            {
                report(address, null, "CiA 406-F reserves 6200h.");
                continue;
            }
            // 406-F Table 17 uses :01 for the position that Annex A describes at :00.
            // A record's complex type cannot tell us whether the position is signed.
            var position = profile == 406 && index == 0x6008 && item.ObjectType is CanOpenObjectType.Array or Record;
            var declared = position && item.SubObjects.TryGetValue(1, out var value) ? value.DataType : item.DataType;
            if (Lookup(profile, flags, index, declared) is not { } rule)
                continue;

            var expected = rule.Kind == Record
                ? (profile == 406 ? 0x81 : RecordType(rule.Type)) + (slot - 1) * 0x40
                : rule.Type;
            if (!position && (item.ObjectType != rule.Kind || expected != 0 && item.DataType.GetValueOrDefault() != expected))
                report(address, null, FormattableString.Invariant($"Unexpected CiA {profile} object code or data type."));

            if (rule.Kind == Var && !position)
            {
                var rights = rule.Access;
                if (profile == 402 && rule.Variable is false && item.FdAccess is { Pdo: Transmit })
                    rights = Status;
                // 410-F A.1 permits either writable or constant resolution.
                var variable = profile == 410 && index == 0x6000
                    ? item.FdAccess is { Usdo: ReadWrite }
                    : rule.Variable;
                Element(null, item.DataType, item.FdAccess, 0, rights, variable);
                continue;
            }

            if ((position || rule.Kind == Record) && !item.SubObjects.ContainsKey(1))
                report(address, 1, "Missing application value at sub-index 01h.");
            foreach (var (sub, member) in item.SubObjects)
            {
                if (sub == 255)
                    continue;
                // For the CAM arrays selected by Lookup, 406-F Table A.1 requires
                // rw/no for the count despite the constant flag in 406-B.
                if (sub == 0 && profile == 406 && index is 0x6301 or 0x6302 or >= 0x6310 and <= 0x6367)
                    Element(sub, member.DataType, member.FdAccess, Unsigned8, Write, null);
                else if (sub == 0)
                {
                    // 401-F Annex A limits its count access rule to listed objects.
                    var countAccess = profile == 401 && rule.Access == null ? null : Read;
                    Element(sub, member.DataType, member.FdAccess, Unsigned8, countAccess, false);
                }
                else if (profile == 406 && rule.Kind == Record && sub is >= 2 and <= 4)
                    Element(sub, member.DataType, member.FdAccess, Unsigned16, Control, true);
                else if (rule.Kind == Record && sub is 2 or 3)
                    Element(sub, member.DataType, member.FdAccess, sub == 2 ? Unsigned8 : Integer8, Metadata, null);
                else if (rule.Kind == CanOpenObjectType.Array || sub == 1)
                    Element(sub, member.DataType, member.FdAccess, rule.Type, rule.Access, rule.Variable);
            }

            void Element(byte? key, ushort? type, CanOpenFdAccess? access, ushort required, Rights? rights, bool? variable)
            {
                if (required != 0 && type.GetValueOrDefault() != required)
                    report(address, key, FormattableString.Invariant($"Unexpected CiA {profile} data element type."));
                else if (rights != null && !Matches(access, rights, profile == 401))
                    report(address, key, FormattableString.Invariant($"CiA {profile} expects accessUSDO/accessPDO {rights.Text}."));
                else if (variable.HasValue && access?.Modification is { } change && change != variable.Value)
                    report(address, key, variable.Value ? "Expected modification=true." : "Expected modification=false.");
                else if (profile == 402 && access is { Srdo: Transmit or Receive or Both })
                    report(address, key, "CiA 402-6 requires accessSRDO=no.");
            }
        }
    }

    private static bool Matches(CanOpenFdAccess? access, Rights rights, bool requirePair)
    {
        if (access is not { Usdo: { } usdo, Pdo: { } pdo })
            return !requirePair;
        return pdo == rights.Process && (rights.Service is { } service ? service == usdo : usdo is ReadOnly or ReadWrite);
    }

    // 408-B §5.9, complex data types advance by 40h per logical device (1301 Table 53).
    private static int RecordType(ushort type) => type switch
    {
        Unsigned8 => 0x80,
        Unsigned16 => 0x81,
        Unsigned32 => 0x82,
        Integer16 => 0x84,
        _ => 0x85 // INTEGER32
    };
}
