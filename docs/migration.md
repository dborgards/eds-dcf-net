# Migration guide

This page helps you migrate from legacy `CanOpenFile` facade methods to the canonical format entry points introduced in v1.8.0 and finalized in **v1.9.0**.

---

## Upgrading to Newer Versions

If you create or copy Object Dictionary entries, review [the v1.18.0 SRDO change](#upgrading-from-v117x-to-v1180). The table summarizes the public additions, followed by notes on changes to existing calls.

| Version | What was added |
|---------|----------------|
| **v1.11.0** | Typed OD value access (`GetParameterValue<T>`, `GetParameterValueAsObject`, typed `SetParameterValue`) with optional `$NODEID` evaluation |
| **v1.12.0** | Opt-in `CanOpenFileOptions.StrictParsing`; CompactSubObj expansion into individual sub-objects; `SubNumber` emission/validation; decimal `FileVersion` parsing (`010` → `10`); XDC commissioning omission semantics |
| **v1.13.0** | `Read*WithDiagnostics` parse-diagnostics channel; `CanOpenDataType` / `CanOpenObjectType` metadata constants; strong-named assembly; `EdsParseException.Code` |
| **v1.14.0** | `CanOpenValidationOptions` (`CheckSubNumberCount`, `CheckValueRanges`, `RequireMandatoryEntries`, `Strict`); `CanOpenFile.Validate` / `ValidateAsync` overloads that take those options. Default validation is unchanged. |
| **v1.15.0** | `CanOpenFileOptions.Encoding`, `CanOpenWriteOptions.Encoding`, `CanOpenWriteOptions.NewLine`; further opt-in validation flags (`CheckObjectListRanges`, `RequireIso646`, `CheckLineLength`, `CheckObjectListEntries`); `RemainingEntries`, `SectionRemainingEntries`, `FileVersionText`, `PPOffsetAddressDifference`, `UniqueIdRef`, `OrderNumbers`, `Versions`, `BaudRate100`, `AutoBaudRate`, and the XDD feature flags on `DeviceInfo` |
| **v1.16.0** | `CanOpenWriteOptions.ValidationOptions`, `ValidationIssue.Severity`, raw `CanOpenIniValidator` API; typed `DeviceManager`, `DeviceFunctions`, `NetworkModuleManagement`; `ApVariableRef.MemberRefs`, `ApParameterTemplate.TemplateIdRef` |
| **v1.17.0** | `CanOpenIniValidationOptions`, `CanOpenValidationRuleCatalog`, `CanOpenWriteOptions.AllowWarnings`, `CanOpenFileOptions.ApplyDomainDataTypeDefault`, and the `EdsDcfNet.Checker` .NET tool |
| **v1.17.1** | Packaging and release tooling fixes, including the location of `LICENSE` in the NuGet package |
| **v1.18.0** | Opt-in CiA 401 and 408 checks, `IncludeProfileValidation`, `ProfileNumberOverride` and `SrdoMappingSpecified` on objects and sub-objects |

> **Strong naming (v1.13.0):** `EdsDcfNet.dll` is strong-named as of **1.13.0**. The key (`src/EdsDcfNet/EdsDcfNet.snk`) is committed and public: it provides assembly identity only, not authenticity. If you consume EdsDcfNet on **.NET Framework** and upgrade to 1.13.0 or later, **rebuild** your project against the new package — the assembly identity changed from unsigned to strong-named. No source changes are required. On .NET (Core) 5+ nothing changes.

See the [CHANGELOG](changelog.md) for the full release notes.

## Strong naming since 1.13.0

`EdsDcfNet.dll` is strong-named as of **1.13.0**. The key
(`src/EdsDcfNet/EdsDcfNet.snk`) is committed and public: it provides assembly identity
only, not authenticity. On .NET (Core) 5+ nothing changes. .NET Framework consumers that
referenced the previously unsigned assembly must **rebuild** against 1.13.0; no source
changes are required.

### Upgrading from v1.17.x to v1.18.0

**Review assignments to `SrdoMapping`.** The property remains a `bool`. Assigning `false` now writes an explicit `SRDOMapping=0` in EDS/DCF. To keep the key absent, leave the property unset on new entries or clear `SrdoMappingSpecified` on existing entries. If you copy values by hand, copy the presence flag last so an absent source key stays absent.

```csharp
target.SrdoMapping = source.SrdoMapping;
target.SrdoMappingSpecified = source.SrdoMappingSpecified;
```

`CanOpenFile.Eds.ConvertToDcf` already preserves the declaration. See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations) for compact objects and sub-indices.

**Enable device-profile checks when needed.** Existing checker invocations and validated writes keep their validation defaults. For CiA 401 and 408 checks, pass `--profiles` or set `CanOpenIniValidationOptions.IncludeProfileValidation`. The rule catalog now includes `PRF001`–`PRF004`, all warnings by default. See [Device Profile Checks](device-profile-checks.md) for the differences between v1.18.0 and `main`, including CiA 402, 404, 406, 410 and 450.

### Upgrading from v1.16.0 to v1.17.0

Existing reads and writes keep their defaults. Enable `ApplyDomainDataTypeDefault` for the CiA 306 DOMAIN sub-index replacement or `AllowWarnings` for a validated write that should succeed with warnings. See [DOMAIN sub-index defaults](reading-eds-files.md#domain-sub-index-defaults) and [write options](api-reference.md#canopenwriteoptions).

`CanOpenIniValidator` still runs just the raw scan by default. Pass `CanOpenIniValidationOptions` to include reader diagnostics, validate the loaded model or set severities per rule. The command-line checker enables both additional passes by default.

For scripts that ran the checker from the repository's examples directory, install `EdsDcfNet.Checker` and invoke `edsdcf-check`. To run from a source checkout, use `dotnet run --project src/EdsDcfNet.Checker -- device.eds`. See [Command-line Checker](command-line-checker.md).

### Behavior changes in v1.16.0

- **Indirect XDD/XDC references are resolved.** `variableRef`, parameter/allowed-values templates, and scalar member paths can now fill missing OD metadata. An invalid, cyclic, ambiguous, or non-scalar indirect chain reports `XDD_UNRESOLVED_INDIRECT_UNIQUE_ID_REF`; strict reads throw. The old `XDD_UNIQUE_ID_REF_INDIRECT` constant remains for compatibility and is no longer emitted.
- **Validated XML writes check more lexical values**, including IDs/IDREFs, language tags, enumerations, and array bounds. Invalid values can now block a validated write (`XDD_LEXICAL_VALUE_INVALID`). These checks are a subset of XSD validation.
- **Sub-object `ObjFlags` is mapped** on EDS/DCF reads, including module fixed sub-objects, and on XDD/XDC reads. INI code should use `CanOpenSubObject.ObjFlags` rather than a preserved `RemainingEntries["ObjFlags"]` key.
- **Retained INI sections keep relative placement** before the next generated source section. CPJ topologies keep their original names; newly constructed topologies receive unused generated names. DCF compact value/denotation lists for objects without sub-objects stay in `AdditionalSections` with `INI_ORPHAN_COMPANION_SECTION`.
- **XDD/XDC retains additional profiles, comments and processing instructions**, plus independent device/network file metadata. Array-member projection no longer treats a whole-array composite initializer as a scalar default.
- **Read-only file targets are rejected** with an inner `UnauthorizedAccessException` on the format write exception. EDS/DCF/CPJ check before text generation; XML writers check before byte serialization. `[Tools] Items` is no longer limited to 255; only existing canonical `[ToolN]` sections within the Unsigned32 count are visited.

The opt-in `RequireIso646` and `CheckLineLength` findings carry `ValidationSeverity.Warning`. Warnings block validated writes by default. From v1.17.0, `AllowWarnings` can relax that write policy.

New write validation options take effect only with `ValidateBeforeWrite = true`. Existing `CanOpenWriteOptions.Validated` still selects default rules; XDD/XDC writes skip INI-only text/list checks even when given `CanOpenValidationOptions.Strict`.

### Behavior changes since v1.13.0

These are the places where the same call produces a different result after upgrading from v1.13.0. New properties and opt-in flags are not listed here.

- **Lenient EDS/DCF reads no longer abort** on a malformed `ObjectType`, `DataType`, `SubNumber`, `CompactSubObj`, `ObjFlags`, object-list index, `[DeviceInfo]` number, `[DeviceComissioning]` number, comment/`Tools`/module counter, or `[DynamicChannels]` `NrOfSeg` / `Type` / `PPOffset`. The object or section is kept, the absent-key default is used, and `Read*WithDiagnostics` reports a `ParseDiagnostic`. `StrictParsing` still throws `EdsParseException` with the same code. A readable `NodeID` outside 1–127 is kept in lenient mode (`INVALID_NODE_ID`) instead of failing the read.
- **DCF output uses `[DeviceComissioning]`** (CiA 306-1, one `m`). Readers of both spellings are unchanged. If a file contains both spellings, the normative one is loaded and the other stays in `AdditionalSections`.
- **`$NODEID` with several `+` offsets** (`$NODEID+0x200+1`) is evaluated. v1.13.0 rejected that form. A single `-` offset is unchanged.
- **Sub-index sections above `SubNumber` are loaded.** v1.13.0 stopped at `SubNumber` and dropped the rest (for example `[1010sub4]` when `SubNumber=3`).
- **Written `SubNumber`** is the count of described sub-indexes including `00h` and excluding `FFh`, not the highest sub-index. **`Comments.Lines`** is written from the comment lines, not from the stored `Lines` value. A validated EDS/DCF write rejects a gap in those line numbers.
- **CiA 306-1 Table 7 keys** that the object type does not support are still read (diagnostic `INI_OBJECT_KEY_NOT_SUPPORTED`) and are omitted on write, including on `[MxFixedxxxx]`, `[MxFixedxxxxsubx]`, and `[MxSubExtxxxx]`.
- **A missing `EDSVersion` reads as `3.0`** (CiA 306-1 Table 1). A model you construct in code still defaults `EdsFileInfo.EdsVersion` to `4.0`. A DOMAIN object with an absent `DataType` or `AccessType` reads as data type `0x000F` and access `rw`.
- **Typed `OCTET_STRING` formatting** no longer prefixes `0x` (CiA 306-1 §6.3). Parsing still accepts both forms. An empty `byte[]` is formatted as `"0x"` so it stays distinct from an unset value.
- **`ConvertToDcf` description** is `DCF generated from EDS` when `FileInfo.FileName` is missing or whitespace, and `DCF generated from {FileName}` otherwise (the file name is trimmed).
- **XDD/XDC `fileVersion`** is a free string. Strict mode no longer rejects non-numeric text; the original is kept in `FileVersionText` and reported (`XDD_FILE_VERSION_MAJOR_MINOR` or `XDD_FILE_VERSION_NOT_NUMERIC`). `100 Kbps` and `auto-baudRate` are known baud rates. `nodeID` accepts the `xsd:unsignedByte` lexical space (surrounding whitespace and a leading `+`). `actualBaudRate` `100 Kbps` sets `Baudrate` to 100.
- **CPJ `NodeXPresent`** values other than `0x00` / `0x01` (and the aliases `0`, `1`, `true`, `false`, `yes`, `no`, `0x0`, `0x1`) are reserved: lenient mode treats them as not present and reports `CPJ_RESERVED_NODE_PRESENT`; strict mode throws. `Nodes` without a `0x` prefix is reported as `CPJ_NODES_NOT_HEX` (strict: throw).
- **File writes normally use a temporary file and replacement** (see [runtime and filesystem limits](api-reference.md#file-write-guarantees)), and a null model throws `ArgumentNullException` instead of a format write exception. Unix modes of an existing file are preserved, and symbolic links are followed. An explicit `Encoding` no longer turns invalid bytes into U+FFFD. INI section names, keys, and values that cannot round-trip are rejected on every EDS/DCF/CPJ write.
- **EDS/DCF file times** read from XDD (`xsd:time`) are written as `hh:mmAM/PM`. A value that is neither form is written unchanged; a validated EDS/DCF write reports `INI_FILE_TIME_INVALID`.

---

## Why Migrate?

Starting with v1.9.0, the recommended API uses format-specific entry points on `CanOpenFile`:

| Format | Entry point |
|--------|-------------|
| EDS | `CanOpenFile.Eds` |
| DCF | `CanOpenFile.Dcf` |
| CPJ | `CanOpenFile.Cpj` |
| XDD | `CanOpenFile.Xdd` |
| XDC | `CanOpenFile.Xdc` |

These entry points provide:

- **`CanOpenFileOptions`** — configurable input size limits in one place
- **`CanOpenWriteOptions`** — optional pre-write model validation
- **Stream and async overloads** — without adding more facade methods
- **Consistent naming** — `ReadFile`, `WriteFile`, `ReadString`, `WriteToString`, etc.

Legacy `Read*` / `Write*` / `EdsToDcf` facade methods remain for backward compatibility and delegate to the same implementation. All legacy `Read*` / `Write*` overloads are marked `[Obsolete]` (advisory), including options, stream, and async overloads. They remain available until a future major release. The `EdsToDcf` overload taking an explicit `DateTime timestamp` is intentionally retained without `[Obsolete]`; prefer `Eds.ConvertToDcf` for new code. `Validate`, `EnsureValid`, and their async methods remain current API.

---

## Facade → Format Entry Point

Each format uses the same method names on its entry point. Replace the legacy facade prefix with the matching entry point:

| Legacy facade method | Canonical replacement |
|----------------------|------------------------|
| `ReadEds(...)`, `ReadDcf(...)`, … | `Eds.ReadFile(...)`, `Dcf.ReadFile(...)`, … |
| `ReadEdsFromString(...)`, … | `Eds.ReadString(...)`, `Dcf.ReadString(...)`, … |
| `ReadEds(stream, ...)`, … | `Eds.ReadStream(stream, ...)`, `Dcf.ReadStream(stream, ...)`, … |
| `ReadEdsAsync(path, ...)`, … | `Eds.ReadFileAsync(path, ...)`, `Dcf.ReadFileAsync(path, ...)`, … |
| `WriteEds(...)`, … | `Eds.WriteFile(...)`, `Dcf.WriteFile(...)`, … |
| `WriteEds(model, stream)`, … | `Eds.WriteStream(model, stream)`, … |
| `WriteEdsAsync(...)`, … | `Eds.WriteFileAsync(...)`, `Eds.WriteStreamAsync(...)`, … |
| `WriteEdsToString(...)`, … | `Eds.WriteToString(...)`, `Dcf.WriteToString(...)`, … |
| `ReadEdsAsync(stream, ...)`, … | `Eds.ReadStreamAsync(stream, ...)`, … |
| `EdsToDcf(...)` (no timestamp) | `Eds.ConvertToDcf(...)` — obsolete |
| `EdsToDcf(..., DateTime timestamp, ...)` | Prefer `Eds.ConvertToDcf(..., timestamp, ...)`; facade overload kept (not obsolete) |

`CanOpenFile.Validate(...)` and `CanOpenFile.EnsureValid(...)` are unchanged.

These `CanOpenFile` static members are **not** marked `[Obsolete]`:

| Member | Notes |
|--------|-------|
| `Validate(...)` / `ValidateAsync(...)` | Unchanged validation entry points |
| `EnsureValid(...)` / `EnsureValidAsync(...)` | Throw-on-invalid helpers for EDS/DCF/CPJ |
| `EdsToDcf(..., DateTime timestamp, ...)` | Intentional retained shim; prefer `Eds.ConvertToDcf` for new code |
| Format entry points (`Eds`, `Dcf`, `Cpj`, `Xdd`, `Xdc`) | Canonical API |


---

## Example Migration

```csharp
// Before (legacy facade)
var eds = CanOpenFile.ReadEds("device.eds");
var dcf = CanOpenFile.EdsToDcf(eds, nodeId: 2, baudrate: 500);
CanOpenFile.WriteDcf(dcf, "device_node2.dcf");
```

```csharp
// After (canonical entry points)
var eds = CanOpenFile.Eds.ReadFile("device.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 2, baudrate: 500);
CanOpenFile.Dcf.WriteFile(dcf, "device_node2.dcf");
```

---

## Input Size Limits

Pass `CanOpenFileOptions` instead of a bare `maxInputSize` parameter:

```csharp
// Before
var xdd = CanOpenFile.ReadXdd("device.xdd", maxInputSize: 50L * 1024 * 1024);
```

```csharp
// After
var xdd = CanOpenFile.Xdd.ReadFile(
    "device.xdd",
    new CanOpenFileOptions { MaxInputSize = 50L * 1024 * 1024 });
```

---

## Pre-Write Validation

Use `CanOpenWriteOptions.Validated` on format entry point write methods. To let
warnings pass and fail the write only on errors, also set `AllowWarnings`. See
[read, write, and validation options](options.md#validated-writes).

```csharp
// Before — no built-in write-time validation on facade methods
CanOpenFile.WriteDcf(dcf, "updated.dcf");

// After — validate automatically before writing
CanOpenFile.Dcf.WriteFile(dcf, "updated.dcf", CanOpenWriteOptions.Validated);
```

Or validate explicitly without writing:

```csharp
var issues = CanOpenFile.Validate(dcf);
if (issues.Count == 0)
    CanOpenFile.Dcf.WriteFile(dcf, "updated.dcf");
```

---

## EDS-to-DCF Conversion

```csharp
// Before
var dcf = CanOpenFile.EdsToDcf(eds, nodeId: 2, baudrate: 500);
```

```csharp
// After
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 2, baudrate: 500);
```

For deterministic generated timestamps (recommended in tests and reproducible builds), pass an explicit `DateTime`:

```csharp
var dcf = CanOpenFile.Eds.ConvertToDcf(
    eds, nodeId: 2, timestamp: DateTime.UtcNow, baudrate: 500);
```

---

## Stream and Async I/O

These capabilities are available only on format entry points:

```csharp
// Stream-based read
using var stream = File.OpenRead("device.eds");
var eds = CanOpenFile.Eds.ReadStream(stream);
```

```csharp
// Async file I/O
using var cts = new CancellationTokenSource();
var eds = await CanOpenFile.Eds.ReadFileAsync("device.eds", cancellationToken: cts.Token);
await CanOpenFile.Eds.WriteFileAsync(eds, "device_updated.eds", cancellationToken: cts.Token);
```

Stream overloads do **not** dispose input or output streams — the caller owns stream lifetime.

---

## See Also

- [Getting Started](getting-started.md)
- [API Reference](api-reference.md)
- [Model Validation](api-reference.md#model-validation)
- [Changelog](changelog.md)
- [CHANGELOG v1.9.0](https://github.com/dborgards/eds-dcf-net/releases/tag/v1.9.0)
- [SRDO mapping presence](srdo-mapping-presence.md)
