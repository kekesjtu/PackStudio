# bare_die 原生字段

[返回全库](../../coverage.md) · [基线](baselines/) · [预设（1）](presets/)

点击字段查看各取值的输入和原生导出。基线列链接到本组使用的对照样本。

| 基线 | 组件 | 原生字段 | 基线值 | 采样值 |
| --- | --- | --- | --- | --- |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [ballDiameterb](parameters/bumped_die/bumped_die/ball_diameterb/) | 0.12 mm | 0.108, 0.114, 0.132 |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [ballHeight](parameters/bumped_die/bumped_die/ball_height/) | 0.1 mm | 0.09, 0.095, 0.11 |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [bumpedDie](options/bumped_die/bumped_die/bumped_die/) | true  | false, true |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [numberOfSolderBalls](parameters/bumped_die/bumped_die/number_of_solder_balls/) | 100 count | 90, 95, 110 |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [solderConductivity](options/bumped_die/bumped_die/solder_conductivity/) | Solder (Pb90/Sn10)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [bumped_die](baselines/bumped_die/) | bumpedDie | [underfillConductivity](options/bumped_die/bumped_die/underfill_conductivity/) | Flip-Chip Underfill (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [bumped_die](baselines/bumped_die/) | modelingOptions | [solderBumpModeling](options/bumped_die/modeling_options/solder_bump_modeling/) | orthotropicCuboid  | collapsedCuboid, orthotropicCuboid |
| [default](baselines/default/) | die | [dieLengthLd](parameters/default/die/die_length_ld/) | 4.9 mm | 4.41, 5.145, 5.39 |
| [default](baselines/default/) | die | [dieMaterial](options/default/die/die_material/) | Si  | GaAs, Si |
| [default](baselines/default/) | die | [dieThicknessTd](parameters/default/die/die_thickness_td/) | 0.22 mm | 0.198, 0.231, 0.242 |
| [default](baselines/default/) | die | [dieWidthWd](parameters/default/die/die_width_wd/) | 4.9 mm | 4.41, 5.145, 5.39 |
| [default](baselines/default/) | die | [flippedDie](options/default/die/flipped_die/) | false  | false, true |
| [default](baselines/default/) | die | [nonUniformDieHeat](options/default/die/non_uniform_die_heat/) | false  | false, true |
| [default](baselines/default/) | die | [packagePower](parameters/default/die/package_power/) | 2 W | 1.8, 2.1, 2.2 |
| [default](baselines/default/) | modelingOptions | [gridDensity](options/default/modeling_options/grid_density/) | fine  | coarse, fine, medium |
| [default](baselines/default/) | modelingOptions | [localizeGrid](options/default/modeling_options/localize_grid/) | true  | false, true |
| [default](baselines/default/) | summary | [maxCaseTemperature](parameters/default/summary/max_case_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxOperatingJunctionTemperature](parameters/default/summary/max_operating_junction_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxPower](parameters/default/summary/max_power/) | None W | 1, 2, 3 |

## 专项案例

| 样本 | 研究目的 | 观察 |
| --- | --- | --- |
| [field_die_material_gaas](cases/field_die_material_gaas/case.json) | 核对 GaAs 的属性编码及材料引用。 | radio_die 回读为 2，die 引用 Gallium Arsenide。 |
