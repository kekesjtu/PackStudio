using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static TestSuite;

static class ProjectChecks
{
    public static void Run(TestSuite tests)
    {
        tests.Case("projects", "clone isolates editable state", () =>
        {
            var document = tests.Create(tests.Catalog.Load("cbga_fc"));
            document.MaterialAssignments["group-substrate"] = "copper";
            document.Values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 1, ["column"] = 2 });
            var clone = document.Clone();
            clone.MaterialAssignments["group-substrate"] = "alumina";
            clone.Values["bga.omitted_cells"]![0]!["row"] = 3;
            clone.CustomMaterials.Add(CustomMaterials.Copy(tests.Catalog.Materials, document, "copper"));
            Assert(document.MaterialAssignments["group-substrate"] == "copper", "material assignments shared by clone");
            Assert(document.Values["bga.omitted_cells"]![0]!["row"].Number() == 1, "layout shared by clone");
            Assert(document.CustomMaterials.Count == 0, "custom material list shared by clone");
        });
        tests.Case("projects", "save and load unified format", () =>
        {
            string directory = Environment.GetEnvironmentVariable("PACKSTUDIO_TEST_DIRECTORY") ?? Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, Guid.NewGuid() + ".packstudio.json");
            try
            {
                var document = tests.Create(tests.Catalog.Load("cbga_fc"), name: "中文方案");
                document.Values["bga.center_solder_enabled"] = false;
                document.Values["bga.center_solder_rows"] = JValue.CreateNull();
                document.Values["bga.explicit_removal_enabled"] = true;
                document.Values["bga.representation"] = "discrete";
                document.Values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 0, ["column"] = 0 });
                CustomMaterials.Save(document, new Material("custom-board", "自定义材料", new(1, 2, 3), 1000, 500, 2));
                document.MaterialAssignments["group-substrate"] = "custom-board";
                ProjectStore.Save(document, path);
                var saved = JsonData.Read(path);
                Assert(saved["PresetId"] == null && saved["Values"]?["footprint.size"] == null, "preset fields leaked into saved document");
                var loaded = ProjectStore.Load(path, tests.Catalog);
                Assert(loaded.Name == document.Name && loaded.MaterialAssignments["group-substrate"] == loaded.CustomMaterials.Single().Id, "current project roundtrip");
                Assert(!loaded.Values["bga.center_solder_enabled"].Flag() && loaded.Values["bga.center_solder_rows"]!.Type == JTokenType.Null, "layout false/null roundtrip");
                Assert(loaded.Values["bga.explicit_removal_enabled"].Flag(), "explicit removal enable state was not saved");
                loaded.Values["bga.explicit_removal_enabled"] = false;
                ProjectStore.Save(loaded, path);
                var disabled = ProjectStore.Load(path, tests.Catalog);
                Assert(!disabled.Values["bga.explicit_removal_enabled"].Flag() && ((JArray)disabled.Values["bga.omitted_cells"]!).Count == 1,
                    "disabled explicit removal did not preserve its state and selection through save/load");
                Near(loaded.CustomMaterials.Single().Conductivity.Y, 2, "custom material roundtrip");
                var input = JsonData.Read(path);
                input["extra"] = true;
                File.WriteAllText(path, input.ToString());
                bool rejected = false;
                try { ProjectStore.Load(path, tests.Catalog); }
                catch (JsonSerializationException) { rejected = true; }
                Assert(rejected, "unknown project field was silently ignored");
            }
            finally { File.Delete(path); }
        });
        tests.Case("projects", "ISO-looking project names and ball IDs remain exact strings", () =>
        {
            const string id = "2026-12-17T02:03:04.000+08:00";
            var doc = tests.Create(tests.Catalog.Load("cbga_fc"), name: id);
            doc.Values["bga.ball_map_enabled"] = true;
            doc.Values["bga.representation"] = "discrete";
            doc.Values["bga.ball_map"] = new JArray(new JObject { ["id"] = id, ["x"] = 0, ["y"] = 0 });
            string directory = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, Guid.NewGuid() + ".packstudio.json");
            try
            {
                ProjectStore.Save(doc, path);
                var loaded = ProjectStore.Load(path, tests.Catalog);
                Assert(loaded.Name == id && loaded.Values["bga.ball_map"]![0]!["id"]!.Text() == id,
                    "date interpretation changed a text field");
                tests.Generate(loaded);
                File.AppendAllText(path, "{}");
                try { ProjectStore.Load(path, tests.Catalog); }
                catch (JsonReaderException) { return; }
                throw new Exception("trailing JSON content was ignored");
            }
            finally { File.Delete(path); }
        });
        tests.Case("projects", "oversized save preserves the last readable project", () =>
        {
            string directory = Environment.GetEnvironmentVariable("PACKSTUDIO_TEST_DIRECTORY") ??
                Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, Guid.NewGuid() + ".packstudio.json");
            try
            {
                var doc = tests.Create(tests.Catalog.Load("bare_die"), name: "before");
                ProjectStore.Save(doc, path);
                doc.Name = new string('大', 6 * 1024 * 1024);
                bool rejected = false;
                try { ProjectStore.Save(doc, path); }
                catch (InvalidDataException) { rejected = true; }
                Assert(rejected, "saved a project exceeding the loader's UTF-8 file size limit");
                Assert(ProjectStore.Load(path, tests.Catalog).Name == "before", "oversized save replaced the last readable file");
            }
            finally { File.Delete(path); }
        });
        tests.Case("projects", "every built-in preset is directly importable", () =>
        {
            var index = (JObject)JsonData.Read(Path.Combine(tests.Root, "runtime_data", "presets", "index.json"))["presets"]!;
            foreach (var entry in index.Properties())
            {
                string path = Path.Combine(tests.Root, "runtime_data", "presets", entry.Value["file"].Text());
                var imported = ProjectStore.Load(path, tests.Catalog);
                Assert(imported.Name == entry.Name, "preset name differs from catalog selection");
                var template = tests.Catalog.Load(imported.TemplateId);
                Assert(imported.MaterialAssignments.Count == template.MaterialSelections.Count, "preset materials are incomplete");
            }
        });
        tests.Case("projects", "four-layer roundtrip preserves edited geometry and complete materials", () =>
        {
            string directory = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "four-layer-roundtrip.packstudio.json");
            try
            {
                var template = tests.Catalog.Load("pbga_wb");
                var document = tests.Create(template, options: new JObject { ["substrate.layers"] = "4-Layer" });
                document.Values["metal.layers"]![0]!["thickness"] = 0.025;
                document.MaterialAssignments["group-encapsulant"] = "copper";
                ProjectStore.Save(document, path);
                var loaded = ProjectStore.Load(path, tests.Catalog);
                Near(loaded.Values["metal.layers"]![0]!["thickness"].Number(), 0.025, "import reran layer initialization");
                var model = tests.Generate(loaded);
                Assert(model.Blocks.Single(b => b.StructureType == "encapsulant").MaterialId == "copper", "saved material choice lost");
                loaded.MaterialAssignments.Remove("group-encapsulant");
                Reject(() => tests.Generate(loaded));
            }
            finally { File.Delete(path); }
        });
        tests.Case("projects", "import preserves invalid and missing inputs for editing", () =>
        {
            string directory = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "incomplete-project.packstudio.json");
            try
            {
                var document = tests.Create(tests.Catalog.Load("pbga_wb"), name: "");
                document.Values["die.length"] = JValue.CreateNull();
                document.Values["die.power"] = 0;
                document.Values["grid.enabled"] = false;
                document.Values.Remove("bga.pitch");
                document.Values["metal.layers"]![0]!["thickness"] = 0.025;
                document.MaterialAssignments.Remove("group-encapsulant");
                ProjectStore.Save(document, path);
                var loaded = ProjectStore.Load(path, tests.Catalog);
                Assert(loaded.Name == "" && loaded.Values["die.length"]!.Type == JTokenType.Null, "import rejected or filled invalid input");
                Assert(loaded.Values["bga.pitch"] == null && !loaded.MaterialAssignments.ContainsKey("group-encapsulant"), "import filled missing values");
                Near(loaded.Values["die.power"].Number(), 0, "zero replaced on import");
                Assert(!loaded.Values["grid.enabled"].Flag(), "false replaced on import");
                Near(loaded.Values["metal.layers"]![0]!["thickness"].Number(), 0.025, "import recomputed layer stack");
                var result = tests.GenerateResult(loaded);
                Assert(result.Model == null && result.Issues.Count(i => i.Severity == IssueSeverity.Error) >= 3, "incomplete import bypassed generation checks");
                var choice = tests.Catalog.Load("pbga_wb").MaterialSelections.Single(s => s["key"].Text() == "group-encapsulant");
                Assert(MaterialSelection.Choices(tests.Catalog.Materials, loaded, choice).Items.Count > 0, "incomplete selection cannot be edited");
            }
            finally { File.Delete(path); }
        });
        tests.Case("projects", "custom conductivity types survive a round trip", () =>
        {
            string directory = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "custom-materials.packstudio.json");
            try
            {
                var document = tests.Create(tests.Catalog.Load("bare_die"));
                document.CustomMaterials =
                [
                    new("custom-constant", "constant", new(3, 3, 3), 1, 1, 0),
                    new("custom-reference", "reference", new(3, 3, 3), 1, 1, 1),
                    new("custom-directional", "directional", new(1, 2, 3), 1, 1, 2)
                ];
                var data = JObject.FromObject(document);
                ProjectStore.Save(document, path);
                var loaded = ProjectStore.Load(path, tests.Catalog);
                Assert(loaded.CustomMaterials.Select(m => m.ConductType).SequenceEqual(new[] { 0, 1, 2 }), "conductivity types changed");
                Assert(loaded.CustomMaterials.All(m => m.Category == CustomMaterials.Category), "custom category lost");
                var missingType = (JObject)data["CustomMaterials"]![0]!.DeepClone();
                missingType.Remove("ConductType");
                foreach (JToken malformed in new JToken[] { missingType, JValue.CreateNull(), new JObject { ["Conductivity"] = JValue.CreateNull() } })
                {
                    data["CustomMaterials"] = new JArray(malformed);
                    File.WriteAllText(path, data.ToString());
                    bool rejected = false;
                    try { ProjectStore.Load(path, tests.Catalog); }
                    catch (InvalidDataException) { rejected = true; }
                    Assert(rejected, "malformed material structure entered the editable document");
                }
            }
            finally { File.Delete(path); }
        });
    }
}
