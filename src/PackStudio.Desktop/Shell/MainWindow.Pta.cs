using System.Windows;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace PackStudio.Desktop;

public partial class MainWindow
{
    bool CanSendToPta() => !workspace.IsBusy && !workspace.IsExporting;

    [RelayCommand(CanExecute = nameof(CanSendToPta))]
    async Task SendToPtaAsync()
    {
        if (!CanSendToPta() || !CommitEdits()) return;

        var document = workspace.Document;
        string name = document.Name;
        long revision = workspace.Revision;
        if (!workspace.IsCurrent)
            await workspace.GenerateAsync();
        if (workspace.Revision != revision || !workspace.CanExport || workspace.Result is not { } result)
            return;

        bool IsSourceCurrent() => workspace.Document == document && workspace.Revision == revision
            && workspace.Result == result && !workspace.IsBusy;

        string? exportedPath = null;
        try
        {
            string? executable = null;
            if (!ptaSessionId.HasValue)
            {
                executable = FindOrSelectPta();
                if (executable == null || !IsSourceCurrent())
                    return;
            }

            workspace.Status = "正在导出 PTA 工程…";
            exportedPath = await Task.Run(() => PtaHandoff.Export(result, forSession: ptaSessionId.HasValue));
            if (!IsSourceCurrent())
            {
                PtaHandoff.DiscardExport(exportedPath);
                return;
            }

            if (ptaSessionId is { } session)
            {
                workspace.Status = "等待 PTA 确认接收工程…";
                await PtaSession.SendAsync(session, exportedPath);
                PtaHandoff.DiscardExport(exportedPath);
                if (IsSourceCurrent())
                    workspace.Status = "PTA 已接收工程，请在 PTA 中另存为正式工程。";
            }
            else
            {
                PtaHandoff.Open(executable!, exportedPath);
                workspace.Status = "已导出工程并请求 PTA 打开：" + exportedPath;
            }
        }
        catch (Exception ex)
        {
            string message = exportedPath == null
                ? $"无法为方案「{name}」准备 PTA 工程。\n{ex.Message}"
                : $"{ex.Message}\n\n方案「{name}」的工程文件保留在\n{exportedPath}";
            if (IsSourceCurrent())
                ShowError(message);
            else
            {
                PtaNoticeTitle.Text = $"查看先前的 PTA 交接提示（{name}）";
                PtaNotice.ToolTip = message;
                PtaNotice.Visibility = Visibility.Visible;
            }
        }
    }

    void PtaNotice_Click(object sender, RoutedEventArgs e)
    {
        PtaNotice.Visibility = Visibility.Collapsed;
        MessageBox.Show(this, (string)PtaNotice.ToolTip, "PTA 交接", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    string? FindOrSelectPta()
    {
        if (PtaHandoff.FindExecutable() is { } executable)
            return executable;

        var dialog = new OpenFileDialog
        {
            Title = "选择本机安装的 PTA.exe",
            Filter = "PTA 程序|PTA.exe",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
            return null;

        PtaHandoff.RememberExecutable(dialog.FileName);
        return dialog.FileName;
    }
}
