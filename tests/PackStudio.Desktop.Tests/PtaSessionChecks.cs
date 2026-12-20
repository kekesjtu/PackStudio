using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class PtaSessionChecks
{
    public static async Task Run(MainWindow standalone)
    {
        if (standalone.FindName("PtaButton") is not Fluent.Button { Header: "在\u00A0PTA\u00A0中打开" })
            throw new Exception("standalone mode must offer to open the project in PTA");

        Guid sessionId = Guid.NewGuid();
        using var server = new NamedPipeServerStream($"PackStudio.PTA.{sessionId:N}", PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var window = new MainWindow(sessionId) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Loaded += (_, _) => loaded.TrySetResult();
        var exports = new List<string>();
        var workspace = (Workspace)window.DataContext;
        window.Show();
        try
        {
            await loaded.Task.WaitAsync(timeout.Token);
            while (workspace.IsBusy)
                await Task.Delay(20, timeout.Token);
            workspace.Select("bare_die");
            workspace.Rename("方案 A");
            if (window.FindName("PtaButton") is not Fluent.Button { Header: "传回\u00A0PTA", IsEnabled: true } button
                || !ReferenceEquals(button.Command, window.SendToPtaCommand))
                throw new Exception("session mode must bind the return action to the ribbon button");

            const string received = """{"version":2,"received":true}""";
            var (send, path) = await StartTransferAsync();
            byte[] copy = await File.ReadAllBytesAsync(path, timeout.Token);
            await FinishTransferAsync(send, received);
            if (File.Exists(path) || !workspace.Status.Contains("PTA 已接收") || !workspace.Status.Contains("另存")
                || workspace.Status.Contains("打开") || XDocument.Load(new MemoryStream(copy)).Root?.Name.LocalName != "Structure")
                throw new Exception("receipt must release the transfer file before PTA opens or saves its own copy");
            Console.WriteLine("PASS PTA receipt, independent copy and transfer file cleanup");

            (send, path) = await StartTransferAsync();
            workspace.Select("bare_die");
            workspace.Rename("方案 B");
            string status = workspace.Status;
            await FinishTransferAsync(send, """{"version":2,"received":false,"message":"接收队列已满"}""");
            CheckNotice(path, status, "方案 A", "接收队列已满");

            (send, path) = await StartTransferAsync();
            workspace.Rename("方案 C");
            status = workspace.Status;
            await FinishTransferAsync(send, received);
            if (workspace.Status != status || File.Exists(path))
                throw new Exception("late receipt must release the file without changing the edited project");

            foreach (string? reply in new[] { """{"version":2}""", """{"version":99,"received":true}""", null })
            {
                (send, path) = await StartTransferAsync();
                string originalName = workspace.DesignName;
                workspace.Rename(originalName + " 修改");
                status = workspace.Status;
                await FinishTransferAsync(send, reply);
                CheckNotice(path, status, originalName, "无法确认 PTA 是否已接收");
            }
            Console.WriteLine("PASS PTA rejection, invalid or lost receipt, file retention and project isolation");
        }
        finally
        {
            window.Close();
            foreach (string path in exports) File.Delete(path);
        }

        async Task<(Task Transfer, string Path)> StartTransferAsync()
        {
            var transfer = window.SendToPtaCommand.ExecuteAsync(null);
            var connection = server.WaitForConnectionAsync(timeout.Token);
            if (await Task.WhenAny(connection, transfer) == transfer)
                throw new Exception("return ended before connecting to PTA: " + workspace.Status);
            await connection;
            using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
            string request = await reader.ReadLineAsync(timeout.Token) ?? throw new Exception("missing transfer request");
            using var json = JsonDocument.Parse(request);
            string? path = json.RootElement.GetProperty("projectPath").GetString();
            if (path == null || !Path.IsPathFullyQualified(path) || !path.EndsWith(".pta.xml") || !File.Exists(path)
                || Directory.GetParent(path)?.Name != "Transfers" || exports.Contains(path))
                throw new Exception("PTA must receive the absolute path of the completed project file");
            exports.Add(path);
            if (json.RootElement.GetProperty("version").GetInt32() != 2 || !workspace.CanExport
                || transfer.IsCompleted || !workspace.Status.Contains("等待 PTA 确认接收"))
                throw new Exception("return must generate the dirty model and await PTA's reply");
            return (transfer, path);
        }

        async Task FinishTransferAsync(Task transfer, string? reply)
        {
            if (reply == null)
                server.Disconnect();
            else
                await server.WriteAsync(Encoding.UTF8.GetBytes(reply + "\n"), timeout.Token);
            await transfer.WaitAsync(timeout.Token);
            if (reply != null) server.Disconnect();
        }

        void CheckNotice(string path, string status, string source, string reason)
        {
            if (!File.Exists(path) || workspace.Status != status ||
                window.FindName("PtaNotice") is not Button { Visibility: Visibility.Visible, ToolTip: string message }
                || !message.Contains($"「{source}」") || !message.Contains(reason) || !message.Contains(path))
                throw new Exception("late failure must preserve the file and identify the source without changing the current status");
        }
    }
}
