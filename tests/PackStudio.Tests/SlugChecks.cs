using PackStudio.Core;
using static TestSuite;

static class SlugChecks
{
    public static void Run(TestSuite tests)
    {
        foreach (var (family, preset, size, height) in new[]
        {
            ("pbga_fc", "PBGAFC_119_14X22mm", 12.0, 1.2),
            ("cbga_fc", "CBGAFC_49_6X6mm", 4.0, 1.2),
            ("pbga_wb", "PBGA_121_15X15mm", 13.0, 0.8)
        })
            tests.Case("slug", family + " creates a complete slug from the encapsulant", () =>
            {
                var definition = tests.Catalog.Load(family);
                var options = new Newtonsoft.Json.Linq.JObject { ["slug.enabled"] = true };
                if (family != "pbga_wb") options["cover.type"] = "encapsulant";
                var doc = tests.Create(definition, preset, options: options);
                var values = doc.Values;
                Near(values["slug.length"].Number(), size * 0.784, "slug length");
                Near(values["slug.width"].Number(), size * 0.784, "slug width");
                Near(values["slug.foot_length"].Number(), size * 0.84, "foot length");
                Near(values["slug.foot_width"].Number(), size * 0.84, "foot width");
                Near(values["slug.diameter"].Number(), size * 0.7, "slug diameter");
                Near(values["slug.thickness"].Number(), height / 4, "slug thickness");
                Near(values["slug.offset"].Number(), height / 12, "slug offset");
                Near(values["slug.clearance"].Number(), height * 0.17, "foot clearance");
                Assert(tests.Generate(doc).Blocks.Any(b => b.GroupId == "group-slug"), "missing slug");
                options["slug.thickness"] = 0.15;
                Near(tests.Create(definition, preset, options: options).Values["slug.thickness"].Number(), 0.15, "explicit slug thickness");
            });

        foreach (string family in new[] { "cbga_fc", "pbga_fc" })
        {
            tests.Case("slug", family + " ignores slug values when the cover does not use a slug", () =>
            {
                var document = Create(tests, family);
                document.Values["cover.type"] = "bare_die";
                document.Values["slug.length"] = 0;
                Assert(tests.Generate(document).Blocks.All(b => b.GroupId != "group-slug"), "inactive slug was generated");
                document.Values["cover.type"] = "encapsulant";
                var result = tests.GenerateResult(document);
                Assert(result.Model == null && result.Issues.Any(i => i.Code == "input.slug.size"), "reactivated slug escaped validation");
            });

            foreach (bool flush in new[] { false, true })
            foreach (bool adhesive in new[] { false, true })
                tests.Case("slug", $"{family} contact flush={flush} adhesive={adhesive}", () =>
                {
                    var document = Create(tests, family);
                    document.Values["cover.flush"] = flush;
                    document.Values["slug.adhesive_enabled"] = adhesive;
                    foreach (double bumpHeight in new[] { 0.07, 0.2 })
                    {
                        document.Values["bumps.height"] = bumpHeight;
                        var model = tests.Generate(document);
                        var substrate = Part(model, "substrate");
                        Near(substrate.Maximum.Z, 1.55, "substrate top");
                        double top = flush ? substrate.Maximum.Z + bumpHeight + 0.8 : 2.75;
                        CheckContact(model, substrate.Maximum.Z, 0.1, top, adhesive);
                        Near(Part(model, "die").Origin.Z, substrate.Maximum.Z + bumpHeight, "die follows bumps");
                    }
                });

            tests.Case("slug", family + " clearance controls adhesive thickness and foot position", () =>
            {
                var document = Create(tests, family);
                foreach (double clearance in new[] { 0.09, 0.18 })
                {
                    document.Values["slug.clearance"] = clearance;
                    CheckContact(tests.Generate(document), 1.55, clearance, 2.75, true);
                }
            });

            tests.Case("slug", family + " XML substrate-to-foot contact", () =>
            {
                var xml = tests.Export(tests.Generate(Create(tests, family)));
                var blocks = xml.Descendants("block").ToDictionary(b => (string)b.Attribute("id")!);
                foreach (string side in new[] { "left", "right", "upper", "lower" })
                {
                    var glue = blocks[$"slug-adhesive-{side}-part-1"];
                    var foot = blocks[$"slug-foot-{side}-part-1"];
                    var wall = blocks[$"slug-v-{side}-part-1"];
                    double bottom = (double)glue.Attribute("z")! * 1000;
                    double height = (double)glue.Attribute("dz")! * 1000;
                    Near(bottom, 1.55, "exported adhesive bottom");
                    Near(height, 0.1, "exported adhesive thickness");
                    Near((double)foot.Attribute("z")! * 1000, bottom + height, "exported foot contact");
                    Near((double)wall.Attribute("z")! * 1000, bottom + height, "exported wall bottom");
                    Near((double)wall.Attribute("dz")! * 1000, 0.6, "exported wall height");
                }
            });
        }

        tests.Case("slug", "wirebond retains solder-mask offset", () =>
        {
            var document = Create(tests, "pbga_wb");
            document.Values["encapsulant.thickness"] = 1.2;
            foreach (double mask in new[] { 0.02, 0.06 })
            {
                document.Values["solder_mask.thickness"] = mask;
                var model = tests.Generate(document);
                double substrateTop = Part(model, "dielectric").Maximum.Z;
                CheckContact(model, substrateTop + mask, 0.1, substrateTop + 1.2, true);
            }
        });

        // 字段下限为 0，几何关系在输入阶段报告并定位到相关参数。
        foreach (string family in new[] { "cbga_fc", "pbga_fc" })
            tests.Case("slug", family + " definition bounds and linked checks", () =>
            {
                Expect(tests, family, "input.range", "slug.clearance", d => d.Values["slug.clearance"] = -0.01);
                Expect(tests, family, "input.slug.size", "slug.thickness", d => d.Values["slug.thickness"] = 0);
                Expect(tests, family, "input.slug.foot", "slug.foot_length", d => d.Values["slug.foot_length"] = d.Values["slug.length"]!.DeepClone());
                Expect(tests, family, "input.slug.plate", "slug.diameter", d => d.Values["slug.diameter"] = 5);
                Expect(tests, family, "input.slug.wall", "slug.thickness", d => d.Values["slug.thickness"] = 2);
                Expect(tests, family, "input.slug.die", "die.length", d => d.Values["die.length"] = d.Values["slug.length"]!.DeepClone());
                Expect(tests, family, "input.slug.height", "slug.offset", d => d.Values["slug.offset"] = 2);
                Expect(tests, family, "input.slug.adhesive", "slug.clearance", d => d.Values["slug.clearance"] = 0);
                tests.Generate(Create(tests, family));
            });

        tests.Case("slug", "wirebond vertical space excludes the solder mask", () =>
        {
            var document = Create(tests, "pbga_wb");
            document.Values["encapsulant.thickness"] = 0.6;
            var issue = InputValidator.Validate(document, tests.Catalog.Load("pbga_wb"), tests.Catalog.Materials)
                .SingleOrDefault(i => i.Code == "input.slug.height") ?? throw new Exception("wirebond slug height check missing");
            Assert(issue.ParameterPaths.Contains("encapsulant.thickness") && issue.ParameterPaths.Contains("solder_mask.thickness"),
                "wirebond height check lost its source parameters");
            Assert(tests.GenerateResult(document).Model == null, "wirebond slug height issue did not block generation");
        });
    }

    static void Expect(TestSuite tests, string family, string code, string path, Action<ProjectDocument> change)
    {
        var document = Create(tests, family);
        change(document);
        var issue = InputValidator.Validate(document, tests.Catalog.Load(family), tests.Catalog.Materials)
            .SingleOrDefault(i => i.Code == code) ?? throw new Exception($"{family}: 缺少 {code}");
        Assert(issue.ParameterPaths.Contains(path), $"{family}: {code} 未定位到 {path}");
        Assert(tests.GenerateResult(document).Model == null, $"{family}: {code} 未阻止生成");
    }

    static ProjectDocument Create(TestSuite tests, string family)
    {
        var document = tests.Create(tests.Catalog.Load(family));
        var values = document.Values;
        values["slug.enabled"] = values["slug.adhesive_enabled"] = true;
        values["slug.length"] = values["slug.width"] = 4;
        values["slug.foot_length"] = values["slug.foot_width"] = 4.5;
        values["slug.thickness"] = 0.4;
        values["slug.diameter"] = 2;
        values["slug.offset"] = values["slug.clearance"] = 0.1;
        values["die.length"] = values["die.width"] = 2.5;
        if (family != "pbga_wb")
        {
            values["cover.type"] = "encapsulant";
            values["cover.flush"] = false;
            values["cover.length"] = values["cover.width"] = 4;
            values["cover.thickness"] = 1.2;
            values["substrate.thickness"] = 1.15;
            values["bga.height"] = 0.4;
            values["bumps.height"] = 0.1;
            values["die.thickness"] = 0.8;
        }
        return document;
    }

    static Block Part(PackageModel model, string name) => model.Blocks.Single(b => b.Id == name + "-part-1");

    static void CheckContact(PackageModel model, double surface, double clearance, double top, bool adhesive)
    {
        Near(Part(model, "slug-top").Maximum.Z, top, "slug top follows encapsulant");
        Near(Part(model, "slug-top").Size.Z, 0.4, "central plate thickness");
        Assert(model.Blocks.Count(b => b.GroupId == "group-slug-adhesive") == (adhesive ? 4 : 0), "adhesive switch");
        foreach (string side in new[] { "left", "right", "upper", "lower" })
        {
            var foot = Part(model, "slug-foot-" + side);
            var wall = Part(model, "slug-v-" + side);
            var horizontal = Part(model, "slug-h-" + side);
            Near(foot.Origin.Z, surface + clearance, "foot clearance");
            Near(foot.Size.Z, 0.4, "foot thickness");
            Near(wall.Origin.Z, foot.Origin.Z, "wall joins foot bottom");
            Near(wall.Maximum.Z, horizontal.Origin.Z, "wall joins horizontal plate");
            Near(horizontal.Origin.Z, top - 0.4 - 0.1, "horizontal plate offset");
            Near(horizontal.Size.Z, 0.4, "horizontal plate thickness");
            if (!adhesive) continue;
            var glue = Part(model, "slug-adhesive-" + side);
            Near(glue.Origin.Z, surface, "adhesive touches supporting surface");
            Near(glue.Maximum.Z, foot.Origin.Z, "adhesive touches foot");
            Near(glue.Size.Z, clearance, "adhesive fills clearance");
            Assert(Math.Min(glue.Maximum.X, foot.Maximum.X) > Math.Max(glue.Origin.X, foot.Origin.X)
                && Math.Min(glue.Maximum.Y, foot.Maximum.Y) > Math.Max(glue.Origin.Y, foot.Origin.Y), "adhesive overlaps foot in XY");
        }
    }
}
