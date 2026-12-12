using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static TestSuite;

static class MaterialChecks
{
    public static void Run(TestSuite tests)
    {
        tests.Case("materials", "omitted options offer library and custom materials with matching validation", () =>
        {
            var original = tests.Catalog.Load("bare_die");
            var data = (JObject)original.Data.DeepClone();
            var slot = (JObject)data["materials"]!.Single(s => s["key"].Text() == "group-bump-solder");
            slot.Remove("options");
            var template = new PackageDefinition(original.Info, data, original.Presets);
            var document = tests.Create(template);
            var custom = tests.Catalog.Materials.Items["copper"] with { Id = "custom-test", Name = "Custom test material" };
            CustomMaterials.Save(document, custom);
            bool Rejected() => InputValidator.Validate(document, template, tests.Catalog.Materials)
                .Any(i => i.Code == "input.material.reference" && i.ParameterPaths.Contains("MaterialAssignments.group-bump-solder"));
            foreach (string id in new[] { "copper", custom.Id })
            {
                document.MaterialAssignments["group-bump-solder"] = id;
                var choices = MaterialSelection.Choices(tests.Catalog.Materials, document, slot);
                Assert(choices.SelectedId == id && choices.Items.Any(m => m.Id == id) && !Rejected(), "default material candidates disagree with validation");
            }
            foreach (string id in new[] { "", "unknown-material" })
            {
                document.MaterialAssignments["group-bump-solder"] = id;
                Assert(Rejected(), "default candidates accepted an empty or unknown material");
            }
        });
        tests.Case("materials", "explicit options restrict choices and control empty assignments", () =>
        {
            var original = tests.Catalog.Load("bare_die");
            var data = (JObject)original.Data.DeepClone();
            var slot = data["materials"]!.Single(s => s["key"].Text() == "group-bump-solder");
            slot["options"] = new JArray(new JObject { ["value"] = "solder-pb90" });
            var template = new PackageDefinition(original.Info, data, original.Presets);
            var document = tests.Create(template);
            var choices = MaterialSelection.Choices(tests.Catalog.Materials, document, slot);
            Assert(choices.Items.Any(m => m.Id == "solder-pb90") && !choices.Items.Any(m => m.Id == "copper"), "explicit options did not restrict choices");
            bool Rejected() => InputValidator.Validate(document, template, tests.Catalog.Materials)
                .Any(i => i.Code == "input.material.reference" && i.ParameterPaths.Contains("MaterialAssignments.group-bump-solder"));
            document.MaterialAssignments["group-bump-solder"] = "copper";
            Assert(Rejected(), "explicit material restrictions were ignored");
            document.MaterialAssignments["group-bump-solder"] = "";
            Assert(Rejected(), "empty material accepted without an explicit option");
            slot["options"] = new JArray(new JObject { ["value"] = "" }, new JObject { ["value"] = "*" });
            Assert(!Rejected(), "explicit empty material option was ignored");
            document.MaterialAssignments["group-bump-solder"] = "copper";
            Assert(!Rejected(), "wildcard did not allow a library material");
            slot["options"] = new JArray();
            Assert(Rejected(), "an empty option list acted like omitted options");
        });
        tests.Case("materials", "user material assignment wins", () =>
        {
            var document = tests.Create(tests.Catalog.Load("cbga_fc"));
            document.MaterialAssignments["group-substrate"] = "copper";
            var model = tests.Generate(document);
            Assert(model.Blocks.Single(b => b.StructureType == "substrate").MaterialId == "copper", "material assignment not applied");
        });
        tests.Case("materials", "custom materials are local and assigned materials cannot be deleted", () =>
        {
            var template = tests.Catalog.Load("bare_die");
            var document = tests.Create(template);
            var original = tests.Catalog.Materials.Items["silicon"];
            var copy = CustomMaterials.Copy(tests.Catalog.Materials, document, original.Id) with { Density = 2345 };
            CustomMaterials.Save(document, copy);
            Assert(copy.ConductType == 1 && copy.Id != original.Id && copy.Category == "Custom Materials", "copy changed type or shared identity");
            Assert(tests.Create(template).CustomMaterials.Count == 0 && original.Density != copy.Density, "custom edit leaked");
            document.MaterialAssignments["group-underfill"] = copy.Id;
            bool blocked = false;
            try { CustomMaterials.Delete(document, copy.Id); }
            catch (InvalidOperationException) { blocked = true; }
            Assert(blocked && document.CustomMaterials.Count == 1, "in-use custom material deleted");
            document.MaterialAssignments["group-underfill"] = "underfill";
            CustomMaterials.Delete(document, copy.Id);
            Assert(document.CustomMaterials.Count == 0, "unused material not deleted");
        });
        tests.Case("materials", "derived materials are computed only and respond to composition and geometry", () =>
        {
            var template = tests.Catalog.Load("bare_die");
            var document = tests.Create(template);
            document.Values["bumps.enabled"] = true;
            const string id = "flip-chip-bumps-equivalent";
            var original = tests.Generate(document).Materials[id];
            Reject(() => CustomMaterials.Copy(tests.Catalog.Materials, document, id));
            var slot = template.MaterialSelections.Single(s => s["key"].Text() == "group-underfill");
            Assert(!MaterialSelection.Choices(tests.Catalog.Materials, document, slot).Items.Any(m => m.Id == id), "derived material offered");
            document.MaterialAssignments["group-underfill"] = id;
            Assert(tests.GenerateResult(document).Issues.Any(i => i.Code == "input.material.reference"), "derived material selected");
            var custom = CustomMaterials.Copy(tests.Catalog.Materials, document, "underfill") with { Conductivity = Vector.Isotropic(5) };
            CustomMaterials.Save(document, custom);
            document.MaterialAssignments["group-underfill"] = custom.Id;
            double updated = tests.Generate(document).Materials[id].Conductivity.X;
            Assert(updated != original.Conductivity.X, "composition did not affect equivalent");
            document.Values["bumps.total"] = 40;
            Assert(tests.Generate(document).Materials[id].Conductivity.X != updated && document.CustomMaterials.Count == 1, "stale equivalent");
            foreach (string reserved in new[] { "silicon", id })
            {
                document.CustomMaterials.Add(custom with { Id = reserved });
                Assert(tests.GenerateResult(document).Issues.Any(i => i.Code == "input.material.identity"), "reserved ID accepted");
                document.CustomMaterials.RemoveAt(1);
            }
        });
        tests.Case("materials", "validate only active properties with an explicit type", () =>
        {
            var document = tests.Create(tests.Catalog.Load("bare_die"));
            var m = new Material("custom-zero", "zero", new(0, 0, 0), 0, 0, 1);
            document.CustomMaterials.Add(m);
            tests.Generate(document);
            foreach (var invalid in new[] { m with { Density = -1 }, m with { ConductType = 3 }, m with { Conductivity = new(double.NaN, 1, 1) } })
            {
                document.CustomMaterials[0] = invalid;
                var result = tests.GenerateResult(document);
                Assert(result.Model == null && result.Issues.Any(i => i.Code == "input.material"), "invalid custom material entered modeling");
            }
        });
        tests.Case("materials", "flat records select active conductivity fields by type", () =>
        {
            string directory = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests", "material-records-" + Guid.NewGuid().ToString("N"));
            string materials = Path.Combine(directory, "materials");
            Directory.CreateDirectory(materials);
            try
            {
                var index = new JObject();
                foreach (int type in new[] { 0, 1, 2 })
                {
                    string id = "material-" + type;
                    var record = new JObject
                    {
                        ["name"] = id, ["group"] = "Test", ["density_kg_m3"] = 10,
                        ["specific_heat_j_kg_k"] = 20, ["conductivity_w_m_k"] = 78.4,
                        ["conductivity_coefficient"] = "unused", ["conductivity_reference_temperature"] = null,
                        ["kx_w_m_k"] = 1, ["ky_w_m_k"] = 2, ["kz_w_m_k"] = 3, ["conduct_type"] = type
                    };
                    File.WriteAllText(Path.Combine(materials, id + ".json"), record.ToString());
                    index[id] = new JObject { ["file"] = id + ".json", ["category"] = "Test" };
                }
                File.WriteAllText(Path.Combine(materials, "index.json"), new JObject { ["schema_version"] = "packstudio.material-index/v1", ["material_count"] = index.Count, ["materials"] = index }.ToString());
                File.WriteAllText(Path.Combine(materials, "runtime.json"), new JObject { ["schema_version"] = "packstudio.runtime-materials/v1", ["aliases"] = new JObject(), ["project_materials"] = new JArray() }.ToString());
                var library = new MaterialCatalogReader().Read(directory);
                var constant = library.Items["material-0"];
                var temperature = library.Items["material-1"];
                var orthotropic = library.Items["material-2"];
                Assert(constant.Conductivity == new Vector(78.4, 78.4, 78.4) && constant.ConductType == 0, "constant conductivity");
                Assert(temperature.Conductivity == constant.Conductivity && temperature.ConductType == 1, "type 1 reference value not preserved");
                Assert(orthotropic.Conductivity == new Vector(1, 2, 3) && orthotropic.ConductType == 2, "directional conductivity");
                Assert(orthotropic.Category == "Test", "material group not mapped");
                var blocks = library.Items.Values.Select((material, index) => new Block(material.Id, material.Name, "die", new(index * 2, 0, 0), new(1, 1, 1), material.Id, "group-die", "Die"));
                var model = new PackageModel("bare_die", "test", new ModelMetadata(new PackageGeometry(new(1, 1), new(1, 1), new(1, 1), new(1, 1), 1, false)), tests.Catalog.Groups,
                    blocks, library.Items, []);
                var exported = tests.Export(model);
                var definitions = exported.Root!.Element("materials")!.Elements("material").ToArray();
                Assert((string?)definitions.Single(m => (string?)m.Attribute("name") == constant.Name).Attribute("type") == "isotropic", "constant material exported as temperature dependent");
                Assert(definitions.Count(m => (string?)m.Attribute("type") == "isotropic") == 2, "type 1 must be constant");
                Assert(!exported.Descendants("coefficient").Any() && !exported.Descendants("reference_temperature").Any(), "inactive fields exported");
                Assert((string?)definitions.Single(m => (string?)m.Attribute("name") == orthotropic.Name).Attribute("type") == "orthotropic", "orthotropic material export lost");
                Assert(exported.Root.Elements("group").Count() == 3, "mixed-material internal group was not split");
                foreach (var group in exported.Root.Elements("group"))
                {
                    var block = group.Element("block")!;
                    var definition = definitions.Single(m => (string?)m.Attribute("id") == group.Element("material")!.Value);
                    Assert((string?)definition.Attribute("name") == (string?)block.Attribute("name"), "split group referenced the wrong material");
                }
            }
            finally { Directory.Delete(directory, true); }
        });
        tests.Case("materials", "generation does not reread preset material assignments", () =>
        {
            var template = tests.Catalog.Load("pbga_wb");
            var first = tests.Create(template);
            var second = tests.Create(template);
            first.MaterialAssignments["group-encapsulant"] = "copper";
            Assert(tests.Generate(first).Blocks.Single(b => b.StructureType == "encapsulant").MaterialId == "copper", "assignment overwritten");
            Assert(second.MaterialAssignments["group-encapsulant"] != "copper", "preset assignment mutated");
        });
        tests.Case("materials", "FC via matrix retains isotropic conductivity", () =>
        {
            var document = tests.Create(tests.Catalog.Load("pbga_fc"));
            var values = document.Values;
            values["vias.enabled"] = true;
            values["vias.modeling"] = "equivalent";
            values["vias.rows"] = 4; values["vias.columns"] = 3;
            values["vias.pitch"] = 0.5; values["vias.diameter"] = 0.2; values["vias.plating"] = 0.025;
            var matrix = tests.Generate(document).Materials["fc-core-via"];
            Assert(matrix.Conductivity.X > 0 && matrix.Conductivity.Y > 0, "matrix conductivity lost");
        });
    }
}
