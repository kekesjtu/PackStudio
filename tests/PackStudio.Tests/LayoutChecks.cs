using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static TestSuite;

static class LayoutChecks
{
    public static void Run(TestSuite tests)
    {
        tests.Case("layout", "PACK retained positions use the top left origin and row-major complement", () =>
        {
            var doc = tests.CreateForGeneration(tests.Catalog.Load("chip_array"));
            var v = doc.Values;
            v["bga.rows"] = v["bga.columns"] = 5;
            v["bga.pitch"] = 0.8;
            v["bga.explicit_removal_enabled"] = true;
            v["bga.center_solder_enabled"] = v["bga.ball_map_enabled"] = false;
            var omitted = PackBallList.Parse("0x0:1x0:4x1:2x3:0x4\r\n", 5, 5);
            v["bga.omitted_cells"] = omitted;
            Assert(omitted.Count == 20 && omitted[0]["row"]!.Value<int>() == 0 && omitted[0]["column"]!.Value<int>() == 2,
                "the first omitted cell should be the third position of the first row");
            var model = tests.Generate(doc);
            var centers = model.Blocks.Where(b => b.StructureType == "solder_ball").Select(b =>
                (Math.Round(b.Origin.X + b.Size.X / 2, 8), Math.Round(b.Origin.Y + b.Size.Y / 2, 8))).ToHashSet();
            Assert(model.Metadata.SolderBallCount == 5 && centers.SetEquals([(-1.6, 1.6), (-0.8, 1.6), (1.6, 0.8), (0, -0.8), (-1.6, -1.6)]),
                "retained balls do not match native FloXML centers");
            Assert(PackBallList.Parse("0x1:1x0:3x2", 3, 4).Count == 9 && PackBallList.Parse("0x0:1x0", 1, 2).Count == 0,
                "non-square or fully retained array");
        });
        tests.Case("layout", "PACK position lists reject malformed, repeated and out-of-bounds entries", () =>
        {
            foreach (var (value, error) in new[] { ("", "为空"), ("0x0:00x0", "重复"), ("4x0", "越界"), ("1x3", "越界"),
                         ("0x0\n1x0", "单行"), ("1,0,1", "格式"), ("0X0", "格式"), ("1x-1", "格式"), ("0x0:", "格式"),
                         ("balls|0x1", "格式"), ("0x0::1x0", "格式"), ("0x0 1x0", "格式"), ("010", "格式") })
            {
                try { PackBallList.Parse(value, 3, 4); }
                catch (FormatException ex) when (ex.Message.Contains(error)) { continue; }
                throw new Exception("incorrectly accepted list " + value);
            }
        });

        foreach (string family in new[] { "chip_array", "cbga_fc", "pbga_fc", "pbga_wb" })
        {
            tests.Case("layout", family + " explicit removals and central balls", () =>
            {
                var template = tests.Catalog.Load(family);
                var document = tests.CreateForGeneration(template);
                var values = document.Values;
                values["bga.rows"] = values["bga.columns"] = 5;
                values["bga.representation"] = "discrete";
                values["bga.staggered"] = false;
                values["bga.solder_removal_enabled"] = false;
                values["bga.explicit_removal_enabled"] = true;
                values["bga.populated_rows"] = values["bga.populated_columns"] = 5;
                values["bga.center_solder_enabled"] = false;
                values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 0, ["column"] = 0 });
                var model = tests.Generate(document);
                Assert(model.Blocks.Count(b => b.StructureType == "solder_ball") == 24, "explicit removal not applied");
                Assert(model.Blocks.All(b => b.Id != "solder-ball-r5-c1-part-1"), "removal row orientation changed");
                Assert(model.Metadata.SolderBallCount == 24 && SolderBalls.WireCount(new BuildContext(template, values,
                    "balls", tests.Catalog.Materials, tests.Catalog.Groups, document.MaterialAssignments)) == 24,
                    "explicit removal did not independently control ball and wire counts");
                values["bga.explicit_removal_enabled"] = false;
                Assert(tests.Generate(document).Metadata.SolderBallCount == 25 && SolderBalls.WireCount(new BuildContext(template, values,
                    "balls", tests.Catalog.Materials, tests.Catalog.Groups, document.MaterialAssignments)) == 25,
                    "disabled explicit removal still changed geometry or wire counts");
                values["bga.omitted_cells"]![0]!["row"] = 5;
                tests.Generate(document);
                values["bga.explicit_removal_enabled"] = true;
                Assert(tests.GenerateResult(document).Issues.Any(i => i.ParameterPaths.Any(path => path.StartsWith("bga.omitted_cells"))),
                    "enabling a retained invalid selection did not validate it");
                values["bga.omitted_cells"]![0]!["row"] = 0;
                values["bga.center_solder_enabled"] = true;
                values["bga.center_solder_rows"] = values["bga.center_solder_columns"] = 2;
                values["bga.center_staggered"] = false;
                Assert(tests.Generate(document).Blocks.Count(b => b.StructureType == "solder_ball") == 28, "central array missing");
                values["bga.omitted_cells"]![0]!["row"] = 5;
                Assert(tests.GenerateResult(document).Issues.Any(i => i.Stage == ValidationStage.Input &&
                    i.ParameterPaths.Any(path => path.StartsWith("bga.omitted_cells"))), "independent removal bypassed cell validation");
            });
            tests.Case("layout", family + " coordinate map", () =>
            {
                var document = tests.CreateForGeneration(tests.Catalog.Load(family));
                document.Values["bga.representation"] = "discrete";
                document.Values["bga.ball_map_enabled"] = true;
                document.Values["bga.ball_map"] = new JArray(new JObject { ["id"] = "A1", ["x"] = -0.1, ["y"] = 0.2 });
                var saved = document.Clone();
                document.Values["bga.pitch"] = "unused";
                document.Values["bga.rows"] = document.Values["bga.columns"] = JValue.CreateNull();
                var ball = tests.Generate(document).Blocks.Single(b => b.StructureType == "solder_ball");
                Assert(ball.Name == "A1" && ball.Id == "solder-map-1-part-1", "ball ID was discarded or used as the internal key");
                Near(ball.Origin.X + ball.Size.X / 2, -0.1, "map x");
                Near(ball.Origin.Y + ball.Size.Y / 2, 0.2, "map y");
                ((JArray)document.Values["bga.ball_map"]!).Add(new JObject { ["id"] = "B1", ["x"] = -0.1, ["y"] = 0.2 });
                var duplicate = tests.GenerateResult(document);
                Assert(duplicate.CanExport && duplicate.Issues.Any(i => i.Code == "input.bga.map.duplicate" &&
                    i.ParameterPaths.Contains("bga.ball_map[1].x")), "duplicate positions should locate the duplicate and allow export");
                Assert(duplicate.Issues.Any(i => i.Code == "model.overlap" && i.Message.Contains("A1") && i.Message.Contains("B1")),
                    "overlap diagnostics lost the input ball names");
                document.Values["bga.ball_map"] = new JArray();
                var empty = tests.GenerateResult(document);
                Assert(empty.CanExport && empty.Model!.Metadata.SolderBallCount == 0 && empty.Issues.Any(i => i.Code == "input.bga.map.empty"),
                    "empty map did not override the array");
                document = saved;
                document.Values["bga.ball_map_enabled"] = false;
                document.Values["bga.ball_map"] = new JArray(new JObject { ["id"] = "invalid", ["x"] = "unused", ["y"] = "unused" });
                tests.Generate(document);
            });
            tests.Case("layout", family + " preserves coordinate IDs in both model formats", () =>
            {
                var doc = tests.CreateForGeneration(tests.Catalog.Load(family));
                var values = doc.Values;
                values["bga.representation"] = "discrete";
                values["bga.ball_map_enabled"] = true;
                string[] labels = ["B&<2>", "芯片_A", "die-part-1"];
                var points = new JArray(labels.Select((label, i) => new JObject { ["id"] = label, ["x"] = i - 1, ["y"] = 0 }));
                values["bga.ball_map"] = points;
                var result = tests.GenerateResult(doc);
                Assert(result.CanExport, "named solder balls failed validation");
                var xml = ModelXmlExporter.Export(result);
                var pta = PtaProjectExporter.Export(result);
                var names = pta.Descendants().Where(e => e.Name.LocalName == "Rect")
                    .SelectMany(e => e.Elements().Where(f => f.Name.LocalName == "Name").Select(f => f.Value)).ToHashSet();
                Assert(labels.All(label => xml.Descendants("block").Any(b => (string?)b.Attribute("name") == label) && names.Contains(label)),
                    "export discarded a coordinate ID");
                points[0]["id"] = "a\u0001b";
                Assert(tests.GenerateResult(doc).Issues.Any(i => i.ParameterPaths.Contains("bga.ball_map[0].id")), "invalid XML identifier not reported");
            });
            if (family != "chip_array")
                tests.Case("layout", family + " independent removals require discrete representation", () =>
                {
                    var document = tests.Create(tests.Catalog.Load(family));
                    document.Values["bga.solder_removal_enabled"] = false;
                    document.Values["bga.explicit_removal_enabled"] = true;
                    document.Values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 0, ["column"] = 0 });
                    var result = tests.GenerateResult(document);
                    Assert(result.Model == null && result.Issues.Any(i => i.Code == "input.bga.layout"),
                        "equivalent modeling silently ignored independent removals");
                    document.Values["bga.omitted_cells"] = new JArray();
                    Assert(tests.GenerateResult(document).Issues.Any(i => i.Code == "input.bga.layout"),
                        "empty enabled explicit removal bypassed the discrete requirement");
                    document.Values["bga.explicit_removal_enabled"] = false;
                    tests.Generate(document);
                });
        }
        tests.Case("layout", "blank ball map IDs are invalid outside the desktop editor", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("cbga_fc"));
            doc.Values["bga.representation"] = "discrete";
            doc.Values["bga.ball_map_enabled"] = true;
            doc.Values["bga.ball_map"] = new JArray(new JObject { ["id"] = "  ", ["x"] = 0, ["y"] = 0 });
            var result = tests.GenerateResult(doc);
            Assert(result.Model == null && result.Issues.Any(i => i.ParameterPaths.Contains("bga.ball_map[0].id")),
                "whitespace-only coordinate ID accepted");
        });

        tests.Case("layout", "explicit removal supersedes retained center removal inputs only while populated", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("chip_array"));
            var v = doc.Values;
            v["bga.explicit_removal_enabled"] = v["bga.solder_removal_enabled"] = true;
            v["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 1, ["column"] = 1 });
            v["bga.populated_rows"] = "unused";
            v["bga.removal_columns"] = -1.5;
            var model = tests.Generate(doc);
            Assert(model.Metadata.SolderBallCount == 24 && v["bga.populated_rows"].Text() == "unused",
                "inactive center removal inputs changed the explicit layout");
            v["bga.omitted_cells"] = new JArray();
            var issues = tests.GenerateResult(doc).Issues;
            Assert(issues.Any(i => i.ParameterPaths.Contains("bga.populated_rows")) &&
                issues.Any(i => i.ParameterPaths.Contains("bga.removal_columns")), "clearing the list did not reactivate center removal checks");
        });

        tests.Case("layout", "a full populated axis leaves equivalent solder material unchanged", () =>
        {
            var document = tests.Create(tests.Catalog.Load("cbga_fc"));
            var v = document.Values;
            v["bga.solder_removal_enabled"] = false;
            var reference = tests.Generate(document);
            v["bga.solder_removal_enabled"] = true;
            v["bga.populated_rows"] = v["bga.rows"];
            v["bga.populated_columns"] = 2;
            v["bga.removal_rows"] = v["bga.removal_columns"] = JValue.CreateNull();
            var full = tests.Generate(document);
            const string id = "solder-ball-equivalent";
            Assert(full.Metadata.SolderBallCount == reference.Metadata.SolderBallCount, "full array count changed");
            Near(full.Materials[id].EffectiveConductivity.Z, reference.Materials[id].EffectiveConductivity.Z,
                "zero removed cells changed conductivity");
        });

        tests.Case("layout", "Chip Array keeps PACK auto count for staggered balls", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("chip_array"));
            doc.Values["bga.staggered"] = true;
            var result = tests.GenerateResult(doc);
            Assert(result.CanExport && result.Model!.Metadata.SolderBallCount == 13 &&
                result.Issues.Any(i => i.Code == "input.wire.auto_count" && i.Severity == IssueSeverity.Warning),
                "the staggered ball count should be distinguished from the automatic wire count");
            doc.Values["bond_wire.auto_count"] = false;
            doc.Values["bond_wire.total"] = 25;
            Near(result.Model!.Materials["chip-array-bondwire-x"].EffectiveConductivity.X,
                tests.Generate(doc).Materials["chip-array-bondwire-x"].EffectiveConductivity.X, "native automatic wire count changed");
        });

        tests.Case("layout", "inconsistent removal counts, empty discrete layout and central collisions", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("chip_array"));
            var v = doc.Values;
            v["bga.solder_removal_enabled"] = true;
            v["bga.populated_rows"] = v["bga.populated_columns"] = 0;
            v["bga.removal_rows"] = 2;
            Assert(tests.GenerateResult(doc).Issues.Any(i => i.Code == "input.bga.removal.sum"), "contradictory counts accepted");
            v["bga.removal_rows"] = 5;
            var empty = tests.GenerateResult(doc);
            Assert(empty.CanExport && empty.Issues.Any(i => i.Code == "input.bga.empty"), "empty discrete array needs a warning");
            v["bga.solder_removal_enabled"] = false;
            v["bga.center_solder_enabled"] = true;
            v["bga.center_solder_rows"] = v["bga.center_solder_columns"] = 1;
            var central = tests.GenerateResult(doc);
            Assert(central.CanExport && central.Issues.Any(i => i.Code == "model.overlap" && i.Message.Contains("中央焊球") &&
                i.EntityIds.Count == 2), "central collision did not retain its block pair");
        });

        tests.Case("layout", "integral JSON floats work as populated row and column counts", () =>
        {
            var document = tests.Create(tests.Catalog.Load("cbga_fc"));
            var values = document.Values;
            values["bga.solder_removal_enabled"] = true;
            values["bga.populated_rows"] = values["bga.populated_columns"] = 4.0;
            values["bga.removal_rows"] = values["bga.removal_columns"] = JValue.CreateNull();
            var model = tests.Generate(document);
            Assert(model.Blocks.Count(b => b.StructureType == "solder_ball") == 4, "equivalent border was not generated");
            values["bga.representation"] = "discrete";
            Assert(tests.Generate(document).Metadata.SolderBallCount == 40, "discrete border did not use the same counts");
        });

        tests.Case("layout", "BGA bounds follow equivalent regions, retained cells and Ball Map edges", () =>
        {
            var document = tests.Create(tests.Catalog.Load("cbga_fc"));
            var values = document.Values;
            values["bga.columns"] = 9;
            CheckFit("bga.columns");
            values["bga.representation"] = "discrete";
            values["bga.solder_removal_enabled"] = true;
            var omitted = new JArray();
            values["bga.explicit_removal_enabled"] = true;
            values["bga.omitted_cells"] = omitted;
            for (int row = 0; row < 7; row++)
            foreach (int column in new[] { 0, 8 })
                omitted.Add(new JObject { ["row"] = row, ["column"] = column });
            tests.Generate(document);

            values["bga.center_solder_enabled"] = true;
            values["bga.center_solder_rows"] = 1;
            values["bga.center_solder_columns"] = 9;
            CheckFit("bga.center_solder_columns");

            values["bga.ball_map_enabled"] = true;
            double edge = values["substrate.length"]!.Value<double>() / 2 - Math.Sqrt(Math.PI) * values["bga.diameter"]!.Value<double>() / 4;
            var point = new JObject { ["id"] = "A1", ["x"] = -edge, ["y"] = 0 };
            values["bga.ball_map"] = new JArray(point);
            tests.Generate(document);
            point["x"] = -edge - 0.01;
            CheckFit("bga.ball_map[0].x");

            void CheckFit(string path)
            {
                var result = tests.GenerateResult(document);
                Assert(result.Model == null && result.Issues.Any(i => i.Stage == ValidationStage.Input &&
                    i.Code == "input.bga.fit" && i.ParameterPaths.Contains(path)), "missing solder ball footprint issue for " + path);
            }
        });

        foreach (string family in new[] { "pbga_fc", "pbga_wb" })
            tests.Case("layout", family + " via removal uses selected cells directly", () =>
            {
                var template = tests.Catalog.Load(family);
                var document = tests.Create(template);
                document.Values["vias.enabled"] = true;
                document.Values["vias.removal_enabled"] = true;
                document.Values["vias.omitted_cells"] = new JArray(new JObject { ["row"] = 0, ["column"] = 0 });
                document.Values["vias.rows"] = document.Values["vias.columns"] = 5;
                document.Values["vias.pitch"] = 0.5;
                document.Values["vias.diameter"] = 0.2;
                document.Values["vias.plating"] = 0.025;
                document.Values["vias.modeling"] = family == "pbga_wb" ? "discreteCuboids" : "discrete";
                var retained = tests.Generate(document).Blocks.Where(b => b.GroupId == "group-vias").ToList();
                Assert(retained.Count == 24 && retained.All(b => !b.Id.Contains("-r1-c1-")), "selected via was not removed from generated geometry");
                var centers = retained.Select(b => (Math.Round(b.Origin.X + b.Size.X / 2, 8),
                    Math.Round(b.Origin.Y + b.Size.Y / 2, 8))).ToHashSet();
                Assert(!centers.Contains((-1, 1)) && centers.Contains((-1, -1)) && centers.Contains((1, 1)),
                    "the first via cell must be at negative X and positive Y");
                document.Values["vias.removal_enabled"] = false;
                Assert(tests.Generate(document).Blocks.Count(b => b.GroupId == "group-vias") == 25, "disabled via removal changed geometry");
                document.Values["vias.removal_enabled"] = true;
                document.Values["vias.omitted_cells"] = new JArray();
                Assert(tests.Generate(document).Blocks.Count(b => b.GroupId == "group-vias") == 25, "empty via selection did not restore the full array");
                document.Values["vias.omitted_cells"] = new JValue("invalid");
                Assert(InputValidator.Validate(document, template, tests.Catalog.Materials).Any(i => i.ParameterPaths.Contains("vias.omitted_cells")), "invalid via list accepted");
            });
        tests.Case("layout", "QFN equivalent rows cover the corresponding discrete lead and solder envelopes", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("qfn"));
            doc.Values["leads.count_x"] = 17;
            doc.Values["leads.count_y"] = 9;
            doc.Values["leads.pitch_y"] = 0.55;
            doc.Values["leads.modeling"] = "discreteLeads";
            var discrete = tests.Generate(doc);
            doc.Values["leads.modeling"] = "orthotropicCuboid";
            var equiv = tests.Generate(doc);
            var rows = equiv.Blocks.Where(b => b.GroupId == "group-lead-frame" ||
                b.GroupId == "group-solder" && b.Id != "center-solder-part-1").ToArray();
            Assert(rows.Length == 12, "each side requires two lead levels and solder");
            foreach (var row in rows)
            {
                string prefix = row.Id[..^"part-1".Length];
                var pins = discrete.Blocks.Where(b => b.Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                Assert(pins.Length == (prefix.Contains("left") || prefix.Contains("right") ? 9 : 17), "wrong transverse pin count");
                Near(row.Origin.X, pins.Min(p => p.Origin.X), row.Id + " left");
                Near(row.Origin.Y, pins.Min(p => p.Origin.Y), row.Id + " bottom");
                Near(row.Origin.Z, pins.Min(p => p.Origin.Z), row.Id + " z");
                Near(row.Maximum.X, pins.Max(p => p.Maximum.X), row.Id + " right");
                Near(row.Maximum.Y, pins.Max(p => p.Maximum.Y), row.Id + " top");
                Near(row.Maximum.Z, pins.Max(p => p.Maximum.Z), row.Id + " height");
                Assert(equiv.Materials[row.MaterialId].ConductType == 2, "equivalent lead lost directional material");
            }
        });
        tests.Case("layout", "QFN vias form a full rectangular array", () =>
        {
            var document = tests.Create(tests.Catalog.Load("qfn"));
            document.Values["vias.enabled"] = true;
            document.Values["vias.rows"] = document.Values["vias.columns"] = 5;
            document.Values["vias.pitch"] = 0.5;
            document.Values["vias.diameter"] = 0.2;
            document.Values["vias.plating"] = 0.02;
            document.Values["vias.length"] = 0.85;
            document.Values["vias.modeling"] = "discrete";
            Assert(tests.Generate(document).Blocks.Count(b => b.GroupId == "group-vias") == 25, "QFN array has missing vias");
        });
    }
}
