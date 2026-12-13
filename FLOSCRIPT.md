# FloTHERM PACK 的 FloSCRIPT 协议

FloSCRIPT 用 XML 依次记录对 PACK 设计的操作。研究一个字段时，需要同时读懂三份证据。

| 文件 | 能回答的问题 | 关键内容 |
| --- | --- | --- |
| FloSCRIPT | 要求 PACK 做什么 | 创建或加载设计、设置属性、保存与导出 |
| DES | PACK 保存了什么 | 设计参数、选项状态及可能的附件 |
| FloXML | PACK 实际生成了什么 | 几何、材料、热源、网格约束与监视点等 |

下文以 PACK 2504 的 Schema 和原生样本为依据。执行脚本见 [FloSCRIPT 工具](tools/floscript/README.md)，批量采集见 [PACK 扫参](tools/pack_sweep/README.md)。

## 从脚本到模型

[Bare Die 样本](flotherm_pack_data/packages/bare_die/parameters/default/die/die_length_ld/4.41/)将芯片长度从 [基线](flotherm_pack_data/packages/bare_die/baselines/default/)的 4.9 mm 改为 4.41 mm。

```xml
<?xml version="1.0" encoding="utf-8"?>
<flopack_xml_log_file version="1.0">
    <new_package package_type="Die">
        <new_value property_name="designName" new_value="Die" />
    </new_package>
    <modify_component name="die" property_name="dieLengthLd" new_value="4.41" />
    <save_des filename="model.des" />
    <export_floxml filename="model.xml" />
    <quit />
</flopack_xml_log_file>
```

1. [脚本](flotherm_pack_data/packages/bare_die/parameters/default/die/die_length_ld/4.41/script.xml)用 `package_type="Die"` 选择包型，用 `name="die"` 指定组件，再写入属性 `dieLengthLd`。
2. [保存的 DES](flotherm_pack_data/packages/bare_die/parameters/default/die/die_length_ld/4.41/model.des) 中，参数成员记录 `Ld|4.41`。这里的 DES 键、组件属性名与界面标签分别命名。
3. 在 [FloXML](flotherm_pack_data/packages/bare_die/parameters/default/die/die_length_ld/4.41/model.xml) 的 `geometry` 下找到名称为 `die` 的 `cuboid`。其 `size/x` 约为 `0.00441` m，与输入的 4.41 mm 一致。热源也有尺寸，核对时先定位对象再读取数值。

## 命令与标识符

PACK 脚本使用根元素 `flopack_xml_log_file`。按文档顺序执行命令，创建参数、加载的设计和此前的修改共同决定当前状态。先确定结构与分支，再设置依赖它们的属性。保存和导出各自记录命令执行时的状态。

| 操作 | XML 写法与含义 |
| --- | --- |
| 新建设计 | `new_package` 的 `package_type` 选择包型。子元素 `new_value` 用 `property_name` 和 `new_value` 指定创建选项。 |
| 加载设计 | `load_des` 的 `filename` 指向 DES。需要外部材料或附件时保留相应依赖。 |
| 修改组件 | `modify_component` 的 `name`、`property_name`、`new_value` 分别指定组件、属性和值。 |
| 修改表格 | `modify_component_table_row` 还需指定整数 `row` 和 `column`。行列含义以具体表格为准。 |
| 编辑材料库 | `create_material` 指定 `group_name`。`modify_material` 用 `material_name` 子元素指明材料，并在命令上指定属性和值。为组件选材时修改相应组件属性。 |
| 保存与导出 | `save_des` 保存设计，`export_floxml` 导出模型。批处理时分别指定 `filename`。 |
| 退出 | `quit` 结束 PACK 会话。 |

### 包型名称

`package_type` 取值由 `FlopackCommands.xsd` 的 `packageType` 枚举限定，大小写须与 Schema 一致。

| 项目包型 | PACK 取值 | 项目包型 | PACK 取值 |
| --- | --- | --- | --- |
| `bare_die` | `Die` | `chip_array` | `chip_array` |
| `cbga_fc` | `cbga_fc` | `pbga_fc` | `pbga_fc` |
| `pbga_wb` | `pbga_wb` | `pqfp` | `pqfp` |
| `qfn` | `QFN` | `sop` | `tsop_conv` |

### 属性值与表格

许多属性和值在 XSD 中只声明为字符串。沿用录制脚本中的大小写、枚举拼写和单位。开关可能使用 `true/false`、`yes/no` 或专用枚举，DES 还可能保存为 `CHECKED/UNCHECKED` 或数字编码。动态生成脚本时用 XML 库转义属性值。

例如 [Wirebond PBGA 两层基板](flotherm_pack_data/packages/pbga_wb/cases/unequal_2_layer/script.xml) 用同一列设置上下铜厚，行号分别为 `0` 和 `5`。

```xml
<modify_component_table_row name="metalLayers" property_name="metalLayersTable"
                            row="0" column="1" new_value="0.01" />
<modify_component_table_row name="metalLayers" property_name="metalLayersTable"
                            row="5" column="1" new_value="0.04" />
```

## 如何确认未知字段

1. **查结构。** 从安装包的 `FlopackFloSCRIPTSchema.xsd` 查允许的命令，再查其引用的 `FlopackCommands.xsd` 和 `CommonCommands.xsd`。脚本和导出模型使用各自的 XSD。
2. **录制最小操作。** 在 PACK 中建立能激活目标字段的设计，记录必要的创建选项。一次只改一个值，区分创建窗口的 `new_value` 与创建后的 `modify_component`。
3. **核对保存状态。** 对照基线和变体的 DES 参数，记录目标键、单位、编码及联动变化。PACK 保存的 ZIP 型 DES 中，按每行第一个 `|` 分隔键和值，另查矩阵等附件。字段命名可查 [DES 字段与内部参数对应表](docs/DES字段与内部参数对应表.md)。
4. **核对物理结果。** 在同一分支下检查目标块的位置、尺寸、材料引用及其实际物性，或核对热源功率。组件可能参与等效材料计算，原始材料名未必出现在块上。

**区分预填、启用与导出。** 例如 [PQFP 热焊盘关闭](flotherm_pack_data/packages/pqfp/options/thermal_land/thermal_land_and_solder/include_thermal_land_and_solder/false/)与[开启](flotherm_pack_data/packages/pqfp/options/thermal_land/thermal_land_and_solder/include_thermal_land_and_solder/true/)都预填了 `landThickness=0.05`。关闭时 DES 仍保留 `ts`。判断焊盘是否参与建模，还要看 `landsolder` 和导出的几何。两个基线的 FloXML 相同，仍可能保存了不同的分支参数。
