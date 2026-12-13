"""Native sample generation, validation and publication."""

import json
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile

import pytest

from tools.floscript.des import write_des
from tools.pack_sweep.archive import archive_tree
from tools.pack_sweep.artifacts import dump, point_payload, write_indexes, write_verification
from tools.pack_sweep.catalog import Point, initial_points
from tools.pack_sweep.publish import publish
from tools.pack_sweep.rebuild import execute_points, indexed_samples
from tools.pack_sweep.screenshots import preserve_screenshots
from tools.pack_sweep.validate import validate_tree


def test_factory_emits_unique_native_points():
    points = initial_points()
    assert len({point.key for point in points}) == len(points)
    assert {point.template for point in points} == {
        "bare_die", "chip_array", "cbga_fc", "pbga_fc", "pbga_wb", "pqfp", "qfn", "sop"
    }
    for point in points:
        assert all(
            ET.fromstring(command).tag not in {"save_des", "export_floxml", "quit"}
            for command in point.commands
        )


@pytest.mark.parametrize("identifier", ["../escape", "/absolute", "..", "a/b", "a\\b"])
def test_point_rejects_directory_traversal(identifier):
    with pytest.raises(ValueError, match="unsafe"):
        Point("bare_die", identifier, [])


@pytest.mark.parametrize("exit_code", [0, 1])
def test_failed_native_process_cannot_produce_reference_points(tmp_path, monkeypatch, exit_code):
    monkeypatch.setattr(
        "tools.pack_sweep.rebuild.replay",
        lambda *a, **k: {
            "status": "failed", "exit_code": exit_code,
            "errors": ["invalid export_floxml output model.xml: Element invalid"],
        },
    )
    point = Point("bare_die", "baseline", ["<new_package/>"])
    with pytest.raises(RuntimeError, match="native batch failed"):
        execute_points(
            [("packages/bare_die/baselines/default", point)],
            tmp_path / "stage", tmp_path, Path(__file__).parents[2], 1, 60,
        )
    assert not (tmp_path / "stage").exists()


def test_archive_and_screenshot_copy_keep_directory_layout(tmp_path):
    source = tmp_path / "source"
    image = source / "packages/bare_die/screenshots/page.png"
    image.parent.mkdir(parents=True)
    image.write_bytes(b"image")
    (source / "screenshots.json").write_text(
        json.dumps([{"path": image.relative_to(source).as_posix()}]), encoding="utf-8",
    )
    (source / "empty").mkdir()
    archive = tmp_path / "backup.zip"
    archive_tree(source, archive)
    with ZipFile(archive) as container:
        assert "source/packages/bare_die/screenshots/page.png" in container.namelist()
        assert "source/empty/" in container.namelist()
    target = tmp_path / "staging"
    records = preserve_screenshots(source, target, {"bare_die"})
    assert (target / records[0]["path"]).is_file()


def test_publish_retains_previous_output_and_rolls_back_on_failure(tmp_path, monkeypatch):
    work, output = tmp_path / "work", tmp_path / "output"
    stage = work / "stage"
    stage.mkdir(parents=True)
    output.mkdir()
    (output / "original.xml").touch()
    (stage / "new.xml").touch()
    rename = Path.rename

    def fail_stage(path, destination):
        if path == stage:
            raise OSError("publication failed")
        return rename(path, destination)

    monkeypatch.setattr(Path, "rename", fail_stage)
    with pytest.raises(OSError, match="publication failed"):
        publish(stage, output, work)
    assert (output / "original.xml").is_file() and stage.exists()
    monkeypatch.setattr(Path, "rename", rename)
    previous = publish(stage, output, work)
    assert (output / "new.xml").is_file()
    assert (previous / "original.xml").is_file()


def test_materials_library_samples_index_rebuild_and_validate(tmp_path, monkeypatch):
    root = tmp_path / "ref"
    baseline_id = "packages/cbga_fc/baselines/default"
    material_id = "materials/bt"
    baseline = Point(
        "cbga_fc",
        "baseline",
        ['<new_package package_type="cbga_fc"/>'],
        origin="resweep",
        metadata={"kind": "baseline"},
    )
    material = Point(
        "cbga_fc",
        "bt",
        [
            '<new_package package_type="cbga_fc"/>',
            '<modify_component name="packageSubstrate" new_value="BT" '
            'property_name="dielectricMaterial"/>',
        ],
        origin="resweep",
        metadata={
            "kind": "material_library",
            "target": {
                "component": "packageSubstrate",
                "property": "dielectricMaterial",
                "baseline": "Alumina (Typical)",
                "value": "BT",
            },
            "comparison_baseline": baseline_id,
            "des_key": "k_substr",
            "expected_des": {"k_substr": "BT"},
        },
    )
    for rel, pt in [(baseline_id, baseline), (material_id, material)]:
        d = root / rel
        d.mkdir(parents=True)
        dump(d / "case.json", point_payload(pt, rel))
        dump(
            d / "native_run.json",
            {"status": "success", "checks": {"script_schema": True, "outputs": True}},
        )
        write_des(d / "model.des", {"k_substr": "BT" if pt is material else "Alumina (Typical)"})
    samples = [(material_id, material), (baseline_id, baseline)]
    write_indexes(root, samples)
    dump(root / "screenshots.json", [])

    mat_index = json.loads((root / "materials/index.json").read_text(encoding="utf-8"))
    assert mat_index["carrier"]["package"] == "cbga_fc"
    assert mat_index["carrier"]["des_key"] == "k_substr"
    assert mat_index["points"] == [material_id]
    pkg_index = json.loads((root / "packages/cbga_fc/index.json").read_text(encoding="utf-8"))
    assert pkg_index["points"] == [baseline_id]

    full_samples, full_families = indexed_samples(root, None)
    assert [rel for rel, _ in full_samples] == [material_id, baseline_id]
    assert full_families == {"cbga_fc"}
    pkg_only, _ = indexed_samples(root, ["cbga_fc"])
    assert [rel for rel, _ in pkg_only] == [baseline_id]

    monkeypatch.setattr("tools.pack_sweep.validate.validate_xml", lambda *a, **kw: None)
    report = validate_tree(root, tmp_path)
    assert report["status"] == "passed"
    assert report["point_count"] == 2
    assert report["categories"] == {"materials": 1, "baselines": 1}
    assert report["points"][0]["target_readback"] == {"k_substr": "BT"}
    write_des(root / material_id / "model.des", {"k_substr": "Copper (Pure)"})
    with pytest.raises(ValueError, match="DES readback differs"):
        validate_tree(root, tmp_path)


def test_switch_uses_shared_context_and_retains_native_differences(tmp_path, monkeypatch):
    monkeypatch.setattr("tools.pack_sweep.validate.validate_xml", lambda *a, **kw: None)
    package = "packages/pqfp"
    baseline = f"{package}/baselines/thermal_land"
    field = f"{package}/options/thermal_land/thermal_land_and_solder/include_land"
    enabled, disabled = f"{field}/true", f"{field}/false"
    samples = [baseline, enabled, disabled]
    index = {"schema": "packstudio.reference-tree/v1", "packages": ["pqfp"], "points": samples}
    dump(tmp_path / "index.json", index)
    dump(tmp_path / "screenshots.json", [])
    for path in samples:
        directory = tmp_path / path
        directory.mkdir(parents=True)
        state = "UNCHECKED" if path == disabled else "CHECKED"
        metadata = {"kind": "baseline"}
        if path != baseline:
            metadata = {
                "kind": "boolean_option",
                "comparison_baseline": baseline,
                "target": {"baseline": True, "value": path == enabled},
                "readback_keys": ["landsolder"],
                "expected_des_changes": {"landsolder": state} if path == disabled else {},
            }
        dump(directory / "case.json", {"template": "pqfp", "id": path, "metadata": metadata})
        dump(
            directory / "native_run.json",
            {"status": "success", "checks": {"script_schema": True, "outputs": True}},
        )
        write_des(directory / "model.des", {"landsolder": state, "ts": "0.05"})
    report = validate_tree(tmp_path)
    assert report["status"] == "passed"
    write_verification(tmp_path, report)
    saved = json.loads((tmp_path / disabled / "verification.json").read_text(encoding="utf-8"))
    assert saved["des_changes"] == saved["target_readback"] == {"landsolder": "UNCHECKED"}
    dump(tmp_path / "index.json", {**index, "points": [baseline, disabled]})
    assert validate_tree(tmp_path)["status"] == "incomplete"
    dump(tmp_path / "index.json", {**index, "points": [enabled, disabled]})
    with pytest.raises(ValueError, match="unindexed comparison baseline"):
        validate_tree(tmp_path)
