# Reading and Writing DCF Files

A **Device Configuration File (DCF)** is a configured instance of an EDS file. It adds commissioning data (node ID, baud rate, node name) and can specify `ParameterValue` entries for individual objects and sub-objects.

---

## Reading a DCF File

```csharp
using EdsDcfNet;

// Read from file
var dcf = CanOpenFile.Dcf.ReadFile("configured_device.dcf");

// Read from string
string content = File.ReadAllText("configured_device.dcf");
var dcfFromString = CanOpenFile.Dcf.ReadString(content);
```

---

## The `DeviceConfigurationFile` Model

`Dcf.ReadFile` returns a `DeviceConfigurationFile`, which extends the EDS model with commissioning data:

```
DeviceConfigurationFile
├── FileInfo              — [FileInfo] section
├── DeviceInfo            — [DeviceInfo] section
├── ObjectDictionary      — OD with optional ParameterValue entries
├── DeviceCommissioning   — commissioning section (node ID, baud rate); written as [DeviceComissioning]
├── ConnectedModules      — [ConnectedModules] (modular devices)
├── Comments              — [Comments] (optional)
├── SupportedModules      — [ModuleInfo] (optional)
├── DynamicChannels       — [DynamicChannels] (optional)
├── Tools                 — [ToolInfo] sections (optional)
└── AdditionalSections    — unknown/vendor-specific sections
```

---

## Accessing Commissioning Data

```csharp
var dcf = CanOpenFile.Dcf.ReadFile("device_node3.dcf");
var comm = dcf.DeviceCommissioning;

Console.WriteLine($"Node ID:      {comm.NodeId}");          // 3
Console.WriteLine($"Baudrate:     {comm.Baudrate} kbit/s"); // 500
Console.WriteLine($"Node Name:    {comm.NodeName}");        // "SensorModule"
Console.WriteLine($"Network Name: {comm.NetworkName}");
Console.WriteLine($"Net Number:   {comm.NetNumber}");
Console.WriteLine($"LSS Serial:   {comm.LssSerialNumber}");
Console.WriteLine($"Manager:      {comm.CANopenManager}");
```

---

## Accessing Parameter Values

A DCF object can specify a `ParameterValue` alongside the original `DefaultValue`. [EDS to DCF conversion](eds-to-dcf-conversion.md#what-happens-during-conversion) keeps these fields separate.

```csharp
var dcf = CanOpenFile.Dcf.ReadFile("device.dcf");

// Direct object access
if (dcf.ObjectDictionary.Objects.TryGetValue(0x1017, out var heartbeat))
{
    Console.WriteLine($"Default:   {heartbeat.DefaultValue}");   // "0"
    Console.WriteLine($"Parameter: {heartbeat.ParameterValue}"); // "1000" if configured
    Console.WriteLine($"Denotation: {heartbeat.Denotation}");   // optional label
}

// Sub-object parameter values
if (dcf.ObjectDictionary.Objects.TryGetValue(0x1800, out var tpdoCom))
{
    if (tpdoCom.SubObjects.TryGetValue(0x01, out var cobId))
    {
        Console.WriteLine($"COB-ID: {cobId.ParameterValue ?? cobId.DefaultValue}"); // e.g. "$NODEID+0x180"
    }
}
```

---

## Modifying Parameter Values

Use the extension methods for a clean, type-safe API:

```csharp
using EdsDcfNet.Extensions;

var dcf = CanOpenFile.Dcf.ReadFile("device.dcf");
var od = dcf.ObjectDictionary;

// String access — exact textual control; falls back to DefaultValue when reading
bool ok = od.SetParameterValue(0x1017, "1000");
bool ok2 = od.SetParameterValue(0x1800, subIndex: 0x02, "255");
string? value = od.GetParameterValue(0x1017);
string? subValue = od.GetParameterValue(0x1800, subIndex: 0x02);

// Typed access (v1.11.0) — converts according to each entry's DataType
ushort heartbeat = od.GetParameterValue<ushort>(0x1017);
od.SetParameterValue(0x1017, (object)(ushort)500);
uint mapping = od.GetParameterValue<uint>(0x1A00, 0x01);
od.SetParameterValue(0x1A00, 0x01, (object)0x60000108U);
```

See [Object Dictionary](object-dictionary.md#typed-value-access-v1110) for data-type mapping, `$NODEID` evaluation, and exception behavior.

---

## Writing a DCF File

```csharp
// Write to file (UTF-8 without BOM)
CanOpenFile.Dcf.WriteFile(dcf, "output.dcf");

// Write to string (for inspection, HTTP responses, etc.)
string dcfContent = CanOpenFile.Dcf.WriteToString(dcf);
Console.WriteLine(dcfContent);
```

**Output encoding:** UTF-8 without BOM. This is ASCII-compatible for standard content and preserves Unicode characters in vendor names and descriptions.

> **Node ID validation (v1.12.0):** writing a DCF whose commissioning section carries a `NodeId` outside the valid range 1–127 is rejected. Use `CanOpenWriteOptions.Validated` to catch commissioning and OD consistency problems before output.
>
> **Section spelling (v1.14.0):** the writer emits `[DeviceComissioning]` (CiA 306-1 Table 12, one `m`). The reader accepts that spelling and `[DeviceCommissioning]`. If both are present, the normative spelling is read and the other section is kept in `AdditionalSections` with diagnostic `INI_DUPLICATE_DEVICE_COMMISSIONING` (strict mode throws).
>
> **Lenient numbers (v1.15.0):** a malformed `NodeID`, `Baudrate`, `NetNumber`, or `LSS_SerialNumber` no longer aborts a lenient read. The absent-key default is used (`NodeID` 1, `Baudrate` 250, `NetNumber` 0, `LSS_SerialNumber` left unset) and a diagnostic is reported (`INVALID_NODE_ID`, `INVALID_BAUDRATE`, `INVALID_NET_NUMBER`, `INVALID_LSS_SERIAL_NUMBER`). A readable `NodeID` outside 1–127 is kept and reported; `StrictParsing` throws. The same policy applies to numeric `[DeviceInfo]` keys (`INVALID_DEVICE_INFO_NUMBER`). Unmapped commissioning keys are on `DeviceCommissioning.RemainingEntries`.

### Changing a DCF without reformatting it

`WriteToString` regenerates the whole file. To change one parameter value in an existing DCF and keep its comments, spelling and line endings, update the text:

```csharp
string text = File.ReadAllText("node5.dcf");
var dcf = CanOpenFile.Dcf.ReadString(text);
dcf.ObjectDictionary.Objects[0x1017].ParameterValue = "750";

string updated = CanOpenFile.Dcf.UpdateString(text, dcf);   // only the ParameterValue line differs
```

See [`UpdateString`](api-reference.md#update-an-existing-text-in-place-updatestring) for the rules.

---

## Full Round-Trip Example

```csharp
using EdsDcfNet;
using EdsDcfNet.Extensions;

// Read
var dcf = CanOpenFile.Dcf.ReadFile("original.dcf");

// Modify (typed or string — both write ParameterValue)
dcf.ObjectDictionary.SetParameterValue(0x1017, (object)(ushort)500); // Heartbeat: 500 ms
dcf.ObjectDictionary.SetParameterValue(0x1018, 0x01, (object)0x1234U); // Vendor ID
dcf.DeviceCommissioning.NodeName = "UpdatedName";

// Write back
CanOpenFile.Dcf.WriteFile(dcf, "modified.dcf");
```

**Round-trip fidelity.** The writer retains unknown and vendor-specific sections in `AdditionalSections`. It writes unmapped keys from `RemainingEntries` or `SectionRemainingEntries` after the generated keys, in reader order. Since v1.18.0, the writer also preserves the difference between an omitted `SRDOMapping` and an explicit `0`. See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations).

The writer formats `CreationTime` and `ModificationTime` read as XML `xsd:time` as `hh:mmAM/PM`, dropping seconds and the time zone. A value in neither format is written unchanged. A validated write reports `INI_FILE_TIME_INVALID` for it.

**Checking a DCF before import.** Run `edsdcf-check --profiles device.dcf` to check the device profile. For object `1000h`, a configured `ParameterValue` takes precedence over `DefaultValue`. Checks against fixed factory defaults still use `DefaultValue`. See [Device Profile Checks](device-profile-checks.md).

---

## Updating File Metadata

When writing a modified DCF, update the file metadata:

```csharp
using System.Globalization;

dcf.FileInfo.ModificationDate = DateTime.UtcNow.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture);
dcf.FileInfo.ModificationTime = DateTime.UtcNow.ToString("hh:mmtt", CultureInfo.InvariantCulture);
dcf.FileInfo.ModifiedBy = "MyTool v1.0";

CanOpenFile.Dcf.WriteFile(dcf, "device_updated.dcf");
```

---

## DCF vs EDS: Key Differences

| Property | EDS (`ElectronicDataSheet`) | DCF (`DeviceConfigurationFile`) |
|----------|-----------------------------|---------------------------------|
| `DeviceCommissioning` | Not present | Always present (node ID, baud rate) |
| `ParameterValue` on objects | Not present | Optional configured value |
| `Denotation` on objects | Not present | Optional label per object |
| `ConnectedModules` | Not present | Present for modular devices |
| Purpose | Template for any node | Configured for one specific node |

---

## Error Handling

```csharp
using EdsDcfNet;
using EdsDcfNet.Exceptions;

try
{
    var dcf = CanOpenFile.Dcf.ReadFile("device.dcf");
    CanOpenFile.Dcf.WriteFile(dcf, "output.dcf");
}
catch (EdsParseException ex)
{
    Console.WriteLine($"Parse error in section [{ex.SectionName}]: {ex.Message}");
}
catch (DcfWriteException ex)
{
    Console.WriteLine($"Write error: {ex.Message}");
}
```

---

## Compact-list preservation (v1.16.0)

`[xxxxValue]` and `[xxxxDenotation]` lists are applied to objects with loaded sub-objects. If the target object has no sub-objects, the entire unapplied list section is kept in `AdditionalSections` and reported as `INI_ORPHAN_COMPANION_SECTION`, so its count and values survive a write. Retained sections keep their position relative to the following generated source section. Sub-index `ObjFlags` now populates `CanOpenSubObject.ObjFlags`, including module fixed sub-objects.

To select stricter checks during a write, set both `ValidateBeforeWrite = true` and `ValidationOptions` on `CanOpenWriteOptions`; see [API Reference](api-reference.md#selecting-rules-for-a-validated-write-v1160).

## See Also

- [DOMAIN sub-index defaults for EDS and DCF](reading-eds-files.md#domain-sub-index-defaults)
- [Checking DCF files from the command line](command-line-checker.md)
- [Reading EDS Files](reading-eds-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [Object Dictionary](object-dictionary.md)
- [Working with CPJ Files](working-with-cpj-files.md)
- [Error Handling](error-handling.md)
