# Flotherm PACK 原生参考数据

本目录保存可复现的 Flotherm PACK 原生样本，用于核对封装参数、选项行为和模型输出。[按包型浏览覆盖摘要](coverage.md)，每个包型可继续按组件、原生字段与取值定位样本。执行命令和发布流程见 [PACK 原生扫参工具](../tools/pack_sweep/README.md)。

## 目录结构

```text
flotherm_pack_data/
  README.md
  coverage.md
  index.json
  verification.json
  screenshots.json
  materials/
    index.json
    <material>/
  packages/<package>/
    coverage.md
    index.json
    baselines/<context>/
    parameters/<context>/<component>/<property>/<value>/
    options/<context>/<component>/<property>/<value>/
    presets/<preset>/
    cases/<case>/
    screenshots/<view>.png
```

| 目录 | 收录内容 |
| --- | --- |
| `materials` | 内置材料库全量 131 种材料的原生导出对照，挂载在 `cbga_fc` 默认基线的 `packageSubstrate/dielectricMaterial` 直赋槽位下。 |
| `baselines` | 每个包型一个 `default` 基线，记录确定的原生创建选项。条件字段共用能激活它们的分支基线，例如 `encapsulant_with_slug`。 |
| `parameters` | 连续数值及计数参数的单变量变化。 |
| `options` | 布尔、枚举或代表性材料选项的变化。创建窗口里的单个独立选项也归入此类。 |
| `presets` | 选择原生预设后导出的整套样本，例如 JEDEC 外形预设。每个预设一个目录。 |
| `cases` | 用单变量路径难以表达的补充样本，例如需要加载自定义去球矩阵的 DES。每个案例直接使用一个简短的语义目录名，例如 `cases/custom_ball_map/`。 |
| `screenshots` | 可选的原生界面证据。采集时直接将原生界面截图保存为 PNG，按页面或选项状态命名，例如 `die.png`、`bumped_die_enabled.png`。 |

## 命名与定位

- 包型目录沿用项目 ID，包括 `bare_die`、`cbga_fc`、`chip_array`、`pbga_fc`、`pbga_wb`、`pqfp`、`qfn`、`sop`。
- 上下文、组件、字段、枚举值、预设和案例名统一用小写英文字母、数字和下划线。组件和字段从 PACK 原生标识转换，例如 `dropInSlug/adhesivePresentUnderSlugFoot` 对应 `drop_in_slug/adhesive_present_under_slug_foot`。创建窗口的字段使用 `creation` 作为组件目录。命名转换发生冲突时，用稳定的语义名称区分，并在 `case.json` 中记录准确的原生标识。
- 布尔值使用 `true`、`false`。数值使用十进制，保留负号与小数点，省去多余的尾零，例如 `0.05`、`-0.1`、`12`。数值单位写在 `case.json` 中，路径使用该单位下的值。
- 样本以完整的库内相对路径标识。索引和对照引用使用以本目录为起点的相对路径，分隔符为 `/`。版本和运行顺序记录在元数据中。

| 样本 | 相对路径 |
| --- | --- |
| Bare Die 默认基线 | `packages/bare_die/baselines/default/` |
| 内置材料库全量样本（铜） | `materials/copper_pure/` |
| 芯片长度取 4.41 mm | `packages/bare_die/parameters/default/die/die_length_ld/4.41/` |
| 网格密度选 Coarse | `packages/bare_die/options/default/modeling_options/grid_density/coarse/` |
| FC PBGA 包封层带散热块的分支基线 | `packages/pbga_fc/baselines/encapsulant_with_slug/` |
| 在带胶层的散热块分支关闭支脚胶层 | `packages/pbga_fc/options/encapsulant_with_bonded_slug/drop_in_slug/adhesive_present_under_slug_foot/false/` |
| SOP 的 JEDEC 预设 | `packages/sop/presets/sop_28_7_6x17_9/` |

## 样本内容

每个基线、扫参点、选项点、预设和专项案例使用相同的文件名。

| 文件 | 内容 |
| --- | --- |
| `case.json` | 采集意图与输入。单变量点记录原生组件和字段标识、比较基线路径、基线值、目标值及适用单位。预设记录原生预设标识。专项案例的 `metadata` 中，`purpose` 说明研究目的，`key_inputs` 列出关键输入与附件，`observation` 记录可从原生证据核对的结果。 |
| `script.xml` | 可重放的 FloSCRIPT。脚本引用样本目录内的相对路径。 |
| `input.des` | 脚本加载的 DES 输入，仅依赖 DES 的案例提供。 |
| `model.des`、`model.xml` | PACK 导出的设计文件与 FloXML 模型，保留原生内容。 |
| `native_run.json` | PACK 版本与原生执行状态。 |
| `verification.json` | PACK 原生执行状态核对、脚本和 FloXML 的 XSD 校验、DES 回读及案例声明的字段、基线差异或模型断言结果。 |

根索引列出全部包型和样本路径（含 `materials/` 与 `packages/`），`materials/index.json` 列出全量材料载体与样本，包型索引列出所属基线与样本。`verification.json` 汇总验证结果与覆盖缺口，`screenshots.json` 记录截图路径及其所示的页面或状态。无截图时保存空数组。

## 基线与采样规则

每个包型保留一个 `default`，记录原生创建选项。用最小的启用分支承载依赖该结构的扫参，按结构或工作状态命名，如 `regular_bumps`、`thermal_land`、`discrete_vias`。同一分支的开关、尺寸、计数及选材共用基线。关闭、忽略或自动模式各作为单变量选项点。嵌套结构在字段生效所需的层级取样，例如散热块主体和支脚胶层分别使用 `encapsulant_with_slug` 和 `encapsulant_with_bonded_slug`。

`comparison_baseline` 指向同包型的对照样本，末段与取值路径中的上下文一致。新建窗口和组件编辑分别保留原生操作入口。除目标输入外保持其余设置不变，原生程序自动引起的联动一并记录。例如在创建窗口关闭散热块时，PACK 也会清空其选材。

| 类别 | 收录标准 |
| --- | --- |
| 数值与计数 | 每个适用上下文至少三个不同的有效非基线值，可行时覆盖基线两侧。受原生约束限制时收录全部有效值并说明缺口。 |
| 布尔与枚举 | 每个适用上下文遍历合法取值，包括基线值。 |
| 组件材料 | 分别以 `BT`、`Copper (Pure)`、`Silicon (Pure)` 和 `Substrate PBGAFC (Typical)` 覆盖低导热、高导热、温度相关与各向异性材料。全量材料单独收录在 `materials/`。 |
| 预设与专项 | 保留完整预设。需要附件、联动输入、空选材或独立解释的原生行为归入 `cases/`。 |

对照样本的取舍同时考虑创建入口、DES 状态和模型结果。具有独立研究价值的专项案例可以直接作为同名上下文的对照。例如 [FC CBGA 均热板模塑料](packages/cbga_fc/cases/plate_with_mold/case.json)记录启用状态和材料，FloXML 中没有 `mold` 块。该案例供对应开关和材料选项共用。

`target_readback` 记录从 DES 读取的目标字段，`des_changes` 记录声明了差分断言的样本相对基线的实际变化。XSD 校验、字段回读与模型效果的区别见 [FloSCRIPT 协议](../FLOSCRIPT.md#如何确认未知字段)。
