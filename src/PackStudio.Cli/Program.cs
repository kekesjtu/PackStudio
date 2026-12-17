using PackStudio.Cli;
using PackStudio.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

const string Usage = "用法：catalog | --presets <template_id> | --help [template_id] | values request.json | generate request.json <output.packstudio.xml 或 output.pta.xml>";

try
{
    if (args is ["--help"])
    {
        Console.WriteLine(Usage);
        return 0;
    }

    string dataRoot = Path.Combine(AppContext.BaseDirectory, "runtime_data");
    if (!Directory.Exists(dataRoot))
        dataRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "runtime_data"));
    var catalog = new RuntimeDataCatalog(dataRoot);
    switch (args)
    {
        case ["catalog"]:
            Console.WriteLine(JsonConvert.SerializeObject(catalog.Families.Select(f => f.Id)));
            return 0;
        case ["--presets", var presetFamily]:
            Console.WriteLine(JsonConvert.SerializeObject(catalog.Load(presetFamily).Presets.Select(p => p.Name)));
            return 0;
        case ["--help", var helpFamily]:
            Console.WriteLine(ParameterHelp.Describe(catalog.Load(helpFamily).Fields).ToString(Formatting.Indented));
            return 0;
        case ["values", _]:
            break;
        case ["generate", var source, var target]:
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new ArgumentException("输入方案和导出文件不能使用同一路径。");
            break;
        default:
            throw new ArgumentException(Usage);
    }

    var file = new FileInfo(args[1]);
    var input = JsonData.Read(file.FullName);
    ProjectDocument document;
    if (input["template_id"] != null)
        document = RequestDocument.Parse(input, catalog);
    else
    {
        ProjectStore.CheckFileSize(file.Length);
        document = ProjectStore.ReadCurrent(input, catalog);
    }
    if (args[0] == "values")
    {
        Console.WriteLine(document.Values.ToString(Formatting.None));
        return 0;
    }

    var result = ModelBuilder.Generate(document, catalog.Load(document.TemplateId), catalog.Materials, catalog.Groups);
    Console.WriteLine(JsonConvert.SerializeObject(new { blocks = result.Model?.Blocks.Count ?? 0, power_w = result.Model?.Sources.Sum(s => s.Power), issues = result.Issues,
        warnings = result.Issues.Where(i => i.Severity == IssueSeverity.Warning).Select(i => i.Message), can_preview = result.CanPreview, can_export = result.CanExport },
        new Newtonsoft.Json.Converters.StringEnumConverter()));
    if (!result.CanExport) return 2;
    if (args[2].EndsWith(".pta.xml", StringComparison.OrdinalIgnoreCase))
        PtaProjectExporter.Save(result, args[2]);
    else
        ModelXmlExporter.Save(result, args[2]);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex);
    return 1;
}
