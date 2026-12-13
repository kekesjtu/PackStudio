# chip_array 原生字段

[返回全库](../../coverage.md) · [基线](baselines/) · [预设（38）](presets/)

点击字段查看各取值的输入和原生导出。基线列链接到本组使用的对照样本。

| 基线 | 组件 | 原生字段 | 基线值 | 采样值 |
| --- | --- | --- | --- | --- |
| [central_balls](baselines/central_balls/) | centralBalls | [centralBalls](options/central_balls/central_balls/central_balls/) | true  | false, true |
| [central_balls](baselines/central_balls/) | centralBalls | [numberCentralRowsMDp](parameters/central_balls/central_balls/number_central_rows_mdp/) | 2 count | 1, 3, 4 |
| [central_balls](baselines/central_balls/) | centralBalls | [numberCentralRowsMEp](parameters/central_balls/central_balls/number_central_rows_mep/) | 2 count | 1, 3, 4 |
| [central_balls](baselines/central_balls/) | centralBalls | [staggeredMatrix](options/central_balls/central_balls/staggered_matrix/) | false  | false, true |
| [default](baselines/default/) | bondWires | [bondWireDiameterDw](parameters/default/bond_wires/bond_wire_diameter_dw/) | 0.025 mm | 0.0225, 0.02625, 0.0275 |
| [default](baselines/default/) | bondWires | [bondWireMaterial](options/default/bond_wires/bond_wire_material/) | Gold (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | bondWires | [extentOfBondWirePadsLw](parameters/default/bond_wires/extent_of_bond_wire_pads_lw/) | 2 mm | 1.8, 2.1, 2.2 |
| [default](baselines/default/) | bondWires | [extentOfBondWirePadsWw](parameters/default/bond_wires/extent_of_bond_wire_pads_ww/) | 2 mm | 1.8, 2.1, 2.2 |
| [default](baselines/default/) | die | [dieAttachMaterial](options/default/die/die_attach_material/) | QMI 595  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | die | [dieAttachThicknessTda](parameters/default/die/die_attach_thickness_tda/) | 0.025 mm | 0.0225, 0.02625, 0.0275 |
| [default](baselines/default/) | die | [dieLengthLd](parameters/default/die/die_length_ld/) | 1.2 mm | 1.08, 1.26, 1.32 |
| [default](baselines/default/) | die | [dieThicknessTd](parameters/default/die/die_thickness_td/) | 0.3 mm | 0.27, 0.315, 0.33 |
| [default](baselines/default/) | die | [dieWidthWd](parameters/default/die/die_width_wd/) | 1.2 mm | 1.08, 1.26, 1.32 |
| [default](baselines/default/) | die | [nonUniformDieHeat](options/default/die/non_uniform_die_heat/) | false  | false, true |
| [default](baselines/default/) | die | [packagePower](parameters/default/die/package_power/) | 0 W | 0.5, 1.0, 2.0 |
| [default](baselines/default/) | encapsulant | [encapsulantMaterial](options/default/encapsulant/encapsulant_material/) | Epoxy Overmold (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | encapsulant | [solderMaskMaterial](options/default/encapsulant/solder_mask_material/) | Solder Mask Material  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | encapsulant | [solderMaskThicknessTsm](parameters/default/encapsulant/solder_mask_thickness_tsm/) | 0.05 mm | 0.045, 0.0525, 0.055 |
| [default](baselines/default/) | encapsulant | [thicknessTe](parameters/default/encapsulant/thickness_te/) | 0.65 mm | 0.585, 0.6825, 0.715 |
| [default](baselines/default/) | metalLayers | [materialOfMetal](options/default/metal_layers/material_of_metal/) | Copper (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | metalLayers | [substrateLayer](options/default/metal_layers/substrate_layer/) | 2-Layer  | 2-Layer, 4-Layer |
| [default](baselines/default/) | modelingOptions | [bondWireModeling](options/default/modeling_options/bond_wire_modeling/) | include  | ignore, include |
| [default](baselines/default/) | modelingOptions | [gridDensity](options/default/modeling_options/grid_density/) | fine  | coarse, fine, medium |
| [default](baselines/default/) | modelingOptions | [localizeGrid](options/default/modeling_options/localize_grid/) | true  | false, true |
| [default](baselines/default/) | modelingOptions | [viaModeling](options/default/modeling_options/via_modeling/) | accurate  | accurate, approximate |
| [default](baselines/default/) | modelingOptions | [viaOffsetInX](parameters/default/modeling_options/via_offset_in_x/) | 0.4 mm | 0.36, 0.42, 0.44 |
| [default](baselines/default/) | modelingOptions | [viaOffsetInY](parameters/default/modeling_options/via_offset_in_y/) | 0.4 mm | 0.36, 0.42, 0.44 |
| [default](baselines/default/) | new_package | [bottomSignalLayerThickness](parameters/default/creation/bottom_signal_layer_thickness/) | 0.018 mm | 0.0162, 0.0189, 0.0198 |
| [default](baselines/default/) | new_package | [dieType](options/default/creation/die_type/) | actualDie  | actualDie, thermalDie |
| [default](baselines/default/) | new_package | [outlineType](options/default/creation/outline_type/) | standardOutline  | nonStandardOutline, standardOutline |
| [default](baselines/default/) | new_package | [substrateLayer](options/default/creation/substrate_layer/) | 2-Layer  | 2-Layer, 4-Layer |
| [default](baselines/default/) | new_package | [topSignalLayerThickness](parameters/default/creation/top_signal_layer_thickness/) | 0.018 mm | 0.0162, 0.0189, 0.0198 |
| [default](baselines/default/) | overallPackage | [dielectricMaterial](options/default/overall_package/dielectric_material/) | BT  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | overallPackage | [lengthD](parameters/default/overall_package/length_d/) | 4 mm | 3.6, 4.2, 4.4 |
| [default](baselines/default/) | overallPackage | [substrateThicknessA2](parameters/default/overall_package/substrate_thickness_a2/) | 0.36 mm | 0.324, 0.378, 0.396 |
| [default](baselines/default/) | overallPackage | [widthE](parameters/default/overall_package/width_e/) | 4 mm | 3.6, 4.2, 4.4 |
| [default](baselines/default/) | solderBalls | [ballDiameterB](parameters/default/solder_balls/ball_diameter_b/) | 0.46 mm | 0.414, 0.483, 0.506 |
| [default](baselines/default/) | solderBalls | [ballPitchE](parameters/default/solder_balls/ball_pitch_e/) | 0.8 mm | 0.72, 0.84, 0.88 |
| [default](baselines/default/) | solderBalls | [numberOfSolderBallsInXMD](parameters/default/solder_balls/number_of_solder_balls_in_xmd/) | 5 count | 4, 6, 7 |
| [default](baselines/default/) | solderBalls | [numberOfSolderBallsInYME](parameters/default/solder_balls/number_of_solder_balls_in_yme/) | 5 count | 4, 6, 7 |
| [default](baselines/default/) | solderBalls | [solderBallMap](options/default/solder_balls/solder_ball_map/) | false  | false, true |
| [default](baselines/default/) | solderBalls | [solderMaterial](options/default/solder_balls/solder_material/) | Solder (Sn63/Pb37)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | solderBalls | [staggeredMatrix](options/default/solder_balls/staggered_matrix/) | false  | false, true |
| [default](baselines/default/) | solderBalls | [substrateStandoffA1](parameters/default/solder_balls/substrate_standoff_a1/) | 0.4 mm | 0.36, 0.42, 0.44 |
| [default](baselines/default/) | summary | [maxCaseTemperature](parameters/default/summary/max_case_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxOperatingJunctionTemperature](parameters/default/summary/max_operating_junction_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxPower](parameters/default/summary/max_power/) | None W | 1, 2, 3 |
| [default](baselines/default/) | vias | [filledVias](options/default/vias/filled_vias/) | no  | no, yes |
| [default](baselines/default/) | vias | [platingThicknessTpl](parameters/default/vias/plating_thickness_tpl/) | 0.025 mm | 0.0225, 0.02625, 0.0275 |
| [default](baselines/default/) | vias | [viaDiameterDv](parameters/default/vias/via_diameter_dv/) | 0.2 mm | 0.18, 0.21, 0.22 |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [depopulatedCenter](options/depopulated_center/solder_ball_depopulation/depopulated_center/) | true  | false, true |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [numberFullyPopulatedRowsMDp](parameters/depopulated_center/solder_ball_depopulation/number_fully_populated_rows_mdp/) | 2 count | 1, 3, 4 |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [numberFullyPopulatedRowsMEp](parameters/depopulated_center/solder_ball_depopulation/number_fully_populated_rows_mep/) | 2 count | 1, 3, 4 |
| [explicit_wire_count](baselines/explicit_wire_count/) | bondWires | [numberBondWiresEqualsSolderBalls](options/explicit_wire_count/bond_wires/number_bond_wires_equals_solder_balls/) | no  | no, yes |
| [explicit_wire_count](baselines/explicit_wire_count/) | bondWires | [numberOfBondWiresNw](parameters/explicit_wire_count/bond_wires/number_of_bond_wires_nw/) | 16 count | 14, 15, 18 |
| [four_layer](baselines/four_layer/) | new_package | [bottomSignalLayerThickness](parameters/four_layer/creation/bottom_signal_layer_thickness/) | 0.018 mm | 0.0162, 0.0189, 0.0198 |
| [four_layer](baselines/four_layer/) | new_package | [solidPlaneThickness](parameters/four_layer/creation/solid_plane_thickness/) | 0.036 mm | 0.0324, 0.0342, 0.0396 |
| [four_layer](baselines/four_layer/) | new_package | [topSignalLayerThickness](parameters/four_layer/creation/top_signal_layer_thickness/) | 0.018 mm | 0.0162, 0.0189, 0.0198 |
| [metal_layer_opening](baselines/metal_layer_opening/) | metalLayers | [conductivity](options/metal_layer_opening/metal_layers/conductivity/) | Alloy-42  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [metal_layer_opening](baselines/metal_layer_opening/) | metalLayers | [lengthLml](parameters/metal_layer_opening/metal_layers/length_lml/) | 1 mm | 0.9, 1.05, 1.1 |
| [metal_layer_opening](baselines/metal_layer_opening/) | metalLayers | [widthWml](parameters/metal_layer_opening/metal_layers/width_wml/) | 1 mm | 0.9, 1.05, 1.1 |

## 专项案例

| 样本 | 研究目的 | 观察 |
| --- | --- | --- |
| [csv_0](cases/csv_0/case.json) | 核对自定义焊球表与规则阵列的优先关系。 | 未生成焊球块，未回退到规则阵列。 |
| [csv_3](cases/csv_3/case.json) | 核对重复坐标的焊球记录是否合并。 | A、B、C 各自生成焊球块，B 和 C 的位置重合。 |
| [even_staggered](cases/even_staggered/case.json) | 观察偶数行交错排列的焊球数量。 | 导出 10 个独立焊球块。 |
| [explicit_false](cases/explicit_false/case.json) | 核对显式矩阵与中心去球开关的联动。 | 导出 24 个焊球块，切换中心去球开关未改变数量。 |
| [explicit_true](cases/explicit_true/case.json) | 核对显式矩阵与中心去球开关的联动。 | 导出 24 个焊球块，切换中心去球开关未改变数量。 |
| [field_component_layer_1](cases/field_component_layer_1/case.json) | 核对创建后修改基板层数的 DES 编码。 | num_metal_layers 回读为 1。 |
| [field_component_layer_2](cases/field_component_layer_2/case.json) | 核对创建后修改基板层数的 DES 编码。 | num_metal_layers 回读为 2。 |
