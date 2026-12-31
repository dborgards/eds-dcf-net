# Device Profile Checks

Use the [command-line checker](command-line-checker.md) or `CanOpenIniValidator` to check whether an EDS or DCF describes the objects its device type calls for. The checks run on the INI source, so you can use them before import without a CAN adapter. They are off by default. They do not test bus traffic, timing or device behavior, and a clean report cannot establish conformance.

| Profile | [v1.18.0 packages](https://github.com/dborgards/eds-dcf-net/releases/tag/v1.18.0) | [Additional checks on main](https://github.com/dborgards/eds-dcf-net) |
|---|---|---|
| CiA 401 · Generic I/O | Digital and analog I/O objects, attributes and channel counts | Reserved indices, communication records and factory PDO mappings |
| CiA 402 · Drives | Reports `PRF004` (unsupported) | Drive type, supported modes, mode-dependent objects and generic factory PDO mappings |
| CiA 404 · Measuring devices and controllers | Reports `PRF004` (unsupported) | Function blocks, channel counts, alarms, EUROMAP objects and selected factory PDO mappings |
| CiA 406 · Encoders | Reports `PRF004` (unsupported) | Encoder classes C1–C3, scaling, position limits, diagnostics and selected PDO and SRDO mappings |
| CiA 408 · Hydraulic devices | Device capabilities, resolution, core objects and selected process records | Reserved indices, drive feedback records and recognized factory PDO mappings |
| CiA 410 · Inclinometers | Reports `PRF004` (unsupported) | Classes C1–C4, presets and offsets, resolution, safety objects and factory TPDO and SRDO mappings |
| CiA 450 · Pumps | Reports `PRF004` (unsupported) | Generic and rotodynamic pump objects, physical units, reserved values and default PDO mappings |

## Try a known failure

Run these commands from the repository root with the [missing-input example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-missing-input.eds).

```bash
file=tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-missing-input.eds
edsdcf-check --profiles "$file"
edsdcf-check --profiles --severity PRF001=error "$file"
```

The device type in `[1000]` is `0x00010191`. The low word `0x0191` selects profile 401 and the high word `0x0001` declares digital inputs. The file lacks the corresponding object `6000h`, so the checker points to the declaration that requires it.

```text
warning PRF001 [1000]: Required profile object 6000h is missing.
```

The first command exits with **0** and the second with **1**. To see the corrected object and its sub-indices, compare [cia401-digital.eds](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-digital.eds). Even when the profile requires an object such as `6000h`, list it in `[OptionalObjects]`. The communication objects `1000h`, `1001h` and `1018h` belong in `[MandatoryObjects]`.

## How profile selection works

- **Automatic detection** (`--profiles`) reads object `1000h`. For a DCF, the checker uses `ParameterValue` when supplied and falls back to `DefaultValue`. The upper 16 bits describe profile-specific functions or capabilities.
- **Explicit selection** (`--profile 401`, for example) enables the checks and replaces the profile number while retaining the declared function bits. A different declared number produces `PRF003`. The CLI accepts decimal numbers from 1 to 65535.
- **Multiple logical devices** use the high word `FFFFh`. The checker reads `67FFh`, `6FFFh` and subsequent device types through `9FFFh`, with an offset of `0800h` per slot. Prefer automatic detection on mixed devices because an override applies to every slot.

## Interpreting findings

All four rules default to **warning**. Reports include the source line, section and key when available.

| Rule | What to check |
|---|---|
| `PRF001` | Look for a missing object or sub-index required by a declared function. |
| `PRF002` | Check the object list, type, access, mapping permission and any declared fixed default. On `main`, also check reserved indices and factory mapping words. |
| `PRF003` | Compare the declared functions, logical device identities, selected values and related channel counts. |
| `PRF004` | Check whether the file supplies enough information to select the rules and whether your checker version supports the profile. Coverage may be incomplete. |

For CI that must reject unresolved profiles, use `edsdcf-check --profiles --severity PRF004=error devices/`. Use `--warnings-as-errors` to fail on **all** warnings, including those from the generic checks. See [report formats and exit codes](command-line-checker.md#reports-and-exit-codes) and the [C# options](api-reference.md#device-profile-options-v1180).

To list what a profile requires or allows instead of checking for violations, use [`CanOpenDeviceProfiles`](api-reference.md#profile-objects-v1210).

## What v1.18.0 checks

**CiA 401.** Function bits select `6000h` (digital inputs), `6200h` (digital outputs), `6401h` (analog inputs) and `6411h` (analog outputs). Analog inputs also need `6423h`. The checker handles expanded arrays and compact templates, with explicit sub-indices taking precedence. The profile rules accept `0/1`, `false/true`, `no/yes` and `0x0/0x1` for `PDOMapping`. A channel-count warning merits review if a device implements an optional function on only some channels.

**CiA 408.** The checker requires `6040h`, `6041h` and `6042h`, plus `6044h` and `6045h` for resolution selectors `10b` and `11b`. Capabilities and control mode determine which process records to check, including spool position, pressure and flow. See the [valve example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia408-valve.eds) and [coverage by object and control mode](cia408-profile-checking.md).

For comparisons against fixed factory values, the checker uses a declared `DefaultValue`. Omitting the key leaves that comparison open. A configured DCF `ParameterValue` can differ from the factory setting. The generic value checks still apply.

## Additional checks on main

These examples use the [source at `b45f56c`](https://github.com/dborgards/eds-dcf-net/tree/main). Run them from that checkout with the [build prerequisites](contributing.md#building-from-source).

```bash
dotnet run --project src/EdsDcfNet.Checker -- --profiles tests/EdsDcfNet.Tests/Fixtures/Profiles/cia402-drive.eds
dotnet run --project src/EdsDcfNet.Checker -- --version
```

An ordinary source build reports `0.0.0`. The release workflow supplies the package version at pack time. Use `git rev-parse --short HEAD` to identify a local checkout.

**CiA 401 I/O.** The additional rules cover reserved indices on generic modules, the error register, the SYNC counter and PDO communication records. For example, a generic PDO for an undeclared I/O function must start disabled. A nonzero `CompactPDO` allows implicit communication records.

**CiA 402 drives.** Each logical drive needs a controlword (`6040h`), a statusword (`6041h`) and the supported drive modes (`6502h`). Multiple supported modes also require `6060h` and `6061h`. The capability mask determines the required objects. For example, selecting mode 3 in `6060h` when `6502h` advertises only profile position produces `PRF003`. The checker compares factory and configured modes separately. It also recognizes the legacy multiple-drive marker `0x0FFF0192`.

**CiA 404 measuring devices and controllers.** Automatic detection uses profile number `0194h`. Declared function bits require the matching I/O, controller and alarm objects, including `6000h` for digital inputs and `6600h` for the first alarm. EUROMAP bits select the optional part 2 objects. See the [measurement example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia404-measurement.eds) and [CiA 404 coverage](profile-checking.md#cia-404-measuring-devices-and-controllers).

**CiA 406 encoders.** Automatic detection uses profile number `0196h`. Encoder classes C1–C3 and the declared encoder type determine the required objects, including `6004h` and, for linear types, `6005h`. The checker also recognizes CANopen FD logical-device lists in `1000h`. See the [encoder example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia406-encoder.eds) and [CiA 406 coverage](profile-checking.md#cia-406-encoders).

**CiA 408 hydraulic devices.** Additional rules flag selected reserved indices and check drive feedback records at `6501h`, `6581h` and `6601h` when present. For recognized PDO layouts, the factory control mode in `6043h` determines which mapping to expect.

**CiA 410 inclinometers.** Automatic detection uses profile number `019Ah`. The declared class selects one or two axes with 16-bit or 32-bit values, for example `6010h` and `6020h` for C2. CANopen FD logical-device lists are recognized as well. See the [inclinometer example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia410-inclinometer.eds) and [CiA 410 coverage](profile-checking.md#cia-410-inclinometers).

**CiA 450 pumps.** Automatic detection uses profile number `01C2h`. All pump types need the generic objects such as `6005h` (control) and `6007h` (identification). Rotodynamic pumps (`0x03xx01C2`) also use the objects from `6300h` and a default TPDO. See the [pump example](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia450-pump.eds) and [CiA 450 coverage](profile-checking.md#cia-450-pumps).

**Factory PDO mappings.** A generic PDO check can accept a mappable value of the right width even when it represents the wrong signal. In the [digital I/O example on main](https://github.com/dborgards/eds-dcf-net/blob/main/tests/EdsDcfNet.Tests/Fixtures/Profiles/cia401-digital.eds), changing `[1A00sub1]` from `0x60000108` (inputs) to `0x60020108` (polarity) produces `PRF002` with `--profiles`. The checker compares the factory count and active mapping defaults. DCF `ParameterValue` and `[xxxxValue]` entries affect the configured mapping, which the generic PDO rules check separately.

See the [profile rules and drive mode table](profile-checking.md), [CiA 404 measuring devices](profile-checking.md#cia-404-measuring-devices-and-controllers), [CiA 406 encoders](profile-checking.md#cia-406-encoders), [CiA 410 inclinometers](profile-checking.md#cia-410-inclinometers), [CiA 450 pumps](profile-checking.md#cia-450-pumps) and [CiA 408 mapping recognition](cia408-profile-checking.md#factory-pdo-mapping-recognition) for the layouts covered.
