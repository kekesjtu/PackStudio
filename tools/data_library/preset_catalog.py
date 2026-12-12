"""Read normalized PackStudio presets without the Flotherm installation."""

from tools.data_library.runtime_data import read_default_value, read_defaults


class PresetCatalog:
    """Internal values, material IDs and layouts; no native property projection."""

    def list_ids(self, family: str | None = None) -> list[str]:
        index = read_defaults("presets/index.json", "packstudio.preset-index/v4")
        return [
            name
            for name, entry in index["presets"].items()
            if family is None or entry["family"] == family
        ]

    def read(self, preset_id: str) -> dict:
        try:
            entry = read_default_value(
                "presets/index.json", "packstudio.preset-index/v4", "presets", preset_id
            )
        except KeyError as error:
            raise ValueError(f"unknown catalog preset: {preset_id}") from error
        payload = read_defaults(f"presets/{entry['file']}", None)
        if (
            payload.get("SchemaVersion") != "packstudio.project/v4"
            or payload.get("Name") != preset_id
            or payload.get("TemplateId") != entry["family"]
        ):
            raise ValueError(f"preset identity mismatch: {preset_id}")
        return payload
