"""Offline cross-check of EdsDcfNet exports using ElementTree and libxml2."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

TOOLS = Path(__file__).resolve().parent
NS = "{http://www.canopenfd.org/xml/1.0}"
PEAK = "Digital1_DR_CiA401.xdd"


def check(ok, message):
    if not ok:
        raise ValueError(message)


def entries(root):
    values = {}
    for obj in root.iter(NS + "CANopenFDDataObject"):
        for element in obj.findall(NS + "CANopenFDDataElement"):
            key = (int(obj.attrib["index"], 16), int(element.attrib["subIndex"], 16))
            check(key not in values, f"Duplicate address {key}")
            values[key] = element
    return values


def audit(files):
    """Check the corpus-specific evidence directly, independently of the .NET reader."""
    enabled = disabled = 0
    for path in files:
        root = ET.parse(path).getroot()
        data = entries(root)
        version = int(data[0x1030, 1].attrib["defaultValue"], 0)
        if path.suffix == ".xdc":
            check(version == 0, f"{path.name} unexpected communication edition")
            indices = {int(obj.attrib["index"], 16) for obj in root.iter(NS + "CANopenFDDataObject")}
            reserved = indices.intersection({0x1003, 0x1F50, 0x1F51})
            expected = {0x1003, 0x1F50, 0x1F51} if path.name == "Basic FD.xdc" else set()
            check(reserved == expected, f"{path.name} reserved objects changed")
            continue
        check(version == 0x51500100 and int(data[0x1030, 2].attrib["defaultValue"], 0) == 0x19100300,
              f"{path.name} unexpected profile declarations")
        for (index, sub), element in data.items():
            if not (0x1800 <= index <= 0x19FF and sub == 1):
                continue
            value = element.attrib["defaultValue"]
            check(value.startswith("$NODEID+0x") and "actualValue" not in element.attrib,
                  f"{path.name} unexpected TPDO declaration")
            offset = int(value.removeprefix("$NODEID+"), 16)
            base = 0x180 + (index - 0x1800) * 0x100
            check(offset in (0x40000000 + base, 0xC0000000 + base) and base <= 0x480,
                  f"{path.name} unexpected TPDO base")
            for node in range(1, 128):
                cob = offset + node
                check(cob & 0x40000000 and 0x181 <= (cob & 0x1FFFFFFF) <= 0x4FF,
                      f"{path.name} {index:04X}:01 node {node} unexpected bit 30 or CAN-ID")
            if offset & 0x80000000:
                disabled += 1
            else:
                enabled += 1
    check((enabled, disabled) == (12, 8), "TPDO totals changed")
    print(f"TPDO bit 30 set for all 127 node IDs: {enabled} enabled, {disabled} disabled")


def prepare(source, path):
    # Independent commissioning of a legacy file. Keep its original vocabulary.
    tree = ET.parse(source)
    root = tree.getroot()
    for body in root.iter(NS + "ProfileBody"):
        body.set("fileName", path.name)
    check(any(r.get("bitratesIndex") == "21" for r in root.iter(NS + "supportedBitrates")),
          "PEAK fixture does not advertise index 21")
    addresses = entries(root)
    check(tuple(int(addresses[0x1018, i].attrib["defaultValue"], 0) for i in (1, 2, 3))
          == identity(root), "PEAK description and 1018h identity disagree")
    management = root.find(".//" + NS + "NetworkManagement")
    ET.SubElement(management, NS + "deviceCommissioning", nodeID="7", nodeName="",
                  bitratesIndexActual="21", clockValActual="80", netNumber="2",
                  netName="", master="false")
    addresses[0x1017, 0].set("actualValue", "501")
    tree.write(path, encoding="utf-8", xml_declaration=True)


def identity(root):
    node = root.find(".//" + NS + "DeviceIdentity")
    return tuple(int(node.findtext(NS + name), 0)
                 for name in ("vendorID", "productCode", "revisionNumber"))


def verify(original, export, schema, heartbeat=None):
    subprocess.run(["xmllint", "--nonet", "--noout", "--schema", schema, export], check=True)
    before, after = (ET.parse(p).getroot() for p in (original, export))
    check(identity(before) == identity(after), f"{export.name} identity changed")
    source, result = entries(before), entries(after)
    check(source.keys() == result.keys(), f"{export.name} address set changed")
    for key, element in source.items():
        for field in ("defaultValue", "actualValue"):
            expected = element.get(field)
            if heartbeat and key == (0x1017, 0) and field == "actualValue":
                expected = heartbeat
            check(result[key].get(field) == expected, f"{export.name} {key} {field} changed")
    node = after.find(".//" + NS + "deviceCommissioning")
    if heartbeat:
        check([node.get(k) for k in ("nodeID", "networkID", "actualBitrates")] == ["7", "2", "21"],
              "Unexpected commissioning")
        check(all(b.get("fileName") == export.name for b in after.iter(NS + "ProfileBody")),
              "Profile file names disagree")
    elif original.suffix == ".xdc":
        previous = before.find(".//" + NS + "deviceCommissioning")
        for old, new in (("nodeID", "nodeID"), ("netNumber", "networkID"),
                         ("bitratesIndexActual", "actualBitrates"), ("master", "master")):
            check(previous.attrib[old] == node.attrib[new], f"{export.name} {new} changed")
    else:
        check(node is None, f"{export.name} unexpected commissioning")
    print(f"{export.name} OK ({len(result)} entries)")


def audit_schema_pairs(schema):
    """Separate Annex A acceptance from the model and profile checks in the .NET tests."""
    fixtures = TOOLS.parent / "tests/EdsDcfNet.Tests/Fixtures/CanOpenFd"
    command = ["xmllint", "--nonet", "--noout", "--schema", schema]
    names = ("Probe", "Languages", "Encoder", "Slope", "Inputs", "Valve", "HydraulicDrive",
             "Axes", "Inverter", "Services", "Joystick2D", "Joystick3D", "Gateway", "GatewayDual")
    for name in names:
        subprocess.run([*command, fixtures / (name + ".xdc")], check=True)

    for name in ("Gateway", "GatewayDual"):
        data = entries(ET.parse(fixtures / (name + ".xdc")).getroot())
        check(int(data[0x60, 0].attrib["defaultValue"], 0) == 48 * 8, "Unexpected IO_LINK_DATA width")
        for field in ("defaultValue", "actualValue"):
            port = 1 if field == "actualValue" and name == "GatewayDual" else 0
            active = [i for i in range(16) if (0x6400 + i * 16, 1) in data
                      and data[0x6400 + i * 16, 1].get(field, data[0x6400 + i * 16, 1].get("defaultValue")) == "3"]
            check(active == [port], f"{name} unexpected {field} port assignment")
            for index, direction in ((0x1600, "r"), (0x1A00, "t")):
                entry = data[index, 1]
                word = int(entry.get(field, entry.attrib["defaultValue"]), 0)
                target = 0x6000 + port * 16 + (direction == "r")
                check(word == (target << 16 | 0x0208) and data[target, 2].get("accessPDO") == direction,
                      f"{name} wrong {field} PDO direction or port")

    variants = (
        ("Probe", 'granularity="0"', 'granularity="9"', True),
        ("Probe", 'bitratesIndex="22"', 'bitratesIndex="23"', True),
        ("Probe", 'defaultValue="0x1234ABCD"', '', True),
        ("Languages", 'lang="en">Counter and status', 'lang="not_a_language">Counter and status', False),
        ("Probe", "<vendorID>", '<vendorID readOnly="maybe">', False),
        ("Services", "0x80000180", "0x00000180", True),
        ("Services", "0x80000100", "0xC0000100", True),
        ("Services", "0x87", "0x40000087", True),
        ("Services", "0x007FFFFF", "0x00070001", True),
        ("Services", "0x00010001", "0x00010000", True),
        ("Services", 'name="Module count"', 'name="Module count" actualValue="1"', True),
        ("Services", 'unit="ms"', 'unit="s"', True),
        ("Joystick2D", "0x60000408", "0x60000108", True),
        ("Joystick3D", "0x64010310", "0x64010110", True),
        ("Gateway", "0x00000180", "0x00000181", True),
        ("GatewayDual", "0x60110208", "0x60100208", True),
    )
    for name, old, new, valid in variants:
        source = (fixtures / (name + ".xdc")).read_text(encoding="utf-8")
        check(source.count(old) == 1, f"Expected exactly one {old} in {name}")
        candidate = source.replace(old, new).encode("utf-8")
        ET.fromstring(candidate)
        result = subprocess.run([*command, "-"], input=candidate, capture_output=True)
        if valid:
            result.check_returncode()
        else:
            field = b"lang" if name == "Languages" else b"readOnly"
            check(result.returncode == 3 and field in result.stderr, f"Unexpected schema result: {result.stderr}")
    rights = (("Encoder", 0x6000), ("Valve", 0x6044))
    for name, index in rights:
        root = ET.parse(fixtures / (name + ".xdc")).getroot()
        entry = entries(root)[index, 0]
        check(entry.get("accessUSDO") == "rw", f"Unexpected {index:04X}h access")
        entry.set("accessUSDO", "ro")
        subprocess.run([*command, "-"], input=ET.tostring(root), check=True)
    print(f"Annex A: {len(names)} fixtures and {len(variants) + len(rights)} targeted mutations checked")


def audit_dictionary_pairs(work, schema):
    """Check the exact inputs used by the library, checker and MCP against Annex A."""
    changes = {
        48: ("2002", "01", "dataType", "05", "0E"),
        49: ("2002", "00", "defaultValue", "1", "2"),
        50: ("2002", "01", "dataType", "05", "40"),
        51: ("2003", "FF", "defaultValue", "0x00000507", "0x00000509"),
        52: ("0002", "00", "defaultValue", "8", "9"),
        53: ("2003", None, "name", "Sample", "Bad_Name"),
        54: ("2004", "00", "lowLimit", None, "0"),
        56: ("6000", "00", "defaultValue", "1", "1001"),
    }
    command = ["xmllint", "--nonet", "--noout", "--schema", schema]
    for name in ("Slope.xdc", "1234ABCD_Slope.xdd"):
        subprocess.run([*command, work / name], check=True)
        for case in range(48, 57):
            path = work / f"FD-{case}-{name}"
            expected = ET.parse(work / name).getroot()
            if case == 55:
                header = expected.findall(f".//{NS}ProfileHeader")[1]
                header.remove(header.find(NS + "ProfileName"))
            else:
                index, sub, field, old, new = changes[case]
                obj = expected.find(f".//{NS}CANopenFDDataObject[@index='{index}']")
                target = obj if sub is None else obj.find(f"{NS}CANopenFDDataElement[@subIndex='{sub}']")
                check(target.get(field) == old, f"Unexpected positive field for {path.name}")
                target.set(field, new)
            check(ET.tostring(expected) == ET.tostring(ET.parse(path).getroot()), f"Unexpected delta in {path.name}")
            result = subprocess.run([*command, path], capture_output=True, text=True)
            if case == 55:
                check(result.returncode == 3 and "ProfileName" in result.stderr, result.stderr)
            else:
                check(result.returncode == 0, result.stderr)
    print("Annex A: 2 dictionary positives and 18 single-field mutations checked")


def main():
    # Unprefixed xsi:type values depend on preserving the default namespace.
    ET.register_namespace("", NS[1:-1])
    ET.register_namespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")
    samples = Path(os.environ["EDS_DCF_FD_SAMPLES"]).resolve()
    schema = Path(os.environ["CIA1311_DIR"]).resolve() / "CANopenFD_Base.xsd"
    print("Python", sys.version)
    subprocess.run(["xmllint", "--version"], check=True)
    files = {}
    for line in (TOOLS / "fd-samples.sha256").read_text().splitlines():
        digest, name = line.split("  ", 1)
        path = samples / name
        check(hashlib.sha256(path.read_bytes()).hexdigest() == digest, f"Changed input {name}")
        files[path.name] = path
    check(len(files) == 8, "Expected eight distinct files")
    audit(files.values())
    audit_schema_pairs(schema)
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        prepare(files[PEAK], work / "External.xdc")
        subprocess.run(["dotnet", "test", TOOLS.parent / "tests/EdsDcfNet.Tests",
                        "--no-restore", "-c", "Release", "-f", "net10.0", "--filter",
                        "FullyQualifiedName~CanOpenFdInteropTests"], check=True,
                       env=dict(os.environ, EDS_DCF_FD_EXCHANGE=folder,
                                EDS_DCF_FD_SAMPLES=str(samples), CIA1311_DIR=str(schema.parent)))
        audit_dictionary_pairs(work, schema)
        for name, path in files.items():
            verify(path, work / name, schema)
        verify(files[PEAK], work / "Commissioned.xdc", schema, "501")
        verify(files[PEAK], work / "Edited.xdc", schema, "502")


if __name__ == "__main__":
    main()
