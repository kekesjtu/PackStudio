using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed class ParameterField : ObservableObject
{
    readonly ParameterForm form;
    string text;
    string unit;
    double scale = 1;
    public JToken Definition { get; }
    public ParameterField(ParameterForm form, JToken definition)
    {
        this.form = form; Definition = definition;
        unit = Type == "table" ? "mm" : definition["unit"].Text();
        text = Type is "number" or "integer" or "text" ? Display(Value) : "";
    }
    public string Key => Definition["key"].Text();
    internal static bool MatchesPath(string field, string issue) => issue == field || issue.StartsWith(field + "[");
    internal bool ContainsPath(string path) => MatchesPath(Key, path) || Definition["enabled_key"].Text() == path;
    public string Label => Definition["label"].Text();
    public string Type => Definition["type"].Text();
    public string Step => Definition["step"].Text();
    public JToken? Value => form.Values[Key];
    public bool Visible => JsonData.Matches(Definition["visible_when"] as JObject, form.Values);
    public bool Enabled => JsonData.Matches(Definition["enabled_when"] as JObject, form.Values);
    public string Symbol => TemplateSymbols.Resolve(Definition, form.Values);
    public bool IsLength => Definition["unit"].Text() == "mm";
    public string Unit
    {
        get => unit;
        set
        {
            if (value == unit || !IsLength && Type != "table") return;
            scale = LengthUnits.Scale(value);
            form.FinishTyping();
            SetProperty(ref unit, value);
            if (IsLength) SetProperty(ref text, Display(Value), nameof(TextValue));
            OnPropertyChanged(nameof(Range));
            OnPropertyChanged(nameof(InputHelp));
        }
    }
    public string Range => Bounds(Definition, scale);
    public string InputHelp => $"{Range} {Unit}".Trim();
    public string RowsRange => Rows(Definition);
    public JArray Options => form.Template.OptionsFor(Definition);
    public string? Error => form.Error(Key) ?? form.Error(Definition["enabled_key"].Text());
    public bool HasError => Error != null;
    public bool MatrixEnabled
    {
        get => form.Values[Definition["enabled_key"].Text()].Flag();
        set => form.Set(Definition["enabled_key"].Text(), new JValue(value));
    }
    public string Notice => (Key == "bga.omitted_cells" && MatrixEnabled ||
        Key == "bga.ball_map_enabled" && BooleanValue || Key == "bga.representation" && SolderBalls.RequiresDiscrete(form.Values))
        ? "已启用显式去球或焊球坐标表，BGA 焊球固定使用 Discrete Cuboids（离散建模）。关闭这两项后可选择其他建模方式。" : "";
    public int MatrixRows => Count(Definition["rows_key"].Text());
    public int MatrixColumns => Count(Definition["columns_key"].Text());
    int Count(string key)
    {
        if (form.Values[key] is not { Type: JTokenType.Integer or JTokenType.Float } value) return 0;
        double count = value.Number();
        return count is >= 1 and <= 1000 && count == Math.Truncate(count) ? (int)count : 0;
    }
    public bool BooleanValue { get => Value.Flag(); set => Set(new JValue(value)); }
    public JToken? ChoiceValue { get => Value; set { if (value != null) Set(value); } }
    public string TextValue
    {
        get => text;
        set
        {
            if (SetProperty(ref text, value))
                form.Set(Key, FieldValues.Parse(Definition, value, scale), typing: true);
        }
    }
    internal void FinishTyping() => form.FinishTyping();
    public void Set(JToken value) => form.Set(Key, value);
    internal IEnumerable<string> RuleDependencies(string rule) =>
        Definition[rule] is JObject condition ? condition.Properties().Select(p => p.Name) : [];
    internal void Notify(string property)
    {
        OnPropertyChanged(property);
        if (property != nameof(Value)) return;
        OnPropertyChanged(nameof(BooleanValue));
        OnPropertyChanged(nameof(ChoiceValue));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HasError));
        if (Type is "number" or "integer" or "text" && !JToken.DeepEquals(FieldValues.Parse(Definition, text, scale), Value))
            SetProperty(ref text, Display(Value), nameof(TextValue));
    }
    string Display(JToken? value) => value switch
    {
        null or { Type: JTokenType.Null } => "",
        { Type: JTokenType.Integer or JTokenType.Float } when scale != 1 => LengthUnits.Display(value.Number(), scale),
        JValue scalar => scalar.ToString(CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
    internal static string Bounds(JToken definition, double scale = 1)
    {
        string? Format(JToken? token) => token?.Type is JTokenType.Integer or JTokenType.Float
            ? LengthUnits.Display(token.Value<double>(), scale, scale == 1 ? "0.################" : "G6") : null;
        string? min = Format(definition["minimum"]), exclusive = Format(definition["exclusive_minimum"]), max = Format(definition["maximum"]);
        if (exclusive != null) return max == null ? ">" + exclusive : ">" + exclusive + "~" + max;
        if (min != null) return max == null ? "≥" + min : min + "~" + max;
        return max == null ? "" : "≤" + max;
    }
    static string Rows(JToken definition)
    {
        static string? Format(JToken? token) => token?.Type is JTokenType.Integer ? token.Value<int>().ToString(CultureInfo.InvariantCulture) : null;
        string? min = Format(definition["min_rows"]), max = Format(definition["max_rows"]);
        if (min == null && max == null) return "";
        if (max == null) return "行数 ≥" + min;
        return min == null ? "行数 ≤" + max : "行数 " + min + "~" + max;
    }
}
