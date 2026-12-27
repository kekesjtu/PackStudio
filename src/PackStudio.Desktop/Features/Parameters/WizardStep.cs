using CommunityToolkit.Mvvm.ComponentModel;

namespace PackStudio.Desktop;

public sealed partial class WizardStep(string key, string label) : ObservableObject
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string Icon => Key switch
    {
        "summary" => "M3 1.5 H10 L13 4.5 V14.5 H3 Z M6 6 H10 M6 9 H10 M6 12 H9",
        "die" => "M3.5 3.5 H12.5 V12.5 H3.5 Z M6 6 H10 V10 H6 Z M6 1 V3 M10 1 V3 M6 13 V15 M10 13 V15 M1 6 H3 M1 10 H3 M13 6 H15 M13 10 H15",
        "bond_wires" => "M1 13 H5 V7 H1 Z M11 13 H15 V10 H11 Z M3 7 C3 -1 13 0 13 10",
        "bumped_die" or "flip_chip_bumps" => "M1 3 H15 V8 H1 Z M2 11 A1.5 1.5 0 1 0 5 11 A1.5 1.5 0 1 0 2 11 M7 11 A1.5 1.5 0 1 0 10 11 A1.5 1.5 0 1 0 7 11 M12 11 A1.5 1.5 0 1 0 15 11 A1.5 1.5 0 1 0 12 11",
        "thermal_vias" => "M2 4 A6 2.5 0 1 1 14 4 A6 2.5 0 1 1 2 4 V12 A6 2.5 0 0 0 14 12 V4 M6 4 H10",
        "package_substrate" => "M1 4 H15 V12 H1 Z M1 8 H6 V12 M10 4 V8 H15",
        "metal_layers" => "M1 5 L8 1.5 L15 5 L8 8.5 Z M1 8 L8 11.5 L15 8 M1 11 L8 14.5 L15 11",
        "upper_built_up" => "M1 10 H15 V14 H1 Z M4 6 L8 2 L12 6 M8 3 V8",
        "lower_built_up" => "M1 2 H15 V6 H1 Z M4 10 L8 14 L12 10 M8 13 V8",
        "top_cover" or "encapsulant" => "M1.5 12 V4 H14.5 V12 H12 V7 H4 V12 Z M6 12 H10 V10 H6 Z",
        "die_flag_solder_mask" => "M1 10 H15 V14 H1 Z M4 10 V5 H12 V10 M1 7 H2 M14 7 H15",
        "die_flag_tie_bars" => "M2 3 H14 V13 H2 Z M5 5.5 H11 V10.5 H5 Z M2 3 L5 5.5 M14 3 L11 5.5 M2 13 L5 10.5 M14 13 L11 10.5",
        "dap" => "M1 11 H15 V14 H1 Z M4 11 V3 H12 V11 M6.5 6 H9.5",
        "leadframe" => "M3 4 H13 V11 H3 Z M1 2 V6 H3 M1 14 V9 H3 M15 2 V6 H13 M15 14 V9 H13 M6 2 V4 M10 2 V4 M6 11 V14 M10 11 V14",
        "lead_solder_interconnect" => "M1 2 H9 V8 H1 Z M4 8 V5 H9 M4 8 H12 L15 13 H4 Z M1 13 H15",
        "solder_balls" => "M2.5 3 H3 M7.5 3 H8 M12.5 3 H13 M2.5 8 H3 M7.5 8 H8 M12.5 8 H13 M2.5 13 H3 M7.5 13 H8 M12.5 13 H13",
        "solder_removal" => "M2 4 H14 M2 8 H14 M2 12 H14 M2 14 L14 2",
        "central_solder_balls" => "M2 2 H14 V14 H2 Z M5.5 5.5 H6.5 V6.5 H5.5 Z M9.5 5.5 H10.5 V6.5 H9.5 Z M5.5 9.5 H6.5 V10.5 H5.5 Z M9.5 9.5 H10.5 V10.5 H9.5 Z",
        "thermal_land" or "thermal_land_solder" => "M1 11 H15 V14 H1 Z M4 8 V2 M8 8 V2 M12 8 V2",
        "backside_spreader" => "M1 11 H15 V14 H1 Z M2 5 L5 2 M2 5 L5 8 M14 5 L11 2 M14 5 L11 8 M2 5 H14",
        "slug" => "M1 13 H4 V8 H12 V13 H15 V5 H11 V2 H5 V5 H1 Z",
        "modeling" => "M1.5 4 H4 M8 4 H14.5 M1.5 12 H8 M12 12 H14.5 M4 2 H8 V6 H4 Z M8 10 H12 V14 H8 Z",
        _ => "M1.5 4.5 L8 1 L14.5 4.5 V11.5 L8 15 L1.5 11.5 Z M1.5 4.5 L8 8 L14.5 4.5 M8 8 V15"
    };
    [ObservableProperty] bool isIssueRelated;
}
