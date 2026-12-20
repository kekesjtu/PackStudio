# PTA 接入 PackStudio

在 PTA 中点击「封装模板」启动 PackStudio。完成建模后，点击「传回 PTA」，由发起会话的 PTA 窗口接收一份完整的独立块工程。

**PTA 取得独立副本后立即确认接收，通信到此完成。** 工程加载、当前工程的保存确认和新工程的首次另存均由 PTA 独立处理。

## 1. 安装与定位

在安装 PTA 的 Windows x64 计算机上运行 `PackStudio-Setup-x64.exe`，安装 PackStudio Desktop 即可。命令行组件为可选项。两个应用须以同一 Windows 用户和相同的权限提升级别运行。

从 64 位注册表视图读取以下项的默认值，取得 `PackStudio.exe` 的绝对路径。

```text
HKLM\Software\Microsoft\Windows\CurrentVersion\App Paths\PackStudio.exe
```

安装目录可以自定义。若注册表项缺失或路径失效，允许手动选择并记住 `PackStudio.exe` 的位置。启动前检查文件名、绝对路径和文件是否存在。

## 2. 从 PTA 启动会话

1. 每次点击「封装模板」时，PTA 用 `Guid.NewGuid().ToString("N")` 生成非空会话 ID，共 32 个小写十六进制字符。
2. 发起窗口先创建本机命名管道服务端 `PackStudio.PTA.<id>`。使用 `PipeDirection.InOut`、`PipeTransmissionMode.Byte` 和 `PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly`。
3. 启动 PackStudio，工作目录设为可执行文件所在目录。通过 `ProcessStartInfo.ArgumentList` 依次传入 `--pta-session` 和会话 ID。

例如，PTA 创建管道 `PackStudio.PTA.6b1b2e2c80d746658f9179073a0ed9ea` 后，使用同一个 ID 启动 PackStudio。

```text
"C:\Program Files\PackStudio\PackStudio.exe" --pta-session 6b1b2e2c80d746658f9179073a0ed9ea
```

PackStudio 显示「传回 PTA」表示已进入会话模式。同一会话可以多次交接，每次建立新连接，始终由发起窗口接收。启动失败、发起窗口关闭或对应的 PackStudio 进程退出时，PTA 停止监听并释放管道。已接收的副本仍归 PTA 管理。

直接启动 PackStudio 时，按钮为「在 PTA 中打开」。该入口通过 `PTA.exe <工程路径>` 打开持久保存的工程文件，不使用会话管道。

## 3. 会话协议 v2

每个连接只传递一份工程。PackStudio 作为客户端发送一行请求，PTA 回复一行回执。双方使用 **UTF-8、无 BOM**，每条消息是单行 JSON，末尾写入换行符 `\n`（LF）。字段名区分大小写，同一对象内的字段名不能重复。

### 请求与回执

PackStudio 写完交接文件后，通过管道发送协议版本和文件路径。PTA 从本机读取 XML。

```json
{"version":2,"projectPath":"C:\\Users\\User\\AppData\\Local\\PackStudio\\PTA\\Transfers\\die.pta.xml"}
```

PTA 取得独立副本并交给发起窗口的待处理队列后，立即回复接收成功。

```json
{"version":2,"received":true}
```

请求校验、文件读取或入队失败时，PTA 回复拒收并说明原因。

```json
{"version":2,"received":false,"message":"无法读取交接文件。"}
```

| 消息 | 字段 | JSON 类型 | 约定 |
| --- | --- | --- | --- |
| 请求和回执 | `version` | 整数 | 必填，固定为 `2`，表示会话协议版本。 |
| 请求 | `projectPath` | 字符串 | 必填，指向已写完的本机 `.pta.xml` 文件的绝对路径。 |
| 回执 | `received` | 布尔值 | 必填，`true` 表示 PTA 已接管完整副本，`false` 表示拒收。 |
| 回执 | `message` | 字符串 | 拒收时提供可直接显示的原因，成功时可省略。 |

### 超时与文件保留

| 阶段 | PackStudio 等待上限 | 超时处理 |
| --- | --- | --- |
| 连接命名管道 | 5 秒 | 提示未连接到发起会话的 PTA，保留交接文件。 |
| 写入请求并读取回执 | 连接成功后共 30 秒 | 提示接收结果未确认，保留交接文件。 |

PTA 写完回执后刷新输出缓冲区，等 PackStudio 读完并关闭连接，再断开本次连接并继续监听。**只有收到有效的成功回执，PackStudio 才会清理本次已发送的交接文件。** 拒收、超时、断线或回执无效时，PackStudio 保留文件并提供路径。

若连接中断或回执丢失，PTA 继续处理已入队的副本。PackStudio 不自动重发，用户再次传回前应先检查 PTA 窗口，避免重复接收。

## 4. 接收、加载与首次保存

交接文件采用 PTA 3.1.0 和 3.2.1 的工程 XML 格式，包含独立块、材料和热源。每次传回都创建一份独立工程。边界条件、网格和求解设置由 PTA 管理。

1. PTA 校验版本和文件路径，**完整读取文件并关闭句柄**，将副本交给发起窗口。仅保存路径或打开文件句柄时不能确认接收。发出成功回执后，PTA 必须能脱离交接文件继续加载和保存。
2. 发起窗口按序解析和校验副本，沿用当前工程的未保存修改确认。用户取消、当前工程保存失败或新工程加载失败时保留原工程，由 PTA 提示用户。后续操作不再回传结果。
3. 将副本作为**未命名、已修改的新工程**加载，当前文件路径为空，交接路径不进入最近文件列表。
4. **首次保存时弹出「另存为」**，由用户选择正式位置。保存成功后才绑定路径并清除修改标记。取消另存或写入失败时保持未保存状态，关闭或切换工程时再次提示保存。

## 5. 接收端简例

以下 C# 伪代码省略管道读写和异常处理。`inbox` 属于发起窗口，队列满时拒收，保留已入队的工程。

```csharp
// 后台处理通过校验的请求。
async Task ReceiveAsync(string projectPath, CancellationToken token)
{
    byte[] xml = await File.ReadAllBytesAsync(projectPath, token);
    if (xml.Length > 0 && inbox.Writer.TryWrite(xml))
        await ReplyAsync(new { version = 2, received = true });
    else
        await ReplyAsync(new { version = 2, received = false, message = "PTA 无法接收工程。" });
}

// 发起窗口从队列取出副本后，在 UI 线程独立处理。
void ImportReceivedProject(byte[] copy)
{
    var project = ReadAndValidateProject(copy);
    if (ConfirmSaveCurrentProject())
        SetCurrentProject(project, filePath: null, isModified: true);
}
```

## 6. 联调重点

- 保持 PTA 的保存确认窗口不操作，PackStudio 仍能收到回执并清理交接文件。随后 PTA 能从副本加载，首次保存弹出另存对话框。
- 两个窗口分别发起、同一会话连续传回时，工程送达各自发起窗口。关闭 PackStudio 后，已接收的工程仍可保存。
- 拒收、回执丢失和加载失败分别验证。前两种情况保留交接文件，后一种由 PTA 保留当前工程并报告原因。
