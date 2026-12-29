namespace EdsDcfNet.Benchmarks;

using BenchmarkDotNet.Attributes;
using EdsDcfNet.Models;

/// <summary>
/// A generated file with 5 000 objects, three in five of them with sub-objects: what an editor
/// does after every edit of a large device description.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(launchCount: 1, warmupCount: 3, iterationCount: 5)]
public class LargeFileBenchmarks
{
    private const int ObjectCount = 5000;

    private string _content = null!;
    private ElectronicDataSheet _edited = null!;
    private string _dcfContent = null!;
    private DeviceConfigurationFile _editedDcf = null!;
    private string _xddContent = null!;
    private ElectronicDataSheet _editedXdd = null!;

    [GlobalSetup]
    public void Setup()
    {
        var eds = CanOpenFile.Eds.ReadString(File.ReadAllText(FixturePaths.Get("sample_device.eds")));
        for (var i = 0; i < ObjectCount; i++)
        {
            var index = (ushort)(0x2000 + i);
            var obj = new CanOpenObject
            {
                Index = index,
                ParameterName = "Parameter " + index.ToString("X4", System.Globalization.CultureInfo.InvariantCulture),
                ObjectType = CanOpenObjectType.Var,
                DataType = 0x5,
                DefaultValue = "1"
            };
            if (i % 5 < 3)
            {
                obj.ObjectType = CanOpenObjectType.Array;
                obj.SubNumber = 4;
                for (byte sub = 0; sub < 4; sub++)
                {
                    obj.SubObjects[sub] = new CanOpenSubObject
                    {
                        SubIndex = sub,
                        ParameterName = "Element",
                        ObjectType = CanOpenObjectType.Var,
                        DataType = 0x5,
                        DefaultValue = "3"
                    };
                }
            }

            eds.ObjectDictionary.Objects[index] = obj;
            eds.ObjectDictionary.ManufacturerObjects.Add(index);
        }

        _content = CanOpenFile.Eds.WriteToString(eds);
        _edited = CanOpenFile.Eds.ReadString(_content);
        _edited.ObjectDictionary.Objects[0x2500].ParameterName = "Changed";

        _dcfContent = CanOpenFile.Dcf.WriteToString(CanOpenFile.Eds.ConvertToDcf(eds, 5, DateTime.UnixEpoch, 250, "Node"));
        _editedDcf = CanOpenFile.Dcf.ReadString(_dcfContent);
        _editedDcf.ObjectDictionary.Objects[0x2500].ParameterName = "Changed";

        _xddContent = CanOpenFile.Xdd.WriteToString(eds);
        _editedXdd = CanOpenFile.Xdd.ReadString(_xddContent);
        _editedXdd.ObjectDictionary.Objects[0x2500].ParameterName = "Changed";
    }

    [Benchmark(Description = "Large EDS parse from string")]
    public ElectronicDataSheet EdsParse() => CanOpenFile.Eds.ReadString(_content);

    [Benchmark(Description = "Large EDS update after one edit")]
    public string EdsUpdateString() => CanOpenFile.Eds.UpdateString(_content, _edited);

    [Benchmark(Description = "Large DCF update after one edit")]
    public string DcfUpdateString() => CanOpenFile.Dcf.UpdateString(_dcfContent, _editedDcf);

    [Benchmark(Description = "Large XDD update after one edit")]
    public string XddUpdateString() => CanOpenFile.Xdd.UpdateString(_xddContent, _editedXdd);
}
