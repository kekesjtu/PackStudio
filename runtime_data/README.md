# 运行数据、预设与材料库

生产应用从本目录读取版本化 JSON，运行库随应用分发。运行时不需要 PACK 安装、Python 或 docs/。

## 数据组织

| 路径 | 内容 |
| --- | --- |
| `families.json` | 家族显示名、分组、描述、默认选择、图标与示意图样式 |
| `definitions/<family>.json` | `keys` 定义参数、选项、字段约束与展示信息；`materials` 定义材料槽位；`steps` 定义向导栏目和示意图 |
| `model_groups.json` | 领域模型、模型树与导出共用的分组显示名称及父子关系 |
| `presets/<来源目录>/<预设名>.json` | 343 个可直接导入的完整方案预设 |
| `presets/<family>/four_layer.json` | Chip Array、Wirebond PBGA 的四层初始化小契约 |
| `presets/tsop_conv/exposed_pad.json`、`presets/pqfp/exposed_pad.json` | SOP、PQFP 的露出焊盘初始化小契约 |
| `presets/index.json` | 内部家族 ID、完整方案预设文件路径 |
| `materials/<分类>/<文件>.json` | PACK 内置材料记录 |
| `materials/index.json` | 材料名称、分类、路径 |
| `materials/runtime.json` | 内部材料 ID、别名、颜色与项目补充材料 |

八类模板为 `bare_die`、`cbga_fc`、`pbga_fc`、`pbga_wb`、`chip_array`、`qfn`、`pqfp`、`sop`。
QFN、tsop_conv 等来源目录名用于追溯；预设正文的 TemplateId 及索引中的 family 使用内部 ID。
Bare Die 使用项目内置的单一预设 [Bare Die](presets/bare_die/Bare_Die.json)。

参数定义声明材料槽位和候选。初始选材来自预设，固定物性来自 `materials/`，等效物性由生成器按当前参数计算，自定义材料保存在当前方案的 `CustomMaterials`。

封装定义采用 `packstudio.definition/v3`，文件头的 `schema_version`、`template_id` 标识版本和家族，正文为 `keys`、`materials` 与 `steps`：

- `keys` 中每个条目以 `key` 标识参数；`type` 同时用于数据解析、校验和控件选择。包含 `step` 的参数进入对应向导栏目；内部参数只保存必要定义，不声明栏目，不设置隐藏控件。
- 整数类型统一为 `integer`；`unit` 仅用于 `number`，表格中的数值列按各列类型声明单位。
- `options` 为包含 `value` 和可选 `label` 的选项记录。方案保存和校验使用 `value`，下拉框显示 `label`，省略名称时直接显示值。`options_source: "presets"` 按预设生成同样结构的候选。
- `footprint.size` 的 `default` 指定创建时初选的预设名称。无 Footprint 的家族自动使用唯一预设。
- `materials` 的条目定义材料槽位，`key` 即组件材料组 ID，默认采用下拉框，无需声明 `type`。选项中的 `value` 是材料 ID，`*` 表示全部材料，空字符串选项允许 No Attachment。省略 `options` 时提供全部可用材料。方案通过独立的 `MaterialAssignments` 保存选择。
- 表格列放在 `columns` 中。矩阵字段的 `enabled_key` 引用独立的布尔业务参数，勾选状态与名单分别保存；名单的 `active_when` 声明相同的启用条件。`schematic: true` 标记影响示意图结构的参数，用于场景更新。
- `steps` 保存栏目顺序、名称及示意图类型。参数标签、单位、符号和显隐条件均随对应 `key` 存放。

字段约束直接随 definition 的参数键声明：`required` 控制必填，`minimum`、`maximum` 为闭区间上下限，`exclusive_minimum` 为严格下限，`min_rows`、`max_rows` 为表格行数限制。`active_when`、`inactive_when`、`requires_numeric`、`requires_positive` 表达业务生效条件，与 UI 显隐条件分别维护。跨字段关系、家族与组件规则、模型有效性和诊断由 C# 定义；输入检查按家族组合共用组件检查，生成后检查模型，严重度与消息不由运行数据配置。计算前提失败由生成器携带问题编号和消息返回。

字段的 `des_symbol` 是 DES 键字符串、包含 `selector` 与 `cases` 的选择映射，或无直接符号时的 null。
它负责界面符号显示，不承担原生属性寻址或数据转换。没有 DES 键的内部字段仍保留完整定义。

`creation_option` 声明创建窗口展示的选项；`creation_only` 声明仅参与创建初始化的输入，不作为保存方案生成时的有效输入。创建后的金属厚度以层表为准。`options_source: "presets"` 从预设目录查询候选，不改写参数定义中的 options。创建时保留用户输入，生成前统一执行业务校验。

## 完整方案与四层配置

预设与用户保存的方案统一使用 `packstudio.project/v4`，通过相同入口导入；索引版本为 `packstudio.preset-index/v4`。预设 Name 与索引键相同。完整方案包含：

- `SchemaVersion`、`TemplateId`、`Name`：契约版本、家族与方案名称。
- `Values`：以内部字段名为键的方案参数。焊球及阵列配置使用 `bga.*`，显式去球开关为 `bga.explicit_removal_enabled`；PBGA 通孔去除由 `vias.removal_enabled` 控制，启用后应用 `vias.omitted_cells`，空名单表示完整阵列，去孔或通孔关闭时名单保留但不参与生成与校验。QFN 不提供去孔参数。显式去球关闭时保留名单但不应用名单。
- `MaterialAssignments`：每个组件材料组到材料 ID 的完整选择，缺少材料组会报错。
- `CustomMaterials`：当前方案的自定义材料数组。每个材料使用唯一的 `custom-` 前缀 ID，组件按 ID 引用。内置材料和等效材料不能被覆盖。

正文不保存 PresetId、footprint.size、预设分支或原生来源字段。材料库记录仍通过材料 ID 引用。

四层初始化独立使用 `packstudio.four-layer/v1`：`schema_version`、`family` 标识契约，`values` 保存共用设置，`preset_values` 以预设 Name 为键保存散热片尺寸差异。它不是完整方案，不进入普通预设索引。完成创建时，根据最终四层选择按需读取。

SOP、PQFP 的露出焊盘初始化使用 `packstudio.exposed-pad/v1`：`schema_version`、`family` 标识契约，`values` 保存 `thermal_land.enabled` 与 `thermal_land.thickness`，`flag_downset_source` 指定 `flag.downset` 的来源参数键 `leads.height`。SOP 文件位于其预设来源目录 `tsop_conv/`，PQFP 位于 `pqfp/`。仅在完成创建且最终选择 `package.exposed_pad = true` 时读取；初始化按引用复制下沉量，再应用用户提交的覆盖值。小契约不进入普通预设索引，不作为完整方案导入，导入与生成方案时不读取或重新应用。

值以已核实的原生向导初始化及计算结果为依据。单位、枚举、原生开关状态、材料 ID、派生层深度与保留球位补集在提取阶段处理。
预设不包含原生 DLL 类型、属性路径、序列化字符串或完整 DES 源文本。
原生组件及 FloSCRIPT 属性的人工核对入口为 [字段对照表](../docs/DES字段与内部参数对应表.md)及其 [JSON](../docs/DES字段与内部参数对应表.json)。

创建时复制预设的完整参数与材料选择，用户输入具有优先级。
Chip Array 与 Wirebond PBGA 的四层配置应用共用设置和具体封装差异；显式覆盖值最后合成，包括 null、0、false 与恰好等于默认值的输入。导入和生成保存方案不触发四层读取或初始化回填。
基板层栈初始化不改变 `bga.*` 布局配置。生成时直接使用方案 MaterialAssignments，不叠加预设材料；等效材料由建模核心重新计算。

未指定和没有数值的不适用项保存 null，界面显示空白；原生保留的数值不因分支禁用而清空。
null、0、false 与缺少字段不互相替代。启用结构缺少必需参数时提示填写。
选材空字符串表示 No Attachment；材料库分类、`*` 选项及缺省材料见 [材料决策](../docs/decisions/materials/材料组与默认材料.md)。

金属层使用真实 JSON 数组，行包含 `depth`、`thickness`、`coverage`、`disconnect`，单位分别为 mm、mm、%、布尔值。
depth 从全基板顶面计量，空槽省略。预设、方案保存、表格编辑和生成器统一使用数组。
方案与生成请求中的未知顶层字段会返回错误。功率通过 `Values["die.power"]` 或请求的 `overrides["die.power"]` 设置。
完成创建时由 Core 根据厚度参数计算层栈，不因输入不合理阻断创建；无法参与运算的派生值留空。显式提供的层表具有优先级。保存方案的层表按输入参与生成。

## 材料契约

内置材料索引使用 `packstudio.material-index/v1`，别名及补充材料使用 `packstudio.runtime-materials/v1`。原始材料库保留来源的全部字段，包括温度系数、参考温度和非生效方向值。读取时核对材料名称、分类和标识。内置材料只读。

方案的自定义材料包含 `Id`、`Name`、`ConductType`、`Conductivity`、`Density`、`SpecificHeat` 和展示信息。自定义分类为 `Custom Materials`。导热率单位为 W/(m·K)，密度为 kg/m³，比热为 J/(kg·K)。三项均要求有限且非负。

| 显式类型 | 来源材料的生效字段 | 方案与计算 |
| --- | --- | --- |
| 0 常数各向同性 | `conductivity_w_m_k` | 读取 `Conductivity.X`，三向使用同一常数 |
| 1 温度相关各向同性 | `conductivity_w_m_k` | 保留类型标识，按 `Conductivity.X` 的参考值作为常数 |
| 2 正交各向异性 | `kx_w_m_k`、`ky_w_m_k`、`kz_w_m_k` | 分别读取 `Conductivity.X/Y/Z`，即使相等也保留三向类型 |

温度系数和参考温度不进入编辑、校验、建模或导出。组件候选仅来自内置和当前方案自定义材料，受槽位的 `options` 约束。计算产生的等效材料只在模型及输出中存在。权限见[材料组与默认材料](../docs/decisions/materials/材料组与默认材料.md)。

Bumps 使用有厚度的各向同性等效算法，见 [BGA 与 Bumps](../docs/decisions/modeling/BGA与Bumps建模表达.md)。

## 验证与研究

```powershell
dotnet run --project tests/PackStudio.Tests -c Release -- .
dotnet run --project tests/PackStudio.Desktop.Tests -c Release
uv run --locked pytest tests/research
```

核心回归包含 catalog、parameters、layout、materials、projects、generation 和 export 等分组，覆盖模型生成、材料与功率、分支/空值、阵列布局和方案读写。参考数据与文档不作为内容快照或指纹校验对象。
原生扫参和导出位于 `flotherm_pack_data/packages/`，截图为可选证据，入口见 [原生参考库](../tools/pack_sweep/README.md)。
原生研究快照使用独立的 `packstudio.native-preset/v1`，提取必须显式指定运行库外的输出目录。
完整研究记录不是正式运行预设；正式数据的编译、迁移与核对使用任务专属临时目录，不作为产品运行依赖。
本机原生集成检查由 `PACK_NATIVE_INSTALLATION` 指定经过审核的安装，未指定时跳过。
