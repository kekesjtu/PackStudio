using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class ModelPresenter
{
    readonly Dictionary<string, (string Summary, string Dimensions)> groupDetails = [];

    (string Summary, string Dimensions) DescribeGroup(PackageModel model, ModelNode group)
    {
        var blocks = group.Blocks;
        var materials = blocks.Select(b => b.MaterialId).Distinct().ToList();
        bool package = group.Id == "package";
        string heading = package ? $"封装概览\n{model.Name}" : $"组件分组\n{group.Name}";
        string detail = package
            ? $"封装类型：{workspace.Catalog.Families.Single(c => c.Id == model.TemplateId).Name}\n组件分组：{blocks.Select(b => b.GroupId).Distinct().Count()}\n材料种类：{materials.Count}"
            : $"所属封装：{model.Name}\n材料：{string.Join("、", materials.Select(id => model.Materials[id].Name))}";

        bool Includes(HeatSource source)
        {
            if (!Nodes.TryGetValue(source.BlockId, out var node)) return false;
            if (package) return true;
            for (var id = node.Block?.GroupId; id != null; id = model.Groups[id].Parent)
                if (id == group.Id) return true;
            return false;
        }

        double power = model.Sources.Where(Includes).Sum(s => s.Power);
        return ($"{heading}\n\n{detail}\n矩形块数：{blocks.Count}", $"包围尺寸：{Bounds(blocks)} mm\n总功率：{power:G6} W");
    }

    void UpdateInspector()
    {
        if (workspace.Model is not PackageModel model) return;
        if (workspace.InspectedGroup is ModelNode group)
        {
            if (!groupDetails.TryGetValue(group.Id, out var info))
                groupDetails[group.Id] = info = DescribeGroup(model, group);
            Inspector.Text = $"{info.Summary}\n可见块数：{group.VisibleCount}\n{info.Dimensions}";
            return;
        }

        int count = 0;
        double volume = 0;
        Block? selected = null;
        foreach (string id in workspace.Selected)
        {
            if (Nodes.GetValueOrDefault(id)?.Block is not { } block) continue;
            count++;
            volume += block.Size.Volume;
            selected = block;
        }
        if (selected == null)
        {
            Inspector.Text = "点击根节点查看封装概览，点击分组查看组件统计。\n\n点击实体块查看物性，再次点击取消选择。\nCtrl 多选，Shift 连选。\n右键菜单可显示、隐藏或隔离组件。";
            return;
        }
        if (count > 1)
        {
            Inspector.Text = $"已选择 {count} 个矩形块\n总体积：{volume:G6} mm³";
            return;
        }

        var b = selected;
        var m = model.Materials[b.MaterialId];
        var k = m.EffectiveConductivity;
        Inspector.Text = $"{b.Name}\n\n类型：{b.StructureType}\n位置：{b.Origin.X:G6}, {b.Origin.Y:G6}, {b.Origin.Z:G6} mm\n尺寸：{b.Size.X:G6} × {b.Size.Y:G6} × {b.Size.Z:G6} mm\n\n材料：{m.Name}\nkx / ky / kz：\n{k.X:G6} / {k.Y:G6} / {k.Z:G6} W/(m·K)\n密度：{m.Density:G6} kg/m³\n比热：{m.SpecificHeat:G6} J/(kg·K)\n功率：{model.Sources.Where(s => s.BlockId == b.Id).Sum(s => s.Power):G6} W";
    }

    static string Bounds(IReadOnlyList<Block> blocks)
    {
        if (blocks.Count == 0) return "0 × 0 × 0";
        double x = blocks.Max(b => b.Origin.X + b.Size.X) - blocks.Min(b => b.Origin.X);
        double y = blocks.Max(b => b.Origin.Y + b.Size.Y) - blocks.Min(b => b.Origin.Y);
        double z = blocks.Max(b => b.Origin.Z + b.Size.Z) - blocks.Min(b => b.Origin.Z);
        return $"{x:G6} × {y:G6} × {z:G6}";
    }
}
