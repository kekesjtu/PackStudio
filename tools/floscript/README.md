# 执行 PACK FloSCRIPT

本工具在 Windows 上启动独立的 PACK 进程，校验脚本并收集原生导出。脚本语法与参数取证见 [FloSCRIPT 协议](../../FLOSCRIPT.md)，批量重建参考库见 [PACK 扫参](../pack_sweep/README.md)。

## 环境

准备 uv、PowerShell 7 和可用的 FloTHERM PACK。以下命令在仓库根目录运行。

```powershell
uv sync --locked
uv run --locked python -m tools.floscript check
```

PACK 根目录按以下顺序确定。

1. 当前进程的 `PACK_NATIVE_INSTALLATION` 环境变量。目录下应有 `WinXP/bin/flopack.exe`。
2. Windows 中 Simcenter Flotherm 2504 的安装记录。
3. 系统 `ProgramFiles` 下的 `Siemens/SimcenterFlotherm/2504`。

PowerShell 优先使用 `PATH` 中的 `pwsh`，其次使用 `ProgramFiles` 下的 `PowerShell/7/pwsh.exe`。需要指定其他 PACK 安装时，可在当前 PowerShell 会话中设置路径。

```powershell
$env:PACK_NATIVE_INSTALLATION = Read-Host '请输入 PACK 安装根目录'
uv run --locked python -m tools.floscript check
```

`check` 列出程序、宿主、Schema 和运行目录的解析结果，只检查路径是否存在。许可证和实际导出能力需通过一次运行确认。示例与协议依据 PACK 2504，使用其他版本时先核对安装布局和 Schema。

## 重放一个样本

以下命令将脚本中的相对输出写入 `tmp/` 下的新目录，保留参考库原件。

```powershell
$sample = 'flotherm_pack_data/packages/bare_die/parameters/default/die/die_length_ld/4.41'
$scriptPath = Join-Path $sample 'script.xml'
$runDir = Join-Path 'tmp' ('floscript-' + [guid]::NewGuid().ToString('N'))

uv run --locked python -m tools.floscript run --script $scriptPath --output $runDir
if ($LASTEXITCODE -ne 0) { throw "请检查命令输出及 $runDir 中的日志" }

Get-Content -Raw (Join-Path $runDir 'run.json') | ConvertFrom-Json |
    Select-Object status, seconds, checks, exports
```

`run` 自动执行 XSD 校验。该样本应生成 `model.des` 和 `model.xml`，可按[示例中的字段和尺寸](../../FLOSCRIPT.md#从脚本到模型)核对。只检查 XML 结构时，下面两条命令直接读取已有文件，无需启动 PACK。

```powershell
uv run --locked python -m tools.floscript validate --script "$sample/script.xml"
uv run --locked python -m tools.floscript validate --script "$sample/model.xml" --floxml
```

## 运行约束

- `--output` 指向尚不存在的目录。每次运行使用新目录，失败后保留现场。
- `load_des` 的相对路径从原脚本目录解析。`save_des` 和 `export_floxml` 从运行目录解析。脚本内先保存再加载同一 DES 时，用运行产物的绝对路径加载。
- 三类文件命令均需指定 `filename`。输出必须在运行目录内，不能覆盖现有文件或占用运行器文件名。至少包含一次 `export_floxml`，多个导出文件的主名须互不相同。
- 工具将上述路径转为绝对路径并写入 `replay.xml`。缺少末尾的 `quit` 时自动补齐。`quit` 只能出现在末尾。嵌套的 `project_run_script` 需先展开，其他文件参数按原样传递。
- `--timeout` 指定 PACK 进程等待秒数，默认 60，范围 1 至 86400。超时后终止本次启动的进程树。
- 工具复制安装配置和 PACK 数据，在本次进程中设置独立的配置、材料库、用户目录和临时目录。默认复制用户材料库，`--empty-material-library` 只保留内置材料。加载引用自定义材料的设计前，确认材料和附件可用。

## 判断结果

| 情况 | 先查看什么 |
| --- | --- |
| 预检失败 | 命令行错误、输入路径及 XSD。此时可能没有 `run.json`。 |
| 启动或运行失败 | `run.json` 的 `errors`、`process.json`、`launcher-stderr.txt`、`stderr.txt` 及 `LogFiles/`。 |
| 导出内容不符合预期 | 对照 `replay.xml`、保存的 DES 和 FloXML 中的目标对象，检查字段单位、设置顺序及分支是否启用。 |

`run.json` 汇总输入输出、原生退出码、版本、耗时和检查结果。`run` 成功时退出码为 `0`，状态为 `success`。运行失败与超时都返回 `1`，分别对应 `failed` 与 `timed_out`。

成功要求 PACK 正常退出、原生日志可读且无 `ERROR` 消息、输出非空、脚本和 FloXML 通过对应 XSD。若保存 DES，还需能读取 ZIP 中唯一的 DES 参数成员。参数效果和模型物理含义由具体研究任务核对。

## 批次与维护

批量研究共用 [运行器](runner.py) 和 [PowerShell 启动器](run_pack.ps1)。对已由 Python 准备、尚未执行的批次，可使用 `uv run --locked python -m tools.floscript run --prepared <运行目录>`。准备和执行须使用同一 PACK 安装及启动器。此模式沿用准备阶段的目录和材料库设置。

定向回归使用 `uv run --locked pytest tests/research/test_floscript.py`。
