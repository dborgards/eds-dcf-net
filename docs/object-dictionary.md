# Object Dictionary

The **Object Dictionary (OD)** is the central data structure of every CANopen device. Each entry is addressed by a 16-bit index and an optional 8-bit sub-index. EdsDcfNet exposes the OD as a **fully typed, editable application API** — not just parser state — with both direct dictionary access and convenient extension methods.

---

## Object Dictionary Structure

```
ObjectDictionary
├── MandatoryObjects    — List<ushort>  indices of mandatory objects
├── OptionalObjects     — List<ushort>  indices of optional objects
├── ManufacturerObjects — List<ushort>  indices of manufacturer-specific objects (0x2000–0x5FFF)
├── Objects             — Dictionary<ushort, CanOpenObject>   all objects by index
└── DummyUsage          — Dictionary<ushort, bool>            dummy object flags
```

### Index Ranges

| Range | Category |
|-------|----------|
| `0x1000`–`0x1FFF` | Communication profile objects (mandatory + optional) |
| `0x2000`–`0x5FFF` | Manufacturer-specific objects |
| `0x6000`–`0x9FFF` | Standardized device profile objects |

For EDS/DCF, list device profile entries such as `6000h` in `OptionalObjects`, even when the device's declared functions require them. See [Device Profile Checks](device-profile-checks.md) for rules that compare these entries with object `1000h`.

---

## Object Types

| Code | Name | Description |
|------|------|-------------|
| `0x00` | NULL | Object with no data |
| `0x02` | DOMAIN | Arbitrary-length binary data (e.g. firmware) |
| `0x05` | DEFTYPE | Standard or vendor-specific data type definition |
| `0x06` | DEFSTRUCT | Structure type definition |
| `0x07` | VAR | Single variable |
| `0x08` | ARRAY | Array with homogeneous sub-objects |
| `0x09` | RECORD | Structure with heterogeneous sub-objects |

---

## Access Types

| Enum | String | Meaning |
|------|--------|---------|
| `ReadOnly` | `ro` | Read only |
| `WriteOnly` | `wo` | Write only |
| `ReadWrite` | `rw` | Read and write |
| `ReadWriteInput` | `rwr` | Read/write, process input |
| `ReadWriteOutput` | `rww` | Read/write, process output |
| `Constant` | `const` | Constant, not modifiable |

> **Note:** Parsing of unknown or invalid `AccessType` values is intentionally tolerant and falls back to `ReadOnly` to maximize interoperability with non-compliant files. With `CanOpenFileOptions.StrictParsing = true` (v1.12.0) unknown tokens throw an `EdsParseException`; `Read*WithDiagnostics` (v1.13.0) reports them as `UNKNOWN_ACCESS_TYPE_TOKEN` diagnostics. See [Error Handling](error-handling.md#error-tolerance-strategy).

---

## Direct Dictionary Access

```csharp
var od = dcf.ObjectDictionary;

// Check if object exists
bool exists = od.Objects.ContainsKey(0x1017);

// Get an object
if (od.Objects.TryGetValue(0x1017, out var heartbeat))
{
    Console.WriteLine($"[0x1017] {heartbeat.ParameterName}");
    Console.WriteLine($"  Type:    0x{heartbeat.ObjectType:X2}");     // 0x07 (VAR)
    Console.WriteLine($"  DataType: 0x{heartbeat.DataType:X4}");
    Console.WriteLine($"  Access:  {heartbeat.AccessType}");           // ReadWrite
    Console.WriteLine($"  Default: {heartbeat.DefaultValue}");         // "0"
    Console.WriteLine($"  Value:   {heartbeat.ParameterValue}");       // "1000" (DCF only)
    Console.WriteLine($"  PDO:     {heartbeat.PdoMapping}");
}

// Iterate all objects
foreach (var (index, obj) in od.Objects)
{
    Console.WriteLine($"[0x{index:X4}] {obj.ParameterName}");
}
```

---

## Accessing Sub-Objects

For an EDS/DCF DOMAIN sub-index, `CanOpenSubObject.DataType` defaults to `0` when the key is absent. Enable `ApplyDomainDataTypeDefault` on read to expose `CanOpenDataType.Domain` (`0x000F`) and omit the inferred value on write. See [DOMAIN sub-index defaults](reading-eds-files.md#domain-sub-index-defaults).

ARRAY and RECORD objects contain sub-objects addressed by sub-index:

```csharp
// Sub-index 0 = number of entries
// Sub-index 1, 2, ... = the actual sub-objects
if (od.Objects.TryGetValue(0x1800, out var tpdoCom)) // TPDO Communication Parameter
{
    // Sub-index 0: number of sub-objects
    if (tpdoCom.SubObjects.TryGetValue(0x00, out var count))
        Console.WriteLine($"Sub-count: {count.DefaultValue}");

    // Sub-index 1: COB-ID
    if (tpdoCom.SubObjects.TryGetValue(0x01, out var cobId))
        Console.WriteLine($"COB-ID: {cobId.ParameterValue ?? cobId.DefaultValue}");

    // Sub-index 2: Transmission type
    if (tpdoCom.SubObjects.TryGetValue(0x02, out var txType))
        Console.WriteLine($"Tx type: {txType.ParameterValue}");
}

// Iterate all sub-objects
foreach (var (subIdx, sub) in tpdoCom.SubObjects)
{
    Console.WriteLine($"  [{subIdx:X2}] {sub.ParameterName} = {sub.ParameterValue}");
}
```

---

## Extension Methods

Add `using EdsDcfNet.Extensions;` for convenient access:

```csharp
using EdsDcfNet.Extensions;

var od = dcf.ObjectDictionary;
```

### Getting Objects and Sub-Objects

```csharp
// Null-safe — returns null if not found
CanOpenObject? obj = od.GetObject(0x1017);
CanOpenSubObject? sub = od.GetSubObject(0x1800, subIndex: 0x01);

if (obj != null)
    Console.WriteLine(obj.ParameterName);
```

### Reading and Writing String Values

```csharp
// Prefers ParameterValue, falls back to DefaultValue; null if neither is set
string? value = od.GetParameterValue(0x1017);
string? subValue = od.GetParameterValue(0x1800, subIndex: 0x01);

// Returns true if the object was found and value was set
bool ok = od.SetParameterValue(0x1017, "1000");
bool ok2 = od.SetParameterValue(0x1800, subIndex: 0x02, "255");
```

`SetParameterValue` (string overloads) returns `false` (and does not throw) if the object or sub-object does not exist. String getters leave `$NODEID` formulas unevaluated.

---

## Typed Value Access (v1.11.0)

Typed helpers convert between the textual EDS/DCF representation and the .NET type indicated by each entry's CANopen `DataType`. Use them when you want range-checked, type-safe reads and writes instead of raw strings.

```csharp
using EdsDcfNet.Extensions;

var od = dcf.ObjectDictionary;

// Boxed conversion — .NET type follows DataType (UNSIGNED32 → uint)
object? deviceType = od.GetParameterValueAsObject(0x1000);

// Strongly typed — throws KeyNotFoundException if the value is missing
ushort heartbeatMs = od.GetParameterValue<ushort>(0x1017);
uint mapping = od.GetParameterValue<uint>(0x1A00, subIndex: 0x01);

// Pass a .NET value; it is validated and formatted into ParameterValue
od.SetParameterValue(0x1017, (object)(ushort)2000);
od.SetParameterValue(0x1A00, 0x01, (object)0x60000108U);

// Evaluate $NODEID formulas when reading typed values
uint cobId = od.GetParameterValue<uint>(0x1800, subIndex: 0x01, nodeId: 5);
// Object-level read with nodeId: second positional arg is always sub-index —
// pass nodeId by name
uint value = od.GetParameterValue<uint>(0x2002, nodeId: 5);
```

### Resolution Order

1. Non-empty `ParameterValue` (configured / DCF)
2. Otherwise non-empty `DefaultValue` (EDS template)
3. Otherwise `null` / missing

Empty or whitespace-only configured values fall through to the default (except VISIBLE_STRING / UNICODE_STRING, where whitespace is meaningful content).

### Supported CANopen Data Types

| DataType | Name | .NET type |
|----------|------|-----------|
| `0x0001` | BOOLEAN | `bool` |
| `0x0002` | INTEGER8 | `sbyte` |
| `0x0003` | INTEGER16 | `short` |
| `0x0004` | INTEGER32 | `int` |
| `0x0005` | UNSIGNED8 | `byte` |
| `0x0006` | UNSIGNED16 | `ushort` |
| `0x0007` | UNSIGNED32 | `uint` |
| `0x0008` | REAL32 | `float` |
| `0x0009` | VISIBLE_STRING | `string` |
| `0x000A` | OCTET_STRING | `byte[]` |
| `0x000B` | UNICODE_STRING | `string` |
| `0x0010` | INTEGER24 | `int` |
| `0x0011` | REAL64 | `double` |
| `0x0012`–`0x0015` | INTEGER40/48/56/64 | `long` |
| `0x0016` | UNSIGNED24 | `uint` |
| `0x0018`–`0x001B` | UNSIGNED40/48/56/64 | `ulong` |

**Not supported for typed conversion:**

| DataType | Reason |
|----------|--------|
| `0x000C` / `0x000D` | TIME_OF_DAY / TIME_DIFFERENCE — no interoperable EDS/DCF ↔ .NET mapping |
| `0x000F` | DOMAIN — payload is referenced via `UploadFile` / `DownloadFile`, not an inline value |

Integer literals may use decimal, hexadecimal (`0x…`), or octal notation. OCTET_STRING accepts hex with optional spaces/dashes (e.g. `01 02-fe`). Since v1.15.0, `CanOpenValueConverter.Format` writes a non-empty `byte[]` without a `0x` prefix (`0102FE`). An empty array is written as `"0x"`.

### Data-Type Metadata (v1.13.0)

Instead of comparing raw `ushort` codes, use the `CanOpenDataType` helpers — the same single source of truth the typed converters use internally:

```csharp
using EdsDcfNet;

ushort dataType = od.GetObject(0x1000)?.DataType ?? 0;

CanOpenDataType.IsStandardType(dataType);  // is it a CiA 301 standard type?
CanOpenDataType.TryGetBitLength(dataType); // fixed bit width, or null for variable-length types
CanOpenDataType.IsSigned(dataType);        // false
CanOpenDataType.IsUnsigned(dataType);      // true
CanOpenDataType.GetName(dataType);         // "UNSIGNED32", or null when unknown
```

`TryGetBitLength` returns `null` for variable-length types (`VISIBLE_STRING`, `OCTET_STRING`, `UNICODE_STRING`, `DOMAIN`), reserved codes, and manufacturer-specific or unknown types (`0x0040`+). The full constant set (`CanOpenDataType.Unsigned32`, `.Boolean`, …) is listed in [API Reference](api-reference.md#data-type-metadata-canopendatatype-v1130).

### `$NODEID` Formulas

Typed integer reads evaluate formulas such as `$NODEID`, `$NODEID+0x200`, `$NODEID+0x200+1` (several `+` offsets, summed, v1.14.0), or `$NODEID-2` (a single `-` offset) when you pass `nodeId`. Mixed operators and empty terms are rejected. The string overloads of `GetParameterValue` return the formula text unchanged. Omitting `nodeId` for a typed integer read of a formula throws `NotSupportedException`, even after [EDS to DCF conversion](eds-to-dcf-conversion.md#nodeid-formula-evaluation).

### Exceptions and Failure Modes

| Situation | Behavior |
|-----------|----------|
| Object / sub-object missing | `GetParameterValueAsObject` → `null`; `GetParameterValue<T>` → `KeyNotFoundException`; typed `SetParameterValue` → `false` |
| Value missing (no ParameterValue/DefaultValue) | Same as above |
| Missing or zero `DataType` | `InvalidOperationException` |
| Wrong `T` for the converted .NET type | `InvalidCastException` |
| Malformed literal | `FormatException` (via converter) |
| Out-of-range integer | `OverflowException` / `ArgumentException` on set |
| Non-finite REAL32/REAL64 (`NaN`, ±∞, or values that saturate) | Rejected — never persisted as `Infinity` |
| Unsupported data type (DOMAIN, TIME_*, unknown) | `NotSupportedException` |
| `null` passed to typed set | `ArgumentNullException` |

String overloads remain available when you need exact control of the serialized text (hex vs decimal, preserving a `$NODEID` formula, etc.).

Low-level conversion without an OD entry is available as `CanOpenValueConverter.Parse` / `.Format` in `EdsDcfNet.Utilities`.

---

## Creating Objects Programmatically

```csharp
using EdsDcfNet.Extensions;
using EdsDcfNet.Models;

var od = dcf.ObjectDictionary;

od.ManufacturerObjects.Add(0x2000);
od.Objects[0x2000] = new CanOpenObject
{
    Index = 0x2000,
    ParameterName = "Application mode",
    ObjectType = 0x07,       // VAR
    DataType = 0x0005,       // UNSIGNED8
    AccessType = AccessType.ReadWrite,
    DefaultValue = "0",
    ParameterValue = "1",
    PdoMapping = true
};

od.SetParameterValue(0x2000, (object)(byte)2);
CanOpenFile.Dcf.WriteFile(dcf, "updated.dcf");
```

---

## Filtering by Category

```csharp
using EdsDcfNet.Extensions;

// Get all mandatory objects
var mandatory = od.GetObjectsByType(ObjectCategory.Mandatory);

// Get all optional objects
var optional = od.GetObjectsByType(ObjectCategory.Optional);

// Get manufacturer-specific objects
var manufacturer = od.GetObjectsByType(ObjectCategory.Manufacturer);
```

---

## PDO Objects

```csharp
using EdsDcfNet.Extensions;

// TPDO communication parameters (0x1800–0x19FF)
var tpdoCom = od.GetPdoCommunicationParameters(transmit: true);
foreach (var obj in tpdoCom)
    Console.WriteLine($"TPDO com 0x{obj.Index:X4}: {obj.ParameterName}");

// RPDO communication parameters (0x1400–0x15FF)
var rpdoCom = od.GetPdoCommunicationParameters(transmit: false);

// TPDO mapping objects (0x1A00–0x1BFF)
var tpdoMap = od.GetPdoMappingParameters(transmit: true);

// RPDO mapping objects (0x1600–0x17FF)
var rpdoMap = od.GetPdoMappingParameters(transmit: false);
```

---

## Common CANopen Objects

| Index | Name | Type |
|-------|------|------|
| `0x1000` | Device Type | VAR (UNSIGNED32) |
| `0x1001` | Error Register | VAR (UNSIGNED8) |
| `0x1008` | Manufacturer Device Name | VAR (VISIBLE_STRING) |
| `0x1017` | Producer Heartbeat Time | VAR (UNSIGNED16) |
| `0x1018` | Identity Object | RECORD |
| `0x1400`–`0x15FF` | RPDO Communication Parameters | RECORD |
| `0x1600`–`0x17FF` | RPDO Mapping Parameters | ARRAY |
| `0x1800`–`0x19FF` | TPDO Communication Parameters | RECORD |
| `0x1A00`–`0x1BFF` | TPDO Mapping Parameters | ARRAY |

---

## Modifying an Object Dictionary Entry

```csharp
using EdsDcfNet;
using EdsDcfNet.Extensions;

var dcf = CanOpenFile.Dcf.ReadFile("device.dcf");
var od = dcf.ObjectDictionary;

// Typed read/write (preferred when DataType is known)
ushort current = od.GetParameterValue<ushort>(0x1017);
Console.WriteLine($"Current heartbeat: {current} ms");

od.SetParameterValue(0x1017, (object)(ushort)2000);
Console.WriteLine($"New heartbeat: {od.GetParameterValue<ushort>(0x1017)} ms");

// Or keep exact textual control
od.SetParameterValue(0x1017, "2000");

CanOpenFile.Dcf.WriteFile(dcf, "device_modified.dcf");
```

---

## SRDO mapping declarations

Since v1.18.0, `CanOpenObject` and `CanOpenSubObject` track whether the EDS/DCF file supplied an SRDO mapping permission. Check `SrdoMappingSpecified` before interpreting a `false` value.

| EDS/DCF input | `SrdoMappingSpecified` | `SrdoMapping` | EDS/DCF output |
|---|---|---|---|
| Key absent or new object | `false` | `false` | Key omitted |
| `SRDOMapping=0` | `true` | `false` | `SRDOMapping=0` |
| `SRDOMapping=1` | `true` | `true` | `SRDOMapping=1` |

Assigning either permission marks it as specified. To remove the key, clear `SrdoMappingSpecified`. This also resets the permission to `false`. Setting `SrdoMappingSpecified = true` declares the current value.

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
var input = eds.ObjectDictionary.Objects[0x6000].SubObjects[1];
input.SrdoMapping = false;
var explicitDenial = CanOpenFile.Eds.WriteToString(eds); // SRDOMapping=0

input.SrdoMappingSpecified = false;
var omitted = CanOpenFile.Eds.WriteToString(eds);        // Key omitted
```

The example uses the [digital input fixture](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-digital.eds) as `device.eds`. Both regular and validated writes preserve the distinction, including module fixed objects. [EDS to DCF conversion](eds-to-dcf-conversion.md) copies both properties into independent objects.

**Compact objects.** Generated members at sub-indices 1–254 inherit the template's permission and presence flag. The generated count at sub-index 0 starts unspecified. An explicit sub-index section has its own declaration, even when it omits the key. If a member differs from the template in either respect, the writer emits a separate section to preserve that difference.

**Input tokens.** An empty `SRDOMapping=` counts as supplied and writes back as `0`. An unrecognized token produces `UNKNOWN_BOOLEAN_TOKEN` in lenient diagnostics and throws `EdsParseException` in strict mode. The library never derives SRDO permission from `PdoMapping`. The [presence rules](srdo-mapping-presence.md) apply to EDS/DCF only. XDD/XDC serialization is unchanged.

---

## Sub-object flags (v1.16.0)

`CanOpenSubObject.ObjFlags` is read and written for EDS/DCF sub-index sections (including module fixed sub-objects) and XDD/XDC `CANopenSubObject` elements. Change this typed property rather than `RemainingEntries["ObjFlags"]`.

```csharp
// Bit 0 refuses writing on download; bit 1 refuses reading on scan.
var sub = dcf.ObjectDictionary.Objects[0x1800].SubObjects[0x01];
sub.ObjFlags = 0x01;
```

Validated EDS/DCF writes reject reserved bits 2..31 (`INI_OBJ_FLAGS_RESERVED_BITS`). XDD/XDC defines bit 2 as taking effect after reset and reserves bits 3..31 (`XDD_OBJ_FLAGS_RESERVED_BITS`). XML uses hexadecimal digits without a `0x` prefix. An even-length XML value exceeding `uint` is retained while the numeric property stays unchanged and reported as `XDD_OBJ_FLAGS_EXCEEDS_UINT32`.

---

## See Also

- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [API Reference](api-reference.md)
- [Glossary](glossary.md)
