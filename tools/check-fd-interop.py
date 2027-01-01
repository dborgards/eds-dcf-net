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


def prepare(source, path):
    # Independent commissioning of a legacy file. Keep its original vocabulary.
    ET.register_namespace("", NS[1:-1])
    ET.register_namespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")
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


def main():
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
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        prepare(files[PEAK], work / "External.xdc")
        subprocess.run(["dotnet", "test", TOOLS.parent / "tests/EdsDcfNet.Tests",
                        "--no-restore", "-c", "Release", "-f", "net10.0", "--filter",
                        "FullyQualifiedName~CanOpenFdInteropTests"], check=True,
                       env=dict(os.environ, EDS_DCF_FD_EXCHANGE=folder,
                                EDS_DCF_FD_SAMPLES=str(samples), CIA1311_DIR=str(schema.parent)))
        for name, path in files.items():
            verify(path, work / name, schema)
        verify(files[PEAK], work / "Commissioned.xdc", schema, "501")
        verify(files[PEAK], work / "Edited.xdc", schema, "502")


if __name__ == "__main__":
    main()
