namespace EdsDcfNet.Mcp.Tests;

/// <summary>Fixture paths and a temporary directory for files written by a test.</summary>
public sealed class TestFiles : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "edsdcf-mcp-" + Guid.NewGuid().ToString("N"));

    public TestFiles() => Directory.CreateDirectory(_dir);

    public static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public string Write(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content.ReplaceLineEndings("\r\n"));
        return path;
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>A device without findings: 0x1000, 0x1001, 0x1018 and one manufacturer object.</summary>
    public const string CleanEds = """
        [FileInfo]
        FileName=a.eds
        FileVersion=1
        FileRevision=0
        EDSVersion=4.0
        Description=Sample
        CreationTime=10:00AM
        CreationDate=01-01-2026
        CreatedBy=Me
        ModificationTime=10:00AM
        ModificationDate=01-01-2026
        ModifiedBy=Me

        [DeviceInfo]
        VendorName=Vendor
        VendorNumber=0x10
        ProductName=Product
        ProductNumber=0x20
        RevisionNumber=0x30
        OrderCode=OC
        BaudRate_10=0
        BaudRate_20=0
        BaudRate_50=0
        BaudRate_125=0
        BaudRate_250=1
        BaudRate_500=1
        BaudRate_800=0
        BaudRate_1000=0
        SimpleBootUpMaster=0
        SimpleBootUpSlave=1
        Granularity=8
        DynamicChannelsSupported=0
        GroupMessaging=0
        NrOfRXPDO=0
        NrOfTXPDO=0
        LSS_Supported=0

        [MandatoryObjects]
        SupportedObjects=3
        1=0x1000
        2=0x1001
        3=0x1018

        [1000]
        ParameterName=Device type
        ObjectType=0x7
        DataType=0x0007
        AccessType=ro
        DefaultValue=0
        PDOMapping=0

        [1001]
        ParameterName=Error register
        ObjectType=0x7
        DataType=0x0005
        AccessType=ro
        DefaultValue=0
        PDOMapping=1

        [1018]
        ParameterName=Identity object
        ObjectType=0x9
        SubNumber=2

        [1018sub0]
        ParameterName=Highest sub-index supported
        ObjectType=0x7
        DataType=0x0005
        AccessType=ro
        DefaultValue=1
        PDOMapping=0

        [1018sub1]
        ParameterName=Vendor-ID
        ObjectType=0x7
        DataType=0x0007
        AccessType=ro
        DefaultValue=0x10
        PDOMapping=0

        [ManufacturerObjects]
        SupportedObjects=1
        1=0x2000

        [2000]
        ParameterName=Speed setpoint
        ObjectType=0x7
        DataType=0x0003
        AccessType=rww
        DefaultValue=0
        LowLimit=-100
        HighLimit=100
        PDOMapping=1
        """;

    /// <summary>
    /// <see cref="CleanEds"/> plus one TPDO with problems (disabled, unknown object, wrong length,
    /// over 64 bits) and one RPDO that maps a read-only object and a dummy.
    /// </summary>
    public const string PdoEds = CleanEds + """


        [DummyUsage]
        Dummy0001=0
        Dummy0002=0
        Dummy0003=0
        Dummy0004=0
        Dummy0005=1
        Dummy0006=0
        Dummy0007=0

        [OptionalObjects]
        SupportedObjects=4
        1=0x1400
        2=0x1600
        3=0x1800
        4=0x1A00

        [1400]
        ParameterName=RPDO1 communication parameter
        ObjectType=0x9
        SubNumber=3

        [1400sub0]
        ParameterName=Highest sub-index supported
        ObjectType=0x7
        DataType=0x0005
        AccessType=const
        DefaultValue=2
        PDOMapping=0

        [1400sub1]
        ParameterName=COB-ID
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=$NODEID+0x200
        PDOMapping=0

        [1400sub2]
        ParameterName=Transmission type
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=1
        PDOMapping=0

        [1600]
        ParameterName=RPDO1 mapping parameter
        ObjectType=0x9
        SubNumber=4

        [1600sub0]
        ParameterName=Number of mapped objects
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=3
        PDOMapping=0

        [1600sub1]
        ParameterName=Mapping entry 1
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x20000010
        PDOMapping=0

        [1600sub2]
        ParameterName=Mapping entry 2
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x00050008
        PDOMapping=0

        [1600sub3]
        ParameterName=Mapping entry 3
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x10010008
        PDOMapping=0

        [1800]
        ParameterName=TPDO1 communication parameter
        ObjectType=0x9
        SubNumber=6

        [1800sub0]
        ParameterName=Highest sub-index supported
        ObjectType=0x7
        DataType=0x0005
        AccessType=const
        DefaultValue=5
        PDOMapping=0

        [1800sub1]
        ParameterName=COB-ID
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x80000181
        PDOMapping=0

        [1800sub2]
        ParameterName=Transmission type
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=254
        PDOMapping=0

        [1800sub3]
        ParameterName=Inhibit time
        ObjectType=0x7
        DataType=0x0006
        AccessType=rw
        DefaultValue=25
        PDOMapping=0

        [1800sub4]
        ParameterName=Reserved
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=0
        PDOMapping=0

        [1800sub5]
        ParameterName=Event timer
        ObjectType=0x7
        DataType=0x0006
        AccessType=rw
        DefaultValue=100
        PDOMapping=0

        [1A00]
        ParameterName=TPDO1 mapping parameter
        ObjectType=0x9
        SubNumber=4

        [1A00sub0]
        ParameterName=Number of mapped objects
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=3
        PDOMapping=0

        [1A00sub1]
        ParameterName=Mapping entry 1
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x20000020
        PDOMapping=0

        [1A00sub2]
        ParameterName=Mapping entry 2
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x30000020
        PDOMapping=0

        [1A00sub3]
        ParameterName=Mapping entry 3
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x10000020
        PDOMapping=0
        """;
}
