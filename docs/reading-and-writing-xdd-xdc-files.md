# Reading and Writing XDD/XDC Files

**XDD** (XML Device Description) and **XDC** (XML Device Configuration) are the CiA 311 XML equivalents of the INI-based EDS and DCF formats:

| Format | INI equivalent | Description |
|--------|----------------|-------------|
| XDD | EDS | XML device description template |
| XDC | DCF | XML device configuration for a specific node |

XDD/XDC files use a well-defined XML schema and may contain an additional `ApplicationProcess` element that describes device parameters independently of the communication layer (CiA 311 §6.4.5).

[CANopen FD XML](#canopen-fd-xml) (CiA 1311-1) uses the same file extensions.
The readers identify the protocol from the XML profiles. Full writes and
targeted updates preserve the FD variant. Conversion to classic INI formats
would discard FD configuration data and is rejected.

---

## Reading an XDD File

```csharp
using EdsDcfNet;

// Read from file
var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");

// Read from string
string content = File.ReadAllText("device.xdd");
var xddFromString = CanOpenFile.Xdd.ReadString(content);
```

`Xdd.ReadFile` returns an `ElectronicDataSheet` — the same model used for EDS files. It exposes the shared device info and object dictionary, plus XDD-specific application-process and profile content. INI and XML modular-device descriptions have different models; XML profile module management is described below.

---

## Reading an XDC File

```csharp
using EdsDcfNet;

// Read from file
var xdc = CanOpenFile.Xdc.ReadFile("configured_device.xdc");

// Read from string
string content = File.ReadAllText("configured_device.xdc");
var xdcFromString = CanOpenFile.Xdc.ReadString(content);
```

`Xdc.ReadFile` returns a `DeviceConfigurationFile` — the same model used for DCF files. The `DeviceCommissioning` section (node ID, baud rate, node name) is populated from the XDC commissioning data.

```csharp
Console.WriteLine($"Node ID:  {xdc.DeviceCommissioning.NodeId}");
Console.WriteLine($"Baudrate: {xdc.DeviceCommissioning.Baudrate} kbit/s");
```

---

## Writing an XDD File

```csharp
// Write to file
CanOpenFile.Xdd.WriteFile(xdd, "device_output.xdd");

// Write to string
string xddContent = CanOpenFile.Xdd.WriteToString(xdd);
```

---

## Writing an XDC File

```csharp
// Write to file
CanOpenFile.Xdc.WriteFile(xdc, "configured_output.xdc");

// Write to string
string xdcContent = CanOpenFile.Xdc.WriteToString(xdc);
```

> **XDC commissioning semantics (v1.12.0):** the XDC writer only emits the `deviceCommissioning` element when commissioning data is actually present. An *omitted* (all-default/empty) `DeviceCommissioning` is not written at all, and DCF-only keys (`NodeRefd`, `NetRefd`) are intentionally excluded from XDC output per CiA 311. Non-omitted commissioning with a `NodeId` outside 1–127 fails during serialization.
>
> **nodeID and baud rate (v1.15.0):** `nodeID` accepts the `xsd:unsignedByte` lexical space (surrounding whitespace and a leading `+`; a `0x` form stays a lenient tolerance). `actualBaudRate` `100 Kbps` sets `DeviceCommissioning.Baudrate` to 100. `100 Kbps` and `auto-baudRate` are known values of `supportedBaudRate` and `baudRate/@defaultValue` (`BaudRates.BaudRate100`, `BaudRates.AutoBaudRate`). An unknown baud string is still `XDD_UNKNOWN_BAUD_RATE`. `actualBaudRate` is a free string: a schema-valid value the model cannot hold (`auto-baudRate`, a `networkNumber` above `uint`) is reported and left at 0 in both modes, and the original text is kept until `Baudrate` or `NetNumber` changes.

---

## ApplicationProcess (CiA 311 §6.4.5)

XDD/XDC files may include an `ApplicationProcess` element describing device parameters at the application level, independently of the CANopen object dictionary. This is populated in the `ElectronicDataSheet.ApplicationProcess` property.

`ApplicationProcess` is `null` when:
- The source was an EDS file (not XDD/XDC)
- The XDD/XDC file contains no `ApplicationProcess` element

### Checking for ApplicationProcess

```csharp
var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");

if (xdd.ApplicationProcess is { } ap)
{
    Console.WriteLine($"Parameters: {ap.ParameterList.Count}");
    Console.WriteLine($"Function types: {ap.FunctionTypeList.Count}");
}
else
{
    Console.WriteLine("No ApplicationProcess element present.");
}
```

### Iterating Parameters

```csharp
var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");

if (xdd.ApplicationProcess is { } ap)
{
    foreach (var param in ap.ParameterList)
    {
        // GetDisplayName() prefers English, falls back to first available language
        var name = param.LabelGroup.GetDisplayName() ?? param.UniqueId;
        Console.WriteLine($"Parameter: {name}");
        Console.WriteLine($"  UniqueId:   {param.UniqueId}");
        Console.WriteLine($"  Access:     {param.Access}");
        Console.WriteLine($"  Persistent: {param.Persistent}");

        if (param.ActualValue is { } av)
            Console.WriteLine($"  ActualValue: {av.Value}");

        if (param.DefaultValue is { } dv)
            Console.WriteLine($"  DefaultValue: {dv.Value}");

        if (param.AllowedValues is { } allowed)
        {
            foreach (var v in allowed.Values)
                Console.WriteLine($"  Allowed: {v.Value}");
            foreach (var r in allowed.Ranges)
                Console.WriteLine($"  Range: {r.MinValue?.Value} – {r.MaxValue?.Value}");
        }
    }
}
```

### Inspecting Data Type Definitions

```csharp
if (xdd.ApplicationProcess?.DataTypeList is { } dtl)
{
    foreach (var enumType in dtl.Enums)
        Console.WriteLine($"Enum type: {enumType.Name}");

    foreach (var arrayType in dtl.Arrays)
        Console.WriteLine($"Array type: {arrayType.Name}");

    foreach (var structType in dtl.Structs)
        Console.WriteLine($"Struct type: {structType.Name}");
}
```

### Inspecting Function Types

```csharp
using EdsDcfNet;

var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");
if (xdd.ApplicationProcess is { } ap)
{
    foreach (var funcType in ap.FunctionTypeList)
    {
        Console.WriteLine($"Function type: {funcType.UniqueId}");
    }

    if (ap.FunctionInstanceList is { } instances)
    {
        Console.WriteLine($"Function instances: {instances.FunctionInstances.Count}");
    }
}
```

### Parameter Groups

```csharp
if (xdd.ApplicationProcess is { } ap)
{
    foreach (var group in ap.ParameterGroupList)
    {
        var groupName = group.LabelGroup.GetDisplayName() ?? group.UniqueId;
        Console.WriteLine($"Group: {groupName}");
    }
}
```

---

## Typed device and module profiles (v1.16.0)

`ElectronicDataSheet` and `DeviceConfigurationFile` expose three additional profile properties in `EdsDcfNet.Models`:

| Property | Type | Content |
|----------|------|---------|
| `DeviceManager` | `XddDeviceManager?` | Device-profile LEDs, combined states, and device-side module management |
| `DeviceFunctions` | `ICollection<XddDeviceFunction>` | Characteristics, standards, pictures, and dictionaries |
| `NetworkModuleManagement` | `XddNetworkModuleManagement?` | Communication-profile module interfaces and OD allocation ranges |

These are live typed views over retained XML: editing them changes the next XDD/XDC write while keeping surrounding unknown attributes, elements, and comments. Reading an absent optional property does not create it. EDS/DCF INI writers do not emit these profiles. `ConvertToDcf` deep-copies them, so XDD → XDC conversion can retain and independently edit the content.

```csharp
using EdsDcfNet;
using EdsDcfNet.Models;
using System.Linq;

var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");
foreach (var function in xdd.DeviceFunctions)
    foreach (var group in function.CharacteristicsLists)
        foreach (var characteristic in group.Characteristics)
            foreach (var name in characteristic.Name.Items)
                Console.WriteLine(name.Value);

// Replace the function descriptions with one technical characteristic.
xdd.DeviceFunctions.Clear();
var voltage = new XddDeviceFunction();
var entry = voltage.CharacteristicsLists.Single().Characteristics.Single();
entry.Name.Items.Clear();
entry.Name.Add("Supply voltage", "en");
entry.Contents.Clear();
var content = new XddTextGroup();
content.Add("24 V", "en");
entry.Contents.Add(content);
xdd.DeviceFunctions.Add(voltage);
CanOpenFile.Xdd.WriteFile(xdd, "device_updated.xdd");
```

A new `XddDeviceFunction` starts with one characteristics group and one empty characteristic. Supply the identifying text and values before writing. `XddTextGroup.Items` contains `XddText` entries; `Add(text, language, kind)` is a convenience for labels/descriptions. `XddTextKind` also supports `LabelReference` / `DescriptionReference` with `DictionaryId`, `TextId`, and resource `Value`.

| Model | Main properties |
|-------|-----------------|
| `XddDeviceFunction` | `CharacteristicsLists`, `Standards`, `Pictures`, `Dictionaries` |
| `XddCharacteristicsList` / `XddCharacteristic` | Optional `Category`, `Characteristics`; `Name` and `Contents` text groups |
| `XddStandardCompliance` | `Name`, `Range` (`International` / `Internal`), `Texts` |
| `XddPicture` / `XddTextResource` | Picture `Uri`, optional `Number`, `Texts`; dictionary `Language`, `Id`, `Uri` |
| `XddDeviceManager` | `Indicators`, `CombinedStates`, optional `ModuleManagement` |
| `XddLed` / `XddLedState` | LED `Colors`, optional `Type`, `Texts`, `States`; state `Id`, `State`, `Color`, optional `FlashingPeriod`, `ImpulseWidth`, `NumberOfImpulses`, `Texts` |
| `XddCombinedState` | `Texts`, `StateReferences` |
| `XddDeviceModuleManagement` | `Interfaces` or one `Module` (`XddDeviceModuleReference`) |
| `XddDeviceModuleInterface` | `Id`, `MaxChildren`, `UnusedSlots`, `MultipleChildren`, `Texts`, `SearchPath`, `ModuleTypes`, `ConnectedModuleIds` |
| `XddNetworkModuleManagement` | `Interfaces` or one `Module` (`XddNetworkModuleReference`) |
| `XddNetworkModuleInterface` | `InterfaceReference`, `Addressing` (`Auto` / `Manual`), `Ranges` |
| `XddModuleRange` | `Name`, `ModuleType`, hexadecimal `BaseIndex`, `MaximumIndex`, optional `MaximumSubIndex`, `SortMode`, `SortNumber`, optional `SortStep` |

Module management uses a schema choice: adding the first interface replaces a single-module declaration; assigning a non-null `Module` replaces the interface list. Typed collections support enumeration, `Add`, `Remove`, and `Clear`; they are `ICollection<T>`, not indexed lists. To move XML-backed content between documents, use an independent model copy; adding an already attached item can move its underlying XML node.

## ApplicationProcess Model Reference

### `ApplicationProcess`

| Property | Type | Description |
|----------|------|-------------|
| `ParameterList` | `List<ApParameter>` | Device parameters (mandatory when element is present) |
| `DataTypeList` | `ApDataTypeList?` | Complex data type definitions (arrays, structs, enums, derived types) |
| `FunctionTypeList` | `List<ApFunctionType>` | Function type definitions |
| `FunctionInstanceList` | `ApFunctionInstanceList?` | Function instances at ApplicationProcess level |
| `TemplateList` | `ApTemplateList?` | Parameter and allowed-value templates |
| `ParameterGroupList` | `List<ApParameterGroup>` | Parameter groups for HMI classification |

### `ApParameter`

| Property | Type | Description |
|----------|------|-------------|
| `UniqueId` | `string` | Unique XML ID |
| `Access` | `string` | `const`, `read`, `write`, `readWrite`, `readWriteInput`, `readWriteOutput`, `noAccess` |
| `Support` | `string?` | `mandatory`, `optional`, or `conditional` |
| `Persistent` | `bool` | Whether value persists after power failure |
| `Offset` | `string?` | Engineering-unit offset |
| `Multiplier` | `string?` | Engineering-unit multiplier |
| `LabelGroup` | `ApLabelGroup` | Multilingual names/descriptions |
| `TypeRef` | `ApTypeRef?` | Data type reference |
| `ActualValue` | `ApParameterValue?` | Current value |
| `DefaultValue` | `ApParameterValue?` | Default value |
| `SubstituteValue` | `ApParameterValue?` | Substitute value (used in fault states) |
| `AllowedValues` | `ApAllowedValues?` | Allowed values and/or ranges |
| `Unit` | `ApUnit?` | Engineering unit |
| `Properties` | `List<ApProperty>` | Vendor-specific additional properties |
| `VariableRefs` | `List<ApVariableRef>` | References to interface variables; scalar member paths resolved since v1.16.0 |
| `TemplateIdRef` | `string?` | Parameter-template reference |
| `AccessList` | `string?` | Additional access modes as space-separated tokens |

### `ApLabelGroup`

| Method/Property | Description |
|-----------------|-------------|
| `Labels` | Localized `label` elements |
| `Descriptions` | Localized `description` elements |
| `TextRefs` | External text resource references |
| `GetDisplayName()` | Returns first English label, or first available label; `null` if none |
| `IsEmpty` | `true` when no labels, descriptions, or refs are present |

### `ApDataTypeList`

| Property | Type | Description |
|----------|------|-------------|
| `Arrays` | `List<ApArrayType>` | Array type definitions |
| `Structs` | `List<ApStructType>` | Struct type definitions |
| `Enums` | `List<ApEnumType>` | Enum type definitions |
| `Derived` | `List<ApDerivedType>` | Derived type definitions |
| `IsEmpty` | `bool` | `true` when no types are defined |

---

## XDD/XDC vs EDS/DCF

The INI reader expands a `CompactSubObj` template into individual members. XDD and XDC
write those members explicitly and derive `subNumber` from the expanded set, including
sub-index `00h` and excluding `FFh`. The source model keeps its original INI count.

| Feature | EDS/DCF | XDD/XDC |
|---------|---------|---------|
| Format | INI text | XML |
| Standard | CiA DS 306 v1.4 | CiA 311 v1.1 |
| Object Dictionary | Yes | Yes |
| DeviceCommissioning | DCF only | XDC only |
| `ApplicationProcess` | Not present | Optional (§6.4.5) |
| Schema validation | n/a | Output tested against CiA 311 XSD; reads and writes do not automatically run full XSD validation |
| Round-trip | `AdditionalSections` plus `RemainingEntries` | Modelled elements, plus unmodelled content written back in the namespaces the CiA 311 schema requires |

### Check a conversion before writing

Call `GetWriteDiagnostics` on the **target** format before saving. For example, an
editor can show a list of losses before it offers to export an EDS as XDD.

```csharp
var model = CanOpenFile.Eds.ReadFile("device.eds");
var warnings = CanOpenFile.Xdd.GetWriteDiagnostics(model);
foreach (var warning in warnings)
    Console.WriteLine($"{warning.Kind} {warning.Path} {warning.Message}");
if (warnings.Count == 0)
    CanOpenFile.Xdd.WriteFile(model, "device.xdd");
```

The same method is available on `Eds`, `Dcf` and `Xdc`. It returns a read-only
list of `EdsDcfNet.Diagnostics.WriteDiagnostic`. `Omitted` identifies data with
no writer mapping. `Reduced` identifies a less specific mapping, such as a
TPDO-only flag becoming a Boolean. Paths use zero-based list positions, section
names, hexadecimal dictionary indexes or locations in retained XML.

- XDD/XDC report each INI module and tool (including its child sections), connected
  modules, additional sections, unmapped entries, object links, directional access
  and INI-specific file, commissioning and safety fields. Dynamic channels report
  the optional address difference and access modes that XML reduces. XDC reports a
  node-ID and a baud rate that the DCF does not state, because the XDC writer states them. CiA 311 module management
  describes different data from the CiA 306 module lists.
- EDS/DCF report the application process, extra order numbers and versions,
  supported 100 kbit/s and automatic rates, XML-specific features, references,
  retained profile content such as vendor texts, and extra object attributes.
  The first order number and one numeric firmware version can survive through
  `OrderCode` and `RevisionNumber`. The check compares the actual scalar values.
  A configured 100 kbit/s commissioning rate can still be written to DCF.
  An automatic commissioning rate, a network number above 32 bits and separate
  network profile file attributes are reported while the XML writer still uses
  their retained values. The check also covers non-default baud preferences,
  oversized object flags and channel offsets, bit alignment and channel limits
  that cannot be derived from the index range.

The check inspects the current model without changing it. It covers these known
format differences. It does not validate the document, predict every spelling or
default change, or recover data discarded during parsing. Use read diagnostics for
input repairs. Existing write calls keep their behavior.

---

## Full XDD Workflow Example

```csharp
using EdsDcfNet;

// 1. Read XDD
var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");

Console.WriteLine($"Device: {xdd.DeviceInfo.ProductName}");
Console.WriteLine($"Objects: {xdd.ObjectDictionary.Objects.Count}");

// 2. Check ApplicationProcess
if (xdd.ApplicationProcess is { } ap)
{
    Console.WriteLine($"Parameters: {ap.ParameterList.Count}");
    foreach (var param in ap.ParameterList)
    {
        Console.WriteLine($"  {param.LabelGroup.GetDisplayName() ?? param.UniqueId}");
    }
}

// 3. Convert to XDC (node-specific configuration)
var xdc = CanOpenFile.Eds.ConvertToDcf(xdd, nodeId: 5, baudrate: 500, nodeName: "MySensor");

// 4. Write as XDC
CanOpenFile.Xdc.WriteFile(xdc, "device_node5.xdc");

// or as DCF (interoperable with EDS/DCF tools)
CanOpenFile.Dcf.WriteFile(xdc, "device_node5.dcf");
```

---

## File version, identity, and feature flags (v1.15.0)

`fileVersion` is a free `xsd:string`. `EdsFileInfo.FileVersion` holds the major component when the text starts with a number, or stays at its default when no number can be derived. Anything that is not the plain decimal spelling of that byte is kept in `FileVersionText` and written back while `FileVersion` is unchanged. Strict mode does not reject the text; it reports `XDD_FILE_VERSION_MAJOR_MINOR` or `XDD_FILE_VERSION_NOT_NUMERIC`. A present but empty `fileVersion` is kept. EDS and DCF writers ignore `FileVersionText`.

`DeviceInfo.OrderNumbers` (`DeviceOrderNumber.Value`, `ReadOnly`, default `true`) is the ordered list of `orderNumber` elements. While it is not empty the XDD/XDC writer emits that list and `OrderCode` affects only EDS/DCF. `DeviceInfo.Versions` (`DeviceVersion.Type` of `Software` / `Firmware` / `Hardware`, `Value`, `ReadOnly`) is the ordered `version` list. While it is not empty, `RevisionNumber` does not affect XDD/XDC output. An unknown `versionType` is `XDD_UNKNOWN_VERSION_TYPE`.

Feature flags that have no EDS/DCF key, all on `DeviceInfo`: `SelfStartingDevice`, `SdoRequestingDevice`, `FlyingMaster`, `SdoManager`, `ConfigurationManager`, `LayerSettingServiceMaster`. The INI writers do not emit them.

`[Comments]` lines round-trip as XML comments. A line that is not valid in XML, or whose number is outside 1..65535, is left out of an unvalidated XDD/XDC write and reported as `XDD_COMMENT_LINE_NOT_REPRESENTABLE` on a validated write.

The reader places object 1018h in `MandatoryObjects`, consistent with `CanOpenValidationOptions.RequireMandatoryEntries`.

File times are written as `xsd:time`. A required attribute that the model cannot fill (for example an empty `fileCreationDate`) is omitted; a validated XDD/XDC write reports `XDD_FILE_CREATION_DATE_MISSING`, `XDD_FILE_DATE_INVALID`, or `XDD_FILE_TIME_INVALID`. `objFlags` is `xsd:hexBinary`, normally emitted with at least four hex digits (bits 0..2 defined, bits 3..31 reserved: `XDD_OBJ_FLAGS_RESERVED_BITS`). Since v1.16.0, object and sub-object flags are mapped alike. Even-length hex text too large for `uint` stays preserved while `ObjFlags` is unchanged (`XDD_OBJ_FLAGS_EXCEEDS_UINT32`); odd-length input is tolerated only in lenient mode, and signs or `0x` prefixes are invalid.

## `uniqueIDRef` (v1.15.0)

`CanOpenObject.UniqueIdRef` and `CanOpenSubObject.UniqueIdRef` hold the CiA 311 `uniqueIDRef`. When the object omits `dataType`, `lowLimit`, `highLimit`, `accessType`, or `defaultValue`, the reader fills them from the referenced `ApplicationProcess` parameter: a direct simple type or `dataTypeIDRef`, `access`, `defaultValue`, one unambiguous `allowedValues` range, and `label` for `ParameterName` only when `name` is missing. An attribute that is present on the object wins. `noAccess` is not copied onto `AccessType`. Since v1.16.0, indirect `variableRef` and `templateIDRef` chains are followed as described below. A reference that does not match a parameter is `XDD_UNRESOLVED_UNIQUE_ID_REF`.

The writer emits `uniqueIDRef` again only while a parameter with that id still exists. While the reference is emitted, `dataType`, limits, `accessType`, and `defaultValue` are omitted when they still match that parameter.

### Indirect references (v1.16.0)

Resolution follows nested function-instance paths to interface variables, parameter-template chains, and allowed-values templates. `ApParameterTemplate.TemplateIdRef` links templates. `ApVariableRef.MemberRefs` is the ordered `ObservableCollection<ApMemberRef>` path through structure members (`UniqueIdRef`) and array elements (`Index`, `long?`). The older `MemberRef` property remains an alias for the last path segment; assigning it replaces that segment, and assigning `null` clears the path.

Object attributes still take precedence. A parameter's direct type takes precedence over an indirect type. An interface variable's default/range takes precedence over the parameter's; parameter values and nearer templates take precedence over more distant template values. Declaration/component initial values can provide a scalar default when no explicit default is available.

Projection requires a single scalar target. Whole arrays/structures, multiple packed variables, ambiguous IDs, invalid member paths or array bounds, dangling links, and cycles are not flattened into a scalar. Array-member defaults never use a composite initializer for the whole array. Failed indirect resolution reports `XDD_UNRESOLVED_INDIRECT_UNIQUE_ID_REF` in lenient mode, leaving the affected metadata unset; strict reads throw `EdsParseException` with that code. The old `XDD_UNIQUE_ID_REF_INDIRECT` constant is retained for compatibility and is no longer emitted.

The writer preserves the complete reference/member path. It compares OD metadata against the current resolved parameter projection to decide which redundant attributes it can omit.

## dynamicChannel (v1.15.0)

See [Reading EDS Files](reading-eds-files.md#dynamic-channels-v1150). On XDD/XDC, `accessType` is `readOnly`, `writeOnly`, or `readWriteOutput`. Lenient mode also accepts the EDS short forms; strict mode rejects them. `addressOffset` is `xsd:hexBinary` with no fixed length. A value that does not fit in 32 bits is reported (`XDD_ADDRESS_OFFSET_EXCEEDS_UINT32`) and left at 0 in both modes; the original text is kept until `PPOffset` changes.

## Other XDD/XDC write behavior (v1.15.0)

- Elements are placed in the namespaces the CiA 311 schema requires (`http://www.canopen.org/xml/1.1`, prefix `co` on the document element). Unmodelled content is written back with the names it had when read.
- A model with no `DeviceFunction` is written as the smallest schema-valid one: one characteristic named "Product name" (language `en`) whose content is `DeviceInfo.ProductName`. The reader recognizes exactly that content and does not keep it, so a later change of `ProductName` is what gets written next.
- Enum values are written after the type's labels and before its simple-type element. Nested parameter groups are written before `parameterRef` children.
- A read follows a BOM when one is present; otherwise the encoding in the XML declaration. Set `CanOpenFileOptions.Encoding` to override the declaration. `CanOpenWriteOptions.NewLine` is the line ending between elements.

---

## XML preservation and validation (v1.16.0)

- Additional `ISO15745Profile` elements are retained whole, including profile headers, attributes, and contents. They are not interpreted as additional device models.
- Comments and processing instructions between modeled elements retain an anchor before the following element. If that element disappears, the node is appended instead of dropped. Formatting-only whitespace and byte-for-byte XML serialization are not preserved.
- Device- and network-profile file metadata can differ. The original network value is retained until the corresponding shared `FileInfo` field changes; an intentional change is then applied to both profiles.
- Validated XDD/XDC writes check lexical values in the application process and emitted references: IDs/IDREFs, language tags, URI values, access/support/type enums, array numeric bounds, and preserved numeric values. Failures use `XDD_LEXICAL_VALUE_INVALID`. These are selected checks, not a full schema-validation pass.
- `CanOpenWriteOptions.ValidationOptions` also works for XDD/XDC when `ValidateBeforeWrite` is enabled. XML writes apply shared options (`CheckSubNumberCount`, `CheckValueRanges`, `RequireMandatoryEntries`, `CheckObjectListRanges`) and omit INI-only text/list checks. EDS/DCF checks remain available when writing the same model as INI.

## Error Handling

```csharp
using EdsDcfNet.Exceptions;

try
{
    var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");
}
catch (EdsParseException ex)
{
    Console.WriteLine($"Parse error: {ex.Message}");
    Console.WriteLine($"Section: {ex.SectionName}");
}
catch (FileNotFoundException ex)
{
    Console.WriteLine($"File not found: {ex.FileName}");
}
```

---

## See Also

- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [Working with CPJ Files](working-with-cpj-files.md)
- [API Reference](api-reference.md)
- [Error Handling](error-handling.md)

## CANopen FD XML

The FD reader selects the CiA 1311-1 namespace and the two qualified profile types.
For a new device, set `DeviceInfo.Fd`, its bitrate combinations, the file creation
date and a file name such as `1234ABCD_Probe.xdd` for vendor 0x1234ABCD.
Use UTF-8 for byte output. Strict or schema-checked FD file and stream input
requires UTF-8 with or without a BOM and a matching encoding declaration
when present. Tolerant import and classic decoding are unchanged.
`ReadString` accepts decoded text and cannot verify its original bytes.
On successfully decoded input, `EdsParseException.Code` distinguishes a
forced non-UTF-8 decoder (`XDD_FD_ENCODING_OVERRIDE`), a conflicting byte
signature (`XDD_FD_ENCODING_SIGNATURE`) and an incompatible XML declaration
(`XDD_FD_ENCODING_DECLARATION`). Invalid byte sequences still fail earlier
with `INVALID_ENCODED_BYTES`. Set `DeviceCommissioning.FdBitrateIndex` for a configured
node. Code `21` selects the base combination 500/2000 kbit/s. A profile can override it.

To commission an FD XDD, read the description directly into the XDC model.
The XML reader accepts an uncommissioned description. The INI conversion
`CanOpenFile.Eds.ConvertToDcf` cannot represent the FD bitrate selection.

```csharp
var node = CanOpenFile.Xdc.ReadFile("1234ABCD_Probe.xdd");
node.FileInfo.FileName = "Probe.xdc";
node.DeviceCommissioning.NodeId = 7;
node.DeviceCommissioning.FdBitrateIndex = 21;
node.DeviceCommissioning.NetNumber = 1;
CanOpenFile.Xdc.WriteFile(node, node.FileInfo.FileName);
```

Read and edit FD-specific metadata on `DeviceInfo.Fd`. `DeviceClass` accepts
`compact`, `modular` or `configurable`. `SupportedLanguages` holds the XML
token list, for example `"en de-DE"`. The identity fields `DeviceType`,
`VersionInfo` and `BuildDate` are optional strings. Use an XML date such
as `"2024-02-29+03:00"` to retain the time zone. Set an optional field to
`null` to remove it. An empty version string keeps the element present.

`DeviceInfo.Fd.MasterCapable` and `DeviceInfo.SimpleBootUpMaster` represent
the independent `masterCapable` and `masterStartUpCapable` flags. The
compatibility comparison also reports changes to `MaxParallelSessionsUsdo`.

Full writes retain the original profile as a template. Use `UpdateString` for targeted
changes that should also retain formatting. Switching protocols in an update or
writing a configured value to an FD XDD raises a write exception.

### FD profile identity

Strict parsing, validated output and strict export check both profile
headers and both body declarations (CiA 1311-1 Tables 7–8). An explicit
`formatName` must be `CANopen FD`. The ProfileTechnology element accepts
`CANopen FD` and the Annex B spelling `CANopenFD`. The device header uses
`Device`. The network header accepts `CommunicationNetwork` and the
`Device` variant found in Annex B and all eight pinned originals.
The qualified body type determines which profile is being read.
ISO15745Part and ISO15745Edition must be positive integers. Annex A does
not fix either to the example value 1. These checks do not certify a
particular ISO edition. Tolerant reads and compatible edits preserve the
imported header text.

### FD language tags

CiA 1311-1 §§5.2.3–5 restrict the XML language syntax. Strict reads,
validated writes and strict export require two ASCII letters and an optional
two-letter country suffix separated by a hyphen, such as `de-AT`. The
check covers both labels and descriptions in vendor information and
capability groups. It checks syntax without consulting an ISO registry.

The device's optional `supportedLanguages` list uses the same grammar.
When supplied, it must cover the text languages. Matching ignores case.
A neutral declaration such as `en` covers `en-GB`. A regional declaration
covers that region only. Extra declarations are allowed. Update the list
when adding translations. Tolerant import and compatible edits preserve
legacy tags without rewriting the list.

Generated vendor and capability labels use the first declared language,
including its region if given. Without a declaration they default to `en`.
Existing language tags stay unchanged.

### FD metadata round-trip matrix

CiA 1311-1 §§5.2–5.5 and Annex A define the XML slots below. Full writes
project the model onto its private template. Compatible updates patch the
original text and verify the result. Canonical and strict exports accept
XML, so pass the updated XML to export an edit. Strict export additionally
requires a clean structural and model check and any supplied schema.

| XML fields | Model and editing | Write, compatible update and export |
|---|---|---|
| ProfileIdentification, ProfileRevision, ProfileName and ProfileSource in each ProfileHeader | CanOpenFdMetadata.GetHeaderText and SetHeaderText on an imported document | Independent by body type, including empty strings. No propagation to FileInfo, product names or the other header |
| ProfileDate, AdditionalInformation | CanOpenFdMetadata.GetOptionalHeaderText and SetOptionalHeaderText | Independent XML date and anyURI, inserted in Table 8 order before the reference. Null removes an unannotated field |
| ProfileClassID, ISO15745Reference (ISO15745Part, ISO15745Edition, ProfileTechnology) and IASInterfaceType | Preserved in the imported template only | Retained independently, including namespace bindings. New documents synthesize both headers |
| ProfileBody type, formatName, formatVersion | FD reader selects the protocol. FormatVersion is fixed | Original declarations retained, including omitted defaults |
| fileName, fileCreator, fileModifiedBy, fileVersion | FileInfo.FileName, CreatedBy, ModifiedBy, FileVersion and FileVersionText | Deliberate edits reach both bodies. Compatible no-op keeps legacy names. Canonical export replaces both names |
| fileCreationDate, fileCreationTime, fileModificationDate, fileModificationTime | Corresponding FileInfo date and time properties | Keep independent network spellings until edited. Invalid replacement dates or times fail |
| deviceClass, supportedLanguages | DeviceInfo.Fd.DeviceClass and SupportedLanguages | Token lists retained, null removes the attribute |
| vendorID, productCode, revisionNumber | DeviceInfo.VendorNumber, ProductNumber, RevisionNumber | Numeric projection preserves readOnly and annotations. Classic order and version lists are rejected |
| deviceType, versionInfo, buildDate | DeviceInfo.Fd properties above | Individual edits preserve annotations. Removing annotated content fails |
| deviceName, vendorInfo, DeviceFunction/capabilities, label and description (lang, URI) | ProductName, VendorName, Fd.Capabilities and CanOpenFdMetadata.GetTexts/SetText by language entry and occurrence | Compatible updates preserve translations. Canonical export reduces a legacy deviceName to its first label with a Reduced diagnostic. Unsupported mixed content blocks export |
| readOnly on vendorID, vendorInfo, productCode, revisionNumber, deviceName, deviceType and versionInfo | CanOpenFdMetadata.GetIdentityReadOnly and SetIdentityReadOnly on existing XML fields | Explicit true or false is editable. Null removes the attribute and restores the schema default true. This is a downstream UI hint. Annex A provides no such slot for buildDate or capabilities, nor a serialNumber element |
| networkVariableChannelNumber and networkVariableChannels | DeviceInfo.DynamicChannelsSupported and DeviceInfo.Fd.Channels | Count is independent. Channel identity follows startIndex, including on reorder. Removing or rekeying an annotated channel fails. Removing the last channel moves container comments and processing instructions to ApplicationLayers. Other container extensions block removal |
| dataType, startIndex, endIndex, maxNumber, addressOffset, byteAlignment, accessUSDO, accessPDO, accessSRDO | CanOpenFdChannel and Access | Values and omitted alignment survive round trips. Element-only attributes and Boolean hints fail on channels |
| CANopenFDObjectList, CANopenFDDataObject (index, objectType, dataType, name) | ObjectDictionary.Objects, ObjectType, DataType and ParameterName | Objects matched by index. Changing the index changes identity |
| CANopenFDDataElement (subIndex, name, dataType, accessUSDO, accessPDO, accessSRDO, modification, unit) | SubObjects, ParameterName, DataType and FdAccess. For a scalar, FdAccess.ElementName retains the separate 00h name | Sub-index selects the member. Scalar 00h projects onto the parent. FFh remains separate |
| lowLimit, highLimit, defaultValue, actualValue, denotation, paramRefd, objFlags | LowLimit, HighLimit, DefaultValue, ParameterValue, Denotation, ParamRefd and ObjFlags | XDC-only actual values, denotations and references are reported by GetDescriptionLosses before conversion to XDD |
| dummyUsage and dummy entry | ObjectDictionary.DummyUsage | Compatible edits retain legacy Dummy0001. Canonical export reports its omission |
| TransportLayers, PhysicalLayer, Bitrates, supportedBitrates (bitratesIndex, baseClock, bitratesIndexInfo) | DeviceInfo.Fd.Bitrates with Index, BaseClock and Info | Pair identity is index plus base clock. Keep advertised pairs separate from commissioning |
| CANopenFDGeneralProperties (granularity, nrOfRxPDO, nrOfTxPDO, maxParallelSessionsUSDO) | DeviceInfo.Granularity, NrOfRxPdo, NrOfTxPdo and Fd.MaxParallelSessionsUsdo | Full writes project these counts independently of the object list |
| startUpSlave, groupMessaging, layerSettingServiceSlave | DeviceInfo.SimpleBootUpSlave, GroupMessaging and LssSupported | Omitted flags remain implicit until set |
| CANopenFDMasterFeatures (masterCapable, masterStartUpCapable, flyingMaster, configurationManager, layerSettingServiceMaster) | DeviceInfo.Fd.MasterCapable, DeviceInfo.SimpleBootUpMaster, FlyingMaster, ConfigurationManager and LayerSettingServiceMaster | The template can retain an existing master group with explicit false values |
| deviceCommissioning (nodeID, nodeName, nodeRefd, networkID, networkName, networkRefd, actualBitrates, master) | DeviceCommissioning.NodeId, NodeName, NodeRefd, NetNumber, NetworkName, NetRefd, FdBitrateIndex and CANopenManager | XDC only. Canonical export reports omitted legacy clock and bitrate annotations and a removed unset commissioning group |

The container and profile wrappers, body types, class identifiers, reference
part, edition and technology select or describe the format. They remain
structural metadata. The repeated IASInterfaceType list is preserved in
document order without a typed collection editor. ProfileHandle is a schema
type with no insertion point in these two headers. Namespace declarations,
comments, processing instructions and unmodelled vendor content are carried
by the template. There is no general XML fragment editor. Compatible
updates are the way to preserve unrelated source spelling.

Use `GetOptionalHeaderText` and `SetOptionalHeaderText` for `ProfileDate`
and `AdditionalInformation`. The latter accepts relative references and
never retrieves the resource. Omission returns null. Pass null to remove
an unannotated field. Empty URI text is a present value. Duplicate or
nested fields are ambiguous. Removing an annotated field throws before
the model changes. Namespace declarations alone do not prevent removal.
Updating text keeps attached comments and CDATA. In a legacy header,
insertion uses the first following field in Table 8 order or appends
when none exists. It leaves missing or repeated references for strict
validation to report.
Edits use XML text semantics, including line-ending normalization.

For example, edit the network revision and the device date independently (CiA 1311-1 Table 8).

```csharp
var model = CanOpenFile.Xdc.ReadString(xml);
CanOpenFdMetadata.SetHeaderText(model.DeviceInfo,
    CanOpenFdProfileKind.CommunicationNetwork, "ProfileRevision", "2");
CanOpenFdMetadata.SetOptionalHeaderText(model.DeviceInfo,
    CanOpenFdProfileKind.Device, "ProfileDate", "2024-02-29Z");
var edited = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
```

The header API selects the profile by its qualified body type. It requires
one header. Required text fields must already exist in the FD namespace. It rejects
ambiguous or nested content before changing the template. Comments, processing
instructions, local namespace bindings and unrelated foreign extensions survive.
A compatible no-op returns the original text. Full writes and canonical exports
may reformat XML. Neither a header edit nor retaining a foreign extension counts
as a loss. Schema checks may still reject extensions. Only canonical export
returns a list of known losses, such as a reduced legacy device name.
See `CanOpenFdHeaderTests` and the [metadata edit and loss tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdMetadataAuditTests.cs).

### Structural and schema checks

`StrictParsing` checks mandatory FD profile headers, device functions, rates and
commissioning attributes before model defaults can hide missing fields.
`CanOpenWriteOptions.Validated` also checks the output structure, including the
actual text returned by `UpdateString`. The built-in checks cover FD element
order and cardinality, unexpected fields and attributes, misplaced text,
calendar fields, identity `readOnly` flags and the 255-element limit per
object. A tolerant read can still retain all 256 addresses.

The checks leave extensions in foreign namespaces opaque. The local
schemas remain necessary for full Annex A validation, including foreign
extensions, XML Schema instance attributes and simple type restrictions
such as the permitted IAS interface identifiers. Strict export checks
the canonical candidate. Strict reading checks the original input.

```csharp
var schema = EdsDcfNet.Validation.CanOpenFdSchema.Load(schemaDirectory);
var read = new CanOpenFdReadOptions { Schema = schema, StrictParsing = true };
var write = new CanOpenFdWriteOptions { Schema = schema, ValidateBeforeWrite = true };
var config = CanOpenFile.Xdc.ReadFile("Probe.xdc", read);
CanOpenFile.Xdc.WriteFile(config, "Probe.xdc", write);
schema.Validate(normalizedXml);
```

For mixed classic and FD batches, set `CanOpenFdReadOptions.ApplyToFdOnly`
to true to limit strict parsing and schema validation to FD XML. The checker
uses this option for `--fd-strict` and `--fd-schema <directory>`. MCP
`validate_file` accepts `fdStrict` and `fdSchema`, using the server's
`CIA1311_DIR` for the latter. In both tools schema selection implies strict
mode and cannot be combined with FD compatibility.

The compiled schema is reusable. The loader reads only the five expected files
from a trusted directory and never follows external schema locations. Schema
validation runs on the input before legacy normalization and on output before
writing. It can be enabled independently of strict parsing and model validation.
Omit the schema for tolerant legacy imports and validate the exported XML instead.
Standalone validation uses the library's default XML size and nesting limits.

For local schema checks use a separate licensed copy of the five Annex A schemas
with `xmllint --nonet --noout --schema "$CIA1311_DIR/CANopenFD_Base.xsd" file.xdc`.
To exercise generated and updated XDD and XDC documents against the same
schemas, set `CIA1311_DIR` to the absolute path of the FD schema directory
and run the following command from the repository root.

```bash
dotnet test tests/EdsDcfNet.Tests -c Release -f net10.0 --filter FullyQualifiedName~CanOpenFdSchemaTests
```

The prefixed thermal monitor fixture runs without local schemas. Only the
Annex A test is skipped when the variable is unset. A configured directory
with a missing or invalid schema fails the test. Keep the CiA 311 and
CiA 1311-1 schema directories separate.

The informative Annex B example differs in identity element order, uses
`clockVal` in place of `baseClock`, and includes odd-width hex values.
The tests use synthetic data. The schemas and specifications are excluded from
the repository pending verification of redistribution rights.

### Editing an older FD file in place

Use `UpdateCompatibleString` on Xdd or Xdc with a model read from the same
source. It verifies the edited XML by reading it back. Existing nonstandard
file names, missing creation dates, legacy Dummy0001 declarations and objects
with all 256 subindices can survive an unrelated edit. Introducing these
conditions or removing a valid creation date still fails. This operation
preserves the source dialect and does not certify conformance.

```csharp
var node = CanOpenFile.Xdc.ReadString(original);
node.ObjectDictionary.Objects[0x1017].ParameterValue = "500";
var edited = CanOpenFile.Xdc.UpdateCompatibleString(original, node);
```

### Exporting an older FD file

Use `ExportCanonicalString` on Xdd or Xdc with the source XML and a new
embedded file name. The method reads a private model. It normalizes legacy
attribute names and identity order and sets the name on both profile bodies.
Inspect `ImportDiagnostics` for reader repairs and `Losses` for reductions
before saving. These include flattening device name labels, removing a
reserved Dummy0001 declaration and dropping the old commissioning hints
`clockValActual` and `bitratesIndexActualInfo`. When an unset commissioning
element would be omitted, `Losses` lists `deviceCommissioning` for the whole
element, including any vendor attributes and children. Comments and
processing instructions inside `deviceName` move in front of it, so they never
become part of the name. Comments from an empty dummy list move to its parent.
Mixed device name content
and additional content on Dummy0001 block export.

```csharp
var result = CanOpenFile.Xdd.ExportCanonicalString(editedXml, "1234ABCD_Device.xdd");
foreach (var loss in result.Losses)
    Console.WriteLine($"{loss.Path} {loss.Message}");
```

The exporter preserves PDO mappings, node-relative defaults such as `$NODEID+0x200`
and the spelling of values and limits. For example, a REAL32 default of `0`
is retained. Even with an empty `Losses` list, strict reading rejects it
because the decimal point is missing. Legacy visible text and file references
with unescaped spaces or non-ASCII characters can also prevent strict re-import.
A document can pass Annex A and still require
a tolerant reader or have communication profile errors. Check the resulting
`Xml` separately against the local schemas and validate the model.

### Strict FD export

Use `ExportStrictString` on Xdd or Xdc to check the canonical candidate before
saving. The operation imports into a private model and returns XML only if
strict re-import, model validation and the optional offline schema check pass.
The two- and three-argument calls keep profile checks and extra roles
disabled. To add them, pass a fourth argument of type
`CanOpenValidationOptions`. Pass null for the schema if it is unavailable.
No reference is opened or node-relative value substituted.

```csharp
var checks = new CanOpenValidationOptions
{
    CheckFdProfiles = true,
    FdRoles = CanOpenFdRoles.Time | CanOpenFdRoles.EmcyProducer
};
var result = CanOpenFile.Xdc.ExportStrictString(editedXml, "Device.xdc", schema, checks);
foreach (var warning in result.ModelWarnings)
    Console.WriteLine($"{warning.Code} {warning.Path} {warning.Message}");
foreach (var blocker in result.Blockers)
    Console.WriteLine($"{blocker.Stage} {blocker.Code} {blocker.Path} {blocker.Message}");
if (result.Xml is string xml && result.Losses.Count == 0)
    File.WriteAllText("Device.xdc", xml, new UTF8Encoding(false));
```

Select roles only if the device implements those services. A nonzero
`FdProfileOverride` also enables profile checks. Unknown or missing editions
produce non-blocking `FD_PROFILE_UNSUPPORTED` findings in `ModelWarnings`.
Profile and role errors block export at the Model stage with the original
code and path. Strict export rejects `FdCompatibility`, unknown role bits
and zero profile overrides. Classic validation switches have no effect.

A failure at import or canonicalization stops the operation. For malformed XML,
the import blocker includes the XML parser's reason and the line and position
when available. Once a candidate
exists, the result retains its losses and the original import diagnostics even
when `Xml` is null. A syntax failure triggers a tolerant diagnostic read to
collect model errors with their paths. Check the blocker stage to distinguish
these errors from the first strict reader or schema failure. Review losses
before accepting an export, even when there are no blockers.

### Importing older CANopen FD exports

The default XDD and XDC readers accept several conventions used by older FD
tools. Use `ReadFileWithDiagnostics` to see which fields the reader interpreted.
Set `StrictParsing` to reject these representations with an `EdsParseException`.

```csharp
var imported = CanOpenFile.Xdd.ReadFileWithDiagnostics(path);
foreach (var diagnostic in imported.Diagnostics)
    Console.WriteLine($"{diagnostic.Code} {diagnostic.Path} {diagnostic.Message}");

// Use this instead when legacy syntax must fail the import.
var strict = new CanOpenFileOptions { StrictParsing = true };
var description = CanOpenFile.Xdd.ReadFile(path, strict);
```

- `XDD_OBJ_FLAGS_ODD_HEX_LENGTH` reports a leading zero added to an odd
  number of hexadecimal digits in `objFlags`. The limit remains eight digits.
- `XDD_LEGACY_ATTRIBUTE` reports legacy names, a nested device name label,
  a single-digit bitrate index in a legacy network, or an inferred object type.
  The reader maps `clockVal` to `baseClock` and `CANopenFDGeneralFeatures` to
  `CANopenFDGeneralProperties`. In XDC files it maps `bitratesIndexActual`,
  `netNumber`, `netName` and `netRefd` to their current equivalents.
  `clockValActual` and `bitratesIndexActualInfo` remain in the XML template.
  Conflicting old and current names fail in both modes.
- Only a legacy network enables recovery of counted groups exported as VAR.
  The reader requires an UNSIGNED8 count at 00h and an entry at 01h. It
  infers RECORD for recognized record types or mixed member
  types, and ARRAY otherwise. Check the diagnostics before relying on an
  inferred type. A legacy `Dummy0001` entry is retained for inspection.
- An UNSIGNED32 default such as `$NODEID+0x180` stays in the model as text.
  Pass a node ID to evaluate it, for example
  `dictionary.GetParameterValue<uint>(0x1800, 1, nodeId: 7)`.
  Configured values and limits still require ordinary FD values.

Reading an export does not certify conformance. Validation can still report
reserved types, node ID zero or nonstandard values. A file may need corrections
before it can be written. Use `UpdateCompatibleString` for targeted edits
and `ExportCanonicalString` to normalize supported legacy spellings.

The optional eight-file import test uses `EDS_DCF_FD_SAMPLES` as the root
of the `PEAK/`, `NXP-SDK/` and `CANopenMagic/` directories. Exact filenames
are listed in `CanOpenFdVendorImportTests.Samples`. The files are external.
Without the variable the vendor cases skip and synthetic regression tests still run.
Set both variables to run the full roundtrip checks with the licensed schemas.

```bash
export EDS_DCF_FD_SAMPLES=/path/to/samples
export CIA1311_DIR=/path/to/annex-a
dotnet test tests/EdsDcfNet.Tests -c Release -f net10.0 --filter FullyQualifiedName~CanOpenFdVendor
```

The six XDD and two XDC inputs exercise import, strict rejection, semantic
validation, no-op updates and an edit of 1017h. Tests compare all characters
outside the changed value. They export both the original and the edit, verify
device information, objects, subobjects, commissioning and retained errors,
then require a second export to reproduce the first. With `CIA1311_DIR` set,
the tests also require the original to fail Annex A and both exports to pass.
These XDC examples are independent of the six XDD files. See the
[conformance matrix](canopen-fd-conformance.md) for the separate PEAK
commissioning experiment, sources and independent XML checks.

### Commission an FD description

```csharp
var eds = CanOpenFile.Xdd.ReadString(xml);
var device = CanOpenFdConverter.Commission(eds, "Station.xdc", nodeId: 7,
    bitrateIndex: 21, networkId: 1);
device.ObjectDictionary.Objects[0x1017].ParameterValue = "250";
var xdc = CanOpenFile.Xdc.WriteToString(device);
var losses = CanOpenFdConverter.GetDescriptionLosses(device);
// After reviewing losses and keeping the XDC, explicitly discard configuration.
var restored = CanOpenFdConverter.ToDescription(device,
    $"{device.DeviceInfo.VendorNumber:X8}_Station.xdd", discardConfiguration: true);
```

CiA 1311-1 Table 29 limits node names to 246 XML characters, network names
to 243 and both reference designators to 249. Supplementary characters count
once. Both validation modes report `FD_ATTRIBUTE` for violations or a network
ID outside 0–255. Empty names and absent optional references are permitted.

Choose node 1–127 and an advertised index. Label `21` means decimal 21,
a label such as `AF` means 175. The index is independent of classic baudrate.
The converter copies device identity and 1018h, defaults and permissions.
Review the model with `CanOpenFile.Validate` before deployment. Commissioning
does not assign a physical serial number or derive actual values from defaults.

The loss list covers the whole commissioning block including retained XML,
and each configured value, denotation and reference by address. Even an empty
actual value counts. Conversion refuses any such loss by default. Keep the
original file for source formatting, legacy spellings and extension data.
Legacy inputs with unsupported dummy entries may require `ExportCanonicalString`
first. Review its losses, read the exported XML and supply any missing required
metadata such as a creation date before commissioning. Invalid names raise
argument exceptions. A model that cannot be projected raises `XdcWriteException`
for commissioning or `XddWriteException` for the reverse conversion.
FD models cannot be written as CiA 306 EDS or DCF or commissioned via
`CanOpenFile.Eds.ConvertToDcf`.

### FD semantic validation

Validation defaults to conformance checks, independently of `StrictParsing`.
For older exports, pass `new CanOpenValidationOptions { FdCompatibility = true }`
to `CanOpenFile.Validate`. Empty or whitespace-only limit placeholders on
nonnumeric entries are treated as absent. Populated limits still fail, as do
forbidden attributes on a DOMAIN payload. Validation leaves the XML values
and the behavior of `CanOpenWriteOptions.Validated` unchanged.

Compatibility mode also evaluates recognized UNSIGNED32 `$NODEID+0x…`
defaults against their limits. An XDC uses its valid node ID. For XDDs and
unassigned nodes, the checks cover IDs 1 through 127. PDO communication
COB-IDs are checked even when an actual value overrides a factory default.
CiA 1301 v1.1.0 requires bit 30 to be clear for TPDOs. The observed legacy
templates below produce a warning instead of an error in compatibility mode.
RPDOs ignore that bit. Formulas in limits
and actual values remain invalid.

```csharp
var model = CanOpenFile.Xdc.ReadFile("legacy.xdc");
var issues = CanOpenFile.Validate(model, new CanOpenValidationOptions { FdCompatibility = true });
```

The same mode is available through `edsdcf-check --fd-compatibility` and
the `fdCompatibility` argument of MCP `validate_file`. All three keep the
source types intact. Reader diagnostics are separate from validation results.

| Finding | Default and Strict | FD compatibility |
|---|---|---|
| Type 0001h on a Boolean entry | Error | Warning, with an error for an invalid value |
| Unassigned XDC node ID 0 | Error | Warning |
| Zero identity entry (1018h:01–04) | Error | Warning unless identity fields disagree |
| Node ID above 127 | Error | Error |
| Reserved object index | Error | Error |
| Object or element name outside the CiA 1301 alphabet | Error | Warning |
| Recognized node-relative default | Syntax error in model validation | Validate the resolved values |
| Representable legacy numeric spelling in a value or limit (e.g. REAL32 `1e3` or UNSIGNED16 `0XFF`) | Error | Warning, range checks still apply |
| Malformed or out-of-range numbers | Error | Error |
| Non-ASCII VISIBLE_STRING such as `Gerät` or `22 °C` | Error | Warning for XML text without control characters |
| Otherwise valid OCTET_STRING or DOMAIN file reference with spaces or printable non-ASCII characters, e.g. `file:my file.bin` or `file:Gerät.bin` | Error | Warning |
| Control characters, malformed escapes, invisible formatting characters in file references and invalid hex values | Error | Error |
| Invalid PDO COB-ID | Error for a numeric identifier | Error except for [observed v1.0 TPDO templates](canopen-fd-conformance.md#audit-of-the-23-legacy-communication-findings), which warn |
| Communication modification flag mismatch or missing direction declared as accessPDO=no | Error | Warning |
| Empty self-typed VAR at 0002h–0007h in a consistent 51500100h XDD | Error | Warning |
| Manufacturer RECORD with type 00h in a consistent 51500100h XDD | Error | Warning |
| Zero 1019h or complete type 00h history at 1031h in a consistent 51500100h XDD | Error | Warning |
| Incorrect USDO permissions such as read-only 1011h:01 or 1015h | Error | Error |

A warning about an unassigned node does not make the file ready for
commissioning. Assign a valid node ID before using the configuration.

`CanOpenFile.Validate` checks the six mandatory communication objects, logical
device slots, reserved types and indices, configured bitrate, PDO record pairs,
11-bit identifiers, transmission types and fixed-width mapping permissions.
For FD XML, `FD_ATTRIBUTE` reports missing `modification`, `accessUSDO` or
`accessPDO` on a data element. Explicit `false` and `no` count as present. Their validity depends on the object.
The DOMAIN payload omits `accessPDO`, units, limits and values. Its optional
`FFh` structure entry follows the UNSIGNED32 rules. Only bits 0 to 2
of `objFlags` can be set. These checks run in model validation, in the
checker and in MCP. Default reads and writes preserve missing permissions
so applications can repair them before a validated write.

CiA 1301 §9.5.2.2 reserves type `0001h`. Annex B represents a Boolean as
`UNSIGNED8`. Mark a known Boolean in application code before using typed
Boolean reads or writes. The XML has no Boolean discriminator, so reapply
the hint after reading the file.

```csharp
var od = node.ObjectDictionary;
var flag = od.Objects[0x2002]; // An UNSIGNED8 flag declared by the application
flag.FdAccess = flag.FdAccess! with { IsBoolean = true };
od.SetParameterValue(0x2002, true);
bool enabled = od.GetParameterValue<bool>(0x2002);
byte raw = od.GetParameterValue<byte>(0x2002); // 1
```

Subobjects use their own `FdAccess`. Boolean reads and typed writes accept
only 0 and 1. Raw byte reads and `GetParameterValueAsObject` keep the
underlying byte available for diagnostics.

### File-level conformance and communication roles

| Provision | Scope | Regression tests |
| --- | --- | --- |
| CiA 1310-1 §6.4.1 | Check original bytes and CiA 1311 Annex A grammar separately from model validation | [Offline schema](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdOfflineSchemaTests.cs) |
| §6.4.2.1 to §6.4.2.3 | Required communication objects, limits and typed default values | [Validation](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdValidationTests.cs) |
| §6.4.2.4 | PDO targets, direction and dummy entries | [PDO](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdPdoTests.cs) |
| CiA 1301 §§9.6.6–8, 9.6.15, 9.6.17, 9.6.22 and 9.6.48 | Conditional VAR objects | [Roles](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdRoleTests.cs) |

Set `CanOpenValidationOptions.FdRoles` to a combination such as
`CanOpenFdRoles.SyncConsumer | CanOpenFdRoles.Time`. Both validation modes
require 1005h for SYNC, 1006h and 1019h additionally for producers, 1012h for TIME,
1014h for EMCY production and 1F80h for NMT managers. Missing objects give
`FD_MANDATORY`, incorrect shapes give `FD_TYPE`. Bit 30 of a 1005h default
or configured value declares SYNC production. Explicit `masterCapable`,
`flyingMaster` or a commissioned manager declares NMT management. The prose and schema
disagree about the default for master capability, so omission supplies no
evidence. Startup capability, timestamps and inhibit times alone do not
establish roles. 1028h is optional. Runtime behaviour is outside this check.

#### Optional communication objects

Rules apply only to declared objects. Both default and configured values
are checked. The validator does not infer a supported service from an
optional object alone. See CiA 1301 v1.1.0 §9.6.

| Indices | File checks | Scope limits |
|---|---|---|
| 1002h, 1008h–100Ah | Status register and constant manufacturer strings, types and rights | No interpretation of manufacturer bits |
| 1010h, 1011h | Highest entry 1–127, capabilities, configured save or load signature | No command execution or NVM state inference |
| 1013h, 1015h | Timestamp directions and EMCY inhibit VAR type and access | No clock or timing simulation |
| 1020h | ARRAY of two UNSIGNED32 values, date and time | No external DDF comparison |
| 1023h–1026h | OS command and debugger records, mode, mandatory stdin and stdout, optional stderr | Command execution and queue state excluded |
| 1027h | §9.6.31 permits zero modules without entry 01h despite Table 184. Either nonzero count requires entries from 01h through that count. A missing count is an error | No topology discovery |
| 1028h, 1029h | Emergency consumer flags and identifier, error behavior outside reserved 03h–7Fh | Manufacturer values 80h–FFh opaque |
| 1031h | History RECORD and member types, status capacity, commands and reserved processing bits. Table 201 requires `rw` for 05h and permits both constant and variable processing | Opaque history DOMAIN and runtime state. A complete historical XDD with type 00h retains its type and gets a compatibility warning |
| 1040h, 1041h | Slots 01h–7Fh in both arrays (Tables 207 and 210), network and node IDs 1–127 or FFh, port position and reserved byte | No routing reachability claim |
| 1042h | Maximum payload VAR UNSIGNED16, 32–64 bytes | Independent of physical bus configuration |

Heartbeat consumers (1016h) use an ARRAY of UNSIGNED32. The constant
count names the highest supported slot (1–127), with slot 1 mandatory.
Zero disables a slot. Otherwise the high byte must be zero, the producer
ID must be 1–127 and the timeout 1–65535 ms. Duplicate producers are
checked independently in factory and effective configurations. Findings
identify the default or configured value. Inherited problems appear once.
An override in another slot can introduce a configured duplicate even if
the reported slot inherits its default. A known commissioned node must
not monitor itself in the effective configuration.

SYNC, TIME and EMCY check the frame width and restricted CAN-IDs in
Table 51 for both factory and configured values. Disabled SYNC and EMCY
(bit 31 set) and inactive TIME (bits 30 and 31 clear) may keep an unused
ID but must respect the frame layout. TIME may consume or produce, never
both. EMCY reserves bit 30, even when disabled. In
compatibility mode a node-relative default such as `$NODEID+0x80` is
evaluated for the commissioned node or all legal node IDs.

SYNC uses a configurable identifier (Figure 48). Cycle period
1006h and optional window 1007h allow zero. Counter overflow 1019h is
UNSIGNED8 with range 1–240. Compatibility warns on a zero default only
in historical XDDs with a consistent 51500100h declaration. This observed
NXP convention does not establish a CiA 1301 v1.0.0 rule.

Table 193's version example
differs from CiA 1301 v1.1.0, so no particular 1030h:01 version is required.
The identity, version and active error records require sub-index 01h.
Declared highest sub-indices must match the last implemented entry for
1018h (1–4) and 1030h (1–254), ignoring reserved and structure slots.
1018h:00 and 1018h:01 each need a value (Table 168). An XDC may supply
only the actual value for either entry. The
variable count at 1030h:00 may omit both values. CiA 1301 §9.6.21 rejects
vendor ID zero and reserves zero at 1018h:02–04. Explicit zero values are
model errors or compatibility warnings. Conflicting identity values remain errors.
Both factory and configured values are checked. Error register bit 6 is reserved.
PDO communication records must declare their highest implemented sub-index
(02h to 05h on receive, 02h to 06h on transmit). Mapping slots run from
01h to 40h. FFh is never a mapping target. Zero granularity forbids changes
to the declared count and active defaults. See the [legacy TPDO warning](canopen-fd-conformance.md#audit-of-the-23-legacy-communication-findings).

Communication entries must declare the specified USDO and PDO rights,
modification flag and, if supplied, no SRDO access. This includes role-specific
objects when present. Compatibility warns about conflicting modification
flags and explicit `accessPDO=no` where a direction is required. For entries permitting both access modes,
the validator treats `modification="false"` with `accessUSDO="rw"` as a
conflict under CiA 1301 Tables 59 and 60 (compatibility warning). A variable
may still be read-only. Other rights conflicts remain errors.

The prose and table for 1032h:00 differ on active errors versus highest
subindex. Its value is independent of the static subobject count.

### Generic FD object dictionary rules

CiA 1301 §§9.4.2–3 allow Latin letters, decimal digits, whitespace, plus
and minus in object and element names. The validator uses ASCII digits
and Latin letters in Basic Latin, Latin-1, Extended A/B and Additional.
The rule concerns characters only. XML parsing preserves names, including
the scalar element at 00h. Model validation and validated export report
`FD_ATTRIBUTE` at the object or element. Compatibility warns instead.
The narrower alphabet also excludes spellings used in the specifications,
such as TIME_OF_DAY (Table 63), IO_LINK_DATA at 0060h and the slash in
the data storage entry (CiA 463-B). These examples do not expand the
alphabet in §§9.4.2–3. Identity
labels, units and denotations are outside this rule.

The model validator applies CiA 1301 Table 63 to dictionary indices,
object types and element data types. Reserved codes 000Eh, 0017h,
001Ch–001Fh, 0022h and 0027h–003Fh produce `FD_RESERVED` even with
compatibility enabled. Legacy BOOLEAN retains its separate policy.

For ARRAY, RECORD and DEFSTRUCT, 00h must be UNSIGNED8. Compare a
supplied highest sub-index with the last implemented member, excluding
optional FFh. Gaps are allowed. ARRAY members must have the declared
element type. CiA 463-B Table 42 gives the heterogeneous mailbox its own
ARRAY spelling on a declared gateway at 61n0h with type 0083h (including logical offsets).
Mailbox members can differ in type, but each must still have a simple
type even when profile validation is disabled.
Communication objects retain their dedicated count rules, including
active PDO mappings, logical devices and the module list.

VAR and ARRAY use simple types. RECORD uses a complex type and its
members must be simple (CiA 1301 Tables 52–55 and §9.4.2). DOMAIN uses
000Fh. Type ranges repeat per logical device, with 20h simple then 20h
complex types. A manufacturer RECORD with type 00h in a historical
51500100h XDD produces a compatibility warning. Its count and members
are still checked. The rule does not assign a type to the record.

When FFh is present it has type UNSIGNED32 and describes its parent
(CiA 1301 Figure 44). The high byte is zero, bits 23–8 encode the full
data type and the low byte gives the object code. Factory and configured
words are checked independently. The element and its literals are optional.

Type descriptions are optional (CiA 1301 §9.5). Predefined DEFTYPEs
give the bit width as UNSIGNED32, with zero for unknown length. Profile
DEFTYPEs can describe bit fields of non-byte widths (Table 63). Predefined
DEFSTRUCTs use UNSIGNED16 references to simple types. The validator checks
required fields, reserved slots and the type of each supplied field.
Manufacturer structures and profile types can define their own layouts.
A profile can use UNSIGNED32 references, as in CiA 463-B. When a matching
descriptor exists, RECORD and gateway mailbox members must agree with it.
Both factory and configured values are checked. Compatibility warns about
a legacy BOOLEAN reference in a custom DEFSTRUCT. Predefined layouts and
member mismatches remain errors. The empty dummy VARs observed at 0002h–0007h
in legacy XDDs are a compatibility exception only for self-typed variables
with consistent 51500100h evidence.

### Annex C syntax

Strict reading checks the internal `fileName` in both profile bodies. XDD
names must include the eight-digit vendor ID and XDC names must have the
correct extension. The model validator reports a single `FD_ATTRIBUTE` for
a nonconforming document name, downgraded to a warning in compatibility
mode. Local paths are independent of these fields. A targeted compatible
edit may retain a legacy name. A full write repairs an invalid network profile
name with the valid device file name, including on validated writes. Input
validation identifies an isolated network name issue at `NetworkProfile.FileName`.
Assigning `FileInfo.FileName` even to its current valid value explicitly
repairs the network name in the model and in a compatible update. An
ordinary update also repairs it. Valid independent names are preserved.

Strict parsing and model validation check numeric literals, including limits.
Decimal integers use ASCII digits and signed types permit a sign. Hexadecimal
integers use `0x`. Real numbers need digits on both sides of the decimal
point and may have an exponent. VISIBLE_STRING uses printable ISO 646
characters, while UNICODE_STRING uses hexadecimal words. Binary file
references are data only. For strict input, percent-encode spaces and
non-ASCII characters using UTF-8, e.g. `file:Ger%C3%A4t%201.bin` for
`file:Gerät 1.bin`. Compatible reads and writes preserve the original
spelling and existing escapes. No file is opened.
An ordinary read keeps representable legacy values for diagnostics and edits.
With `FdCompatibility` and `AllowWarnings` enabled, a validated write can retain
the legacy spellings listed in the compatibility table. Actual DOMAIN objects
still forbid default and actual values. Canonical export preserves value text,
so check strict readability separately even when no loss is reported.
Both string and typed `SetParameterValue` overloads reject unrepresentable
FD visible text and malformed FD file references with an `ArgumentException`
wrapping a `FormatException`. Raw numeric text and formulas remain editable.

#### Literal coverage and time values

| Type or context | XML interpretation and bounds | Basis |
| --- | --- | --- |
| Signed and unsigned integer | Decimal or hexadecimal within the declared width. Leading zeros stay decimal. Node-ID expressions have separate rules. | CiA 1311-1 C.1.1, Table C.1 |
| REAL32 and REAL64 | Decimal fraction with optional signed exponent, finite within type range | Table C.1 |
| Boolean | XML flags and their schema defaults are separate from dictionary values. Use UNSIGNED8 for logical 0 and 1. Type 0001h is reserved. | Table C.1, CiA 1301 Table 63 |
| OCTET_STRING and DOMAIN | Hexadecimal byte pairs or file URI where a value attribute is permitted. A DOMAIN object's attribute restrictions still apply. | C.1.2 |
| VISIBLE_STRING and UNICODE_STRING | Printable text or groups of four hexadecimal digits respectively | C.1.3–4 |
| TIME_OF_DAY and TIME_DIFFERENCE | Preserve the XML attribute text, including leading zeros and spaces. No numeric limits. | CiA 1301 §§4.6.5–6, CiA 1310-1 §6.4.2 |

The 48-bit time layout (milliseconds, four unused bits and days) describes
binary data. The day count is relative to 1984-01-01 for TIME_OF_DAY and
represents a duration for TIME_DIFFERENCE. C.1.1 refers generally to IEC
61131-3 but gives no dedicated time production. Strict export does not
certify a time spelling, calendar range or conversion to the binary layout.
Use the string overload of `SetParameterValue`. Nonempty object reads
return text and comparison uses that text after XML attribute normalization.
Typed time conversion is unsupported. See `CanOpenFdTimeTests` for both
configured and default values.

### Identity and capacity checks

CiA 1311-1 Tables 10 and 27 link XML metadata to dictionary entries.
Available vendor, product and revision values in 1018h:01–03 must agree
with the corresponding DeviceIdentity fields, including configured XDC
values. Table 10 requires the vendor ID even though the XSD
permits omission. A missing vendor ID produces `FD_MANDATORY`.
An explicit XML zero participates in comparison. A missing optional
identity field imposes no constraint.

CiA 1311-1 Table 27 and Annex A give `networkVariableChannelNumber` a
default of zero. Omitting it declares no dynamic channels. A reader can
accept this XML, but any channel definitions then cause `FD_CHANNEL` in
both validation modes. When building or editing a model, keep
`DeviceInfo.DynamicChannelsSupported` equal to `DeviceInfo.Fd.Channels.Count`
(0–255) before a validated write. Each channel counts once regardless of
its `maxNumber`. Table 20 requires both USDO and PDO access despite the
optional schema attributes. Channel ranges must lie within A000h–AFFFh
and must not overlap. Table 20 describes `maxNumber` as an object count.
CiA 302-4 §§3.1 and 3.2.6 count variables packed at 01h–FEh instead.
To accommodate both, the file check accepts a positive count up to 254
times the inclusive range length. This upper bound does not establish
how a particular device allocates its variables. Diagnostics use zero-based
input positions even for unsorted channels.

Zero granularity means fixed mapping. Table 27 specifies one-byte steps
but leaves the XML unit ambiguous. The validator accepts byte counts 1–8
and bit counts 8, 16, …, 64, bounded by the maximum mapped object width
(CiA 1301 Table 219). It preserves the number without converting units.
For example 1 and 8 both pass, while 9 and 72 fail. See how the
[compatibility check rates granularity changes](compatibility-check.md#pdo-mapping-granularity).

Bitrate labels contain two hex digits and must be unique per positive base clock.
For an unprofiled device declaring 1301 v1.1.0 and only 40 MHz, the model
requires labels 21, 22, 30 and 31 (Table C.3). No such set is inferred
for other clocks, unknown editions or device-specific profiles.

Flying master, manager commissioning or master capability requires
1F80h. An omitted master capability leaves the role unspecified. Explicit
false conflicts with flying master, manager commissioning or startup bit
0 set. Check reserved manager bits in factory and configured values only
when bit 0 is set (Tables 233–234). With bit 0 set, Table 233 specifies
bit 5 as zero and excludes flying manager negotiation from its scope.
Declaring `flyingMaster` capability does not enable the CiA 302-2 Table 13
extension here. Thus 21h fails with a bit-specific diagnostic. The Table
234 detection values 22h and 28h remain valid. These checks cannot establish runtime
support, memory layout or simultaneous session capacity.

Declared RPDO and TPDO capacities
must cover their communication records, including disabled PDOs, and may
not exceed 512 per direction (CiA 1301 Table 44). An omitted capacity does
not limit a sparse dictionary.

### Versioned XML profile checks

Enable `CheckFdProfiles`, checker `--profiles` or MCP `profiles`. For each
implemented slot of 1000h, match the profile number to 1030h:02h–FEh
(CiA 1301 Figure 59). A profile override changes the number only.
The same selection controls the 463-B mailbox exception. An override
cannot turn an absent slot or a gap (device type 1) into a gateway.
Part F requires part 4, subpart 0. The class nibble is independent of the
edition. Missing, unsupported and conflicting versions produce a single
`FD_PROFILE_UNSUPPORTED` warning per selection. For example, 19100300h
does not identify the FD mapping in 19140100h. Factory and configured
declarations are checked separately.

| Document assessed | File checks and limits |
| --- | --- |
| CiA 401-F draft 1.0.0, Table 2 and §8.2 | At least one I/O function, reserved bits and generic mapping requirements. Digital inputs require 1800h/1A00h and 6000h, outputs 1400h/1600h and 6200h. Analog inputs use 1801h/1A01h and 6401h, outputs 1401h/1601h and 6411h. Each further logical device adds 40h to the PDO indices (CiA 1301 Table 44) and 800h to application targets. Active factory entries must map successive subindices at 8 bits for digital or 16 bits for analog I/O. Configured remaps remain possible. Bit 23 selects manufacturer mapping. See the I/O rules below. |
| CiA 406-F and 410-F 1.1.0 | Encoder capabilities and inclinometer classes, required objects and scalar types. Factory PDO checks are detailed below. |
| CiA 402-6 1.0.0 | See the drive rules below. The profile number alone does not select a layout. |
| CiA 408-F 1.1.0 | The hydraulic profile checks use both 408-B and 408-F. See the mode and factory mapping rules below. |
| CiA 463-F 1.0.0 | IO-Link gateways, one to sixteen ports per master. Check port objects, type descriptors, process lengths, USDO/PDO and declared SRDO directions. See the [gateway rules](canopen-fd-conformance.md#additional-canopen-fd-profile-mappings). |

The synthetic `Inputs.xdc` and `CanOpenFdIoTests` exercise the digital input
case, all four directions and invalid or missing declarations. No classic
INI profile switch changes the FD XML rules.

## FD profile rules by declaration

The [clause audit](canopen-fd-conformance.md#access-and-base-edition-audit)
records the selected access checks and differences between base editions.

The checks below use explicit FD XML data elements. CiA 306 compact
entries are an INI feature. They are never synthesized for FD XML. Only
active 1030h entries select editions. A missing required edition or a
conflict produces `FD_PROFILE_UNSUPPORTED` instead of profile errors.
Generic CiA 1301 checks remain independent. For a slot without a factory
device type, its actual value is the sole declaration for factory checks.
In that case a declared factory count or edition in 1030h still takes
precedence over the configured value during the factory check. Only
missing declarations use the corresponding actual value.

| Profile and clauses | Selection and application data | Active factory entries | Configured values |
| --- | --- | --- | --- |
| 401-B 1.0 §§6.2–6.6 and 401-F 1.0 §§8.1–8.2, Annex A | F 1.0 references B 1.0. An explicit B must agree. Each selected function needs its array even with manufacturer mapping. Subindex zero is read-only U8 without PDO access. Check 1–254 contiguous groups of eight digital lines (U8) or individual analog channels (I16), inputs ro/t and outputs rw/r. Analog input also requires 64A3h under B §6.6.24. | Generic maps use consecutive groups/channels within the declared count, up to 64/32 per 512-bit payload. A shorter map is allowed. Ignore inactive mapping entries. | Validate both declared counts. A configured remap need not match the generic default. |
| 402-6 1.0 Table 1, §§7, 8.3–8.5 and 402-2 §9.4.12 | Old-template part 1, subpart 6 (19216100h). Without both bits 21 and 22 the layout is unchecked (402-6 §7.1). Bits 16–23 select converter (61h), servo (62h), stepper (64h) or multi-axis (66h). Reject reserved modes 5 and 17–127. Require UNSIGNED32 variable 6502h per axis. Check modes 1–4 and 6–16 against its mask when both values are known (402-2 5.0 Tables 59 and 60). | Single-axis RPDO/TPDO 1 use 3/4 or 8/7 entries including permitted placeholders. Multi-axis PDO 1 needs 1–8 words. Consecutive slots declaring the same 66h drive share the first PDO set. A different implemented type starts a new range. Optional PDOs 2 and 3 need complete position or velocity pairs, advancing by 800h per axis. Ignore trailing slots. | Check both mode selections. Single-axis entries are fixed. Generic PDO rules apply to configured multi-axis maps. No mode or axis layout is inferred from names. |
| 406-F 1.1 §7.3, Tables 9, 13, 17 | Require TPDOs 1 and 2 even with manufacturer mappings. Type 11 also requires TPDO 3. Check required pairs for both configured and factory types. | One active position per default TPDO, 6004:00 or multi-sensor 6020:01 (32 bits). TPDO 3 carries 6008 (64 bits). Accept Table 17’s :01 and Annex A’s scalar :00 in the profile check. | Remapping allowed. Generic direction, type and subindex checks still apply. |
| 410-F 1.1 §6.3, Tables 7–10, 14–16, 20 | Classes 1/2 use 16 bits, 3/4 use 32. Default wide mapping accepts TPDO 2 or Table 9’s TPDO 1. Selection 7 requires the TPDO 1 pair (Tables 11 and 13) but leaves its contents open. We do not infer a second TPDO from Tables 17 and 19 for that selection. | One longitudinal slope, plus lateral for even classes. Special 1 prefixes temperature. Special 2 follows Table 16. For special 1 outside C1/C2 or special 2 outside C3/C4, require TPDO 1 and warn with `FD_PROFILE_UNSUPPORTED` instead of assuming a layout. Use the actual class-dependent entries for the count. | Only active defaults are constrained by the profile. Configured remaps use generic checks. |
| 463-B 1.0 §§7–8 and 463-F 1.0 Tables 1–13 | Require active 1CF40100h. An explicit B must agree with 1CF20100h. Check each declared port, including inactive ports. | Inputs transmit, outputs receive. No predefined byte ordering is imposed on the PDO map. | Check both assignments. Command or status 3 requires the two byte arrays. Each holds a qualifier and 32 octets. |
| 408-B 1.0 §6.3 and process records, 408-F 1.1 §§6.2–6.4, Tables 2, 5 and 24 | Require both 19820100h and 19840110h (§6.2.9). Check control/status words, device mode, declared functions, resolution and mode-dependent process values. For each additional logical device, shift complex types 0084h/0085h by 40h (CiA 1301 Table 53). Scalar types stay fixed. No mode is assumed for an absent 6043h. | Recognize the control/status word alone or complete predefined process families by active count, independent of PDO ordinal. Check order, direction, width and subindex. Modular TPDOs and custom layouts remain manufacturer-defined. | Validate selected modes and objects in both views. Remaps use generic checks. |

For the draft's inconsistent 1600h count and last 1A01h entry we use
the listed 64 digital entries and consecutive analog indices. The check
does not infer a physical line count inside the final group.

CiA 401-F Annex B selects joystick layouts via the high byte of 1000h.
Table B.1 allows types 1 and 2 with generic mappings and types 3 and 4
with specific mappings. Types 5–7 have no defined layout and produce
`FD_PROFILE_UNSUPPORTED`. The two special layouts put three or two
16-bit axes first, then two or four descending digital groups. The
2-D memory byte must leave bit 2 clear (401-B Annex A). Table B.6
omits type 4 from mandatory TPDO 1 support, so Table B.10 applies
when that pair is declared. TPDO 2 is required for type 1 (B.13).
Additional proportional inputs in TPDOs 3–4 have no prescribed order.
The profile checks active factory entries. Generic PDO checks apply
to the configured remap. These rules describe files only.

## Editing translated CANopen FD text

For imported XDD and XDC files, address a translation by its group and
zero-based position. Duplicate language tags therefore remain distinct.
`occurrence` selects a capabilities element in document order across
device functions. The supported language list is a separate declaration.

```csharp
var model = CanOpenFile.Xdc.ReadString(xml);
var info = model.DeviceInfo;
var group = CanOpenFdTextGroup.Capabilities;
var entries = CanOpenFdMetadata.GetTexts(info, group);
CanOpenFdMetadata.SetText(info, group, entries.Count,
    new CanOpenFdText("de", "Zähler", IsDescription: true, Uri: "urn:counter"));
info.Fd!.SupportedLanguages = "en de";
var result = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
```

Replace an existing entry at its index or remove it with a null value.
Read the snapshot again after removal. The editor accepts XML
`language` syntax. Strict checks additionally apply the [FD language rules](#fd-language-tags). Only descriptions can have a URI. The last capability text,
the last legacy name, and removal of annotated entries are protected.
A pending vendor name uses the same [language as a generated label](#fd-language-tags).
Adding a description at that position inserts it before the pending label.
The first vendor and device name labels track `VendorName` and
`ProductName`. `Fd.Capabilities` lists capability labels only.

Use `LegacyDeviceName` on an existing translated name. Existing descriptions
can be edited or removed. New legacy entries must be labels. Save with
`UpdateCompatibleString`. A full write of edited name translations is
blocked. For a standard scalar name, pass the updated XML to
`ExportCanonicalString` and review the `DeviceIdentity/deviceName` loss.
