using PackStudio.Core;
using static TestSuite;

static class CoverChecks
{
    public static void Run(TestSuite tests)
    {
        tests.Case("cover", "FC PBGA plate mold and adhesive follow the plate and leave the chip stack clear", () =>
        {
            var doc = tests.Create(tests.Catalog.Load("pbga_fc"));
            var values = doc.Values;
            values["cover.type"] = "plate";
            values["plate.length"] = 5.1;
            values["plate.width"] = 4.8;
            values["plate.die_attach"] = 0.12;
            values["plate.underfill_mold"] = "yes";
            var plain = Generate(tests, doc);
            var left = Part(plain, "plate-mold-left");
            Near(left.Maximum.Z, Part(plain, "die").Maximum.Z, "plain mold top");
            Near(left.Origin.X, -2.55, "mold length");
            Near(left.Size.Y, 4.8, "mold width");
            Assert(left.MaterialId == "epoxy-mold" && plain.Blocks.All(b => b.GroupId != "group-plate-adhesive"), "unexpected plate materials");

            values["plate.adhesive_enabled"] = true;
            doc.MaterialAssignments["group-plate-mold"] = "bt";
            doc.MaterialAssignments["group-plate-adhesive"] = "stiffener-adhesive";
            var model = Generate(tests, doc);
            CheckCap(model, "thermal-plate", "plate-die-attach", 0.12);
            var exported = tests.Export(model).Descendants("block").Select(b => (string)b.Attribute("id")!).ToHashSet();
            foreach (string side in new[] { "left", "right", "upper", "lower" })
            {
                var mold = Part(model, "plate-mold-" + side);
                var adhesive = Part(model, "plate-adhesive-" + side);
                Near(mold.Origin.Z, Part(model, "substrate").Maximum.Z, "mold bottom");
                Near(mold.Maximum.Z, adhesive.Origin.Z, "adhesive meets mold");
                Near(adhesive.Size.Z, 0.05, "adhesive is independent of chip attach");
                Near(adhesive.Maximum.Z, Part(model, "thermal-plate").Origin.Z, "adhesive meets plate");
                Assert(mold.MaterialId == "bt" && adhesive.MaterialId == "stiffener-adhesive", "plate material assignments");
                Assert(exported.Contains(mold.Id) && exported.Contains(adhesive.Id), "missing plate block in XML");
            }
            values["plate.width"] = values["die.width"];
            Expect(tests, doc, "input.cavity", "plate.width", "die.width");
            values["plate.underfill_mold"] = "no";
            Assert(Generate(tests, doc).Blocks.All(b => b.GroupId is not ("group-plate-mold" or "group-plate-adhesive")),
                "hidden adhesive was generated");
        });

        foreach (string family in new[] { "pbga_fc", "cbga_fc" })
        {
            var definition = tests.Catalog.Load(family);
            tests.Case("cover", family + " plate rests on the chip attach", () =>
            {
                var document = tests.Create(definition);
                document.Values["cover.type"] = "plate";
                document.Values["plate.die_attach"] = 0.12;
                CheckCap(Generate(tests, document), "thermal-plate", "plate-die-attach", 0.12);
            });

            tests.Case("cover", family + " default small lids clear the die and rest on the adhesive", () =>
            {
                string prefix = family.Replace("_", "").ToUpperInvariant();
                foreach (string footprint in new[] { "49_6X6mm", "64_7X7mm" })
                {
                    var document = tests.Create(definition, prefix + "_" + footprint);
                    document.Values["cover.type"] = "lid";
                    var model = Generate(tests, document);
                    CheckCap(model, "lid", "lid-die-attach", 0.05);
                    foreach (string side in new[] { "left", "right", "lower", "upper" })
                    {
                        var adhesive = Part(model, "lid-adhesive-" + side);
                        var wall = Part(model, "lid-wall-" + side);
                        Near(adhesive.Origin.Z, Part(model, "substrate").Maximum.Z, "adhesive rests on substrate");
                        Near(wall.Origin.Z, adhesive.Maximum.Z, "wall rests on adhesive");
                        Near(wall.Maximum.Z, Part(model, "lid").Origin.Z, "wall meets lid");
                    }
                }
            });

            tests.Case("cover", family + " stiffener sits between the two adhesive layers", () =>
            {
                var document = tests.Create(definition);
                document.Values["cover.type"] = "lid";
                EnableStiffener(document);
                document.Values["lid.base_thickness"] = "unused";
                var model = Generate(tests, document);
                CheckCap(model, "lid", "lid-die-attach", 0.05);
                foreach (string side in new[] { "left", "right", "lower", "upper" })
                {
                    var bottomAdhesive = Part(model, "stiffener-adhesive-" + side);
                    var stiffener = Part(model, "stiffener-" + side);
                    var topAdhesive = Part(model, "lid-adhesive-" + side);
                    Near(bottomAdhesive.Origin.Z, Part(model, "substrate").Maximum.Z, "adhesive rests on substrate");
                    Near(stiffener.Origin.Z, bottomAdhesive.Maximum.Z, "stiffener rests on adhesive");
                    Near(topAdhesive.Origin.Z, stiffener.Maximum.Z, "top adhesive rests on stiffener");
                    Near(topAdhesive.Maximum.Z, Part(model, "lid").Origin.Z, "top adhesive meets lid");
                }
            });

            tests.Case("cover", family + " flush encapsulant ignores hidden thickness", () =>
            {
                var doc = tests.Create(definition);
                doc.Values["cover.type"] = "encapsulant";
                doc.Values["cover.flush"] = true;
                doc.Values["cover.thickness"] = "unused";
                var model = tests.Generate(doc);
                Near(Part(model, "encapsulant").Maximum.Z, Part(model, "die").Maximum.Z, "flush top");
            });

            tests.Case("cover", family + " validates lid openings and support heights", () =>
            {
                var document = tests.Create(definition);
                document.Values["cover.type"] = "lid";
                document.Values["lid.base_thickness"] = 2.5;
                Expect(tests, document, "input.lid.die", "die.length", "lid.base_thickness");

                document.Values["lid.base_thickness"] = 2.1;
                Generate(tests, document);
                document.Values["lid.adhesive"] = 0.8;
                Expect(tests, document, "input.lid.height", "lid.adhesive", "bumps.height", "die.thickness", "lid.die_attach");

                EnableStiffener(document);
                document.Values["lid.adhesive"] = 0.7;
                Expect(tests, document, "input.lid.height", "lid.adhesive", "stiffener.adhesive");
                document.Values["lid.adhesive"] = 0.2;
                document.Values["stiffener.cavity_width"] = 1.5;
                Expect(tests, document, "input.lid.die", "die.width", "stiffener.cavity_width");
            });
        }
    }

    static void EnableStiffener(ProjectDocument document)
    {
        document.Values["stiffener.enabled"] = true;
        document.Values["stiffener.length"] = document.Values["stiffener.width"] = 6;
        document.Values["stiffener.cavity_length"] = document.Values["stiffener.cavity_width"] = 3;
        document.Values["stiffener.adhesive"] = 0.1;
    }

    static PackageModel Generate(TestSuite tests, ProjectDocument document)
    {
        var result = tests.GenerateResult(document);
        Assert(result.CanExport && result.Issues.All(i => i.Code != "model.overlap"),
            string.Join(" ", result.Issues.Select(i => i.Message + " " + string.Join("/", i.EntityIds))));
        return result.Model!;
    }

    static void Expect(TestSuite tests, ProjectDocument document, string code, params string[] paths)
    {
        var result = tests.GenerateResult(document);
        Assert(result.Model == null && result.Issues.Any(i => i.Code == code && paths.All(i.ParameterPaths.Contains)),
            $"{code} did not block generation and identify the linked fields");
    }

    static Block Part(PackageModel model, string name) => model.Blocks.Single(b => b.Id == name + "-part-1");

    static void CheckCap(PackageModel model, string capId, string attachId, double thickness)
    {
        var attach = Part(model, attachId);
        Near(attach.Size.Z, thickness, "chip attach thickness");
        Near(attach.Origin.Z, Part(model, "die").Maximum.Z, "chip attach rests on die");
        Near(Part(model, capId).Origin.Z, attach.Maximum.Z, "cap rests on chip attach");
    }
}
