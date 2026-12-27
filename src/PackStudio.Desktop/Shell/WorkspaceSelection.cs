using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class Workspace
{
    [ObservableProperty]
    ModelNode? inspectedGroup;
    public string? RangeAnchor { get; private set; }

    public void SelectNode(ModelNode node, bool control = false, List<string>? range = null, bool toggle = true)
    {
        if (node.Block == null)
        {
            Selected.Clear();
            RangeAnchor = null;
            InspectedGroup = node;
        }
        else
        {
            InspectedGroup = null;
            int a = RangeAnchor == null ? -1 : range?.IndexOf(RangeAnchor) ?? -1;
            int b = range?.IndexOf(node.Id) ?? -1;
            if (a >= 0 && b >= 0)
            {
                if (!control) Selected.Clear();
                for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) Selected.Add(range![i]);
            }
            else
            {
                bool deselect = toggle && Selected.Contains(node.Id) && (control || Selected.Count == 1);
                if (!control) Selected.Clear();
                if (deselect) Selected.Remove(node.Id);
                else Selected.Add(node.Id);
                RangeAnchor = Selected.Count > 0 ? node.Id : null;
            }
        }
        SelectionChanged?.Invoke();
    }

    [RelayCommand]
    public void ClearSelection()
    {
        Selected.Clear();
        InspectedGroup = null;
        RangeAnchor = null;
        SelectionChanged?.Invoke();
    }

    [RelayCommand]
    void ShowAll()
    {
        if (Model == null || Hidden.Count == 0) return;
        Hidden.Clear();
        VisibilityChanged?.Invoke(null);
    }
    [RelayCommand]
    void HideAll()
    {
        if (Model is not { } model || Hidden.Count == model.Blocks.Count) return;
        Hidden.EnsureCapacity(model.Blocks.Count);
        foreach (var block in model.Blocks) Hidden.Add(block.Id);
        VisibilityChanged?.Invoke(null);
    }
}
