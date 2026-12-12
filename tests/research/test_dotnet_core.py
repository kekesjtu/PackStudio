"""Explicit CLI invocation, diagnostics, and research request protocol."""

import json
import os
import subprocess
from pathlib import Path
from xml.etree import ElementTree as ET

import pytest

from tools import dotnet_core


def test_missing_binary_requires_explicit_build(monkeypatch, tmp_path):
    monkeypatch.delenv("PACKSTUDIO_CLI_BINARY", raising=False)
    monkeypatch.setattr(dotnet_core, "BINARY", tmp_path / "missing.dll")

    def unexpected_build(*args, **kwargs):
        raise AssertionError("research invocation must not build")

    monkeypatch.setattr(subprocess, "run", unexpected_build)
    with pytest.raises(FileNotFoundError, match="build.ps1 -Target Cli"):
        dotnet_core.resolve_values({"template_id": "bare_die"})


def test_existing_binary_runs_without_build_and_reports_failures(monkeypatch, tmp_path):
    binary = tmp_path / "cli.dll"
    binary.touch()
    monkeypatch.setenv("PACKSTUDIO_CLI_BINARY", str(binary))
    monkeypatch.setattr(dotnet_core, "ROOT", tmp_path)
    calls = []

    def fail(command, **kwargs):
        calls.append(command)
        raise subprocess.CalledProcessError(
            1, command, output="request context", stderr="invalid field"
        )

    monkeypatch.setattr(subprocess, "run", fail)
    with pytest.raises(RuntimeError, match="request context\ninvalid field"):
        dotnet_core.resolve_values({"template_id": "bare_die"})
    assert len(calls) == 1
    assert calls[0][:3] == ["dotnet", str(binary), "values"]


@pytest.fixture
def cli():
    binary = os.environ.get("PACKSTUDIO_CLI_BINARY")
    if not binary or not Path(binary).is_file():
        pytest.skip("set PACKSTUDIO_CLI_BINARY to an explicitly built CLI for integration tests")
    return dotnet_core


def test_request_overrides_flat_fields_and_preserves_preset_values(cli):
    values = cli.resolve_values({
        "template_id": "pbga_wb",
        "overrides": {
            "bga.center_solder_enabled": False,
            "bga.center_solder_rows": None,
            "vias.omitted_cells": [{"row": 0, "column": 0}],
        },
    })
    assert values["bga.center_solder_enabled"] is False
    assert values["bga.center_solder_rows"] is None
    assert values["vias.omitted_cells"] == [{"row": 0, "column": 0}]


def test_request_rejects_unknown_protocol_fields_and_parameter_keys(cli):
    with pytest.raises(RuntimeError, match="extra"):
        cli.resolve_values({"template_id": "bare_die", "extra": True})
    with pytest.raises(RuntimeError, match=r"pbga_wb\.die\.power"):
        cli.resolve_values({"template_id": "pbga_wb", "overrides": {"pbga_wb.die.power": 2.5}})
    with pytest.raises(RuntimeError, match=r"footprint\.size"):
        cli.resolve_values({
            "template_id": "pbga_wb", "overrides": {"footprint.size": "PBGA_121_15X15mm"},
        })


def test_footprint_override_selects_preset(cli):
    preset = cli.query("--presets", "chip_array")[-1]
    values = cli.resolve_values({
        "template_id": "chip_array", "footprint.size": preset,
    })
    index_path = cli.ROOT / "runtime_data/presets/index.json"
    index = json.loads(index_path.read_text(encoding="utf-8"))
    preset_path = cli.ROOT / "runtime_data/presets" / index["presets"][preset]["file"]
    document = json.loads(preset_path.read_text(encoding="utf-8"))
    assert "footprint.size" not in values
    assert values["die.length"] == document["Values"]["die.length"]
    assert values["package.length"] == document["Values"]["package.length"]


def test_cli_catalog_and_presets_are_separate_queries(cli):
    assert set(cli.query("catalog")) == {
        "bare_die", "cbga_fc", "chip_array", "pbga_fc", "pbga_wb", "pqfp", "qfn", "sop",
    }
    assert "QFN_12X12_100" in cli.query("--presets", "qfn")
    assert cli.query("--presets", "bare_die") == ["Bare Die"]
    for command in ("--help", "--presets"):
        with pytest.raises(RuntimeError, match="unknown_family"):
            cli.query(command, "unknown_family")


def test_parameter_help_maps_symbols_choices_and_table_columns(cli):
    fields = cli.query("--help", "chip_array")
    assert fields["die.length"] == {"label": "芯片长度", "des_symbol": "Ld"}
    assert fields["trace.top_thickness"]["des_symbol"] == {
        "selector": "substrate.layers", "cases": {"2-Layer": "tza1", "4-Layer": "tz1"},
    }
    assert any(
        option["value"] == "4-Layer" and option["label"]
        for option in fields["substrate.layers"]["options"]
    )
    assert fields["metal.layers"]["columns"]["depth"]["label"]
    wirebond_fields = cli.query("--help", "pbga_wb")
    assert wirebond_fields["vias.omitted_cells"]["label"]


def test_batch_request_initializes_four_layer_geometry(cli):
    model = cli.export_model({
        "template_id": "chip_array",
        "overrides": {
            "trace.solid_thickness": 0.05,
            "substrate.thickness": 0.75,
            "substrate.layers": "4-Layer",
        },
    })
    assert ET.fromstring(model).find("group/block") is not None


def test_creation_preserves_invalid_input_until_generation(cli):
    request = {
        "template_id": "bare_die",
        "overrides": {
            "die.length": None,
            "die.width": 0,
            "bumps.enabled": False,
        },
    }
    values = cli.resolve_values(request)
    assert values["die.length"] is None
    assert values["die.width"] == 0
    assert values["bumps.enabled"] is False
    with pytest.raises(RuntimeError, match="input.required"):
        cli.export_model(request)


@pytest.mark.parametrize(
    ("family", "preset"),
    [("pbga_wb", "PBGA_121_15X15mm"), ("chip_array", "ChipArray_24_4X4mm_0_8")],
)
def test_creation_resolves_native_layer_choices(cli, family, preset):
    for count, thickness in [(2, 0.36), (4, 0.56)]:
        values = cli.resolve_values({
            "template_id": family, "footprint.size": preset,
            "overrides": {"substrate.layers": f"{count}-Layer"},
        })
        assert values["substrate.thickness"] == thickness
        assert len(values["metal.layers"]) == count


def test_material_request_requires_explicit_type_and_independent_id(cli):
    material = {
        "id": "custom-board", "name": "Custom board",
        "conductivity": {"x": 12, "y": 12, "z": 12},
        "density": 2000, "specific_heat": 700,
    }

    def export(item):
        return cli.export_model({
            "template_id": "cbga_fc",
            "custom_materials": [item],
            "material_assignments": {"group-substrate": item["id"]},
        })

    for kind, expected in [(0, "isotropic"), (1, "isotropic"), (2, "orthotropic")]:
        model = export(dict(material, conduct_type=kind))
        definition = ET.fromstring(model).find("materials/material[@name='Custom board']")
        assert definition.attrib["type"] == expected
        assert definition.find("coefficient") is None
        assert definition.find("reference_temperature") is None
    for invalid in [material, dict(material, conduct_type=0.5)]:
        with pytest.raises(RuntimeError, match="conduct_type"):
            export(invalid)
    for reserved in ["silicon", "solder-ball-equivalent"]:
        with pytest.raises(RuntimeError, match="input.material.identity"):
            export(dict(material, id=reserved, conduct_type=0))
    with pytest.raises(RuntimeError, match="material_assignments"):
        cli.resolve_values({"template_id": "bare_die", "material_assignments": {"group-die": None}})
