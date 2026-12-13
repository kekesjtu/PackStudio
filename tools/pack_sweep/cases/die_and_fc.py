"""Native PACK inputs for Bare Die, flip-chip and Chip Array packages."""

from xml.etree import ElementTree as ET

from tools.pack_sweep.inputs import case_adder


def cases():
    result = []

    add = case_adder(result)

    for family in ("bare_die", "cbga_fc", "pbga_fc", "chip_array"):
        add(family + "-baseline", family)
        for density in ("coarse", "medium"):
            add(
                family + "-grid-" + density,
                family,
                [("modelingOptions", "gridDensity", density)],
            )
        add(
            family + "-grid-off",
            family,
            [("modelingOptions", "localizeGrid", False)],
        )
    for family in ("cbga_fc", "pbga_fc"):
        add(
            family + "-regular",
            family,
            [
                ("flipChipBumps", "arrayType", "regularArray"),
                ("flipChipBumps", "numberOfBumpsInXMDC4", 3),
                ("flipChipBumps", "numberOfBumpsInYMEC4", 4),
            ],
        )
        add(
            family + "-no-underfill",
            family,
            [("flipChipBumps", "underfill", False)],
        )
        for cover in ("lid", "plate", "encapsulant"):
            add(
                family + "-" + cover,
                family,
                wizard={"topCover": cover},
            )
        add(
            family + "-flush",
            family,
            [("topCover", "enableDieFlush", True)],
            wizard={"topCover": "encapsulant"},
        )
        stiff = {
            "stiffenerLengthLs": 5.5,
            "stiffenerWidthWs": 5,
            "stiffenerCavityLengthLsc": 2.8,
            "stiffenerCavityWidthWsc": 2.6,
            "stiffenerAdhesiveThickness": 0.1,
            "stiffener": "yes",
        }
        add(
            family + "-stiffener",
            family,
            [("topCover", k, v) for k, v in stiff.items()],
            wizard={"topCover": "lid"},
        )
        for adhesive in (False, True):
            props = {
                "includeSlug": True,
                "slugLengthLsl": 4,
                "slugWidthWsl": 3.8,
                "slugThicknessTsl": 0.4,
                "slugDiameterDs": 2,
                "slugFootExtendLengthLsf": 4.5,
                "slugFootExtendWidthWsf": 4.4,
                "slugOffsetGs": 0.15,
                "slugFootClearanceGsf": 0.2,
                "slugMaterial": "Copper (Pure)",
                "adhesivePresentUnderSlugFoot": adhesive,
                "slugAdhesiveMaterial": "QMI 595",
            }
            add(
                family + "-slug-" + str(adhesive).lower(),
                family,
                [("dropInSlug", k, v) for k, v in props.items()],
                wizard={"topCover": "encapsulant"},
            )
    for family in ("chip_array", "cbga_fc", "pbga_fc"):
        for representation in ("discrete", "equivalent"):
            native_rep = "discreteCuboids" if representation == "discrete" else "orthotropicCuboid"
            if family == "chip_array" and representation == "equivalent":
                continue
            common = (
                []
                if family == "chip_array"
                else [("modelingOptions", "modelSolderBallArrayAs", native_rep)]
            )
            for rp, cp in ((2, 2), (3, 2), (5, 2), (1, 1)):
                changes = common + [
                    ("solderBallDepopulation", "depopulatedCenter", True),
                    ("solderBallDepopulation", "numberFullyPopulatedRowsMDp", cp),
                    ("solderBallDepopulation", "numberFullyPopulatedRowsMEp", rp),
                ]
                # Use a common 5 x 5 ball grid for parity and frame-boundary checks.
                changes += [
                    ("solderBalls", "numberOfSolderBallsInXMD", 5),
                    ("solderBalls", "numberOfSolderBallsInYME", 5),
                    ("solderBalls", "ballDiameterB", 0.5),
                ]
                add(
                    f"{family}-{representation}-frame-{rp}-{cp}",
                    family,
                    changes,
                )
            add(
                f"{family}-{representation}-staggered-center",
                family,
                common
                + [
                    ("solderBalls", "staggeredMatrix", True),
                    ("centralBalls", "centralBalls", True),
                    ("centralBalls", "numberCentralRowsMDp", 3),
                    ("centralBalls", "numberCentralRowsMEp", 3),
                    ("centralBalls", "staggeredMatrix", True),
                ],
            )
    add(
        "chip-four-layer",
        "chip_array",
        wizard={"substrateLayer": "4-Layer", "solidPlaneThickness": "0.036"},
    )
    for mode in ("accurate", "approximate"):
        for filled in (False, True):
            add(
                f"chip-vias-{mode}-{filled}",
                "chip_array",
                [
                    ("modelingOptions", "viaModeling", mode),
                    ("vias", "filledVias", "yes" if filled else "no"),
                ],
            )
    add(
        "chip-wire-ignore",
        "chip_array",
        [("modelingOptions", "bondWireModeling", "ignore")],
    )
    add(
        "chip-wire-count",
        "chip_array",
        [
            ("bondWires", "numberBondWiresEqualsSolderBalls", "no"),
            ("bondWires", "numberOfBondWiresNw", 17),
        ],
    )
    for flipped in (False, True):
        add(
            f"bare-bumped-{flipped}",
            "bare_die",
            [
                ("die", "flippedDie", flipped),
                ("bumpedDie", "bumpedDie", True),
                ("bumpedDie", "numberOfSolderBalls", 100),
                ("bumpedDie", "ballDiameterb", 0.12),
                ("bumpedDie", "ballHeight", 0.1),
                ("bumpedDie", "solderConductivity", "Solder (Pb90/Sn10)"),
                ("bumpedDie", "underfillConductivity", "Flip-Chip Underfill (Typical)"),
            ],
        )
    for mode in ("discrete", "equivalent"):
        add(
            "fc-core-" + mode,
            "pbga_fc",
            [
                ("coreVias", "numberOfThermalViasInXNVx", 3),
                ("coreVias", "numberOfThermalViasInYNVy", 4),
                ("coreVias", "viaDiameterDv", 0.2),
                ("coreVias", "viaPitchEv", 0.5),
                ("coreVias", "platingThicknessTpl", 0.025),
                (
                    "modelingOptions",
                    "modelCoreViasAs",
                    "discreteCuboids" if mode == "discrete" else "orthotropicCuboid",
                ),
            ],
        )
    for region, native, index in [
        ("upper", "upperBuiltUpRegion", 1),
        ("lower", "lowerBuiltUpRegion", 2),
    ]:
        for filled in ("yes", "no"):
            depth = 0.01 if index == 1 else 1.06
            table = [
                {"depth": depth, "thickness": 0.018, "coverage": 20},
                {"depth": depth + 0.05, "thickness": 0.018, "coverage": 90},
            ]
            add(
                f"fc-{region}-{filled}",
                "pbga_fc",
                [
                    (native, "thicknessA2b" + str(index), 0.1),
                    (native, "dielectricMaterial", "BT"),
                    (native, "totalNumberOfMicroViasNb" + str(index), 49),
                    (native, "viaDiameterDvb" + str(index), 0.1),
                    (native, "filledVias", filled),
                    (native, "platingThicknessTpl", 0.025),
                ],
            )
            for row, values in enumerate(table):
                for col, value in enumerate(values.values()):
                    element = ET.Element(
                        "modify_component_table_row",
                        name=native,
                        property_name="metalLayersTable",
                        row=str(row),
                        column=str(col),
                        new_value=str(value),
                    )
                    result[-1]["commands"].append(ET.tostring(element, encoding="unicode"))
    return result
