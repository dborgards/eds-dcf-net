# 12. Glossary

The complete project glossary, including library types and versioned API terms, is on the [Glossary](../glossary.md) page. This chapter keeps the architecture vocabulary used in the arc42 document.

| Term                          | Description                                                                                      |
|-------------------------------|--------------------------------------------------------------------------------------------------|
| **CANopen**                   | Communication protocol and device profile specification for embedded systems based on CAN (Controller Area Network). |
| **CAN (Controller Area Network)** | Serial bus system for networking control units, widely used in vehicles and industrial automation. |
| **CiA**                       | CAN in Automation e.V. -- international manufacturer and user association that maintains the CANopen specifications. |
| **CiA DS 306**                | Specification for Electronic Data Sheets (EDS) and Device Configuration Files (DCF) for CANopen devices. |
| **CiA 311**                   | XML-based CANopen device description/configuration specification family (XDD/XDC, based on ISO 15745 profiles). |
| **EDS (Electronic Data Sheet)** | Device description file in INI format that defines the communication capabilities and configurable parameters of a CANopen device. Serves as a template. |
| **DCF (Device Configuration File)** | Configured instance of an EDS file for a specific network node. Contains concrete parameter values, node ID, and baud rate. |
| **XDD (XML Device Description)** | XML representation of CANopen device description data (CiA 311). Roughly analogous to EDS content. |
| **XDC (XML Device Configuration)** | XML representation of configured CANopen device data (CiA 311). Roughly analogous to DCF content. |
| **ApplicationProcess** | Optional CiA 311 §6.4.5 element inside an XDD/XDC profile body that describes device services and parameters at the application level, independent of communication technology. Modelled in EdsDcfNet as the typed `ApplicationProcess` class. |
| **ISO 15745 Profile**         | XML profile container concept used by CiA 311 to structure device and communication-network descriptions. |
| **Object Dictionary (OD)**    | Central data object directory of a CANopen device. Each entry is addressable by a 16-bit index and optional 8-bit sub-index. |
| **Node ID**                   | Unique identifier (1-127) of a CANopen device on the network.                                    |
| **Baud rate**                 | Transmission speed on the CAN bus (typical values: 125, 250, 500, 1000 kbit/s).                  |
| **PDO (Process Data Object)** | Real-time data object for fast exchange of process data between CANopen devices.                  |
| **TPDO (Transmit PDO)**       | PDO sent by a device.                                                                            |
| **RPDO (Receive PDO)**        | PDO received by a device.                                                                        |
| **SDO (Service Data Object)** | Access mechanism to the Object Dictionary of a CANopen device for configuration and diagnostics.  |
| **SRDO (Safety-Relevant Data Object)** | Safety-relevant data object per EN 50325-5 (CANopen Safety).                             |
| **NULL**                      | Object Dictionary object type (0x00) indicating an object with no data fields.                    |
| **DOMAIN**                    | Object Dictionary object type (0x02) for arbitrary-length binary data (e.g. firmware transfer).   |
| **DEFTYPE**                   | Object Dictionary object type (0x05) for standard or vendor-specific data type definitions.       |
| **DEFSTRUCT**                 | Object Dictionary object type (0x06) for structure type definitions (can have sub-objects).        |
| **VAR (Variable)**            | Object Dictionary object type (0x07) for a single variable.                                      |
| **ARRAY**                     | Object Dictionary object type (0x08) for an array with homogeneous sub-objects.                   |
| **RECORD**                    | Object Dictionary object type (0x09) for a structure with heterogeneous sub-objects.              |
| **INI format**                | Simple text format with sections (`[Section]`) and key-value pairs (`Key=Value`). Basis for EDS/DCF files. |
| **$NODEID formula**           | Expression in EDS/DCF files (e.g., `$NODEID+0x600`, CiA 306 syntax `$NODEID {"+" number}`) evaluated relative to the device's node ID; a single `$NODEID-n` and a factor (`0xFF+2*$NODEID`) are accepted as extensions. |
| **PDOmapping**                | CiA 311 object attribute: `no` \| `default` \| `optional` \| `TPDO` \| `RPDO`. Modelled as `PdoMappingMode` (EDS/DCF bool view via `PdoMapping`). |
| **CompactSubObj**             | Compact array storage (CiA 306 §4.5.2.4.2): parent object is the template for sub-indexes `0..N`; individual `[xxxsubN]` sections are optional. Values/denotations/names use `[xxxxValue]`, `[xxxxDenotation]`, `[xxxxName]`. |
| **CompactPDO**                | Compact storage of PDO value and denotation information in dedicated sections.                    |
| **Round-trip fidelity**       | Property that a file does not lose information after being read and written back unchanged.        |
| **Semantic Versioning (SemVer)** | Versioning scheme with the format `MAJOR.MINOR.PATCH` that communicates the nature of changes. |
| **Conventional Commits**      | Convention for commit messages (`type(scope): description`) enabling automated versioning.        |
| **NuGet**                     | Package manager for .NET libraries. EdsDcfNet is published as a NuGet package.                    |
| **Source Link**               | Technology that links the debugger directly to source code on GitHub.                             |
| **LSS (Layer Setting Services)** | CANopen service for configuring node ID and baud rate over the CAN bus.                        |
| **Bus coupler**               | Modular CANopen device serving as a carrier for pluggable I/O modules.                            |
| **Dynamic Channels**          | Mechanism per CiA 302-4 for programmable devices that can dynamically extend their Object Dictionary. |
| **CPJ (Nodelist Project)**    | CiA 306-3 file format describing the network topology of a CANopen system. Lists all nodes with their node IDs and associated DCF files. Uses the same INI-based syntax as EDS/DCF. |
| **Network Topology**          | Description of a CANopen network within a CPJ file, including network name, referenced nodes (1-127), and optional base path for EDS/DCF files. |
| **StrictParsing**             | Opt-in mode (`CanOpenFileOptions.StrictParsing`) that turns lenient coercions (unknown tokens, duplicate keys, malformed attributes) into `EdsParseException`. Scoped per call via `AsyncLocal`. |
| **ApplyDomainDataTypeDefault** | Opt-in read flag (`CanOpenFileOptions.ApplyDomainDataTypeDefault`, off by default). For an EDS/DCF DOMAIN sub-index with a missing or empty `DataType`, exposes `0x000F` and lets the writer omit that key again until `DataType` is assigned. XDD, XDC, and CPJ ignore it. |
| **ParseDiagnostic**           | Record of one lenient-mode repair emitted by the `Read*WithDiagnostics` entry points: severity, stable code (`ParseDiagnosticCodes`), path/line, raw value, and the coerced replacement. |
| **CanOpenDataType**           | Static CiA 301 data-type constants (`ushort`) with metadata (bit length, signedness, display name); companion `CanOpenObjectType` holds the object-type constants (`byte`). Constants instead of enums so manufacturer-specific values remain representable. |
