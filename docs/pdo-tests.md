# PDO tests

Does a new revision of a device description still read the same CAN frames the same way? A test case is a frame and the values that have to come out of it. `edsdcf-check pdo-test` runs the test cases of a device on the command line, so that a build notices a changed data type, mapping or bit length even when CAN-ID and length of the PDO stay the same.

The PDO simulator of [EdsDcf Studio](https://studio.eds-dcf.net/) records test cases in this format. They can also be written by hand.

## Command line

```bash
edsdcf-check pdo-test device.eds
edsdcf-check pdo-test firmware-2.0.eds --tests firmware-1.0.pdotests.json
edsdcf-check pdo-test device.eds --tests device.pdotests.json --format sarif -o pdo-tests.sarif
```

```
firmware-2.0.eds: FAILED (firmware-1.0.pdotests.json)
  passed RPDO1 Enabled
  failed TPDO1 Backwards
    0x6064:00 expected -1, got 4294967295

2 test case(s): 1 passed, 1 failed.
```

One device description (`.eds`, `.xdd`) or configuration (`.dcf`, `.xdc`) is tested at a time. Of a configuration the configured mapping counts, and its node-ID resolves `$NODEID`.

| Option | Meaning |
|---|---|
| `--tests <file>` | The test cases. Without it the file beside the device description is taken, `device.pdotests.json` for `device.eds` |
| `--format text\|json\|sarif`, `--json` | Report format, default `text` |
| `-o`, `--output <file>` | Write the report to a file |
| `-q`, `--quiet` | Only list test cases that failed (SARIF always lists only those) |

Exit codes: `0` every test case passed, `1` at least one failed, `2` usage or I/O problem. A file without any test case is also `2`, because a build that tests nothing must not look like one that passed.

A value the reader had to replace, such as a malformed number, is reported as a warning on stderr with file and line (not with `-q`). A folder that is called `pdo-test` is still checked with `edsdcf-check ./pdo-test`.

### In a pull request

```yaml
- uses: actions/checkout@v4
- run: dotnet tool install --global EdsDcfNet.Checker
- run: edsdcf-check pdo-test device.eds --format sarif -o pdo-tests.sarif
- uses: github/codeql-action/upload-sarif@v3
  if: always()
  with:
    sarif_file: pdo-tests.sarif
    category: pdo-test
```

The upload needs the permission `security-events: write`.

In SARIF every result is an error in the device description. For an EDS or DCF it has the line of the mapping entry, and the object itself as related location, because the cause can lie in either.

| Code | Meaning |
|---|---|
| PDT001 | The object has another value than expected |
| PDT002 | The PDO no longer carries the object |
| PDT003 | The frame of the test case ends before the object |
| PDT004 | The PDO is missing, or its mapping describes no CAN frame |
| PDT005 | The CAN FD frame exceeds the device payload limit at 1042h |
| PDT006 | The byte count of a programmatically constructed frame cannot be encoded by a CAN FD DLC |

These codes are not part of the validation rules, so `--severity` and `edsdcf-check.json` do not apply to them.

## When a test case fails

- An expected object has another value, is no longer in the PDO, or lies behind the end of the frame.
- The PDO is missing, disabled or has an invalid mapping.
- A CAN FD frame must fit the whole mapping and respect the device payload limit at 1042h. Padding counts toward that limit. A ten-byte mapping needs a twelve-byte frame.

An object that was added to the PDO does not fail a test case. Neither does another data type that gives the same number, such as UNSIGNED32 in place of UNSIGNED16 with the same bits set.

What the files do not say cannot be found: another unit or scaling, or firmware that does not do what its description says.

## File format

```json
{
  "pdoTests": 1,
  "tests": [
    {
      "name": "Enabled",
      "pdo": "RPDO1",
      "frame": "0F 00 E8 03 00 00",
      "expected": [
        { "object": "0x6040:00", "value": "15" },
        { "object": "0x607A:00", "value": "1000" }
      ]
    }
  ]
}
```

| Property | Meaning |
|---|---|
| `pdoTests` | Version of the format, `1` |
| `name` | Any text that says what is tested |
| `pdo` | `RPDO1` to `RPDO512` or `TPDO1` to `TPDO512`, seen from the device |
| `frame` | Hexadecimal data bytes without the CAN-ID. Classic CAN accepts 1–8 bytes. CAN FD accepts 0–8, 12, 16, 20, 24, 32, 48 or 64 bytes. |
| `expected` | At least one object with its value. An object that is mapped twice is listed twice, in the order of the mapping |

A value is raw, without scaling or unit. It is a decimal number, also with a leading zero, or `0x…` for the pattern of the bits. A REAL32 or REAL64 can have a decimal point; such a number stands for the REAL closest to it, while an integer is compared exactly. An object whose data type is not known gives the pattern of its bits.

Bytes are read as CiA 301 packs them: the first mapped object starts at the lowest bit of byte 0, and the lowest byte goes first. An unknown property is an error, so that a typing error does not go unnoticed.

## Library

```csharp
using EdsDcfNet;
using EdsDcfNet.PdoTesting;

var device = CanOpenFile.Eds.ReadFile("firmware-2.0.eds");
var tests = CanOpenPdoTests.LoadFile("firmware-1.0.pdotests.json");

foreach (var result in CanOpenPdoTests.Run(device, tests).Where(r => !r.Passed))
{
    Console.WriteLine(result.Case.PdoName + " " + result.Case.Name);
    foreach (var deviation in result.Deviations)
    {
        Console.WriteLine("  " + deviation.ToDisplayString());
    }
}
```

A second overload of `Run` takes a `DeviceConfigurationFile`.
For FD inputs, pass `device.DeviceInfo.Protocol` as the second argument to `CanOpenPdoTests.LoadFile` or `Parse`. Check `IsFrameLengthInvalid`, `IsFrameTooShort` and `IsFrameTooLong` separately from `IsPdoMissing`.
