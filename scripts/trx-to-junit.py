#!/usr/bin/env python3
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def convert(trx_path: Path, junit_path: Path) -> None:
    root = ET.parse(trx_path).getroot()
    namespace = ""
    if root.tag.startswith("{"):
        namespace = root.tag.split("}", 1)[0] + "}"

    counters = root.find(f".//{namespace}Counters")
    total = int(counters.attrib.get("total", "0")) if counters is not None else 0
    failed = int(counters.attrib.get("failed", "0")) if counters is not None else 0
    passed = int(counters.attrib.get("passed", "0")) if counters is not None else 0

    suite = ET.Element("testsuite", {
        "name": trx_path.stem,
        "tests": str(total),
        "failures": str(failed),
        "errors": "0",
        "skipped": str(max(total - passed - failed, 0)),
    })

    for result in root.findall(f".//{namespace}UnitTestResult"):
        name = result.attrib.get("testName", "unknown")
        outcome = result.attrib.get("outcome", "NotExecuted")
        duration = result.attrib.get("duration", "")
        case = ET.SubElement(suite, "testcase", {"name": name, "classname": trx_path.stem, "time": duration_to_seconds(duration)})

        if outcome == "NotExecuted":
            ET.SubElement(case, "skipped")
        elif outcome != "Passed":
            failure = ET.SubElement(case, "failure", {"message": outcome, "type": outcome})
            failure.text = outcome

    ET.indent(suite, space="  ")
    junit_path.write_bytes(ET.tostring(suite, encoding="utf-8", xml_declaration=True))


def duration_to_seconds(duration: str) -> str:
    if not duration:
        return "0"
    parts = duration.split(":")
    if len(parts) != 3:
        return "0"
    try:
        hours = int(parts[0])
        minutes = int(parts[1])
        seconds = float(parts[2])
        return f"{hours * 3600 + minutes * 60 + seconds:.3f}"
    except ValueError:
        return "0"


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: trx-to-junit.py <trx-file> [<trx-file> ...]")

    for name in sys.argv[1:]:
        trx = Path(name)
        if not trx.is_file():
            raise SystemExit(f"TRX file not found: {trx}")
        convert(trx, trx.with_suffix(".xml"))
