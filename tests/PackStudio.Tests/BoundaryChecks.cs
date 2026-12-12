using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static TestSuite;

static class BoundaryChecks
{
    public static void Run(TestSuite tests)
    {
        tests.Case("parameters", "creation preserves explicit tables", () =>
        {
            var template = tests.Catalog.Load("chip_array");
            double explicitHeight = tests.CreateForGeneration(template).Values["substrate.thickness"].Number();
            var options = new JObject { ["substrate.thickness"] = explicitHeight, ["substrate.layers"] = "4-Layer" };
            var baseline = tests.CreateForGeneration(template, options: options);
            Near(baseline.Values["substrate.thickness"].Number(), explicitHeight, "equal-to-default user input lost during branch selection");
            var table = (JArray)baseline.Values["metal.layers"]!.DeepClone();
            table[0]!["thickness"] = 0.03;
            options["metal.layers"] = table;
            options["trace.solid_thickness"] = 0.05;
            var document = tests.CreateForGeneration(template, name: "explicit table", options: options);
            Near(document.Values["metal.layers"]![0]!["thickness"].Number(), 0.03, "finalization replaced explicit table");
            Near(document.Values["metal.layers"]![1]!["thickness"].Number(), table[1]!["thickness"].Number(), "finalization recomputed explicit inner layers");
            tests.Generate(document);
        });
        tests.Case("materials", "same-name custom material has a separate selectable identity", () =>
        {
            var template = tests.Catalog.Load("cbga_fc");
            var document = tests.Create(template);
            var copper = tests.Catalog.Materials.Items["copper"];
            var custom = CustomMaterials.Copy(tests.Catalog.Materials, document, copper.Id) with { Name = copper.Name, Density = 2345 };
            CustomMaterials.Save(document, custom);
            document.MaterialAssignments["group-substrate"] = custom.Id;
            var selection = template.MaterialSelections.Single(s => s["key"].Text() == "group-substrate");
            var dropdown = MaterialSelection.Choices(tests.Catalog.Materials, document, selection);
            Assert(dropdown.SelectedId == custom.Id && dropdown.Items.Count(m => m.Name == custom.Name) == 2, "material identities merged");
            Near(tests.Generate(document).Materials[custom.Id].Density, 2345, "custom material not used");
            var die = template.MaterialSelections.Single(s => s["key"].Text() == "group-die");
            Assert(!MaterialSelection.Allows(tests.Catalog.Materials, document, die, custom.Id), "custom material bypassed restricted slot");
        });
    }
}
