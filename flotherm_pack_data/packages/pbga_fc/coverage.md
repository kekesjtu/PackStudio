# pbga_fc 原生字段

[返回全库](../../coverage.md) · [基线](baselines/) · [预设（45）](presets/)

点击字段查看各取值的输入和原生导出。基线列链接到本组使用的对照样本。

| 基线 | 组件 | 原生字段 | 基线值 | 采样值 |
| --- | --- | --- | --- | --- |
| [central_balls](baselines/central_balls/) | centralBalls | [centralBalls](options/central_balls/central_balls/central_balls/) | true  | false, true |
| [central_balls](baselines/central_balls/) | centralBalls | [numberCentralRowsMDp](parameters/central_balls/central_balls/number_central_rows_mdp/) | 2 count | 1, 3, 4 |
| [central_balls](baselines/central_balls/) | centralBalls | [numberCentralRowsMEp](parameters/central_balls/central_balls/number_central_rows_mep/) | 2 count | 1, 3, 4 |
| [central_balls](baselines/central_balls/) | centralBalls | [staggeredMatrix](options/central_balls/central_balls/staggered_matrix/) | false  | false, true |
| [core_metal_layers](baselines/core_metal_layers/) | metalLayers | [materialOfMetal](options/core_metal_layers/metal_layers/material_of_metal/) | Copper (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [core_vias](baselines/core_vias/) | coreVias | [numberOfThermalViasInXNVx](parameters/core_vias/core_vias/number_of_thermal_vias_in_xnvx/) | 5 count | 4, 6, 7 |
| [core_vias](baselines/core_vias/) | coreVias | [numberOfThermalViasInYNVy](parameters/core_vias/core_vias/number_of_thermal_vias_in_ynvy/) | 5 count | 4, 6, 7 |
| [core_vias](baselines/core_vias/) | coreVias | [platingThicknessTpl](parameters/core_vias/core_vias/plating_thickness_tpl/) | 0.025 mm | 0.0225, 0.02625, 0.0275 |
| [core_vias](baselines/core_vias/) | coreVias | [viaDiameterDv](parameters/core_vias/core_vias/via_diameter_dv/) | 0.2 mm | 0.18, 0.21, 0.22 |
| [core_vias](baselines/core_vias/) | coreVias | [viaPitchEv](parameters/core_vias/core_vias/via_pitch_ev/) | 0.8 mm | 0.72, 0.84, 0.88 |
| [core_vias](baselines/core_vias/) | modelingOptions | [modelCoreViasAs](options/core_vias/modeling_options/model_core_vias_as/) | discreteCuboids  | discreteCuboids, orthotropicCuboid |
| [default](baselines/default/) | die | [dieLengthLd](parameters/default/die/die_length_ld/) | 1.8 mm | 1.62, 1.89, 1.98 |
| [default](baselines/default/) | die | [dieThicknessTd](parameters/default/die/die_thickness_td/) | 0.61 mm | 0.549, 0.6405, 0.671 |
| [default](baselines/default/) | die | [dieWidthWd](parameters/default/die/die_width_wd/) | 1.8 mm | 1.62, 1.89, 1.98 |
| [default](baselines/default/) | die | [nonUniformDieHeat](options/default/die/non_uniform_die_heat/) | false  | false, true |
| [default](baselines/default/) | die | [packagePower](parameters/default/die/package_power/) | 0 W | 0.5, 1.0, 2.0 |
| [default](baselines/default/) | flipChipBumps | [bumpDiameterBC4](parameters/default/flip_chip_bumps/bump_diameter_bc4/) | 0.12 mm | 0.108, 0.126, 0.132 |
| [default](baselines/default/) | flipChipBumps | [bumpHeightTC4](parameters/default/flip_chip_bumps/bump_height_tc4/) | 0.1 mm | 0.09, 0.105, 0.11 |
| [default](baselines/default/) | flipChipBumps | [c4SolderMaterial](options/default/flip_chip_bumps/c4_solder_material/) | Solder (Pb90/Sn10)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | flipChipBumps | [totalNumberOfBumpsMNC4](parameters/default/flip_chip_bumps/total_number_of_bumps_mnc4/) | 49 count | 48, 50, 51 |
| [default](baselines/default/) | flipChipBumps | [underfill](options/default/flip_chip_bumps/underfill/) | true  | false, true |
| [default](baselines/default/) | flipChipBumps | [underfillMaterial](options/default/flip_chip_bumps/underfill_material/) | Flip-Chip Underfill (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | modelingOptions | [gridDensity](options/default/modeling_options/grid_density/) | fine  | coarse, fine, medium |
| [default](baselines/default/) | modelingOptions | [localizeGrid](options/default/modeling_options/localize_grid/) | true  | false, true |
| [default](baselines/default/) | modelingOptions | [modelFlipChipBumpsAs](options/default/modeling_options/model_flip_chip_bumps_as/) | isotropicCuboid  | collapsedCuboid, isotropicCuboid |
| [default](baselines/default/) | modelingOptions | [modelSolderBallArrayAs](options/default/modeling_options/model_solder_ball_array_as/) | orthotropicCuboid  | discreteCuboids, orthotropicCuboid |
| [default](baselines/default/) | new_package | [outlineType](options/default/creation/outline_type/) | standardOutline  | nonStandardOutline, standardOutline |
| [default](baselines/default/) | new_package | [topCover](options/default/creation/top_cover/) | bareDie  | bareDie, encapsulant, lid, plate |
| [default](baselines/default/) | packageSubstrate | [dielectricMaterial](options/default/package_substrate/dielectric_material/) | Substrate PBGAFC (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | packageSubstrate | [substrateLengthD](parameters/default/package_substrate/substrate_length_d/) | 6 mm | 5.4, 6.3, 6.6 |
| [default](baselines/default/) | packageSubstrate | [substrateThicknessA2](parameters/default/package_substrate/substrate_thickness_a2/) | 1.15 mm | 1.035, 1.2075, 1.265 |
| [default](baselines/default/) | packageSubstrate | [substrateWidthE](parameters/default/package_substrate/substrate_width_e/) | 6 mm | 5.4, 6.3, 6.6 |
| [default](baselines/default/) | solderBalls | [ballDiameterB](parameters/default/solder_balls/ball_diameter_b/) | 0.5 mm | 0.45, 0.525, 0.55 |
| [default](baselines/default/) | solderBalls | [ballPitchE](parameters/default/solder_balls/ball_pitch_e/) | 0.8 mm | 0.72, 0.84, 0.88 |
| [default](baselines/default/) | solderBalls | [numberOfSolderBallsInXMD](parameters/default/solder_balls/number_of_solder_balls_in_xmd/) | 7 count | 6, 8, 9 |
| [default](baselines/default/) | solderBalls | [numberOfSolderBallsInYME](parameters/default/solder_balls/number_of_solder_balls_in_yme/) | 7 count | 6, 8, 9 |
| [default](baselines/default/) | solderBalls | [solderBallMap](options/default/solder_balls/solder_ball_map/) | false  | false, true |
| [default](baselines/default/) | solderBalls | [solderMaterial](options/default/solder_balls/solder_material/) | Solder (Sn63/Pb37)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [default](baselines/default/) | solderBalls | [staggeredMatrix](options/default/solder_balls/staggered_matrix/) | false  | false, true |
| [default](baselines/default/) | solderBalls | [substrateStandoffA1](parameters/default/solder_balls/substrate_standoff_a1/) | 0.4 mm | 0.36, 0.42, 0.44 |
| [default](baselines/default/) | summary | [maxCaseTemperature](parameters/default/summary/max_case_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxOperatingJunctionTemperature](parameters/default/summary/max_operating_junction_temperature/) | None degC | 85, 100, 125 |
| [default](baselines/default/) | summary | [maxPower](parameters/default/summary/max_power/) | None W | 1, 2, 3 |
| [default](baselines/default/) | topCover | [topCover](options/default/top_cover/top_cover/) | bareDie  | bareDie, encapsulant, lid, plate |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [depopulatedCenter](options/depopulated_center/solder_ball_depopulation/depopulated_center/) | true  | false, true |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [numberFullyPopulatedRowsMDp](parameters/depopulated_center/solder_ball_depopulation/number_fully_populated_rows_mdp/) | 2 count | 1, 3, 4 |
| [depopulated_center](baselines/depopulated_center/) | solderBallDepopulation | [numberFullyPopulatedRowsMEp](parameters/depopulated_center/solder_ball_depopulation/number_fully_populated_rows_mep/) | 2 count | 1, 3, 4 |
| [encapsulant](baselines/encapsulant/) | topCover | [enableDieFlush](options/encapsulant/top_cover/enable_die_flush/) | false  | false, true |
| [encapsulant](baselines/encapsulant/) | topCover | [encapsulantMaterial](options/encapsulant/top_cover/encapsulant_material/) | Epoxy Overmold (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [encapsulant](baselines/encapsulant/) | topCover | [lengthLe](parameters/encapsulant/top_cover/length_le/) | 4 mm | 3.6, 4.2, 4.4 |
| [encapsulant](baselines/encapsulant/) | topCover | [thicknessTe](parameters/encapsulant/top_cover/thickness_te/) | 1.2 mm | 1.08, 1.26, 1.32 |
| [encapsulant](baselines/encapsulant/) | topCover | [widthWe](parameters/encapsulant/top_cover/width_we/) | 4 mm | 3.6, 4.2, 4.4 |
| [encapsulant_with_bonded_slug](baselines/encapsulant_with_bonded_slug/) | dropInSlug | [adhesivePresentUnderSlugFoot](options/encapsulant_with_bonded_slug/drop_in_slug/adhesive_present_under_slug_foot/) | true  | false, true |
| [encapsulant_with_bonded_slug](baselines/encapsulant_with_bonded_slug/) | dropInSlug | [slugAdhesiveMaterial](options/encapsulant_with_bonded_slug/drop_in_slug/slug_adhesive_material/) | QMI 595  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [includeSlug](options/encapsulant_with_slug/drop_in_slug/include_slug/) | true  | false, true |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugDiameterDs](parameters/encapsulant_with_slug/drop_in_slug/slug_diameter_ds/) | 2 mm | 1.8, 2.1, 2.2 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugFootClearanceGsf](parameters/encapsulant_with_slug/drop_in_slug/slug_foot_clearance_gsf/) | 0.1 mm | 0.09, 0.105, 0.11 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugFootExtendLengthLsf](parameters/encapsulant_with_slug/drop_in_slug/slug_foot_extend_length_lsf/) | 4.5 mm | 4.05, 4.725, 4.95 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugFootExtendWidthWsf](parameters/encapsulant_with_slug/drop_in_slug/slug_foot_extend_width_wsf/) | 4.5 mm | 4.05, 4.725, 4.95 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugLengthLsl](parameters/encapsulant_with_slug/drop_in_slug/slug_length_lsl/) | 4 mm | 3.6, 4.2, 4.4 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugMaterial](options/encapsulant_with_slug/drop_in_slug/slug_material/) | Copper (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugOffsetGs](parameters/encapsulant_with_slug/drop_in_slug/slug_offset_gs/) | 0.1 mm | 0.09, 0.105, 0.11 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugThicknessTsl](parameters/encapsulant_with_slug/drop_in_slug/slug_thickness_tsl/) | 0.4 mm | 0.36, 0.42, 0.44 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | dropInSlug | [slugWidthWsl](parameters/encapsulant_with_slug/drop_in_slug/slug_width_wsl/) | 4 mm | 3.6, 4.2, 4.4 |
| [encapsulant_with_slug](baselines/encapsulant_with_slug/) | new_package | [includeSlug](options/encapsulant_with_slug/creation/include_slug/) | true  | false, true |
| [lid](baselines/lid/) | topCover | [dieAttachMaterial](options/lid/top_cover/die_attach_material/) | Flip-Chip Cap Grease (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lid](baselines/lid/) | topCover | [dieAttachThicknessTda](parameters/lid/top_cover/die_attach_thickness_tda/) | 0.05 mm | 0.045, 0.0525, 0.055 |
| [lid](baselines/lid/) | topCover | [lidAdhesiveMaterial](options/lid/top_cover/lid_adhesive_material/) | Stiffener Adhesive (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lid](baselines/lid/) | topCover | [lidAdhesiveThickness](parameters/lid/top_cover/lid_adhesive_thickness/) | 0.2 mm | 0.18, 0.21, 0.22 |
| [lid](baselines/lid/) | topCover | [lidBaseThicknessTcb](parameters/lid/top_cover/lid_base_thickness_tcb/) | 2.5 mm | 2.25, 2.625, 2.75 |
| [lid](baselines/lid/) | topCover | [lidLengthLc](parameters/lid/top_cover/lid_length_lc/) | 6 mm | 5.4, 6.3, 6.6 |
| [lid](baselines/lid/) | topCover | [lidMaterial](options/lid/top_cover/lid_material/) | Aluminum (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lid](baselines/lid/) | topCover | [lidThicknessTc](parameters/lid/top_cover/lid_thickness_tc/) | 1 mm | 0.9, 1.05, 1.1 |
| [lid](baselines/lid/) | topCover | [lidWidthWc](parameters/lid/top_cover/lid_width_wc/) | 6 mm | 5.4, 6.3, 6.6 |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffener](options/lid_with_stiffener/top_cover/stiffener/) | yes  | no, yes |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerAdhesiveMaterial](options/lid_with_stiffener/top_cover/stiffener_adhesive_material/) | Stiffener Adhesive (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerAdhesiveThickness](parameters/lid_with_stiffener/top_cover/stiffener_adhesive_thickness/) | 0.1 mm | 0.09, 0.105, 0.11 |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerCavityLengthLsc](parameters/lid_with_stiffener/top_cover/stiffener_cavity_length_lsc/) | 3 mm | 2.7, 3.15, 3.3 |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerCavityWidthWsc](parameters/lid_with_stiffener/top_cover/stiffener_cavity_width_wsc/) | 3 mm | 2.7, 3.15, 3.3 |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerLengthLs](parameters/lid_with_stiffener/top_cover/stiffener_length_ls/) | 6 mm | 5.4, 6.3, 6.6 |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerMaterial](options/lid_with_stiffener/top_cover/stiffener_material/) | Steel Stainless-302 (Cr18/Ni8)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lid_with_stiffener](baselines/lid_with_stiffener/) | topCover | [stiffenerWidthWs](parameters/lid_with_stiffener/top_cover/stiffener_width_ws/) | 6 mm | 5.4, 6.3, 6.6 |
| [lower_built_up_vias](baselines/lower_built_up_vias/) | lowerBuiltUpRegion | [dielectricMaterial](options/lower_built_up_vias/lower_built_up_region/dielectric_material/) | BT  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [lower_built_up_vias](baselines/lower_built_up_vias/) | lowerBuiltUpRegion | [filledVias](options/lower_built_up_vias/lower_built_up_region/filled_vias/) | yes  | no, yes |
| [lower_built_up_vias](baselines/lower_built_up_vias/) | lowerBuiltUpRegion | [thicknessA2b2](parameters/lower_built_up_vias/lower_built_up_region/thickness_a2b2/) | 0.1 mm | 0.08, 0.09, 0.12 |
| [lower_built_up_vias](baselines/lower_built_up_vias/) | lowerBuiltUpRegion | [totalNumberOfMicroViasNb2](parameters/lower_built_up_vias/lower_built_up_region/total_number_of_micro_vias_nb2/) | 49 count | 40, 45, 55 |
| [lower_built_up_vias](baselines/lower_built_up_vias/) | lowerBuiltUpRegion | [viaDiameterDvb2](parameters/lower_built_up_vias/lower_built_up_region/via_diameter_dvb2/) | 0.1 mm | 0.08, 0.09, 0.12 |
| [lower_plated_vias](baselines/lower_plated_vias/) | lowerBuiltUpRegion | [platingThicknessTpl](parameters/lower_plated_vias/lower_built_up_region/plating_thickness_tpl/) | 0.015 mm | 0.01, 0.012, 0.02 |
| [plate](baselines/plate/) | topCover | [dieAttachMaterial](options/plate/top_cover/die_attach_material/) | Flip-Chip Cap Grease (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [plate](baselines/plate/) | topCover | [plateLengthLc](parameters/plate/top_cover/plate_length_lc/) | 6 mm | 5.4, 6.3, 6.6 |
| [plate](baselines/plate/) | topCover | [plateMaterial](options/plate/top_cover/plate_material/) | Aluminum (Pure)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [plate](baselines/plate/) | topCover | [plateThicknessTc](parameters/plate/top_cover/plate_thickness_tc/) | 1 mm | 0.9, 1.05, 1.1 |
| [plate](baselines/plate/) | topCover | [plateWidthWc](parameters/plate/top_cover/plate_width_wc/) | 6 mm | 5.4, 6.3, 6.6 |
| [plate_with_adhesive](baselines/plate_with_adhesive/) | topCover | [plateAdhesive](options/plate_with_adhesive/top_cover/plate_adhesive/) | true  | false, true |
| [plate_with_adhesive](baselines/plate_with_adhesive/) | topCover | [plateAdhesiveMaterial](options/plate_with_adhesive/top_cover/plate_adhesive_material/) | 空值  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [plate_with_mold](baselines/plate_with_mold/) | topCover | [moldMaterial](options/plate_with_mold/top_cover/mold_material/) | Epoxy Overmold (Typical)  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [plate_with_mold](baselines/plate_with_mold/) | topCover | [underfillMold](options/plate_with_mold/top_cover/underfill_mold/) | yes  | no, yes |
| [regular_bumps](baselines/regular_bumps/) | flipChipBumps | [arrayType](options/regular_bumps/flip_chip_bumps/array_type/) | regularArray  | nonRegularArray, regularArray |
| [regular_bumps](baselines/regular_bumps/) | flipChipBumps | [numberOfBumpsInXMDC4](parameters/regular_bumps/flip_chip_bumps/number_of_bumps_in_xmdc4/) | 6 count | 5, 7, 8 |
| [regular_bumps](baselines/regular_bumps/) | flipChipBumps | [numberOfBumpsInYMEC4](parameters/regular_bumps/flip_chip_bumps/number_of_bumps_in_ymec4/) | 6 count | 5, 7, 8 |
| [upper_built_up_vias](baselines/upper_built_up_vias/) | upperBuiltUpRegion | [dielectricMaterial](options/upper_built_up_vias/upper_built_up_region/dielectric_material/) | BT  | BT, Copper (Pure), Silicon (Pure), Substrate PBGAFC (Typical) |
| [upper_built_up_vias](baselines/upper_built_up_vias/) | upperBuiltUpRegion | [filledVias](options/upper_built_up_vias/upper_built_up_region/filled_vias/) | yes  | no, yes |
| [upper_built_up_vias](baselines/upper_built_up_vias/) | upperBuiltUpRegion | [thicknessA2b1](parameters/upper_built_up_vias/upper_built_up_region/thickness_a2b1/) | 0.1 mm | 0.08, 0.09, 0.12 |
| [upper_built_up_vias](baselines/upper_built_up_vias/) | upperBuiltUpRegion | [totalNumberOfMicroViasNb1](parameters/upper_built_up_vias/upper_built_up_region/total_number_of_micro_vias_nb1/) | 49 count | 40, 45, 55 |
| [upper_built_up_vias](baselines/upper_built_up_vias/) | upperBuiltUpRegion | [viaDiameterDvb1](parameters/upper_built_up_vias/upper_built_up_region/via_diameter_dvb1/) | 0.1 mm | 0.08, 0.09, 0.12 |
| [upper_plated_vias](baselines/upper_plated_vias/) | upperBuiltUpRegion | [platingThicknessTpl](parameters/upper_plated_vias/upper_built_up_region/plating_thickness_tpl/) | 0.015 mm | 0.01, 0.012, 0.02 |

## 专项案例

| 样本 | 研究目的 | 观察 |
| --- | --- | --- |
| [core_depop_discrete_false](cases/core_depop_discrete_false/case.json) | 核对芯层通孔名单在不同基材和建模模式下的导出。 | 仅生成一个离散通孔 core_vias_1_4。 |
| [core_depop_discrete_true](cases/core_depop_discrete_true/case.json) | 核对芯层通孔名单在不同基材和建模模式下的导出。 | 仅生成一个离散通孔 core_vias_1_4。 |
| [core_depop_equivalent_false](cases/core_depop_equivalent_false/case.json) | 核对芯层通孔名单在不同基材和建模模式下的导出。 | 生成一个覆盖阵列区域的等效块 core_vias。 |
| [core_depop_equivalent_true](cases/core_depop_equivalent_true/case.json) | 核对芯层通孔名单在不同基材和建模模式下的导出。 | 生成一个覆盖阵列区域的等效块 core_vias。 |
| [csv_0](cases/csv_0/case.json) | 核对自定义焊球表与规则阵列的优先关系。 | 未生成焊球块，未回退到规则阵列。 |
| [csv_3](cases/csv_3/case.json) | 核对重复坐标的焊球记录是否合并。 | A、B、C 各自生成焊球块，B 和 C 的位置重合。 |
| [even_staggered](cases/even_staggered/case.json) | 观察偶数行交错排列的焊球数量。 | 导出 10 个独立焊球块。 |
| [explicit_false](cases/explicit_false/case.json) | 核对显式矩阵与中心去球开关的联动。 | 导出 24 个焊球块，切换中心去球开关未改变数量。 |
| [explicit_true](cases/explicit_true/case.json) | 核对显式矩阵与中心去球开关的联动。 | 导出 24 个焊球块，切换中心去球开关未改变数量。 |
| [field_activation_default](cases/field_activation_default/case.json) | 确定未配置芯层通孔和增层时的结构。 | 未生成芯层通孔、上下增层和微孔块。 |
| [field_core_defined](cases/field_core_defined/case.json) | 核对芯层通孔计数对结构激活的影响。 | 生成 12 个独立芯层通孔块。 |
| [field_core_metal_baseline](cases/field_core_metal_baseline/case.json) | 核对芯层铜表首行的深度、厚度和覆盖率映射。 | DES 的 z1、tz1、coverage1 分别为 0.1、0.018、30，trace_0 的局部底面 Z 为 1.432 mm。 |
| [field_core_metal_coverage](cases/field_core_metal_coverage/case.json) | 核对芯层铜表首行的深度、厚度和覆盖率映射。 | DES 的 z1、tz1、coverage1 分别为 0.1、0.018、40，trace_0 的局部底面 Z 为 1.432 mm。 |
| [field_core_metal_depth](cases/field_core_metal_depth/case.json) | 核对芯层铜表首行的深度、厚度和覆盖率映射。 | DES 的 z1、tz1、coverage1 分别为 0.2、0.018、30，trace_0 的局部底面 Z 为 1.332 mm。 |
| [field_core_metal_thickness](cases/field_core_metal_thickness/case.json) | 核对芯层铜表首行的深度、厚度和覆盖率映射。 | DES 的 z1、tz1、coverage1 分别为 0.1、0.02、30，trace_0 的局部底面 Z 为 1.43 mm。 |
| [field_core_zero_count](cases/field_core_zero_count/case.json) | 核对芯层通孔计数对结构激活的影响。 | 未生成芯层通孔块。 |
| [field_lower_defined](cases/field_lower_defined/case.json) | 核对下增层与微孔的独立激活条件。 | 生成下增层块，同时生成 microvias2 等效块。 |
| [field_lower_region_only](cases/field_lower_region_only/case.json) | 核对下增层与微孔的独立激活条件。 | 生成下增层块，未生成微孔块。 |
| [field_lower_zero_count](cases/field_lower_zero_count/case.json) | 核对下增层与微孔的独立激活条件。 | 生成下增层块，同时生成 microvias2 等效块。 |
| [field_upper_defined](cases/field_upper_defined/case.json) | 核对上增层与微孔的独立激活条件。 | 生成上增层块，同时生成 microvias1 等效块。 |
| [field_upper_region_only](cases/field_upper_region_only/case.json) | 核对上增层与微孔的独立激活条件。 | 生成上增层块，未生成微孔块。 |
| [field_upper_zero_count](cases/field_upper_zero_count/case.json) | 核对上增层与微孔的独立激活条件。 | 生成上增层块，同时生成 microvias1 等效块。 |
| [slug_after_creation](cases/slug_after_creation/case.json) | 核对创建后在组件中启用散热块的默认选材。 | 生成散热块，k_sl 为空。创建窗口直接启用时，k_sl 为 Copper (Pure)。 |
| [slug_unassigned_adhesive](cases/slug_unassigned_adhesive/case.json) | 观察未指定粘接材料时的散热块支脚胶层。 | k_slad 为空，仍生成四个 slug_adh 支脚胶层块。 |
