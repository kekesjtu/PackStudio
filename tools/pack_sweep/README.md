# PACK 原生扫参工具

在仓库根目录通过 uv 运行。安装定位与环境检查见 [FloSCRIPT 工具](../floscript/README.md#环境)。`rebuild` 和 `validate` 可用 `--installation` 指定 PACK 安装根目录。

数据结构、命名与采样规则见 [原生参考数据](../../flotherm_pack_data/README.md)。[覆盖摘要](../../flotherm_pack_data/coverage.md)按包型链接到原生字段、取值和专项案例。

## 归档、重放与发布

重扫或整理基线前，将完整参考库归档到本地 `tmp/` 任务目录。ZIP 包含原生输入输出、截图、索引和验证记录。以下命令用任务日期替换 `YYYY-MM-DD`。归档文件和已发布的任务目录不能重用。

```powershell
uv run --locked python -m tools.pack_sweep archive --archive tmp/YYYY-MM-DD-pack-resweep/before-resweep.zip
uv run --locked python -m tools.pack_sweep rebuild --work tmp/YYYY-MM-DD-pack-replay
uv run --locked python -m tools.pack_sweep validate
```

`rebuild` 读取源库索引、各点的 `case.json` 及需要的 `input.des`，调用 PACK 重新导出并校验。源库默认是 `flotherm_pack_data/`，也可用 `--source` 指定。重放范围由输入索引决定。调整基线时，应在独立源目录准备样本输入，按包型、入口、原生组件、属性、取值和单位核对覆盖，并保留专项案例和预设。

工具在任务目录中暂存导出、保留参考库说明与已索引截图，生成全库及包型索引、`coverage.md` 和验证报告。逐点报告和根汇总均取自带基线引用的整库验证。验证通过后发布，原输出目录保存在任务目录的 `previous-data/`。样本路径变化时同步维护引用该证据的文档。

中断后用相同命令和任务目录继续。失败批次记录位于任务目录。`--batch-size` 控制每次启动的样本数，`--timeout` 控制单次原生进程的超时秒数。

可用 `--package` 选择一个或多个包型并导出到独立目录。包型重放不包含独立的全量材料库。

```powershell
uv run --locked python -m tools.pack_sweep rebuild --package bare_die --package chip_array --output tmp/YYYY-MM-DD-selected-data --work tmp/YYYY-MM-DD-selected-run
```

## 验证与专项核对

```powershell
uv run --locked python -m tools.pack_sweep validate --point flotherm_pack_data/packages/bare_die/baselines/default
uv run --locked python -m tools.pack_reference.activation_audit --root flotherm_pack_data --work tmp/YYYY-MM-DD-activation-audit --output tmp/YYYY-MM-DD-activation-audit/report.json
```

`validate` 只读取已有证据。它核对 XSD、DES 回读、声明的差异与模型断言。整库验证还核对对照样本是否在索引中、单变量路径与对照上下文是否一致、数值采样数及布尔和枚举组的基线值与其他取值。它无法单凭现有样本推断未采集的字段或全部合法枚举。单个样本可用 [FloSCRIPT 工具](../floscript/README.md#重放一个样本)重放其 `script.xml`。核对参数效果见 [FloSCRIPT 协议](../../FLOSCRIPT.md#如何确认未知字段)。

FC PBGA 激活审计读取专项案例的原生 DES 和 FloXML，核对数据组状态与结构激活机制。
