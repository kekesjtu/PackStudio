using CommunityToolkit.Mvvm.ComponentModel;

namespace PackStudio.Desktop;

public sealed partial class WizardStep(string key, string label) : ObservableObject
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    [ObservableProperty] bool isIssueRelated;
}
