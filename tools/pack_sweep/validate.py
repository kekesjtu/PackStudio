"""Check native execution records, XML schemas and DES field assertions."""

import json
from collections import Counter, defaultdict
from pathlib import Path
from xml.etree import ElementTree as ET

from tools.floscript.des import read_des
from tools.floscript.environment import INSTALLATION
from tools.floscript.script import validate as validate_xml


def validate_point(
    directory: Path, installation: Path = INSTALLATION, *, reference_root: Path | None = None,
) -> dict:
    case = json.loads((directory / "case.json").read_text(encoding="utf-8"))
    provenance = json.loads((directory / "native_run.json").read_text(encoding="utf-8"))
    checks = provenance["checks"]
    if provenance["status"] != "success" or not checks["script_schema"] or not checks["outputs"]:
        raise ValueError(f"native execution failed: {directory}")
    validate_xml(directory / "script.xml", installation)
    validate_xml(directory / "model.xml", installation, floxml=True)
    parameters = read_des(directory / "model.des")
    if not parameters:
        raise ValueError(f"empty native DES: {directory}")
    result = {
        "template": case["template"],
        "point": case["id"],
        "status": "passed",
        "script_xsd": "passed",
        "floxml_xsd": "passed",
        "provenance": "passed",
        "des_parameter_count": len(parameters),
        "validation_scope": "native export, XSD and DES readback",
    }
    metadata = case["metadata"]
    if expected := metadata.get("expected_des"):
        if any(parameters.get(k) != value for k, value in expected.items()):
            raise ValueError(f"DES readback differs from field assertions: {directory}")
        if "target" not in metadata:
            result["des_assertions"] = expected
    if "target" in metadata:
        keys = metadata.get("readback_keys", expected or [])
        if not keys and "des_key" in metadata:
            keys = [metadata["des_key"]]
        result["target_readback"] = {k: parameters.get(k) for k in keys}
    if absent := metadata.get("absent_cuboids"):
        names = {node.findtext("name") for node in ET.parse(directory / "model.xml").iter("cuboid")}
        if unexpected := names.intersection(absent):
            raise ValueError(f"unexpected native cuboids {sorted(unexpected)}: {directory}")
        result["absent_cuboids"] = absent
    if reference_root is not None and "comparison_baseline" in metadata:
        package = reference_root / "packages" / case["template"]
        baseline = (reference_root / metadata["comparison_baseline"]).resolve()
        if not baseline.is_relative_to(package) or not (baseline / "case.json").is_file():
            raise ValueError(f"invalid comparison baseline: {directory}")
        if "expected_des_changes" in metadata:
            previous = read_des(baseline / "model.des")
            changed = {
                k: parameters.get(k)
                for k in previous.keys() | parameters.keys()
                if previous.get(k) != parameters.get(k)
            }
            if changed != metadata["expected_des_changes"]:
                raise ValueError(
                    f"DES differential differs from field assertions: {directory}: {changed}"
                )
            result["des_changes"] = changed
    return result


def validate_tree(root: Path, installation: Path = INSTALLATION) -> dict:
    root = root.resolve()
    index = json.loads((root / "index.json").read_text(encoding="utf-8"))
    if index["schema"] != "packstudio.reference-tree/v1":
        raise ValueError("unsupported reference index")
    indexed = set(index["points"])
    if len(indexed) != len(index["points"]):
        raise ValueError("duplicate point in reference index")
    results = []
    packages = set()
    categories = Counter()
    parameter_values = defaultdict(set)
    option_values = defaultdict(set)
    option_baselines = {}
    for relative in index["points"]:
        point = (root / relative).resolve()
        parts = relative.split("/")
        if any(part in {"", ".", ".."} for part in parts):
            raise ValueError(f"invalid indexed sample path: {relative}")
        if parts[0] == "materials":
            if len(parts) != 2 or point.parent != root / "materials":
                raise ValueError(f"invalid indexed sample path: {relative}")
            report = validate_point(point, installation, reference_root=root)
            if report["point"] != relative or report["template"] not in index["packages"]:
                raise ValueError(f"indexed sample identity differs: {relative}")
            categories["materials"] += 1
        elif parts[0] == "packages":
            if len(parts) < 4 or not point.is_relative_to(root / "packages" / parts[1]):
                raise ValueError(f"invalid indexed sample path: {relative}")
            report = validate_point(point, installation, reference_root=root)
            if (report["point"], report["template"]) != (relative, parts[1]):
                raise ValueError(f"indexed sample identity differs: {relative}")
            packages.add(parts[1])
            categories[parts[2]] += 1
        else:
            raise ValueError(f"invalid indexed sample path: {relative}")
        metadata = json.loads((point / "case.json").read_text(encoding="utf-8"))["metadata"]
        baseline = metadata.get("comparison_baseline")
        if baseline is not None and baseline not in indexed:
            raise ValueError(f"unindexed comparison baseline: {relative}")
        if parts[0] == "packages" and parts[2] in {"parameters", "options"}:
            if len(parts) != 7 or baseline not in {
                f"packages/{parts[1]}/baselines/{parts[3]}",
                f"packages/{parts[1]}/cases/{parts[3]}",
            }:
                raise ValueError(f"sample context differs from comparison baseline: {relative}")
            target = metadata["target"]
            if parts[2] == "parameters":
                group = parameter_values[point.parent]
                if target["value"] != target["baseline"]:
                    group.add(target["value"])
            elif metadata["kind"] in {"boolean_option", "enum_option"}:
                previous = option_baselines.setdefault(point.parent, target["baseline"])
                if previous != target["baseline"]:
                    raise ValueError(f"inconsistent option baseline: {relative}")
                option_values[point.parent].add(target["value"])
        results.append(report)
    if not results or packages != set(index["packages"]):
        raise ValueError("indexed packages differ from the packages with samples")
    coverage_gaps = [
        {"parameter": group.relative_to(root).as_posix(), "point_count": len(values)}
        for group, values in sorted(parameter_values.items())
        if len(values) < 3
    ]
    for group, values in sorted(option_values.items()):
        if option_baselines[group] not in values or len(values) < 2:
            coverage_gaps.append({
                "option": group.relative_to(root).as_posix(), "point_count": len(values)
            })
    screenshots = json.loads((root / "screenshots.json").read_text(encoding="utf-8"))
    for record in screenshots:
        relative = Path(record["path"])
        parts = relative.parts
        path = (root / relative).resolve()
        if (
            len(parts) < 4 or parts[0] != "packages" or parts[1] not in packages
            or parts[2] != "screenshots"
            or not path.is_relative_to(root / "packages" / parts[1] / "screenshots")
            or not path.is_file()
        ):
            raise ValueError(f"invalid indexed screenshot: {relative}")
    return {
        "status": "incomplete" if coverage_gaps else "passed",
        "point_count": len(results),
        "screenshot_count": len(screenshots),
        "categories": dict(categories),
        "coverage_gaps": coverage_gaps,
        "points": results,
    }
