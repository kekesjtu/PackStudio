using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PackStudio.Desktop;

public sealed partial class ModelPresenter
{
    IReadOnlyDictionary<string, ModelNode> Nodes => workspace.Preview!.Nodes;
    readonly Dictionary<string, TreeViewItem> items = [];
    readonly List<ModelNode> groups = [];

    void BuildTree(PreviewScene scene)
    {
        ModelGroupItem CreateGroup(ModelNode node)
        {
            groups.Add(node);
            bool package = node == scene.Root;
            ModelGroupItem item = package ? new ModelRootItem(this) : new ModelGroupItem(this);
            items.Add(node.Id, item);
            item.Tag = node;
            item.Header = new TreeRow(node.Name, true, modelGroup: true);
            item.Style = (Style)ModelTree.FindResource(package ? "ExplorerModelRootItem" : "ExplorerTreeItem");
            AutomationProperties.SetName(item, node.Name);
            item.IsExpanded = true;
            var children = scene.Children[node.Id];
            item.ItemsSource = children.Any(child => child.Block == null)
                ? children.Select(n => n.Block == null ? (object)CreateGroup(n) : n).ToArray()
                : children;
            return item;
        }

        ModelTree.Items.Add(CreateGroup(scene.Root));
    }

    internal void AttachLeaf(TreeViewItem item, ModelNode node)
    {
        items[node.Id] = item;
        item.Tag = node;
        item.Style = (Style)ModelTree.FindResource("ExplorerTreeItem");
        item.Header = new TreeRow(node.Name, false);
        SetRowVisibility(node, !workspace.Hidden.Contains(node.Id));
        SetRowSelection(item, workspace.Selected.Contains(node.Id));
    }

    internal void DetachLeaf(TreeViewItem item, ModelNode node)
    {
        if (items.GetValueOrDefault(node.Id) == item) items.Remove(node.Id);
        item.ClearValue(HeaderedItemsControl.HeaderProperty);
        item.Tag = null;
    }

    void OpenTreeMenu(object sender, ContextMenuEventArgs e)
    {
        if (workspace.Model is not { } model)
        {
            e.Handled = true;
            return;
        }
        var menu = ModelTree.ContextMenu;
        menu.Items.Clear();
        void Add(string title, Action action, bool enabled = true)
        {
            var entry = new MenuItem { Header = title, IsEnabled = enabled };
            entry.Click += (_, _) => action();
            menu.Items.Add(entry);
        }

        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(null, source) is TreeViewItem { Tag: ModelNode node })
        {
            var ids = node.Block != null && workspace.Selected.Contains(node.Id)
                ? workspace.Selected.ToArray() : node.Blocks.Select(b => b.Id).ToArray();
            int hidden = ids.Count(workspace.Hidden.Contains);
            Add("显示", () => workspace.ChangeVisibility(ids, true), hidden > 0);
            Add("隐藏", () => workspace.ChangeVisibility(ids, false), hidden < ids.Length);
            Add("只显示", () => workspace.ChangeVisibility(ids, true, true));
            menu.Items.Add(new Separator());
        }
        Add("显示全部", () => workspace.ShowAllCommand.Execute(null), workspace.Hidden.Count > 0);
        Add("隐藏全部", () => workspace.HideAllCommand.Execute(null), workspace.Hidden.Count < model.Blocks.Count);
    }

    static IEnumerable<string> ExpandedBlocks(ItemsControl parent)
    {
        foreach (var item in parent.Items)
            if (item is ModelNode leaf) yield return leaf.Id;
            else if (item is ModelGroupItem { IsExpanded: true } group)
                foreach (var id in ExpandedBlocks(group)) yield return id;
    }

    public void ExpandTree(bool expand)
    {
        foreach (var group in groups)
            items[group.Id].IsExpanded = group.Id == "package" || expand;
    }
}
