using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace PackStudio.Desktop;

public sealed partial class ModelPresenter
{
    bool updatingModelTree;
    readonly HashSet<string> highlighted = [];

    void Tree_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element != null && element is not TreeViewItem)
        {
            if (element is ToggleButton or ScrollBar or Thumb) return;
            element = VisualTreeHelper.GetParent(element);
        }
        if (element is TreeViewItem { Tag: ModelNode node })
            SelectTreeNode(node, Keyboard.Modifiers);
        else
            workspace.ClearSelection();
        e.Handled = true;
    }

    void ModelTree_SelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (updatingModelTree) return;
        if (e.NewValue is ModelNode leaf)
        {
            workspace.SelectNode(leaf, toggle: false);
            return;
        }
        if (e.NewValue is not TreeViewItem { Tag: ModelNode node } item) return;
        // WPF 折叠时会把单选移到祖先，保留被折叠的实体选择。
        if (!item.IsExpanded && (e.OldValue is TreeViewItem old && item.IsAncestorOf(old) ||
            e.OldValue is ModelNode previous && node.Blocks.Contains(previous.Block!)))
        {
            RefreshSelection();
            return;
        }
        workspace.SelectNode(node, toggle: false);
    }

    public void SelectTreeNode(ModelNode node, ModifierKeys modifiers)
    {
        var range = modifiers.HasFlag(ModifierKeys.Shift) && node.Block != null ? ExpandedBlocks(ModelTree).ToList() : null;
        workspace.SelectNode(node, modifiers.HasFlag(ModifierKeys.Control), range);
    }

    void SetRowSelection(TreeViewItem item, bool selected)
    {
        bool updating = updatingModelTree;
        updatingModelTree = true;
        try
        {
            item.IsSelected = selected && workspace.Selected.Count <= 1;
            TreeRow.SetIsHighlighted(item, selected);
        }
        finally { updatingModelTree = updating; }
    }

    void RefreshSelection()
    {
        if (workspace.Model == null) return;
        highlighted.SymmetricExceptWith(workspace.Selected);
        UpdateBatches(highlighted);
        highlighted.Clear();
        highlighted.UnionWith(workspace.Selected);
        foreach (var (id, item) in items)
            SetRowSelection(item, workspace.Selected.Contains(id) || workspace.InspectedGroup?.Id == id);
        UpdateInspector();
    }

    void SelectViewportBlock(Point point)
    {
        // 移动时的临时条带不携带单个实体的顶点索引。
        EndNavigation();
        ModelNode? node = null;
        VisualTreeHelper.HitTest(Viewport.Viewport, null, result =>
        {
            if (result is RayMeshGeometry3DHitTestResult mesh && mesh.VisualHit is BlockBatch batch && batch.Hit(mesh) is { } hit)
            {
                node = Nodes[hit.Id];
                return HitTestResultBehavior.Stop;
            }
            return HitTestResultBehavior.Continue;
        }, new PointHitTestParameters(point));
        if (node == null) workspace.ClearSelection();
        else workspace.SelectNode(node, toggle: false);
    }
}
