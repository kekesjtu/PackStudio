using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static TestSuite;

static class InputRelationChecks
{
    public static void Run(TestSuite tests)
    {
        ProjectDocument Create(string family) => tests.Create(tests.Catalog.Load(family));
        foreach (var family in tests.Catalog.Families)
            tests.Case("relations", family.Id + " preset initialization satisfies input relations", () =>
            {
                var definition = tests.Catalog.Load(family.Id);
                var errors = definition.Presets.SelectMany(preset =>
                    InputValidator.Validate(tests.Create(definition, preset.Name), definition, tests.Catalog.Materials)
                        .Where(issue => issue.Severity == IssueSeverity.Error)
                        .Select(issue => $"{preset.Name} {issue.Code} {issue.Message}")).ToList();
                Assert(errors.Count == 0, string.Join(Environment.NewLine, errors));
            });

        void Check(ProjectDocument doc, string code, bool expected, params string[] paths)
        {
            var issues = InputValidator.Validate(doc, tests.Catalog.Load(doc.TemplateId), tests.Catalog.Materials);
            Assert(issues.Any(i => i.Code == code && paths.All(i.ParameterPaths.Contains)) == expected,
                $"{doc.TemplateId}: expected {code} ({string.Join(", ", paths)}) = {expected}. {string.Join(" | ", issues.Select(i => i.Message))}");
        }

        tests.Case("relations", "QFN one-sided axes, pitch and die stack", () =>
        {
            var doc = Create("qfn");
            var v = doc.Values;
            v["package.length"] = 12;
            v["package.width"] = 8;
            v["pad.width"] = v["pad.exposed_width"] = 7;
            v["leads.length"] = 1;
            v["leads.etch"] = 0;
            v["die.width"] = 6;
            v["die.length"] = 3;
            v["leads.count_x"] = 2;
            v["leads.count_y"] = 0;
            Check(doc, "input.qfn.wire_endpoint", true, "die.width");
            v["leads.count_x"] = 0;
            v["leads.count_y"] = 2;
            v["leads.pitch_y"] = 0.4;
            Check(doc, "input.qfn.wire_endpoint", false);
            Check(doc, "input.qfn.pad_upper", true, "pad.length");
            Check(doc, "input.qfn.pad_lower", true, "pad.exposed_length");
            v["pad.length"] = v["pad.exposed_length"] = 10;
            v["leads.pitch_x"] = v["bond_wire.length_y"] = JValue.CreateNull();
            var wires = tests.Generate(doc).Blocks.Where(b => b.StructureType == "bond_wire").ToArray();
            Assert(wires.Length > 0 && wires.All(b => b.Id.StartsWith("qfn-bondwire-x-")), "left and right leads must bond along X");
            v["die.length"] = 10;
            Check(doc, "input.qfn.wire_endpoint", true, "die.length");
            v["leads.width"] = 0.45;
            Check(doc, "input.qfn.pitch", true, "leads.pitch_y");
            v["leads.count_y"] = 1;
            Check(doc, "input.qfn.pitch", false);
            double stack = v["leads.thickness"].Number() + v["die.attach"].Number() + v["die.thickness"].Number();
            v["encapsulant.thickness"] = stack;
            Check(doc, "input.encapsulant.stack", false);
            v["encapsulant.thickness"] = stack - 0.01;
            Check(doc, "input.encapsulant.stack", true, "leads.thickness");
        });

        tests.Case("relations", "QFN exposed pad, corner clearance and die overhang", () =>
        {
            var doc = Create("qfn");
            var v = doc.Values;
            v["pad.exposed_length"] = 13;
            Check(doc, "input.package.fit", true, "pad.exposed_length", "package.length");
            v["pad.exposed_length"] = 10;
            v["leads.count_x"] = v["leads.count_y"] = 28;
            Check(doc, "input.qfn.corner", true);
            v["leads.count_y"] = 0;
            v["pad.width"] = v["pad.exposed_width"] = 5;
            var result = tests.GenerateResult(doc);
            Assert(result.CanExport && result.Issues.Any(i => i.Code == "input.die.overhang" && i.Severity == IssueSeverity.Warning),
                "an inactive side blocked export or a die overhang went unnoticed");
        });

        foreach (string family in new[] { "cbga_fc", "pbga_fc" })
        {
            tests.Case("relations", family + " regular bump spans and lid contact", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                v["bumps.array_type"] = "regular";
                v["bumps.rows"] = 0;
                v["bumps.columns"] = 16;
                Check(doc, "input.range", true, "bumps.rows");
                Check(doc, "input.bumps.span", true, "bumps.columns", "die.length");
                v["bumps.rows"] = v["bumps.columns"] = 15;
                v["cover.type"] = "lid";
                v["stiffener.enabled"] = true;
                v["stiffener.length"] = v["stiffener.width"] = 6;
                v["stiffener.cavity_length"] = v["stiffener.cavity_width"] = 3;
                v["stiffener.adhesive"] = 0;
                Check(doc, "input.range", true, "stiffener.adhesive");
                v["stiffener.adhesive"] = 0.1;
                v["lid.length"] = v["lid.width"] = 3;
                Check(doc, "input.lid.contact", true, "lid.width", "stiffener.cavity_width");
                v["lid.width"] = 4;
                Check(doc, "input.lid.partial", true);
                tests.Generate(doc);
                v["cover.type"] = "plate";
                v["plate.length"] = 1;
                Check(doc, "input.package.fit", true, "plate.length");
            });

            tests.Case("relations", family + " enabled slug requires its selected materials", () =>
            {
                var doc = tests.Create(tests.Catalog.Load(family), options: new JObject
                    { ["cover.type"] = "encapsulant", ["slug.enabled"] = true, ["slug.adhesive_enabled"] = true });
                doc.MaterialAssignments["group-slug"] = doc.MaterialAssignments["group-slug-adhesive"] = "";
                Check(doc, "input.material.missing", true, "MaterialAssignments.group-slug");
                Check(doc, "input.material.missing", true, "MaterialAssignments.group-slug-adhesive");
                doc.Values["cover.type"] = "bare_die";
                tests.Generate(doc);
            });
        }

        foreach (string family in new[] { "cbga_fc", "pbga_fc" })
            tests.Case("relations", family + " encapsulant footprint and flush height", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                v["cover.type"] = "encapsulant";
                v["cover.flush"] = false;
                v["cover.thickness"] = 0.1;
                v["cover.width"] = v["die.width"].Number() - 0.1;
                Check(doc, "input.package.fit", true, "cover.width");
                Check(doc, "input.encapsulant.stack", true, "bumps.height");
                v["cover.width"] = v["die.width"];
                v["cover.flush"] = true;
                var mold = tests.Generate(doc).Blocks.Single(b => b.StructureType == "encapsulant");
                Near(mold.Size.Z, v["bumps.height"].Number() + v["die.thickness"].Number(), "flush height");
            });

        foreach (string family in new[] { "pqfp", "sop" })
            tests.Case("relations", family + " outer lead dimensions", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                foreach (string dim in family == "pqfp" ? new[] { "length", "width" } : new[] { "width" })
                {
                    string key = "package." + dim;
                    double limit = v["body." + dim].Number() + 2 * (v["leads.foot_length"].Number() - v["leads.thickness"].Number());
                    v[key] = limit;
                    Check(doc, "input.leadframe.outer", true, key);
                    v[key] = limit + 0.02;
                    Check(doc, "input.leadframe.outer", false, key);
                }
                if (family == "sop")
                {
                    v["package.standoff"] = 0;
                    v["leads.height"] = v["leads.thickness"];
                    Check(doc, "input.sop.bend", true, "leads.height");
                    v["leads.height"] = v["leads.thickness"].Number() + 0.01;
                    Check(doc, "input.sop.bend", false);
                }
            });

        foreach (string family in new[] { "pqfp", "sop" })
            tests.Case("relations", family + " leadframe edges and thermal land contact", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                v["flag.downset"] = 1;
                v[family == "sop" ? "leads.total" : "leads.count_x"] = 12;
                Check(doc, "input.leadframe.downset", true);
                Check(doc, "input.leadframe.span", true, "body.length");
                v["flag.downset"] = 0;
                v["thermal_land.enabled"] = true;
                v["thermal_land.thickness"] = 0.05;
                Check(doc, "input.thermal_land.contact", true);
                v["flag.downset"] = v["leads.height"];
                Check(doc, "input.thermal_land.contact", false);
                v["body.thickness"] = 0.7;
                Check(doc, "input.leadframe.height", true);
            });

        tests.Case("relations", "zero depth is the board surface and active build-ups require a material", () =>
        {
            var doc = Create("pbga_fc");
            var v = doc.Values;
            doc.MaterialAssignments["group-upper"] = "";
            tests.Generate(doc);
            v["upper.enabled"] = true;
            v["upper.thickness"] = 0.1;
            var layer = Layer(0, 0.15);
            v["upper.layers"] = new JArray(layer);
            Check(doc, "input.material.missing", true, "MaterialAssignments.group-upper");
            Check(doc, "input.metal.build_up", true, "upper.layers[0].depth");
            doc.MaterialAssignments["group-upper"] = "bt";
            layer["thickness"] = 0.02;
            layer["coverage"] = 150;
            Check(doc, "input.range", true, "upper.layers[0].coverage");
            layer["coverage"] = 100;
            var model = tests.Generate(doc);
            Near(model.Blocks.Single(b => b.Name == "uppertrace-0").Maximum.Z,
                model.Blocks.Single(b => b.Name == "substrate").Maximum.Z, "surface row vanished");
        });

        tests.Case("relations", "wirebond mask, top trace and disconnect use actual opening sizes", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("pbga_wb"), options: new JObject { ["substrate.layers"] = "4-Layer" });
            var v = doc.Values;
            v["flag.length"] = 9;
            v["vias.columns"] = 12;
            v["vias.pitch"] = 1.32;
            Check(doc, "input.flag.mask", true, "flag.length");
            Check(doc, "input.via.disconnect", true, "metal.layers[2].disconnect", "vias.columns");
            v["flag.length"] = 8.5;
            Check(doc, "input.flag.trace", true);
            v["flag.length"] = 8.44;
            v["metal.layers"]![2]!["disconnect"] = false;
            tests.Generate(doc);
        });

        tests.Case("relations", "Chip Array optional wires, actual die top and required hollow-via plating", () =>
        {
            var doc = Create("chip_array");
            var v = doc.Values;
            v["vias.plating"] = JValue.CreateNull();
            v["encapsulant.thickness"] = 0.1;
            v["bond_wire.extent_length"] = 6;
            Check(doc, "input.required", true, "vias.plating");
            Check(doc, "input.encapsulant.stack", true);
            Check(doc, "input.package.fit", true, "bond_wire.extent_length");
            v["vias.diameter"] = 0.1;
            v["vias.plating"] = 0.12;
            v["encapsulant.thickness"] = 0.35;
            v["bond_wire.include"] = false;
            v["bond_wire.auto_count"] = false;
            v["bond_wire.total"] = 500;
            v["bond_wire.diameter"] = "unused";
            var plated = tests.Generate(doc);
            Assert(!plated.Blocks.Any(b => b.StructureType == "bond_wire"), "disabled wires were generated");
            v["vias.filled"] = true;
            v["vias.plating"] = JValue.CreateNull();
            var filled = tests.Generate(doc);
            Near(plated.Materials["chip-array-via"].EffectiveConductivity.Z, filled.Materials["chip-array-via"].EffectiveConductivity.Z,
                "plating that closes the bore must have the same cross section as a filled via");
        });

        tests.Case("relations", "build-ups share the core with active through vias", () =>
        {
            var doc = Create("pbga_fc");
            var v = doc.Values;
            v["substrate.thickness"] = 1;
            v["upper.enabled"] = v["lower.enabled"] = true;
            v["upper.thickness"] = v["lower.thickness"] = 0.5;
            Check(doc, "input.substrate.core", false);
            v["vias.enabled"] = true;
            Check(doc, "input.substrate.core", true);
            v["vias.enabled"] = false;
            v["lower.thickness"] = 0.6;
            Check(doc, "input.substrate.core", true);
            v["upper.enabled"] = false;
            Check(doc, "input.substrate.core", false);
        });

        foreach (string region in new[] { "upper", "lower" })
            tests.Case("relations", region + " filled microvias ignore plating", () =>
            {
                var doc = Create("pbga_fc");
                var v = doc.Values;
                v[region + ".enabled"] = true;
                v[region + ".thickness"] = 0.2;
                v[region + ".count"] = 4;
                v[region + ".diameter"] = 0.1;
                v[region + ".filled"] = true;
                v[region + ".plating"] = "unused";
                tests.Generate(doc);
                v[region + ".filled"] = false;
                v[region + ".plating"] = 0.08;
                Check(doc, "input.microvia.plating", true, region + ".plating");
                v[region + ".plating"] = 0.02;
                tests.Generate(doc);
            });

        tests.Case("relations", "unsorted same-table and cross-table metal intervals", () =>
        {
            var doc = Create("pbga_fc");
            var v = doc.Values;
            v["metal.layers"] = new JArray(Layer(0.30, 0.05), Layer(0.10, 0.05));
            v["upper.enabled"] = true;
            v["upper.thickness"] = 0.4;
            var upper = Layer(0.15, 0.1);
            v["upper.layers"] = new JArray(upper);
            tests.Generate(doc);
            upper["depth"] = 0.12;
            Check(doc, "input.metal.overlap", true, "metal.layers[1].depth", "upper.layers[0].thickness");
            v["upper.enabled"] = false;
            Check(doc, "input.metal.overlap", false);
            v["metal.layers"]![0]!["depth"] = 0.11;
            Check(doc, "input.metal.overlap", true, "metal.layers[0].depth", "metal.layers[1].depth");
        });

        foreach (string family in new[] { "pbga_wb", "chip_array" })
            tests.Case("relations", family + " bottom metal follows substrate thickness", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                v["metal.layers"] = new JArray(Layer(0, 0.02), Layer(0.30, 0.05), Layer(0.7, 0.05));
                v["substrate.thickness"] = 0.40;
                Check(doc, "input.metal.overlap", false);
                v["substrate.thickness"] = 0.38;
                Check(doc, "input.metal.overlap", true, "metal.layers[1].depth", "metal.layers[2].thickness");
            });

        foreach (string family in new[] { "pbga_fc", "pbga_wb" })
            tests.Case("relations", family + " retained discrete via edges and equivalent footprint", () =>
            {
                var doc = Create(family);
                var v = doc.Values;
                string board = family == "pbga_fc" ? "substrate.length" : "package.length";
                v[board] = 6;
                v["vias.enabled"] = true;
                v["vias.columns"] = 7;
                v["vias.rows"] = 1;
                v["vias.pitch"] = 1;
                v["vias.diameter"] = 0.2;
                v["vias.plating"] = 0.02;
                v["vias.modeling"] = family == "pbga_fc" ? "discrete" : "discreteCuboids";
                Check(doc, "input.via.fit", true, board);
                v["vias.removal_enabled"] = true;
                var cells = new JArray(Cell(0), Cell(6));
                v["vias.omitted_cells"] = cells;
                Check(doc, "input.via.fit", false);
                cells.Add(Cell(6));
                Check(doc, "input.array.duplicate", true, "vias.omitted_cells[2].row");
                cells.RemoveAt(2);
                v["vias.modeling"] = family == "pbga_fc" ? "equivalent" : "orthotropicCuboid";
                Check(doc, "input.via.fit", true, board);
            });

        tests.Case("relations", "native 4 mm chip array locates and recovers from outboard vias", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("chip_array"), "ChipArray_24_4X4mm_0_8");
            tests.Generate(doc);
            doc.Values["vias.offset_x"] = doc.Values["vias.offset_y"] = 0.4;
            Check(doc, "input.via.fit", true, "vias.offset_x");
            Check(doc, "input.via.fit", true, "vias.offset_y");
            doc.Values["vias.offset_x"] = doc.Values["vias.offset_y"] = 0.3;
            tests.Generate(doc);
        });

        tests.Case("relations", "chip array via offsets, paired openings and duplicate ball removals", () =>
        {
            var doc = Create("chip_array");
            var v = doc.Values;
            v["vias.enabled"] = true;
            v["vias.modeling"] = "accurate";
            v["bga.ball_map_enabled"] = true;
            v["bga.ball_map"] = new JArray(new JObject { ["id"] = "A1", ["x"] = v["package.length"].Number() / 2 - 0.3, ["y"] = 0 });
            v["vias.offset_x"] = 0.3;
            v["vias.offset_y"] = 0;
            Check(doc, "input.via.fit", true, "vias.offset_x");
            v["vias.modeling"] = "approximate";
            Check(doc, "input.via.fit", false);
            v["metal.hole_length"] = 1;
            Check(doc, "input.metal.hole_pair", true);
            v["metal.hole_width"] = 0;
            Check(doc, "input.metal.hole_size", true, "metal.hole_width");
            v["metal.hole_width"] = v["package.width"].Number() + 1;
            Check(doc, "input.package.fit", true, "metal.hole_width");
            v["metal.hole_width"] = 1;
            Assert(tests.Generate(doc).Blocks.Any(b => b.Id.StartsWith("trace-hole-")), "valid opening missing");
            v["bga.ball_map_enabled"] = false;
            v["bga.explicit_removal_enabled"] = true;
            v["bga.omitted_cells"] = new JArray(Cell(0), Cell(0));
            Check(doc, "input.array.duplicate", true, "bga.omitted_cells[1].column");
        });
    }

    static JObject Layer(double depth, double thickness) => new() { ["depth"] = depth, ["thickness"] = thickness, ["coverage"] = 50, ["disconnect"] = false };
    static JObject Cell(int column) => new() { ["row"] = 0, ["column"] = column };
}
