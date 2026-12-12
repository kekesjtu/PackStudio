"""Native standard-outline initialization for every retained wirebond footprint."""

from tools.data_library.preset_catalog import PresetCatalog


def append_presets(add):
    catalog = PresetCatalog()
    for family in ("pqfp", "sop", "qfn", "pbga_wb"):
        for index, identifier in enumerate(catalog.list_ids(family)):
            wizard = {}
            if family in {"pqfp", "sop"}:
                preset = catalog.read(identifier)
                wizard[family + "PackageType"] = preset["Values"]["package.type"]
            add(
                f"preset-{family}-{index}",
                family,
                footprint=identifier,
                wizard=wizard,
            )
