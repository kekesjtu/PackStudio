using System.Windows;
using System.Windows.Controls;

namespace PackStudio.Desktop;

// 分组数量由封装定义决定。实体由 WPF 按视口生成和回收行容器。
public class ModelGroupItem(ModelPresenter presenter) : TreeViewItem
{
    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (item is ModelNode node) presenter.AttachLeaf((TreeViewItem)element, node);
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        if (item is ModelNode node) presenter.DetachLeaf((TreeViewItem)element, node);
        base.ClearContainerForItemOverride(element, item);
    }
}

public sealed class ModelRootItem(ModelPresenter presenter) : ModelGroupItem(presenter)
{
    static ModelRootItem()
    {
        IsExpandedProperty.OverrideMetadata(typeof(ModelRootItem),
            new FrameworkPropertyMetadata(true, null, (_, _) => true));
    }
}
