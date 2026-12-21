# Reading EDS Files

An **Electronic Data Sheet (EDS)** is an INI-format file that describes the communication capabilities and configurable parameters of a CANopen device. It serves as a template — not a configured instance.

---

## Basic Usage

```csharp
using EdsDcfNet;

// Read from file
var eds = CanOpenFile.Eds.ReadFile("device.eds");

// Read from string (useful for testing or in-memory processing)
string content = File.ReadAllText("device.eds");
var edsFromString = CanOpenFile.Eds.ReadString(content);
```

---

## Writing EDS Files

You can serialize an `ElectronicDataSheet` back to disk or to a string:

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
eds.FileInfo.FileRevision++;

// Write to file
CanOpenFile.Eds.WriteFile(eds, "device_updated.eds");

// Write to string
string edsContent = CanOpenFile.Eds.WriteToString(eds);
```

`Eds.WriteFile` preserves unknown/vendor-specific sections from `AdditionalSections` to keep round-trip fidelity.

### Saving an edited file without reformatting it

`WriteToString` and `WriteFile` regenerate the file in canonical form, which re-spells hex values, reorders sections and drops `;` comments. To change a file that someone maintains by hand, update its text instead:

```csharp
string text = File.ReadAllText("device.eds");        // you own encoding and BOM
var eds = CanOpenFile.Eds.ReadString(text);
eds.DeviceInfo.ProductName = "Valve Controller 2";

string updated = CanOpenFile.Eds.UpdateString(text, eds);
File.WriteAllText("device.eds", updated);            // only the ProductName line differs
```

An unchanged model gives back the text itself. See [`UpdateString`](api-reference.md#update-an-existing-text-in-place-updatestring) for the rules (added and removed keys and sections, line endings, duplicates).

---

## The `ElectronicDataSheet` Model

`Eds.ReadFile` returns an `ElectronicDataSheet` object with the following structure:

```
ElectronicDataSheet
├── FileInfo            — [FileInfo] section
├── DeviceInfo          — [DeviceInfo] section (always present)
├── ObjectDictionary    — [MandatoryObjects], [OptionalObjects], [ManufacturerObjects] + all object sections
├── Comments            — [Comments] section (optional)
├── SupportedModules    — [ModuleInfo] (optional, modular devices)
├── DynamicChannels     — [DynamicChannels] (optional, CiA 302-4)
├── Tools               — [Tools] and [ToolN] sections (optional)
└── AdditionalSections  — all unknown/vendor-specific sections (preserved for round-trip fidelity)
```

---

## Accessing Device Information

```csharp
var eds = CanOpenFile.Eds.ReadFile("device.eds");

// File metadata
Console.WriteLine(eds.FileInfo.FileName);         // "device.eds"
Console.WriteLine(eds.FileInfo.FileVersion);      // 1
Console.WriteLine(eds.FileInfo.CreatedBy);        // "Vendor Tool 2.0"
Console.WriteLine(eds.FileInfo.CreationDate);     // "02-21-2026"

// Device identity
Console.WriteLine(eds.DeviceInfo.VendorName);     // "Acme Corp"
Console.WriteLine(eds.DeviceInfo.ProductName);    // "IO Module 8DI"
Console.WriteLine($"0x{eds.DeviceInfo.VendorNumber:X8}"); // "0x00001234"
Console.WriteLine($"0x{eds.DeviceInfo.ProductNumber:X8}");

// CANopen capabilities
Console.WriteLine(eds.DeviceInfo.NrOfRxPdo);      // 4
Console.WriteLine(eds.DeviceInfo.NrOfTxPdo);      // 2
Console.WriteLine(eds.DeviceInfo.LssSupported);   // true/false
Console.WriteLine(eds.DeviceInfo.SimpleBootUpSlave); // true

// Supported baud rates
var br = eds.DeviceInfo.SupportedBaudRates;
Console.WriteLine(br.BaudRate125);   // true
Console.WriteLine(br.BaudRate250);   // true
Console.WriteLine(br.BaudRate500);   // true
Console.WriteLine(br.BaudRate1000);  // false
```

---

## Accessing the Object Dictionary

```csharp
var eds = CanOpenFile.Eds.ReadFile("device.eds");
var od = eds.ObjectDictionary;

// Object index lists
Console.WriteLine($"Mandatory: {od.MandatoryObjects.Count}");
Console.WriteLine($"Optional:  {od.OptionalObjects.Count}");
Console.WriteLine($"Manufacturer: {od.ManufacturerObjects.Count}");

// Access an individual object by index
if (od.Objects.TryGetValue(0x1000, out var deviceType))
{
    Console.WriteLine($"[0x1000] {deviceType.ParameterName}");   // "Device Type"
    Console.WriteLine($"  ObjectType: 0x{deviceType.ObjectType:X2}"); // 0x07 (VAR)
    Console.WriteLine($"  DataType:   0x{deviceType.DataType:X4}");   // 0x0007 (UNSIGNED32)
    Console.WriteLine($"  Access:     {deviceType.AccessType}");      // ReadOnly
    Console.WriteLine($"  Default:    {deviceType.DefaultValue}");
}

// Iterate all objects
foreach (var (index, obj) in od.Objects)
{
    Console.WriteLine($"[0x{index:X4}] {obj.ParameterName}");
}
```

---

## Accessing Sub-Objects (ARRAY / RECORD)

Objects of type ARRAY or RECORD contain sub-objects addressed by a sub-index:

```csharp
// Example: 0x1800 = Transmit PDO Communication Parameter (RECORD)
if (od.Objects.TryGetValue(0x1800, out var tpdoCom))
{
    foreach (var (subIdx, sub) in tpdoCom.SubObjects)
    {
        Console.WriteLine($"  [{subIdx:X2}] {sub.ParameterName} = {sub.DefaultValue}");
    }
}

// Sub-index 0 is the number of entries, sub-index 1 is the COB-ID, etc.
```

---

## PDO Mapping Objects

```csharp
using EdsDcfNet.Extensions;

var od = eds.ObjectDictionary;

// Get all TPDO communication parameter objects (0x1800–0x19FF)
var tpdoComParams = od.GetPdoCommunicationParameters(transmit: true);
foreach (var obj in tpdoComParams)
{
    Console.WriteLine($"TPDO[0x{obj.Index:X4}]: {obj.ParameterName}");
}

// Get all RPDO mapping objects (0x1600–0x17FF)
var rpdoMappings = od.GetPdoMappingParameters(transmit: false);
```

---

## Modular Devices

For modular CANopen devices (bus couplers with pluggable I/O modules):

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("bus_coupler.eds");

Console.WriteLine($"Supported modules: {eds.SupportedModules.Count}");
foreach (var module in eds.SupportedModules)
{
    Console.WriteLine($"  Module: {module.ProductName}");
    Console.WriteLine($"  Version: {module.ProductVersion}");
    Console.WriteLine($"  OD objects: {module.FixedObjects.Count}");
}
```

---

## Parsing Details

| Aspect | Behavior |
|--------|----------|
| **Number formats** | Decimal (`42`), hexadecimal (`0x1A00`), octal (`0177`) all supported |
| **$NODEID formulas** | Preserved by `ConvertToDcf`. Pass `nodeId` to a [typed read](eds-to-dcf-conversion.md#nodeid-formula-evaluation) to evaluate them. |
| **Unknown sections** | Preserved in `AdditionalSections`; since v1.16.0, placed before the next generated section from the source. Trailing/new sections follow generated content |
| **CompactSubObj** | Compact sub-object definitions are expanded into individual sub-objects synthesized from the parent template (v1.12.0) |
| **SRDOMapping** | `SrdoMappingSpecified` distinguishes an omitted permission from an explicit zero on objects and sub-objects, including compact entries (v1.18.0). See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations) |
| **FileInfo section** | Optional — if missing, `FileInfo` properties have default values |
| **FileVersion / FileRevision** | Parsed as decimal like XDD — zero-padded values such as `010` parse as `10` (v1.12.0) |
| **DeviceInfo section** | Mandatory — missing section throws `EdsParseException` |
| **Case sensitivity** | Section and key lookups are case-insensitive |
| **Encoding** | Default: strict UTF-8, then ISO-8859-1 if the bytes are not UTF-8 (`INI_DECODED_AS_ISO_8859_1`). Set `CanOpenFileOptions.Encoding` to force one encoding; invalid bytes then throw `INVALID_ENCODED_BYTES` (v1.15.0). A byte-order mark selects UTF-8, UTF-16, or UTF-32 and is not returned as text |
| **Malformed tokens** | Lenient by default (see [Error Handling](error-handling.md#error-tolerance-strategy)); opt into `StrictParsing` or use `Read*WithDiagnostics` (v1.12.0 / v1.13.0). Since v1.14.0 a malformed numeric object key keeps the object |
| **EDSVersion** | A missing key or `[FileInfo]` section reads as `3.0`. An explicit `EDSVersion=` reads and writes back as empty and the raw validator reports `MND002`. A model created in code defaults to `4.0` |
| **ObjectType** | An empty `ObjectType` is VAR (`0x7`) |
| **SubNumber** | Counts described sub-indexes including `00h` and excluding `FFh`. Sections above `SubNumber` are still loaded (v1.14.0) |
| **Unknown keys** | Kept on `RemainingEntries` of the section object, or in `SectionRemainingEntries` when the section has no object (v1.15.0). Unlisted object sections are kept and reported as `INI_UNLISTED_OBJECT_SECTION` |
| **Table 7** | A key the object type does not support is read and reported as `INI_OBJECT_KEY_NOT_SUPPORTED`; the writer omits it, including on module object sections (v1.15.0) |

### DOMAIN sub-index defaults

An EDS or DCF sub-index with its own `ObjectType=0x2` (DOMAIN) can omit `DataType`. By default, `CanOpenSubObject.DataType` then reads as `0`. Enable `ApplyDomainDataTypeDefault` (v1.17.0) to use the CiA 306-1 Table 7 default of `0x000F` (`CanOpenDataType.Domain`).

```csharp
var options = new CanOpenFileOptions { ApplyDomainDataTypeDefault = true };
var eds = CanOpenFile.Eds.ReadFile("device.eds", options);
```

The default applies to missing, empty and whitespace-only values in `[xxxxsubx]` and `[MxFixedxxxxsubx]`. An explicit `DataType=0` stays zero. A malformed non-empty token follows the usual diagnostic or strict-parsing behavior. A top-level DOMAIN object already defaults to `0x000F` independently of this option. CPJ, XDD and XDC ignore the option.

On an EDS/DCF write, a DOMAIN sub-index that still carries the inferred value omits the key. Assigning `DataType` explicitly, even to `CanOpenDataType.Domain`, makes the writer emit it.

---

## Error Handling

```csharp
using EdsDcfNet.Exceptions;

try
{
    var eds = CanOpenFile.Eds.ReadFile("device.eds");
}
catch (EdsParseException ex)
{
    Console.WriteLine($"Parse error: {ex.Message}");
    Console.WriteLine($"Section: {ex.SectionName}");
    Console.WriteLine($"Line:    {ex.LineNumber}");
}
catch (FileNotFoundException ex)
{
    Console.WriteLine($"File not found: {ex.FileName}");
}
```

See [Error Handling](error-handling.md) for the full error handling guide.

---

## Round-trip details and tools (v1.16.0)

`AdditionalSections` preserves reader ordering of sections and their keys. A retained section is written before the next generated section it preceded in the source. Removed sections are skipped; new sections follow generated content. Removing and re-adding the same name restores its reader position. This is structural preservation: INI comments, whitespace, and original numeric spellings are not generally reproduced.

`CanOpenSubObject.ObjFlags` is now populated from sub-index `ObjFlags`, including module fixed sub-objects, rather than leaving it in `RemainingEntries`. Malformed numeric values use the usual lenient diagnostic / strict exception behavior. INI writes emit the mapped flags; validated writes report reserved bits 2..31 on both objects and sub-objects.

`[Tools] Items` accepts an Unsigned32 count instead of an Unsigned8. The reader visits existing canonical `[ToolN]` sections with decimal `N` from 1 through `Items`, sorted numerically. `[Tool256]` is supported; zero-padded `[Tool0256]` remains unparsed and preserved. Missing tool sections are not synthesized. The writer regenerates `Items` from the loaded tools and writes sequential `[ToolN]` sections. Unmapped keys remain available for round-trip.

For line-aware source checking before import, use [raw INI validation](api-reference.md#raw-ini-validation-v1160). To check whether the device type in `[1000]` agrees with the declared objects, enable [device profile checks](device-profile-checks.md).

## Dynamic channels (v1.15.0)

`[DynamicChannels]` is `ElectronicDataSheet.DynamicChannels`. Each segment's `PPOffset` is an Unsigned32. CiA 306-3 also allows `PPOffsetN=offset, addressDifference` for BOOLEAN segments; the second value is `DynamicChannelSegment.PPOffsetAddressDifference` (`uint?`). The writer emits the comma form only when that property has a value, including `0`. A malformed `PPOffset` is `INVALID_DYNAMIC_CHANNEL_PPOFFSET` in lenient mode and an `EdsParseException` in strict mode. Unmapped keys of the section stay on `DynamicChannels.RemainingEntries`.

XDD/XDC use the same segment type for `dynamicChannel` but do not read or write `PPOffsetAddressDifference`. They do read and write `MaxNumber` (`maxNumber`) and `BitAlignment` (`bitAlignment`). The original `addressOffset` spelling is kept until `PPOffset` changes. The legacy attribute `pDOmappingIndex` is accepted on read when `addressOffset` is absent (`XDD_LEGACY_ATTRIBUTE` in lenient mode; strict throws) and is not written.

---

## Module sections (v1.15.0)

`[MxFixedxxxx]` and `[MxFixedxxxxsubx]` fill `ModuleInfo.FixedObjects` and `FixedObjectDefinitions`. `[MxSubExtends]` fills `SubExtends`. `[MxSubExtxxxx]` fills `SubExtensionDefinitions` (`ModuleSubExtension`), which uses the same entries as an object description plus `Count` and `ObjExtend`. `[MxComments]` fills `ModuleInfo.Comments`. The CiA 306-1 Table 7 key matrix applies to those module object sections. A malformed `NrOfEntries` on `[xxxxName]` (and the DCF `[xxxxValue]` / `[xxxxDenotation]` lists) is `INVALID_COMPACT_LIST_COUNT`; lenient mode still applies the sub-index entries.

`ModuleInfo` identity fields are `ProductName`, `ProductVersion`, and `ProductRevision`. A malformed `ProductVersion` or `ProductRevision` is `INVALID_MODULE_VERSION` (defaults `1` and `0`).

Sections the reader does not load (orphan module, companion, or sub-object sections) are preserved and reported (`INI_UNLISTED_MODULE_SECTION`, `INI_ORPHAN_COMPANION_SECTION`, `INI_ORPHAN_SUB_OBJECT_SECTION`).

---

## See Also

- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [Object Dictionary](object-dictionary.md)
- [API Reference](api-reference.md)
