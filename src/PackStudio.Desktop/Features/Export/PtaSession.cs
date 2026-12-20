using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace PackStudio.Desktop;

internal static class PtaSession
{
    const int ProtocolVersion = 2;
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false
    };

    public static Guid? Parse(string[] args)
    {
        if (args.Length == 0)
            return null;
        if (args is ["--pta-session", var value] && Guid.TryParseExact(value, "N", out Guid id) && id != Guid.Empty)
            return id;
        throw new ArgumentException("启动参数应为 --pta-session <由 32 个十六进制字符组成的会话 ID>。");
    }

    public static async Task SendAsync(Guid sessionId, string projectPath)
    {
        using var pipe = new NamedPipeClientStream(".", $"PackStudio.PTA.{sessionId:N}", PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(5_000);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            throw new IOException("未连接到发起会话的 PTA，请检查 PTA 窗口。", ex);
        }

        using var responseTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
        Reply? reply;
        try
        {
            byte[] request = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Transfer(ProtocolVersion, projectPath), Json) + "\n");
            await pipe.WriteAsync(request, responseTimeout.Token);
            string line = await reader.ReadLineAsync(responseTimeout.Token) ?? throw new EndOfStreamException();
            reply = JsonSerializer.Deserialize<Reply>(line, Json);
        }
        catch (OperationCanceledException) when (responseTimeout.IsCancellationRequested)
        {
            throw Unconfirmed("等待 PTA 接收回执超时。");
        }
        catch (IOException ex)
        {
            throw Unconfirmed("与 PTA 的连接已中断。", ex);
        }
        catch (JsonException ex)
        {
            throw Unconfirmed("PTA 接收回执格式无效。", ex);
        }

        if (reply?.Version != ProtocolVersion || reply.Received is null)
            throw Unconfirmed("PTA 接收回执与当前协议不匹配。");
        if (reply.Received == false)
            throw new IOException(string.IsNullOrWhiteSpace(reply.Message) ? "PTA 未接收工程。" : $"PTA 未接收工程。{reply.Message}");
    }

    static IOException Unconfirmed(string reason, Exception? inner = null) =>
        new($"{reason}无法确认 PTA 是否已接收工程，请先检查 PTA 窗口，避免重复传回。", inner);

    sealed record Transfer(int Version, string ProjectPath);
    sealed record Reply(int Version, bool? Received, string? Message);
}
