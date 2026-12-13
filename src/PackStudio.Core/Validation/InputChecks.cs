using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

internal sealed class InputChecks(PackageDefinition definition, JObject values, List<ValidationIssue> issues)
{
    // Only field errors suppress dependent relations; independent relations still run.
    readonly string[] invalidPaths = issues.Where(i => i.Severity == IssueSeverity.Error).SelectMany(i => i.ParameterPaths).ToArray();
    public JObject Values { get; } = values;

    public bool Invalid(string key) => invalidPaths.Any(p => p == key || p.StartsWith(key + "[") ||
        p.StartsWith(key + ".") || key.StartsWith(p + ".") || key.StartsWith(p + "["));
    public static double Number(JToken? value) => value?.Type is JTokenType.Float or JTokenType.Integer && double.IsFinite(value.Value<double>())
        ? value.Value<double>() : double.NaN;
    public double N(string key) => Invalid(key) ? double.NaN : Number(Values[key]);
    public bool B(string key) => !Invalid(key) && Values[key].Flag();
    public string T(string key) => Invalid(key) ? "" : Values[key].Text();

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
