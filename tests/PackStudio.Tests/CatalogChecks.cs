using PackStudio.Core;
using static TestSuite;

static class CatalogChecks
{
    public static void Run(TestSuite tests)
    {
        foreach (var info in tests.Catalog.Families)
        {
            tests.Case("catalog", info.Id, () =>
            {
                var template = tests.Catalog.Load(info.Id);
                var document = tests.CreateForGeneration(template);
                var model = tests.Generate(document);
                var die = model.Blocks.Single(b => b.StructureType == "die");
                Near(die.Size.X, document.Values["die.length"].Number(), "die length");
                Near(die.Size.Y, document.Values["die.width"].Number(), "die width");
                Near(die.Size.Z, document.Values["die.thickness"].Number(), "die thickness");
                Near(model.Sources.Sum(s => s.Power), document.Values["die.power"].Number(), "power conservation");
                foreach (var preset in template.Presets)
                    foreach (var assignment in tests.Create(template, preset.Name).MaterialAssignments)
                        Assert(tests.Catalog.Materials.Items.ContainsKey(assignment.Value), "unresolved material ID");
            });
        }
        tests.Case("catalog", "runtime directory rejects invalid identities and references", () =>
        {
            string root = Path.Combine(tests.Root, "tmp", DateTime.Now.ToString("yyyy-MM-dd") + "-core-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "materials"));
            Directory.CreateDirectory(Path.Combine(root, "presets"));
            Directory.CreateDirectory(Path.Combine(root, "definitions"));
            try
            {
                void Write(string file, string data) => File.WriteAllText(Path.Combine(root, file + ".json"), data);
                void RejectCatalog(string expected)
                {
                    try { new RuntimeDataCatalog(root).Load("demo"); }
                    catch (InvalidDataException ex) when (ex.Message.Contains(expected)) { return; }
                    throw new Exception("missing configuration diagnostic: " + expected);
                }
                Write("materials/runtime", """{"schema_version":"packstudio.runtime-materials/v1","aliases":{},"project_materials":[]}""");
                Write("materials/index", """{"schema_version":"bad","material_count":0,"materials":{}}""");
                RejectCatalog("材料索引");
                Write("materials/index", """{"schema_version":"packstudio.material-index/v1","material_count":0,"materials":{}}""");
                Write("model_groups", """{"a":{"name":"A","parent":"b"},"b":{"name":"B","parent":"a"}}""");
                RejectCatalog("循环引用");
                Write("model_groups", """{"a":{"name":"A"}}""");
                Write("families", """[{"id":"demo","name":"Demo","schematic":{}}]""");
                RejectCatalog("默认家族");
                Write("families", """[{"id":"demo","name":"Demo","schematic":{},"default":true}]""");
                Write("presets/index", """{"schema_version":"packstudio.preset-index/v4","preset_count":0,"presets":{}}""");
                Write("definitions/demo", """
                    {"schema_version":"packstudio.definition/v3","template_id":"demo","steps":[],"materials":[],
                     "keys":[{"key":"footprint.size","type":"footprint","default":"missing"}]}
                    """);
                RejectCatalog("默认预设");
            }
            finally { Directory.Delete(root, true); }
        });
        tests.Case("catalog", "unknown preset", () => Reject(() => tests.Create(tests.Catalog.Load("qfn"), "missing")));
    }
}
