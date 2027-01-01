# CANopen FD file conformance matrix

The reference run uses CiA 1301 1.1.0, CiA 1310-1 1.0.0 §6.4 and
CiA 1311-1 1.0.1 Annex A. Scope is limited to file processing.
Schema validity, strict parsing and model validation are separate results.

| Operation | Supported scope | Reproducible evidence |
| --- | --- | --- |
| Legacy FD XDD/XDC | Import with diagnostics, unchanged update and isolated 1017h edit on all eight inputs | [Import](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorImportTests.cs) and [roundtrip](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorRoundTripTests.cs) |
| Strict input | Reject all eight legacy originals. Check the original document against locally supplied schemas. | [Schema tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdSchemaTests.cs) |
| Canonical export | All eight exports pass Annex A. Review the loss list for label choices, reserved dummy entries and legacy clock metadata. Strict parsing can still reject retained node-relative defaults and legacy literals such as REAL32 `0`, non-ASCII visible text or file references with unescaped spaces or non-ASCII characters, even with no export losses. | [Roundtrip tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorRoundTripTests.cs) |
| Semantic validation | Strict and compatibility rules, declared roles and PDO checks. Legacy exceptions require explicit opt-in. | [Validation](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorValidationTests.cs) and [clause coverage](reading-and-writing-xdd-xdc-files.md#file-level-conformance-and-communication-roles) |
| Profiles | Opt-in checks for 401-F 1.0, 406-F and 410-F 1.1. No dedicated 402-6 or 408-F checks. | [Scope](reading-and-writing-xdd-xdc-files.md#versioned-xml-profile-checks) and [I/O tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdIoTests.cs) |
| XDD ↔ XDC | Explicit commissioning, identity preservation, loss review before dropping actual values | [Conversion tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdConversionTests.cs) |
| EDS/DCF | CiA 306 remains available for classic devices. FD models cannot be written to classic INI. | [Format guards](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdModelTests.cs) |

## External corpus

The [checksum manifest](https://github.com/dborgards/eds-dcf-net/blob/develop/tools/fd-samples.sha256)
defines exact file names and directory layout. Obtain these resources separately.

| Directory | Source | Files | Objects | Elements | Strict model errors | Compatibility errors |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| PEAK | [Digital1 DR](https://www.peak-system.com/fileadmin/media/files/EDS_IPEH-003100.zip) and [MicroMod FD](https://www.peak-system.com/fileadmin/media/files/EDS_PCAN-MicroMod-FD-Products.zip) | 4 XDD | 227 | 709 | 167 | 16 |
| NXP-SDK | [SDK 2.9.1 mirror, manager and slave examples](https://github.com/lagerdata/SDK_2.9.1_EVK-MIMXRT1064/tree/b8b26517847bdfdfc032aee1047bf0644710a11d/boards/evkmimxrt1064/canopen_examples) | 2 XDD | 72 | 237 | 21 | 4 |
| CANopenMagic | [Basic FD and Minimal FD](https://github.com/x893/CANopenMagic/tree/bf8c06429c5d354510182a144458cba1c50715a7/EDS%20Library) | 2 XDC | 33 | 71 | 12 | 3 |
| Total | | 8 | 332 | 1017 | 200 | 23 |

Counts use the tolerantly imported models with optional profiles off.
The 200 errors include eight file name findings in addition to the original
192. Each XDD name lacks its eight-digit vendor ID and each XDC name contains
a space. Compatibility reports each legacy name as one warning per document.
Compatibility leaves 20 PDO identifier errors in the six XDDs and 3 reserved
object indices (1003h, 1F50h and 1F51h) in Basic FD.xdc. Enabling profile
checks adds six coverage warnings for unconfirmed CiA 401-F versions.
No additional model errors appear.
The two sample configurations have node ID zero and unknown vendor.
No matching manufacturer XDC or independent CANopen tool roundtrip was
available. No redistribution rights are assumed for any of the inputs or the
licensed schemas. Follow each provider's terms. Only checksums, test code
and synthetic fixtures are included here.

## Independent XML exchange

The [Python driver](https://github.com/dborgards/eds-dcf-net/blob/develop/tools/check-fd-interop.py)
uses ElementTree to commission a temporary XDC directly from PEAK's
`Digital1_DR_CiA401.xdd` (CANopen Architect Professional 8.25.5874).
It checks 1018h against vendor 00000175h, product 48003100h and revision 2.
It selects node 7, network 2, bitrate index 21 and heartbeat 501.
The [.NET test](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdInteropTests.cs)
commissions a second configuration from the canonical description and edits
the Python-generated configuration to 502. It exports and reimports both.
Python compares identity, addresses, default and actual values and commissioning.
The independent libxml2 schema check passes for all eight canonical exports
and both test configurations. Both configurations are generated test data.

Run after restoring the project dependencies. The reference run used .NET
SDK 11.0.100 targeting net10.0, Python 3.9.6 and xmllint with libxml2 2.9.13.
The driver reads local inputs and uses a temporary exchange directory.

```bash
export EDS_DCF_FD_SAMPLES=/path/to/samples
export CIA1311_DIR=/path/to/annex-a
dotnet test tests/EdsDcfNet.Tests -c Release -f net10.0 --filter FullyQualifiedName~CanOpenFdVendor
python3 tools/check-fd-interop.py
```
