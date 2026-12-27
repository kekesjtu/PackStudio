using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AvalonDock.Layout;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class SchematicChecks
{
    public static void Run(MainWindow window, Workspace workspace)
    {
        DesLabelChecks.Run();
        var steps = (ListBox)window.FindName("StepList");
        var schematic = (PackageSchematic)window.FindName("Schematic");
        var choices = ((Fluent.DropDownButton)window.FindName("PaletteButton")).Items.Cast<Fluent.MenuItem>();
        Require(!workspace.MaterialColors && workspace.Palette == Palettes.Soft && schematic.Palette == Palettes.Soft &&
            ReferenceEquals(choices.Single(item => item.IsChecked == true).Tag, Palettes.Soft),
            "启动时配色菜单、示意图和三维模型应统一使用柔和配色");
        var modelTab = (LayoutDocument)window.FindName("ModelDocument");
        var diagramTab = (LayoutDocument)window.FindName("SchematicDocument");
        Require(ReferenceEquals(modelTab.Parent, diagramTab.Parent), "示意图与三维模型必须是同级标签页");
        int count = 0;
        foreach (var family in workspace.Catalog.Families)
        {
            workspace.Select(family.Id);
            bool hasVias = steps.Items.Cast<WizardStep>().Any(s => s.Key == "thermal_vias");
            Require(hasVias == (family.Id is "chip_array" or "pbga_fc" or "pbga_wb" or "qfn"),
                "热通孔栏目与封装支持的参数不符：" + family.Id);
            Require(steps.Items.Cast<WizardStep>().Last().Key == "modeling", "建模栏目后出现了多余栏目：" + family.Id);
            object? sharedScene = null;
            foreach (var item in steps.Items.Cast<WizardStep>())
            {
                // Ensure SelectionChanged fires even for the initially selected summary.
                steps.SelectedIndex = -1;
                modelTab.IsSelected = true;
                steps.SelectedValue = item.Key;
                steps.ScrollIntoView(item);
                window.UpdateLayout();
                Require(modelTab.IsSelected && !diagramTab.IsSelected, "切换栏目时离开了三维模型：" + item.Key);
                Require(schematic.TemplateId == family.Id && schematic.StepKey == item.Key && schematic.HasDiagram && diagramTab.IsEnabled,
                    "示意图没有跟随封装与栏目：" + family.Id + "/" + item.Key);
                var row = (ListBoxItem)steps.ItemContainerGenerator.ContainerFromItem(item);
                row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                    { RoutedEvent = UIElement.PreviewMouseUpEvent });
                Require(modelTab.IsSelected && !diagramTab.IsSelected, "再次点击当前栏目时离开了三维模型");
                diagramTab.IsSelected = true;
                steps.SelectedValue = item.Key == "summary" ? "die" : "summary";
                steps.SelectedValue = item.Key;
                window.UpdateLayout();
                Require(diagramTab.IsSelected && schematic.IsVisible && schematic.StepKey == item.Key,
                    "示意图页内切换栏目未保持视图或更新内容：" + item.Key);
                if (family.Id == "pqfp" && item.Key is "thermal_land_solder" or "leadframe")
                    CheckPqfpLeads(schematic, item.Key == "thermal_land_solder");
                if (family.Id == "chip_array" && item.Key is "thermal_vias" or "bond_wires")
                {
                    var labels = EditorLabels((StackPanel)window.FindName("FieldsPanel")).ToList();
                    string[] expected = item.Key == "thermal_vias" ? ["X 偏移 vxoff", "Y 偏移 vyoff", "孔径 dv"] :
                        ["线阵列长度 Lw", "线阵列宽度 Ww", "线径 dw"];
                    Require(expected.All(labels.Contains), "编辑区字段名称或符号与示意图不一致：" + item.Key);
                    NewPackageChecks.Capture(window, "chip_array-" + item.Key + "-editor.png");
                }
                if (item.Key is "central_solder_balls" or "solder_removal")
                {
                    bool central = item.Key == "central_solder_balls";
                    string option = central ? "包含中央焊球" : "主阵列中心去球";
                    string[] expected = central ? ["中央焊球行数 MEc", "中央焊球列数 MDc"] : ["外围满布行数 MEp", "外围满布列数 MDp"];
                    var fields = (StackPanel)window.FindName("FieldsPanel");
                    var checkbox = fields.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<StackPanel>())
                        .SelectMany(panel => panel.Children.OfType<CheckBox>()).Single(box => Equals(box.Content, option));
                    bool initial = checkbox.IsChecked == true;
                    foreach (bool enabled in new[] { initial, !initial, initial })
                    {
                        checkbox.IsChecked = enabled;
                        window.UpdateLayout();
                        var labels = EditorLabels(fields).ToList();
                        string diagramText = LabelText(schematic);
                        string[] symbols = central ? ["MEc", "MDc"] : ["MEp", "MDp"];
                        Require(symbols.All(diagramText.Contains) && !diagramText.Contains("离板高度"),
                            $"焊球示意图标注与栏目不符：{family.Id}/{item.Key}");
                        if (family.Id == "cbga_fc")
                        {
                            var color = central ? schematic.Palette.Metal : schematic.Palette.Solder;
                            Require(ColoredCircles(DrawingOf(schematic), color) == (central ? 4 : 36 + 6),
                                "中央焊球和去球图形应独立于启用开关");
                        }
                        Require(expected.All(label => labels.Contains(label) == enabled),
                            $"行列数未跟随「{option}」选项显示或隐藏：{family.Id}");

                    }
                }
                if (schematic.DiagramKey == "package")
                {
                    var scene = typeof(PackageSchematic).GetField("packageScene", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(schematic);
                    Require(scene != null && (sharedScene == null || ReferenceEquals(sharedScene, scene)),
                        "同一构图在栏目切换时重建了基础图形：" + family.Id + "/" + item.Key);
                    sharedScene = scene;
                }
                Preview(workspace, item.Key, item.Label, family.Id + "-" + item.Key);
                if (item.Key == "modeling") CheckModeling(window, workspace, steps, schematic);
                count++;
            }
            if (steps.Items.Cast<WizardStep>().Any(s => s.Key == "metal_layers"))
            {
                steps.SelectedValue = "thermal_vias";
                string route = schematic.DiagramKey;
                steps.SelectedValue = "metal_layers";
                Require(family.Id == "chip_array" ? schematic.DiagramKey != route : schematic.DiagramKey == route,
                    "通孔与金属层的图形路由不符合封装结构");
            }
            if (family.Id == "bare_die")
            {
                var sceneField = typeof(PackageSchematic).GetField("packageScene", BindingFlags.Instance | BindingFlags.NonPublic)!;
                steps.SelectedValue = "die";
                var originalScene = sceneField.GetValue(schematic);
                workspace.Document.Values["bumps.enabled"] = true;
                steps.SelectedValue = "summary";
                Require(ReferenceEquals(originalScene, sceneField.GetValue(schematic)), "裸芯片凸点开关改动了概要底图");
                steps.SelectedValue = "bumped_die";
                Require(LabelText(schematic).Contains("nballs"), "裸芯片凸点总数未随栏目显示");
                steps.SelectedValue = "die";
                var labels = LabelText(schematic);
                Require(labels.Contains("Wd") && !labels.Contains("nballs"), "裸芯片宽度或凸点标注未按栏目显示");
            }
        }
        workspace.Select("cbga_fc");
        foreach (string arrayType in new[] { "regular", "non_regular" })
        {
            workspace.Document.Values["bumps.array_type"] = arrayType;
            schematic.Update(workspace.Template, workspace.Document, "flip_chip_bumps", "凸点");
            Require(ColoredCircles(DrawingOf(schematic), schematic.Palette.Bump) == 24 &&
                LabelText(schematic).Contains("MNC4"), "凸点图应始终显示满阵列和总数");
        }
        foreach (bool underfill in new[] { false, true })
        {
            workspace.Document.Values["bumps.underfill"] = underfill;
            schematic.Update(workspace.Template, workspace.Document, "flip_chip_bumps", "凸点");
            Require(HasUnderfill(schematic), "倒装凸点剖面应始终显示底填充");
        }
        steps.SelectedValue = "solder_balls";
        var ballFields = ((StackPanel)window.FindName("FieldsPanel")).Children.OfType<FrameworkElement>()
            .Select(row => row.DataContext).OfType<ParameterField>().ToArray();
        var fixedDrawing = DrawingOf(schematic);
        ballFields.First(field => field.Key == "bga.pitch").TextValue = "0.95";
        Require(ReferenceEquals(fixedDrawing, DrawingOf(schematic)), "编辑节距时重建了固定比例的阵列示意图");
        foreach (bool staggered in new[] { false, true })
        {
            ballFields.First(field => field.Key == "bga.staggered").BooleanValue = staggered;
            Require(ColoredCircles(DrawingOf(schematic), schematic.Palette.Solder) == (staggered ? 23 + 5 : 45 + 9),
                "交错主阵列未切换示意图");
            if (staggered) Preview(workspace, "solder_balls", "BGA 焊球", "cbga_fc-staggered");
        }

        CheckCoverChanges(window, workspace, steps, schematic, "pbga_fc");
        CheckCoverChanges(window, workspace, steps, schematic, "cbga_fc");
        workspace.Document.Values["cover.type"] = "encapsulant";
        workspace.Document.Values["slug.enabled"] = false;
        schematic.Update(workspace.Template, workspace.Document, "top_cover", "顶部结构");
        var coverScene = typeof(PackageSchematic).GetField("packageScene", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var coverWithoutSlug = coverScene.GetValue(schematic);
        workspace.Document.Values["slug.enabled"] = true;
        schematic.Update(workspace.Template, workspace.Document, "top_cover", "顶部结构");
        Require(ReferenceEquals(coverWithoutSlug, coverScene.GetValue(schematic)), "Slug 开关改动了顶部结构底图");
        Require(!LabelText(schematic).Contains("L_sl"), "顶部结构图混入了 Slug 尺寸");
        workspace.Document.Values["slug.enabled"] = false;
        workspace.Document.Values["cover.type"] = "lid";
        schematic.Update(workspace.Template, workspace.Document, "slug", "嵌入式散热块");
        Require(LabelText(schematic).Contains("L_sl") && LabelText(schematic).Contains("支脚粘接层"),
            "Slug 结构图应固定显示尺寸和粘接层");
        workspace.Select("pbga_fc");
        foreach (var (step, prefix, symbol) in new[] { ("upper_built_up", "upper", "dv_b1"), ("lower_built_up", "lower", "dv_b2") })
        {
            workspace.Document.Values[prefix + ".enabled"] = false;
            schematic.Update(workspace.Template, workspace.Document, step, "增层");
            string labels = LabelText(schematic);
            Require(labels.Contains(symbol) && labels.Contains("tzn") && !labels.Contains("基板厚度"),
                "增层图缺少微通孔和层表尺寸，或混入基板厚度");

        }
        workspace.Select("qfn");
        workspace.Document.Values["vias.enabled"] = false;
        schematic.Update(workspace.Template, workspace.Document, "thermal_vias", "热通孔");
        string viaLabels = LabelText(schematic);
        Require(viaLabels.Contains("通孔阵列局部俯视") &&
            !viaLabels.Contains("中央去除行数") && !viaLabels.Contains("中央去除列数"),
            "QFN 通孔局部图应保留，且不标注中央去除行列数");
        workspace.Select("cbga_fc");
        steps.SelectedValue = "die";
        diagramTab.IsSelected = true;
        window.UpdateLayout();
        var die = DrawingOf(schematic);
        var fieldsPanel = (StackPanel)window.FindName("FieldsPanel");
        var length = WorkspaceChecks.Descendants(fieldsPanel).OfType<NumericEditor>()
            .Single(e => e.DataContext is ParameterField { Key: "die.length" });
        length.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = UIElement.PreviewMouseDownEvent });
        NewPackageChecks.Capture(window, "schematic-workspace.png");
        void CheckHit()
        {
            double scale = Math.Min(schematic.ActualWidth / 740, schematic.ActualHeight / 630) * schematic.Zoom;
            var center = new Point(schematic.ActualWidth / 2, schematic.ActualHeight / 2);
            length.Select(0, 0);
            Require(schematic.LocateParameter(new Point(center.X, center.Y - 73 * scale)) &&
                length.SelectedText.Length > 0 && length.SelectedText == length.Text &&
                !schematic.LocateParameter(center), "点击芯片长度尺寸标注未定位并选中对应参数");
        }
        CheckHit();
        schematic.ZoomBy(2);
        Require(schematic.Zoom == 2 && ReferenceEquals(die, DrawingOf(schematic)), "缩放时重建了尺寸图");
        CheckHit();
        steps.SelectedValue = "summary";
        steps.SelectedValue = "die";
        Require(schematic.Zoom == 1 && ReferenceEquals(die, DrawingOf(schematic)), "返回同栏未复用尺寸图或未重置缩放");
        Require(WorkspaceChecks.Descendants(fieldsPanel).Contains(length), "返回同栏时重建了直接绑定的输入框");
        schematic.ZoomBy(30);
        Require(schematic.Zoom == 5, "示意图放大超出上限");
        ((Fluent.Button)window.FindName("FitButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Require(schematic.Zoom == 1 && diagramTab.IsSelected, "功能区没有适配当前示意图");
        schematic.ZoomBy(2);
        schematic.ContextMenu.Items.OfType<MenuItem>().Single().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Require(schematic.Zoom == 1 && diagramTab.IsSelected, "右键菜单没有恢复示意图全览");
        Console.WriteLine($"PASS {count} wizard schematics, modeling comparisons, shared diagrams and model tab switching");
    }

    static void CheckPqfpLeads(PackageSchematic schematic, bool bottom)
    {
        var plan = Blocks(DrawingOf(schematic)).Where(b => b.Rect.Top is >= 300 and < 640).ToArray();
        var body = plan.Single(b => b.Color == schematic.Palette.Mold).Rect;
        var metal = plan.Where(b => b.Color == schematic.Palette.Metal).Select(b => b.Rect).ToArray();
        var contacts = metal.Where(r => !body.Contains(r)).Select(pin => Rect.Intersect(body, pin)).ToArray();
        Require(contacts.Length == 24 && contacts.All(r => !r.IsEmpty && (r.Width * r.Height == 0) == bottom),
            bottom ? "PQFP 底视图的外引脚应止于塑封边界" : "PQFP 俯视图应显示延伸至塑封内部的引线");
        if (bottom) Require(metal.Count(body.Contains) == 1, "PQFP 底视图应保留中央散热焊盘");
    }

    static void CheckModeling(MainWindow window, Workspace workspace, ListBox steps, PackageSchematic schematic)
    {
        var fields = (StackPanel)window.FindName("FieldsPanel");
        FrameworkElement Row(string key) => fields.Children.OfType<FrameworkElement>()
            .First(row => row.DataContext is ParameterField f && f.Key == key);
        ParameterField Field(string key) => (ParameterField)Row(key).DataContext;
        string Labels() => string.Concat(Glyphs(DrawingOf(schematic)));
        void Enable(string step, string key, bool enabled)
        {
            steps.SelectedValue = step;
            Field(key).BooleanValue = enabled;
            steps.SelectedValue = "modeling";
        }

        string family = workspace.Document.TemplateId;
        Require(schematic.DiagramKey == "modeling" && !Labels().Contains("网格"), family + " 建模图路由或内容错误");
        if (family == "bare_die")
        {
            Enable("bumped_die", "bumps.enabled", false);
            Require(!Labels().Contains("Isotropic Cuboid"), "关闭凸点后仍显示凸点等效层");
            Enable("bumped_die", "bumps.enabled", true);
            Require(Labels().Contains("Isotropic Cuboid") && ColoredCircles(DrawingOf(schematic), schematic.Palette.Bump) > 0,
                "开启凸点后缺少凸点阵列或等效方式");
        }
        Require(Labels().Contains("实际结构") && Labels().Contains("热模型"), family + " 缺少建模对照列");
        if (family is "pbga_wb" or "pbga_fc" or "qfn" or "chip_array")
        {
            Enable("thermal_vias", "vias.enabled", false);
            Require(!Labels().Contains("通孔"), family + " 关闭通孔后仍显示通孔行");
            Enable("thermal_vias", "vias.enabled", true);
            Require(Labels().Contains("通孔"), family + " 开启通孔后未显示通孔行");
        }
        switch (family)
        {
            case "pbga_wb":
                Field("bond_wire.modeling").ChoiceValue = new JValue("isotropicCuboid");
                Field("vias.modeling").ChoiceValue = new JValue("discreteCuboids");
                var balls = Field("bga.representation");
                balls.ChoiceValue = new JValue("equivalent");
                Require(Labels().Contains("Orthotropic Cuboid") && Labels().Contains("面内与厚向分别取值") &&
                    Labels().Contains("每个通孔独立建块"), "焊球和通孔未分别显示当前建模方式");
                Row(balls.Key).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                    { RoutedEvent = UIElement.PreviewMouseDownEvent });
                Require(Blocks(DrawingOf(schematic)).Any(b => b.Color == schematic.Palette.Accent && b.Rect.Top > 400),
                    "选中焊球字段时未突出第三行");
                NewPackageChecks.Capture(window, "pbga_wb-modeling-editor.png");
                Preview(workspace, "modeling", "建模与局部网格", "pbga_wb-modeling-comparison");
                int equivalentFaces = ColoredFaces(DrawingOf(schematic), schematic.Palette.Solder);
                balls.ChoiceValue = new JValue("discrete");
                Require(equivalentFaces > 0 && ColoredFaces(DrawingOf(schematic), schematic.Palette.Solder) > equivalentFaces &&
                    Labels().Contains("每颗焊球独立建块") && !Labels().Contains("Orthotropic Cuboid"),
                    "修改焊球建模后对照图未更新");
                break;
            case "chip_array":
                Field("bond_wire.include").BooleanValue = false;
                Field("vias.modeling").ChoiceValue = new JValue("approximate");
                Require(Labels().Contains("不包含键合线") && Labels().Contains("Approximate") && Labels().Contains("对中"),
                    "Chip Array 未展示省略键合线和通孔对中");
                Field("vias.modeling").ChoiceValue = new JValue("accurate");
                Require(Labels().Contains("Accurate") && Labels().Contains("偏移"), "精确通孔缺少偏移说明");
                break;
            case "qfn":
                var segments = Field("bond_wire.steps");
                segments.TextValue = "-";
                Require(Labels().Contains("请填写有效的建模参数") && ColoredFaces(DrawingOf(schematic), schematic.Palette.Wire) == 0,
                    "未完成的输入产生了键合线分段");
                segments.TextValue = "4";
                Field("vias.modeling").ChoiceValue = new JValue("lumped");
                Field("leads.modeling").ChoiceValue = new JValue("orthotropicCuboid");
                Require(Labels().Contains("4 段") && Labels().Contains("Lumped") && Labels().Contains("引脚与焊料") &&
                    ColoredFaces(DrawingOf(schematic), schematic.Palette.Wire) > 0,
                    "QFN 分段、等效通孔或引脚与焊料对照缺失");
                Preview(workspace, "modeling", "建模与局部网格", "qfn-modeling-comparison");
                break;
        }
    }

    static void CheckCoverChanges(MainWindow window, Workspace workspace, ListBox steps, PackageSchematic schematic, string family)
    {
        workspace.Select(family);
        var fields = (StackPanel)window.FindName("FieldsPanel");
        ParameterField Field(string key) => fields.Children.OfType<FrameworkElement>()
            .Select(e => e.DataContext).OfType<ParameterField>().First(f => f.Key == key);
        steps.SelectedValue = "top_cover";
        if (family == "cbga_fc")
            foreach (string type in new[] { "bare_die", "encapsulant", "lid", "plate" })
            {
                Field("cover.type").ChoiceValue = new JValue(type);
                Preview(workspace, "top_cover", "顶部结构", family + "-cover-" + type);
            }
        Field("cover.type").ChoiceValue = new JValue("lid");
        Field("stiffener.enabled").BooleanValue = true;
        var palette = workspace.Palette;
        string labels = LabelText(schematic);
        Require(new[] { "Ls", "Ws", "Lsc", "Wsc", "tsadh", "tcadh" }.All(labels.Contains) && !labels.Contains("tcb"),
            "顶盖未切换到加强环内外轮廓和两道胶层的尺寸");
        var walls = SectionBlocks(schematic, palette.Metal).Where(b => b.Height > 10).ToList();
        var glue = SectionBlocks(schematic, palette.Attach).ToList();
        Require(walls.Count == 2 && walls.All(w =>
            glue.Any(g => g.Bottom == w.Top && g.Left >= w.Left && g.Right <= w.Right) &&
            glue.Any(g => g.Top == w.Bottom && g.Left == w.Left && g.Right == w.Right)),
            "加强环应夹在顶盖胶和加强环胶之间");
        Preview(workspace, "top_cover", "顶部结构", family + "-cover-stiffener");
        CheckCoverPalette(workspace);
        foreach (string key in new[] { "summary", "die", "solder_balls" })
        {
            steps.SelectedValue = key;
            Require(SectionBlocks(schematic, workspace.Palette.Metal).Count(b => b.Height > 10) == 2,
                "切换栏目后加强环丢失：" + key);
        }
        steps.SelectedValue = "top_cover";
        Field("stiffener.enabled").BooleanValue = false;
        Require(!LabelText(schematic).Contains("加强环") && LabelText(schematic).Contains("tcb"), "普通顶盖未恢复");
        Field("cover.type").ChoiceValue = new JValue("plate");
        Require(!SectionBlocks(schematic, palette.Mold).Any(), "默认散热板不应带模塑填充");
        if (family == "cbga_fc") return;
        Preview(workspace, "top_cover", "顶部结构", "pbga_fc-cover-plate");
        Field("plate.underfill_mold").ChoiceValue = new JValue("yes");
        Require(LabelText(schematic).Contains("模塑填充") && !LabelText(schematic).Contains("散热板粘接层"), "散热板填充与胶层未独立显示");
        var mold = SectionBlocks(schematic, palette.Mold).OrderBy(r => r.Left).ToArray();
        var die = SectionBlocks(schematic, palette.Die).Single();
        var plate = SectionBlocks(schematic, palette.Cover).Single();
        var board = SectionBlocks(schematic, palette.Substrate).Single();
        Require(mold.Length == 2 && mold[0].Left == plate.Left && mold[1].Right == plate.Right &&
            mold[0].Right == die.Left && mold[1].Left == die.Right && mold.All(m => m.Top == die.Top && m.Bottom == board.Top),
            "模塑填充应位于芯片两侧并延伸至基板和散热板边缘");
        Require(SectionBlocks(schematic, palette.Attach).All(g => g.Left >= die.Left && g.Right <= die.Right),
            "未勾选胶层时，散热板外侧不应画胶");
        Preview(workspace, "top_cover", "顶部结构", "pbga_fc-cover-mold");
        Field("plate.adhesive_enabled").BooleanValue = true;
        Require(LabelText(schematic).Contains("散热板粘接层") && mold.All(m =>
            SectionBlocks(schematic, palette.Attach).Any(g => g.Left == m.Left && g.Right == m.Right &&
                g.Top == plate.Bottom && g.Bottom == m.Top)), "散热板胶层未贴合模塑填充和散热板");
        Preview(workspace, "top_cover", "顶部结构", "pbga_fc-cover-adhesive");
        steps.SelectedValue = "die";
        Require(LabelText(schematic).Contains("散热板粘接层"), "切换至芯片栏目后散热板胶层丢失");
        steps.SelectedValue = "top_cover";
        Field("plate.underfill_mold").ChoiceValue = new JValue("no");
        Require(!SectionBlocks(schematic, palette.Mold).Any() && !LabelText(schematic).Contains("散热板粘接层") &&
            HasUnderfill(schematic), "关闭模塑填充应同时隐藏散热板胶，保留凸点底填充");
    }

    static void CheckCoverPalette(Workspace workspace)
    {
        var view = new PackageSchematic();
        foreach (var palette in Palettes.All)
        {
            view.Palette = palette;
            view.Update(workspace.Template, workspace.Document, "top_cover", "顶部结构");
            var blocks = Blocks(DrawingOf(view)).ToArray();
            var plan = blocks.Where(b => b.Rect.Top is >= 300 and < 640).Select(b => b.Color).ToHashSet();
            var groups = new[] { "group-substrate", "group-stiffener", "group-lid" };
            Require(plan.SetEquals(groups.Select(id => palette.ForGroup(id, workspace.Template.Info.Schematic.Ceramic))) &&
                plan.IsSubsetOf(blocks.Where(b => b.Rect.Top < 300).Select(b => b.Color)) &&
                plan.IsSubsetOf(blocks.Where(b => b.Rect.Top >= 640).Select(b => b.Color)),
                $"{palette.Name}配色下，基板、加强环和顶盖的俯视图、剖面与图例应使用相同的组件色");
        }
    }

    static IEnumerable<(Rect Rect, Color Color)> Blocks(Drawing drawing) => drawing switch
    {
        DrawingGroup group => group.Children.SelectMany(Blocks),
        GeometryDrawing { Brush: SolidColorBrush brush, Geometry: RectangleGeometry rect } => [(rect.Rect, brush.Color)],
        _ => []
    };

    static IEnumerable<Rect> SectionBlocks(PackageSchematic schematic, Color color) =>
        Blocks(DrawingOf(schematic)).Where(b => b.Color == color && b.Rect.Top < 300).Select(b => b.Rect);

    static DrawingGroup DrawingOf(PackageSchematic schematic) =>
        (DrawingGroup)typeof(PackageSchematic).GetField("drawing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(schematic)!;

    static string LabelText(PackageSchematic schematic) => string.Join(" ", Glyphs(DrawingOf(schematic)));

    static int ColoredCircles(Drawing drawing, Color color) => drawing switch
    {
        DrawingGroup group => group.Children.Sum(child => ColoredCircles(child, color)),
        GeometryDrawing { Geometry: EllipseGeometry, Brush: SolidColorBrush brush } when brush.Color == color => 1,
        _ => 0
    };

    static int ColoredFaces(Drawing drawing, Color color) => drawing switch
    {
        DrawingGroup group => group.Children.Sum(child => ColoredFaces(child, color)),
        GeometryDrawing { Geometry: StreamGeometry, Brush: SolidColorBrush brush } when brush.Color == color => 1,
        _ => 0
    };

    static bool HasUnderfill(PackageSchematic schematic) =>
        SectionBlocks(schematic, schematic.Palette.Attach).Contains(new Rect(285, 215, 130, 15));

    static IEnumerable<string> Glyphs(Drawing drawing) => drawing switch
    {
        DrawingGroup group => group.Children.SelectMany(Glyphs),
        GlyphRunDrawing glyph when glyph.GlyphRun.Characters is { } characters => [string.Concat(characters)],
        _ => []
    };

    static void Preview(Workspace workspace, string step, string label, string name)
    {
        var view = new PackageSchematic { Width = 700, Height = 580, Palette = workspace.Palette };
        view.Update(workspace.Template, workspace.Document, step, label);
        view.Measure(new Size(700, 580));
        view.Arrange(new Rect(0, 0, 700, 580));
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap(700, 580, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        string directory = Environment.GetEnvironmentVariable("PACKSTUDIO_TEST_DIRECTORY") ??
            Path.GetFullPath("tmp/" + DateTime.Now.ToString("yyyy-MM-dd") + "-desktop-tests");
        Directory.CreateDirectory(directory);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, name + ".png"));
        encoder.Save(file);
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static IEnumerable<string> EditorLabels(StackPanel fields) => fields.Children.OfType<Grid>()
        .Where(row => row.Visibility == Visibility.Visible && row.Children.Count > 0 && row.Children[0] is DockPanel)
        .Select(row => string.Join(" ", ((DockPanel)row.Children[0]).Children.OfType<TextBlock>()
            .Reverse().Select(label => label.Text.Trim())));
}
