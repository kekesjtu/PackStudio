using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

internal sealed class InputChecks
{
    readonly PackageDefinition definition;
    readonly List<ValidationIssue> issues;
    readonly HashSet<string> invalidPaths = [];
    readonly HashSet<string> invalidParents = [];
    public JObject Values { get; }

    public InputChecks(PackageDefinition definition, JObject values, List<ValidationIssue> issues)
    {
        this.definition = definition;
        this.issues = issues;
        Values = values;
        // 只索引字段错误。单元格错误影响其所属行和整表，不抑制同级单元格的独立检查。
        foreach (var path in issues.Where(i => i.Severity == IssueSeverity.Error).SelectMany(i => i.ParameterPaths))
        {
            invalidPaths.Add(path);
            for (int i = 0; i < path.Length; i++)
                if (path[i] is '.' or '[') invalidParents.Add(path[..i]);
        }
    }

    public bool HasFieldError(string key) => invalidPaths.Contains(key);

    public bool Invalid(string key)
    {
        if (invalidPaths.Count == 0) return false;
        if (invalidPaths.Contains(key) || invalidParents.Contains(key)) return true;
        for (int i = 0; i < key.Length; i++)
            if (key[i] is '.' or '[' && invalidPaths.Contains(key[..i])) return true;
        return false;
    }
    public static double Number(JToken? value)
    {
        double number = value?.Type is JTokenType.Float or JTokenType.Integer ? value.Number() : double.NaN;
        return double.IsFinite(number) ? number : double.NaN;
    }
    public double N(string key) => Invalid(key) ? double.NaN : Number(Values[key]);
    public bool B(string key) => !Invalid(key) && Values[key].Flag();
    public string T(string key) => !Invalid(key) && Values[key] is JValue { Value: string text } ? text : "";

    public void Check(bool failed, string code, string message, params string[] paths)
        => Report(failed, IssueSeverity.Error, code, message, paths);

    public void Warn(bool failed, string code, string message, params string[] paths)
        => Report(failed, IssueSeverity.Warning, code, message, paths);

    void Report(bool failed, IssueSeverity severity, string code, string message, string[] paths)
    {
        if (failed && !paths.Any(Invalid))
        {
            string parameters = string.Join("、", paths.Select(p => definition.ParameterDisplayName(p, Values)).Distinct());
            issues.Add(new(code, severity, ValidationStage.Input, parameters.Length > 0 ? $"{parameters}：{message}" : message, paths, []));
        }
    }

    public void DieSupport(string support)
    {
        foreach (string dimension in new[] { "length", "width" })
        {
            string die = "die." + dimension, pad = support + "." + dimension;
            Warn(N(die) > N(pad) + 1e-10, "input.die.overhang", "芯片超出承载台，请确认悬伸区域。", die, pad);
        }
    }

    public void Fits(string inner, string outer) => Check(N(inner) > N(outer) + 1e-10, "input.package.fit", "部件尺寸必须位于外轮廓内。", inner, outer);
    public void Ring(string outerX, string outerY, string innerX, string innerY) => Check(N(innerX) >= N(outerX) || N(innerY) >= N(outerY),
        "input.cavity", "内孔必须位于外轮廓内。", outerX, outerY, innerX, innerY);
}
