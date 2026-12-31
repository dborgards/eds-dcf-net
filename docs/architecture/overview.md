# Architecture

This page describes the internal architecture of EdsDcfNet. It is intended for contributors and tool integrators who need to understand the library's structure and design decisions.

For a detailed ARC42 architecture document, see the [`docs/architecture/`](index.md) directory in the repository.

---

## Building Block Overview

```
EdsDcfNet (NuGet Package)
│
├── CanOpenFile          — Static facade (public API entry point)
│   ├── Eds / Dcf / Cpj / Xdd / Xdc   — Format-specific operation entry points
│   ├── Validate / EnsureValid        — Model validation
│   └── Legacy Read* / Write* — obsolete; explicit-timestamp EdsToDcf shim retained
│
├── Validation/
│   ├── CanOpenModelValidator — Commissioning and OD consistency rules
│   ├── CanOpenIniValidator   — Line-aware raw EDS/DCF source rules (v1.16.0)
│   ├── Ini/Profiles/         — Optional device-profile checks (v1.18.0)
│   ├── CanOpenValidationRuleCatalog — Rule IDs, severities and specification references
│   └── INI/XML write rules   — Format-specific pre-write checks
│
├── Parsers/
│   ├── IniParser        — Raw INI text → sections dictionary
│   ├── EdsReader        — INI sections → ElectronicDataSheet
│   ├── DcfReader        — INI sections → DeviceConfigurationFile (delegates to EdsReader)
│   ├── CpjReader        — INI sections → NodelistProject
│   ├── XddReader        — XML → ElectronicDataSheet (CiA 311; populates ApplicationProcess)
│   └── XdcReader        — XML → DeviceConfigurationFile (CiA 311)
│
├── Writers/
│   ├── EdsWriter        — ElectronicDataSheet → INI text
│   ├── DcfWriter        — DeviceConfigurationFile → INI text
│   ├── CpjWriter        — NodelistProject → INI text
│   ├── XddWriter        — ElectronicDataSheet → XML (CiA 311)
│   └── XdcWriter        — DeviceConfigurationFile → XML (CiA 311)
│
├── Models/              — Mutable domain models and live XML-backed profile views
│   ├── ElectronicDataSheet / DeviceConfigurationFile
│   ├── ApplicationProcess + Ap* types  (CiA 311 §6.4.5)
│   ├── Xdd* profile views — Device functions, indicators, module management (v1.16.0)
│   └── ... (DeviceInfo, ObjectDictionary, NodelistProject, …)
│
├── Utilities/
│   ├── ValueConverter          — Number/boolean/AccessType parsing and formatting
│   └── CanOpenValueConverter   — Typed OD value Parse/Format by CANopen DataType
│
├── Extensions/
│   └── ObjectDictionaryExtensions — Lookup, string + typed OD value access, PDO helpers
│
├── Diagnostics/
│   └── ParseDiagnostic + AsyncLocal sink — parse-diagnostics channel for Read*WithDiagnostics (v1.13.0)
│
└── Exceptions/
    ├── EdsParseException
    ├── EdsWriteException / DcfWriteException / CpjWriteException
    ├── XddWriteException / XdcWriteException
    └── ModelValidationException
```

---

## Key Design Decisions

### ADR-1: Static Facade (`CanOpenFile`)

`CanOpenFile` is a **static class** with static methods. The library holds no state between calls — every call is self-contained. This makes usage simple:

```csharp
var eds = CanOpenFile.Eds.ReadFile("device.eds");  // no instantiation needed
```

**Trade-off:** Static methods are harder to mock in consumer unit tests. Use `Eds.ReadString` / `Eds.WriteToString` and `Dcf.WriteToString` for testability without a file system.

---

### ADR-2: Custom INI Parser

A **custom `IniParser`** is implemented instead of using an external library. Reasons:
- Zero-dependency principle — no external NuGet packages
- EDS/DCF only needs a subset of INI (sections, key-value pairs, `;` comments)
- Full control over case-insensitive section lookups and parsing behavior

---

### ADR-3: Separate Models for EDS and DCF

`ElectronicDataSheet` and `DeviceConfigurationFile` are **separate classes** (no inheritance):
- EDS is a device template; DCF is a configured instance for one specific node
- DCF always has `DeviceCommissioning`; EDS never does
- The `Eds.ConvertToDcf` conversion makes the transformation explicit and type-safe

---

### Shared model for INI and XML formats

`ElectronicDataSheet` and `DeviceConfigurationFile` are reused for both INI formats (EDS/DCF) and XML formats (XDD/XDC):
- `XddReader` and `XdcReader` populate the same model as `EdsReader` and `DcfReader`
- `ApplicationProcess`, `DeviceManager`, `DeviceFunctions` and `NetworkModuleManagement` expose XML-specific content
- Consumer code can work uniformly with the model regardless of source format
- `Eds.ConvertToDcf` conversion works on XDD-sourced models exactly as on EDS-sourced models

---

### ADR-4: Multi-Targeting (`netstandard2.0` + `net10.0`)

The library targets both `netstandard2.0` and `net10.0`:
- `netstandard2.0` covers .NET Framework 4.6.1+, .NET Core 2.0+, Unity, Xamarin
- `net10.0` enables compiler optimizations and modern APIs
- Industrial applications frequently use older .NET versions

---

### ADR-5: Round-Trip Fidelity via `AdditionalSections`

Unknown and vendor-specific INI sections are stored in `AdditionalSections`. Retained sections and keys keep reader order; since v1.16.0, retained sections are placed before the next generated section from the source. Newly added sections follow generated content. Known-section unmapped keys use `RemainingEntries` / `SectionRemainingEntries`. This preserves structural content rather than original formatting, and helps retain vendor extensions across edits. Generated keys and supported model values take precedence over retained content.

---

### ADR-6: UTF-8 (without BOM) for File Output

`DcfWriter` and `CpjWriter` write files in **UTF-8 without BOM**:
- UTF-8 is ASCII-compatible for standard 7-bit content
- Non-ASCII characters in vendor/device names are preserved
- Reader and writer behavior stays symmetric

---

### ADR-9 — Validation in the library and command-line checker

`EdsDcfNet.Validation` owns the INI rule catalog and validation rules. The `EdsDcfNet.Checker` tool calls that public API and handles file discovery, configuration, reporting and exit codes. Each release packages the tool with the library assembly built from the same source. See [Command-line Checker](../command-line-checker.md) and the [architecture decisions](09-architecture-decisions.md).

### Device profile validation

`CanOpenIniValidator` parses the source into a `RawIniDocument` and runs the mandatory-field and generic object checks. With `IncludeProfileValidation` or a `ProfileNumberOverride`, `ProfileChecker` then selects the rules for each logical device. The individual checkers share `ProfileCheckContext` for source locations, object lists and diagnostics. Version 1.18.0 includes CiA 401 and 408. The [implementation on main](https://github.com/dborgards/eds-dcf-net/tree/main/src/EdsDcfNet/Validation/Ini/Profiles) adds CiA 402, CiA 404, CiA 406, CiA 410, CiA 450 and shared factory PDO mapping checks.

The optional reader and model checks run separately. The validator applies severity overrides to the combined findings before deduplication and sorting. This is why `--no-library` still allows [device profile checks](../device-profile-checks.md), while `CanOpenWriteOptions.Validated` alone never runs them.

---

## XDD profile and validation additions (v1.16.0)

`XddXmlModel` provides typed views over retained XML for device functions, indicators, and device/network module management. The views modify the XML used by the writer and preserve unmodeled fragment content. Conversion clones those fragments to keep source and result independent. `XddUniqueIdResolver` resolves direct and indirect application-process metadata, including nested instance/member paths and templates, into scalar OD values.

`CanOpenWriteGuard` combines shared model checks (selected with `CanOpenWriteOptions.ValidationOptions`) and format-specific INI/XML checks when `ValidateBeforeWrite` is enabled. XML writes filter out INI-only options. The separate public `CanOpenIniValidator` analyzes raw EDS/DCF source, retaining line numbers and evidence that a parsed model cannot represent. Selected XML lexical checks are not a complete XSD-validation pass.

---

## Data Flow

### Reading an EDS File

```
"device.eds" (file)
    │
    ▼
IniParser.ParseFile()
    │  Dictionary<string, Dictionary<string, string>>
    ▼
EdsReader.ParseEds()
    ├── ParseFileInfo()         → EdsFileInfo
    ├── ParseDeviceInfo()       → DeviceInfo
    ├── ParseObjectDictionary() → ObjectDictionary
    │     └── ParseObject()     → CanOpenObject + sub-objects
    ├── ParseComments()         → Comments?
    ├── ParseSupportedModules() → List<ModuleInfo>
    └── ParseDynamicChannels()  → DynamicChannels?
    │
    ▼
ElectronicDataSheet (model)          ApplicationProcess = null
```

### Reading an XDD File

```
"device.xdd" (file)
    │
    ▼
XddReader.ReadFile()          — XML parsing via System.Xml.Linq
    ├── ParseDeviceInfo()         → DeviceInfo
    ├── ParseObjectDictionary()   → ObjectDictionary
    ├── Preserve profile XML      → DeviceManager / DeviceFunctions / NetworkModuleManagement views
    └── ParseApplicationProcess() → ApplicationProcess?
          ├── ParseParameterList()    → List<ApParameter>
          ├── ParseDataTypeList()     → ApDataTypeList?
          ├── ParseFunctionTypes()    → List<ApFunctionType>
          └── ParseParameterGroups() → List<ApParameterGroup>
    │
    ▼
ElectronicDataSheet (model)          ApplicationProcess = <parsed model | null>
```

### Converting EDS to DCF

```
ElectronicDataSheet
    │
    ▼
Eds.ConvertToDcf()
    ├── Deep copy of all model objects
    ├── Create DeviceCommissioning (nodeId, baudrate, nodeName)
    ├── Increment FileRevision (clamped at 255)
    └── Preserve $NODEID formulas and existing configured values
    │
    ▼
DeviceConfigurationFile (model)
```

### Writing a DCF File

```
DeviceConfigurationFile (model)
    │
    ▼
DcfWriter.GenerateDcfContent()
    ├── WriteFileInfo()
    ├── WriteDeviceInfo()
    ├── WriteDeviceCommissioning()
    ├── WriteObjectLists()
    ├── WriteObjects()         (with ParameterValue, Denotation)
    ├── WriteSupportedModules()
    └── WriteAdditionalSections()
    │
    ▼
UTF-8 string / file
```

---

## Number Format Processing

`ValueConverter` handles all numeric conversions as specified in CiA DS 306:

| Input | Format | Example |
|-------|--------|---------|
| Starts with `0x` / `0X` | Hexadecimal | `0x1A00` |
| Starts with `0`, length > 1 | Octal | `0177` |
| Starts with `$NODEID` | Formula | `$NODEID+0x200` |
| Otherwise | Decimal | `1000` |

All parsing uses `CultureInfo.InvariantCulture` to ensure culture independence.

---

## Parser Architecture (IniParser)

`IniParser` reads EDS, DCF and CPJ data for the format readers.

1. Reads lines one by one (streaming, handles large files)
2. Identifies `[SectionName]` headers
3. Splits lines at the first `=` into key-value pairs
4. Strips `;` comments
5. Returns `Dictionary<string, Dictionary<string, string>>` with case-insensitive key lookups (`StringComparer.OrdinalIgnoreCase`)

Section names are preserved as-is (original casing) in the outer dictionary, while lookups within a section are case-insensitive.

---

## Modular Device Support

CANopen supports modular devices (bus couplers with pluggable I/O modules). The model represents this as:

- `ElectronicDataSheet.SupportedModules` — available module types
- `DeviceConfigurationFile.ConnectedModules` — actually plugged-in module slot numbers
- `ModuleInfo.FixedObjects` — OD entries contributed by a module
- `ModuleInfo.SubExtensions` — dynamic sub-index extensions per module slot

---

## Project Structure

```
eds-dcf-net/
├── EdsDcfNet.slnx                  # Solution for the library, checker and supporting projects
├── Directory.Build.props           # Shared build settings, version prefix and NuGet lock policy
├── Directory.Packages.props        # Central NuGet dependency versions
├── NuGet.config                    # Package source and mapping
├── src/
│   ├── EdsDcfNet.Checker/          # edsdcf-check .NET tool
│   └── EdsDcfNet/
│       ├── CanOpenFile.cs          # Public API facade
│       ├── Models/                 # Data models (incl. ApplicationProcess + Ap* types)
│       ├── Parsers/                # EDS/DCF/CPJ/XDD/XDC parsers
│       ├── Writers/                # EDS/DCF/CPJ/XDD/XDC writers
│       ├── Utilities/              # ValueConverter, CanOpenValueConverter
│       ├── Extensions/             # ObjectDictionaryExtensions (incl. typed OD access)
│       ├── CanOpenNodeId.cs        # Public Node-ID range helpers
│       ├── CanOpenDataType.cs      # CiA 301 data-type constants + metadata lookup (v1.13.0)
│       ├── CanOpenObjectType.cs    # CiA 306 object-type constants (v1.13.0)
│       ├── Diagnostics/            # Parse diagnostics channel (v1.13.0)
│       ├── Validation/             # Model validation, INI source rules and rule catalog
│       └── Exceptions/             # EdsParseException, EdsWriteException, DcfWriteException
├── tests/
│   ├── EdsDcfNet.Tests/            # Library tests and device profile fixtures
│   ├── EdsDcfNet.Checker.Tests/    # CLI options, reports and packaging
│   └── EdsDcfNet.TestHost/         # Helper process for integration tests
├── tools/                          # Coverage and release scripts
├── examples/
│   └── EdsDcfNet.Examples/         # Example application
└── docs/
    ├── architecture/               # Full ARC42 documentation
    ├── profile-checking.md         # Profile selection and rule coverage
    ├── cia408-profile-checking.md  # Hydraulic profile details
    ├── srdo-mapping-presence.md    # EDS/DCF declaration semantics
    └── cia/                        # Instructions for local copies of the specifications
```

---

## See Also

- [ARC42 Architecture Documentation](index.md)
- [Contributing](../contributing.md)
- [API Reference](../api-reference.md)
- [Glossary](../glossary.md)
