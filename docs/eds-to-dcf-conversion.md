# EDS to DCF Conversion

`CanOpenFile.Eds.ConvertToDcf` creates a configuration for a specific network node. It sets the node ID, baud rate and node name while preserving `$NODEID` formulas in the Object Dictionary.

---

## Basic Conversion

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 3, baudrate: 500, nodeName: "SensorModule");

CanOpenFile.Dcf.WriteFile(dcf, "sensor_node3.dcf");
```

### Parameters

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `eds` | `ElectronicDataSheet` | Yes | Source EDS to convert |
| `nodeId` | `byte` | Yes | Node address, must be in range **1–127** |
| `baudrate` | `ushort` | No (default: `250`) | Baud rate in kbit/s (e.g. 125, 250, 500, 1000) |
| `nodeName` | `string?` | No (default: `null`) | Human-readable name for the node |

---

## What Happens During Conversion

1. **Deep copy** — A full copy of the EDS model is made so the original is not mutated.
2. **`DeviceCommissioning` is created** — `NodeId`, `Baudrate`, and `NodeName` are set from the parameters.
3. **Formulas are preserved** — A `DefaultValue` such as `$NODEID+0x180` stays in the DCF as text.
4. **`FileRevision` is incremented** — The generated DCF's `FileRevision` is set to `min(source + 1, 255)`.
5. **Configured values are preserved** — Objects and sub-objects keep existing `ParameterValue` entries, including those retained in `RemainingEntries`. If only `DefaultValue` is present, `ParameterValue` stays unset.
6. **Description (v1.15.0)** — `Description` is `DCF generated from {FileName}` with the source name trimmed, or `DCF generated from EDS` when `FileInfo.FileName` is missing or whitespace. The commissioning section is written as `[DeviceComissioning]`.
7. **Preserved entries** — `RemainingEntries`, `SectionRemainingEntries`, `FileVersionText`, order numbers, versions, and dynamic-channel fields are copied with the model.
8. **SRDO mapping (v1.18.0)** — The DCF retains both `SrdoMapping` and `SrdoMappingSpecified` for objects and sub-objects. Clearing a declaration on the DCF leaves the original EDS intact. See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations).

---

## $NODEID Formula Evaluation

Pass the commissioning node ID to a typed Object Dictionary read to evaluate a formula. The read uses the configured value when available and falls back to the default. It leaves both fields unchanged.

Run this example from the repository root with the [digital I/O fixture](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-digital.eds). Its first TPDO has `DefaultValue=$NODEID+0x180` at index `0x1800`, sub-index `1`.

```csharp
using EdsDcfNet;
using EdsDcfNet.Extensions;

var eds = CanOpenFile.Eds.ReadFile("tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-digital.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 3);
var od = dcf.ObjectDictionary;
uint cobId = od.GetParameterValue<uint>(0x1800, 1, nodeId: dcf.DeviceCommissioning.NodeId);
Console.WriteLine(cobId); // 387 (0x183)

// Optional: store the evaluated number as ParameterValue in the DCF.
od.SetParameterValue(0x1800, 1, cobId);
```

| Formula | Node ID | Typed read result |
|-----------|---------|--------|
| `$NODEID` | 3 | `3` |
| `$NODEID+0x180` | 3 | `387` (= `0x183`) |
| `$NODEID+0x200` | 3 | `515` (= `0x203`) |
| `$NODEID+0x600` | 3 | `1539` (= `0x603`) |
| `0xFF+2*$NODEID` | 3 | `261` (= `0x105`) |
| `$NODEID+0x200+1` | 3 | `516` (several `+` offsets are summed, v1.14.0) |

CiA 306-1 §6.3 allows any number of `+` offsets. EdsDcfNet also accepts a single `-` offset (`$NODEID-2`) and a factor with `+` offsets on either side (`0xFF+2*$NODEID`, `$NODEID*2+0xFF`). Without a factor, `$NODEID` has to come first. Typed integer reads throw `FormatException` for mixed operators or empty terms and `OverflowException` for results outside the data type's range. See [Object Dictionary](object-dictionary.md#nodeid-formulas).

---

## Node ID Validation

The node ID must be in the valid CANopen range of **1 to 127**. Values such as `0` and `128` cause `ConvertToDcf` to throw `ArgumentOutOfRangeException`.

```csharp
var firstNode = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 1);
var lastNode = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 127);
```

---

## Batch Conversion (Multiple Nodes)

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("io_module.eds");

// Create DCF for multiple nodes of the same device type
for (byte nodeId = 2; nodeId <= 5; nodeId++)
{
    var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: nodeId, baudrate: 500,
                                   nodeName: $"IO-Module-{nodeId}");
    CanOpenFile.Dcf.WriteFile(dcf, $"io_node{nodeId}.dcf");
}
```

Each call to `ConvertToDcf` produces a fully independent DCF object (deep copy).

---

## Post-Conversion Customization

After conversion, modify the DCF as needed before saving:

```csharp
using EdsDcfNet;
using EdsDcfNet.Extensions;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 4, baudrate: 500, nodeName: "Drive");

// Override specific parameter values
dcf.ObjectDictionary.SetParameterValue(0x1017, (object)(ushort)1000); // Heartbeat = 1000 ms
dcf.ObjectDictionary.SetParameterValue(0x6000, 0x00, (object)(byte)8); // Sub-count
dcf.ObjectDictionary.SetParameterValue(0x6000, 0x01, (object)(byte)0xFF); // Output byte
// String overloads remain available when you need exact textual control

// Update commissioning info
dcf.DeviceCommissioning.NetworkName = "Production Line A";

// Update file metadata
dcf.FileInfo.ModifiedBy = "CommissioningTool v3.0";

CanOpenFile.Dcf.WriteFile(dcf, "drive_node4_configured.dcf");
```

---

## Keeping the Original EDS Intact

`ConvertToDcf` always deep-copies the EDS model, so the original is never modified:

```csharp
var eds = CanOpenFile.Eds.ReadFile("device.eds");

var dcf2 = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 2, baudrate: 250);
var dcf5 = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 5, baudrate: 500);

// eds is unchanged — both DCFs are fully independent
```

---

## Full Workflow: EDS → DCF → CPJ

```csharp
using EdsDcfNet;
using EdsDcfNet.Models;

// 1. Load device description
var ioEds = CanOpenFile.Eds.ReadFile("io_module.eds");

// 2. Create configured instances for each node
var nodes = new (byte id, string name)[] { (2, "IO-Left"), (3, "IO-Right"), (4, "IO-Top") };
foreach (var (id, name) in nodes)
{
    var dcf = CanOpenFile.Eds.ConvertToDcf(ioEds, nodeId: id, baudrate: 500, nodeName: name);
    CanOpenFile.Dcf.WriteFile(dcf, $"io_{id}.dcf");
}

// 3. Build network topology
var project = new NodelistProject();
var topology = new NetworkTopology { NetName = "Assembly Station" };
foreach (var (id, name) in nodes)
    topology.Nodes[id] = new NetworkNode { NodeId = id, Present = true, Name = name, DcfFileName = $"io_{id}.dcf" };

project.Networks.Add(topology);
CanOpenFile.Cpj.WriteFile(project, "assembly.cpj");
```

---

## OCTET_STRING values (v1.15.0)

`CanOpenValueConverter.Format` writes an `OCTET_STRING` `byte[]` as uppercase hex bytes with no `0x` prefix (CiA 306-1 §6.3), for example `0102FE`. `Parse` still accepts a `0x` prefix. An empty array is formatted as `"0x"`, which reads back as an empty array, so it stays distinct from an unset value. Typed `SetParameterValue` uses the same formatting.

---

## See Also

- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [Working with CPJ Files](working-with-cpj-files.md)
- [Object Dictionary](object-dictionary.md)
- [API Reference](api-reference.md)
