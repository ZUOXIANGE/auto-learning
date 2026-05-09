using AutoLearning.Console.Services;
using Serilog;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace AutoLearning.Console.Ui;

internal sealed class ConsoleUiApp(SmartEduAutomationService automationService, ILogger logger)
{
    public void Run()
    {
        using var app = Application.Create();
        app.Init();

        using var window = new Window();
        window.Title = "AutoLearning (.NET 10 + Playwright + Terminal.Gui)";
        window.X = 0;
        window.Y = 0;
        window.Width = Dim.Fill();
        window.Height = Dim.Fill();

        var urlLabel = new Label { Text = "URL:", X = 1, Y = 1 };
        var urlField = new TextField
        {
            Text = "https://www.sc.smartedu.cn/",
            X = 14,
            Y = 1,
            Width = Dim.Fill(2)
        };

        var timeoutLabel = new Label { Text = "超时(毫秒):", X = 1, Y = 3 };
        var timeoutField = new TextField
        {
            Text = "30000",
            X = 14,
            Y = 3,
            Width = 15
        };

        var runButton = new Button { Text = "开始执行", X = 1, Y = 7 };
        var confirmButton = new Button { Text = "确认继续", X = 14, Y = 7, Enabled = false };
        var quitButton = new Button { Text = "退出", X = 27, Y = 7 };
        TaskCompletionSource<bool>? pendingConfirmation = null;

        var logLabel = new Label { Text = "运行日志:", X = 1, Y = 9 };
        var logView = new TextView
        {
            X = 1,
            Y = 10,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            ReadOnly = true,
            WordWrap = false
        };

        runButton.Accepted += (_, _) => _ = StartExecutionAsync();
        confirmButton.Accepted += (_, _) => OnConfirm();
        quitButton.Accepted += (_, _) => app.RequestStop();

        window.Add(urlLabel, urlField);
        window.Add(timeoutLabel, timeoutField);
        window.Add(runButton, confirmButton, quitButton);
        window.Add(logLabel, logView);

        AppendLog(app, logView, "提示: 首次运行前请执行 playwright 安装脚本，详见 README。");
        app.Run(window);

        async Task StartExecutionAsync()
        {
            var url = urlField.Text?.ToString()?.Trim() ?? string.Empty;
            var timeoutText = timeoutField.Text?.ToString()?.Trim() ?? "30000";
            if (string.IsNullOrWhiteSpace(url))
            {
                AppendLog(app, logView, "输入错误: URL 不能为空。");
                return;
            }

            if (!int.TryParse(timeoutText, out var timeoutMs) || timeoutMs <= 0)
            {
                AppendLog(app, logView, "输入错误: 超时必须是正整数。");
                return;
            }

            runButton.Enabled = false;
            AppendLog(app, logView, $"任务开始: {url}");

            try
            {
                var result = await automationService.RunAsync(
                    url,
                    timeoutMs,
                    message => AppendLog(app, logView, message),
                    WaitForUserConfirmationAsync);
                AppendLog(app, logView, $"任务完成: 成功={result.Success}, 标题={result.Title}, 耗时={result.ElapsedMs}ms");
                logger.Information(
                    "任务完成: Success={Success}, Title={Title}, ElapsedMs={ElapsedMs}",
                    result.Success,
                    result.Title,
                    result.ElapsedMs);
            }
            catch (Exception ex)
            {
                AppendLog(app, logView, $"任务失败: {ex.Message}");
                logger.Error(ex, "任务失败");
            }
            finally
            {
                runButton.Enabled = true;
            }
        }

        Task WaitForUserConfirmationAsync(string tip)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            app.Invoke(() =>
            {
                pendingConfirmation = tcs;
                confirmButton.Enabled = true;
                AppendLog(app, logView, tip);
                AppendLog(app, logView, "请在浏览器完成操作后点击“确认继续”按钮。");
            });
            return tcs.Task;
        }

        void OnConfirm()
        {
            if (pendingConfirmation is null)
            {
                AppendLog(app, logView, "当前没有等待确认的步骤。");
                return;
            }

            pendingConfirmation.TrySetResult(true);
            pendingConfirmation = null;
            confirmButton.Enabled = false;
            AppendLog(app, logView, "已确认，继续执行后续流程...");
        }
    }

    private static void AppendLog(IApplication app, TextView view, string message)
    {
        app.Invoke(() =>
        {
            var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            view.Text = $"{view.Text}{line}{Environment.NewLine}";
        });
    }
}
