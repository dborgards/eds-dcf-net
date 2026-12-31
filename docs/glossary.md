# Glossary

Terms used in EdsDcfNet, CANopen, and CiA DS 306.

---

## A

**ApplicationProcess**
A model element in CiA 311 XDD/XDC files (§6.4.5) that describes device parameters at the application level, independently of the communication protocol. Includes a parameter list, data type definitions, function types, function instances, and parameter groups. Represented as `ElectronicDataSheet.ApplicationProcess` (`null` for EDS files).

**AccessType**
The access permission for an Object Dictionary entry. Values: `ro` (read only), `wo` (write only), `rw` (read/write), `rwr` (read/write input), `rww` (read/write output), `const` (constant).

**ARRAY**
An Object Dictionary object type (0x08) containing homogeneous sub-objects (all the same data type). Sub-index 0 holds the number of entries; sub-indexes 1–N hold the values.

---

## B

**Baudrate / Baud Rate**
The transmission speed on the CAN bus. Typical values: 10, 20, 50, 125, 250, 500, 800, 1000 kbit/s. In CiA DS 306 terminology, usually expressed in kbit/s. XDD/XDC also accept `100 Kbps` (`BaudRates.BaudRate100`) and `auto-baudRate` (`BaudRates.AutoBaudRate`); EDS and DCF have no key for those two (v1.15.0).

**Bus Coupler**
A modular CANopen device that serves as a carrier for pluggable I/O modules. The bus coupler provides the CANopen interface; the modules provide the I/O points.

---

## C

**CAN (Controller Area Network)**
A serial bus system for networking embedded control units. Originally developed by Bosch, widely used in automotive and industrial automation.

**CANopen**
A communication protocol and device profile family built on top of CAN, standardized by CiA. Defines how devices communicate, how their parameters are structured, and how networks are configured.

**CANopen Safety**
An extension to CANopen for safety-critical applications, defined in EN 50325-5. Adds safety-relevant data objects (SRDOs).

**CiA (CAN in Automation e.V.)**
International manufacturer and user association that maintains the CANopen specifications.

**CiA 311**
The CiA specification for XML Device Descriptions (XDD) and XML Device Configurations (XDC). Defines an XML-schema-based alternative to the INI-based EDS/DCF formats, including the `ApplicationProcess` model for application-level parameter description (§6.4.5).

**CiA DS 306**
The CiA specification for Electronic Data Sheets (EDS) and Device Configuration Files (DCF) for CANopen devices. EdsDcfNet supports a documented subset of CiA 306-1 v1.4.0.

**CiA 401, 402, 404, 406, 408, 410 and 450**
Device profiles for generic I/O modules, drives, measuring devices and controllers, encoders, hydraulic devices, inclinometers and pumps, respectively. Version 1.18.0 checks selected EDS/DCF declarations for 401 and 408. The source on `main` adds 402, 404, 406, 410 and 450. See [Device Profile Checks](device-profile-checks.md).

**CompactPDO**
An 8-bit mask in `[DeviceInfo]` that identifies implemented sub-indices of PDO communication parameter objects. The library exposes it as `DeviceInfo.CompactPdo`.

**CompactSubObj**
A compact representation of sub-objects where not every sub-object needs to be defined individually in a separate INI section. The parser expands these automatically.

**CPJ (Nodelist Project)**
A CiA 306-3 file format (INI-based, same syntax as EDS/DCF) describing the complete network topology of a CANopen system: all nodes, their node IDs, and their associated DCF files.

**`CanOpenDataType`**
Static helper class (v1.13.0) exposing the CiA 301 (§7.4.7) data-type index constants (`Boolean`, `Unsigned32`, …) and lookup helpers for the raw `ushort` codes stored in `CanOpenObject.DataType`: `IsStandardType`, `TryGetBitLength`, `IsSigned`, `IsUnsigned`, `GetName`. See [API Reference](api-reference.md#data-type-metadata-canopendatatype-v1130).

**`CanOpenFileOptions`**
Shared read options for format entry points. Exposes `MaxInputSize` (default 10 MiB) to limit parser input and reduce denial-of-service risk from unexpectedly large payloads, `StrictParsing` (v1.12.0, default off) to fail fast with `EdsParseException` on tokens the lenient parser would silently coerce, and `Encoding` (v1.15.0, default `null`) for byte decoding of every format, with an ISO-8859-1 fallback for INI when unset. The opt-in `ApplyDomainDataTypeDefault` flag applies the CiA 306 type to EDS/DCF DOMAIN sub-indexes with a missing or blank data type.

**`CanOpenIniValidator`**
A source validator for EDS and DCF. `ValidateString` and `ValidateFile` return `IniValidationIssue` entries with rule code, severity and available source context. Use `CanOpenIniValidationOptions` to include reader and model findings, override rule severities or enable [device profile checks](api-reference.md#device-profile-options-v1180).

**`CanOpenValidationOptions`**
Opt-in CiA 306 rule sets for `CanOpenFile.Validate` (v1.14.0 / v1.15.0): `CheckSubNumberCount`, `CheckValueRanges`, `RequireMandatoryEntries`, `CheckObjectListRanges`, `RequireIso646`, `CheckLineLength`, and `CheckObjectListEntries`. `Strict` enables all of them. The default options leave historic validation unchanged.

**`CanOpenWriteOptions`**
Options for format entry point write methods. `ValidateBeforeWrite` enables pre-write validation, `ValidationOptions` selects rule sets, and `AllowWarnings` (v1.17.0) lets the write proceed with warnings. `Encoding` selects the byte encoding and `NewLine` selects `"\n"` or `"\r\n"` (default `Environment.NewLine`).

---

## D

**DCF (Device Configuration File)**
A configured instance of an EDS file for a specific network node. Extends EDS with concrete `ParameterValue` entries and a commissioning section containing node ID, baud rate, and node name. The writer emits `[DeviceComissioning]` (CiA 306-1, one `m`, v1.14.0). The reader also accepts `[DeviceCommissioning]`. The model property is `DeviceCommissioning`.

**DEFSTRUCT**
An Object Dictionary object type (0x06) defining a structure type (can have sub-objects).

**DEFTYPE**
An Object Dictionary object type (0x05) defining a standard or vendor-specific data type.

**DOMAIN**
An Object Dictionary object type (0x02) for arbitrary-length binary data such as firmware images. For a DOMAIN object, missing `DataType` and `AccessType` entries default to `0x000F` (`CanOpenDataType.Domain`) and `rw`, respectively. For an EDS/DCF DOMAIN sub-index, the missing data type reads as zero unless `CanOpenFileOptions.ApplyDomainDataTypeDefault` is enabled (v1.17.0). See [DOMAIN sub-index defaults](reading-eds-files.md#domain-sub-index-defaults).

**Dynamic Channels**
A mechanism per CiA 302-4 for programmable devices that can dynamically extend their Object Dictionary at runtime. `[DynamicChannels]` maps to `DynamicChannels` / `DynamicChannelSegment`. `PPOffset` is the process-image offset; `PPOffsetAddressDifference` is the optional CiA 306-3 BOOLEAN address difference (v1.15.0). XDD/XDC `dynamicChannel` also carries `maxNumber` (`MaxNumber`) and `bitAlignment` (`BitAlignment`).

---

## E

**EDS (Electronic Data Sheet)**
A device description file in INI format that defines the communication capabilities and configurable parameters of a CANopen device. Serves as a template — it describes what the device can do, not how it is currently configured.

**`ConvertToDcf`**
The operation on `CanOpenFile.Eds` that creates a `DeviceConfigurationFile` from an `ElectronicDataSheet`. It sets the node ID, baud rate and node name while preserving `$NODEID` formulas. It replaces the legacy `EdsToDcf` facade method.

---

## I

**INI Format**
A simple text format with sections (`[SectionName]`) and key-value pairs (`Key=Value`). Comments start with `;`. EDS, DCF, and CPJ files all use this format. Writers reject characters and separators that would not round-trip (v1.15.0).

---

## L

**LSS (Layer Setting Services)**
A CANopen service (CiA 305) for configuring node ID and baud rate over the CAN bus without physical DIP switches.

---

## M

**Manufacturer Objects**
Object Dictionary entries in the index range 0x2000–0x5FFF, defined by the device manufacturer (not standardized by CiA).

**Modular Device**
A CANopen device consisting of a bus coupler (providing the CANopen interface) and pluggable I/O modules. The EDS describes available module types; the DCF lists actually connected modules.

**`ModelValidationException`**
Exception thrown when a model fails validation before a write operation. Exposes an `Issues` collection of `ValidationIssue` entries with path-based diagnostics. Thrown by `CanOpenWriteOptions.Validated` and `CanOpenFile.EnsureValid`.

---

## N

**Network Topology**
A description of one CANopen network within a CPJ file, including network name, all participating nodes (1–127), and optional base path for EDS/DCF files.

**$NODEID Formula**
An expression in EDS/DCF files (e.g., `$NODEID+0x180`) used to compute node-relative COB-IDs for PDOs and SDOs. [Typed Object Dictionary reads](eds-to-dcf-conversion.md#nodeid-formula-evaluation) evaluate the formula when you pass `nodeId`. Since v1.14.0 several `+` offsets are summed (`$NODEID+0x200+1`). A single `-` offset is an EdsDcfNet extension, and so is a factor with offsets on either side (`0xFF+2*$NODEID`), which EDS files of CANopen Safety devices use for the COB-IDs of SRDOs. Mixed operators and empty terms are rejected.

**Node ID**
A unique address (1–127) of a CANopen device on the network. Node ID 0 is reserved; node IDs 128–255 are not valid in standard CANopen.

**NULL**
An Object Dictionary object type (0x00) indicating an object with no data fields.

**NuGet**
The package manager for .NET. EdsDcfNet is published as the `EdsDcfNet` NuGet package.

---

## O

**Object Dictionary (OD)**
The central data object directory of every CANopen device. Each entry is addressable by a 16-bit index (0x0000–0xFFFF) and an optional 8-bit sub-index (0x00–0xFF). In EdsDcfNet, OD values can be read and written as strings or as typed .NET values via each entry's CANopen `DataType` (see [Object Dictionary](object-dictionary.md)).

**ObjectType**
The type of an OD entry: VAR (0x07), ARRAY (0x08), RECORD (0x09), or others (NULL, DOMAIN, DEFTYPE, DEFSTRUCT). An empty `ObjectType` equals VAR (`0x7`, CiA 306-1 Table 7 NOTE 1). `CanOpenObjectType` exposes the codes.

---

## P

**Parse Diagnostics**
Lenient-mode repairs reported by the `Read*WithDiagnostics` methods (v1.13.0). Each `ParseDiagnostic` carries a stable `Code` (`ParseDiagnosticCodes`), `Severity`, `Path`, `Line`, the offending `RawValue`, and the `CoercedTo` substitute. The same condition throws an `EdsParseException` with the same code under `StrictParsing`. See [Error Handling](error-handling.md#parse-diagnostics-v1130).

**`PPOffset`**
Process-image offset of a dynamic-channel segment (`DynamicChannelSegment.PPOffset`, Unsigned32). CiA 306-3 also allows `offset, addressDifference` for BOOLEAN segments; the second value is `PPOffsetAddressDifference` and is not written to XDD/XDC (v1.15.0).

**PDO (Process Data Object)**
A CANopen message type for real-time exchange of process data (e.g., I/O values). PDOs are pre-configured for fast, producer-consumer style communication.

**RPDO (Receive PDO)**
A PDO that the device receives (input data).

**TPDO (Transmit PDO)**
A PDO that the device sends (output data).

---

## R

**RECORD**
An Object Dictionary object type (0x09) containing heterogeneous sub-objects (different data types). Sub-index 0 holds the sub-count; sub-indexes 1–N hold the fields.

**`RemainingEntries`**
An `OrderedStringDictionary` on a known section (`EdsFileInfo`, `DeviceInfo`, `DeviceCommissioning`, `Comments`, `DynamicChannels`, `CanOpenObject`, `CanOpenSubObject`, `NetworkTopology`, and others) holding keys the reader does not map, in file order (v1.15.0). Writers emit them after generated keys. A generated key wins.

**Round-Trip Fidelity**
Preservation of supported model data and retained source content across reading and writing; this does not imply byte-identical output. EdsDcfNet preserves unknown sections in `AdditionalSections` and, since v1.15.0, unmapped keys of known sections in `RemainingEntries` / `SectionRemainingEntries`. Additional sections and keys the reader saw are written in that order. Since v1.16.0, retained INI sections keep their position before the next generated source section, and XDD/XDC retains additional profiles, comments and processing instructions. See the format guides for limits.

---

## S

**SDO (Service Data Object)**
A CANopen access mechanism to the Object Dictionary of a device, used for configuration and diagnostics. SDOs are reliable (confirmed) but slower than PDOs.

**Semantic Versioning (SemVer)**
Versioning scheme `MAJOR.MINOR.PATCH` communicating the nature of changes. EdsDcfNet uses semantic-release to automate version bumps from commit messages.

**Source Link**
A technology that links the debugger directly to source code on GitHub, enabling step-through debugging of the EdsDcfNet source without downloading it manually.

**SRDO (Safety-Relevant Data Object)**
A safety-relevant data object in CANopen Safety. In EDS/DCF, `SrdoMapping` holds the mapping permission and `SrdoMappingSpecified` records whether a value was supplied. See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations).

**`SectionRemainingEntries`**
On `ElectronicDataSheet` and `DeviceConfigurationFile`, unmapped keys of standard sections that have no model object of their own, keyed by section name (v1.15.0). Numbered object-list entries above `SupportedObjects` stay here. The opt-in check `CanOpenValidationOptions.CheckObjectListEntries` reports them as `INI_OBJECT_LIST_EXTRA_ENTRY`.

**StrictParsing**
Opt-in read option on `CanOpenFileOptions` (v1.12.0). When `true`, silent lenient-mode coercions (duplicate INI keys, unknown boolean/access-type/baud-rate tokens, malformed version and numeric attributes, reserved CPJ `NodeXPresent` values, and others) throw an `EdsParseException` instead of mapping to defaults. Default remains lenient. Some conditions are reported in both modes and do not throw, including reserved `ObjFlags` bits and a `SupportedObjects` count that disagrees with its entries (`INI_OBJ_FLAGS_RESERVED_BITS`, `INI_OBJECT_LIST_COUNT_MISMATCH`). XDD/XDC `fileVersion` is never rejected.

**Strong Naming**
Signing an assembly with a public/private key pair to give it a unique identity. `EdsDcfNet.dll` is strong-named as of v1.13.0; the key is committed and public (identity only, not authenticity). .NET Framework consumers must rebuild against 1.13.0.

---

## V

**VAR**
An Object Dictionary object type (0x07) for a single variable (no sub-objects).

**VendorNumber**
A unique manufacturer identifier assigned by CiA to vendors. Used in the `[DeviceInfo]` section and in the Identity Object (0x1018, sub-index 1).

---

## X

**XDC (XML Device Configuration)**
A CiA 311 XML file that is the configured instance of an XDD for a specific network node. Contains an object dictionary with actual parameter values, commissioning data (node ID, baud rate), and an optional `ApplicationProcess` element. The XML equivalent of DCF.

**`uniqueIDRef`**
CiA 311 attribute on `CANopenObject` / `CANopenSubObject`, stored as `UniqueIdRef` (v1.15.0). The reader fills missing `dataType`, limits, `accessType`, `defaultValue`, and `ParameterName` from the referenced application-process parameter. An attribute present on the object wins. Since v1.16.0, scalar variable/member paths and template chains are followed; failed indirect resolution reports `XDD_UNRESOLVED_INDIRECT_UNIQUE_ID_REF` (strict mode throws).

**`WriteException`**
Abstract base class of `EdsWriteException`, `DcfWriteException`, `CpjWriteException`, `XddWriteException`, and `XdcWriteException`.

**XDD (XML Device Description)**
A CiA 311 XML file describing a CANopen device's communication capabilities and configurable parameters. The XML equivalent of EDS. May contain an `ApplicationProcess` element (§6.4.5) for application-level parameter description. `fileVersion` is a free string kept in `EdsFileInfo.FileVersionText` when it is not a plain decimal (v1.15.0).

---


**Conventional Commits**
A convention for commit messages (`type(scope): description`) that lets semantic-release derive the next version.

**PDOmapping**
CiA 311 object attribute: `no` | `default` | `optional` | `TPDO` | `RPDO`. Modelled as `PdoMappingMode`; EDS/DCF expose a boolean view through `PdoMapping`.

## See Also

- [Architecture](architecture/overview.md)
- [API Reference](api-reference.md)
- [Reading and Writing XDD/XDC Files](reading-and-writing-xdd-xdc-files.md)
- [CiA DS 306 Specification](https://www.can-cia.org/) (CiA member access)
