using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using PackStudio.Core;

namespace PackStudio.Desktop;

public partial class IssuePanel : UserControl
{
    enum Kind { Error, Warning, Overlap }
    sealed record Badge(Kind Kind, string Label, int Count);
    sealed record Row(Kind Kind, ValidationIssue Issue, Block? First = null, Block? Second = null);

    Workspace workspace = null!;
    bool? hadErrors;

    public IssuePanel()
    {
        InitializeComponent();
        IssuesToggle.Click += (_, _) => Expand(IssuesList.Visibility != Visibility.Visible);
        IssuesList.SelectionChanged += (_, _) =>
        {
            if (IssuesList.SelectedItem is Row row) workspace.LocateIssue(row.Issue);
        };
        IssuesList.PreviewMouseDown += (_, e) =>
        {
            // 再次点击已选行不会触发 SelectionChanged，且不能让列表抢回编辑器焦点。
            if (e.ChangedButton != MouseButton.Left || e.OriginalSource is not DependencyObject source ||
                ItemsControl.ContainerFromElement(IssuesList, source) is not ListBoxItem { IsSelected: true, Content: Row row })
                return;
            e.Handled = true;
            workspace.LocateIssue(row.Issue);
        };
    }

    internal void Connect(Workspace source)
    {
        workspace = source;
        source.IssuesChanged += Refresh;
        Refresh();
    }

    void Expand(bool expanded)
    {
        IssuesList.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        IssuesChevron.Text = expanded ? "\uE70E" : "\uE70D";
        IssuesToggle.ToolTip = expanded ? "收起问题列表" : "展开问题列表";
    }

    void Refresh()
    {
        var issues = workspace.Issues;
        Visibility = issues.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        IssuesList.SelectedIndex = -1;
        if (issues.Count == 0)
        {
            IssuesList.ItemsSource = null;
            Badges.ItemsSource = null;
            hadErrors = null;
            return;
        }

        var errors = new List<Row>();
        var warnings = new List<Row>();
        var overlaps = new List<Row>();
        Dictionary<string, Block>? blocks = null;
        foreach (var issue in issues)
        {
            if (issue.Severity == IssueSeverity.Error) errors.Add(new(Kind.Error, issue));
            else if (issue.Code == "model.overlap" && issue.EntityIds is [var first, var second])
            {
                Block Resolve(string id)
                {
                    if (workspace.Preview is { } scene) return scene.Nodes[id].Block!;
                    blocks ??= workspace.Result!.Model!.Blocks.ToDictionary(b => b.Id);
                    return blocks[id];
                }
                overlaps.Add(new(Kind.Overlap, issue, Resolve(first), Resolve(second)));
            }
            else warnings.Add(new(Kind.Warning, issue));
        }

        Badge[] counts = [new(Kind.Error, "错误", errors.Count), new(Kind.Warning, "警告", warnings.Count),
            new(Kind.Overlap, "重叠", overlaps.Count)];
        var badges = counts.Where(b => b.Count > 0).ToArray();
        Badges.ItemsSource = badges;
        AutomationProperties.SetName(IssuesToggle, string.Join("，", badges.Select(b => $"{b.Label} {b.Count}")));
        IssuesList.ItemsSource = errors.Concat(warnings).Concat(overlaps).ToArray();
        if (hadErrors != (errors.Count > 0)) Expand(errors.Count > 0);
        hadErrors = errors.Count > 0;
        IssuesList.ScrollIntoView(IssuesList.Items[0]);
    }
}
