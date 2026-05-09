using System.Diagnostics;
using AutoLearning.Console.Models;
using Microsoft.Playwright;
using Serilog;

namespace AutoLearning.Console.Services;

internal sealed class SmartEduAutomationService(
    BrowserLauncher browserLauncher,
    SmartEduApiClient apiClient,
    ILogger logger)
{
    public async Task<RunResult> RunAsync(
        string url,
        int timeoutMs,
        Action<string> uiLog,
        Func<string, Task> waitForUserConfirmationAsync)
    {
        var sw = Stopwatch.StartNew();
        IPage? page = null;
        string? title = null;

        try
        {
            uiLog("正在创建 Playwright 实例...");
            using var playwright = await Playwright.CreateAsync();

            await using var browser = await browserLauncher.LaunchLocalBrowserAsync(playwright);

            page = await browser.NewPageAsync();
            uiLog($"导航到: {url}");
            await page.GotoAsync(url, new PageGotoOptions
            {
                Timeout = timeoutMs,
                WaitUntil = WaitUntilState.DOMContentLoaded
            });

            title = await page.TitleAsync();
            uiLog($"页面标题: {title}");
            logger.Information("页面标题: {Title}", title);

            await waitForUserConfirmationAsync("请先在浏览器中手动进入课程详情页，完成后点击“确认继续”按钮。");

            var courseId = GetCourseIdFromUrl(page.Url);
            if (string.IsNullOrWhiteSpace(courseId))
            {
                throw new InvalidOperationException("当前页面未找到 courseId，请打开课程详情页后再执行。");
            }

            uiLog($"检测到 courseId: {courseId}");
            logger.Information("检测到 courseId: {CourseId}", courseId);

            var discovery = await apiClient.DiscoverTasksAsync(page, courseId);
            if (!discovery.Ok)
            {
                throw new InvalidOperationException($"获取章节失败: {discovery.Error ?? "未知错误"}");
            }

            var tasks = discovery.Tasks ?? [];
            uiLog($"发现 {tasks.Count} 个未完成任务");
            logger.Information("发现 {TaskCount} 个未完成任务", tasks.Count);

            for (var i = 0; i < tasks.Count; i++)
            {
                var task = tasks[i];
                uiLog($"[{i + 1}/{tasks.Count}] {task.Name ?? "Task"}");

                var attempt = 0;
                while (true)
                {
                    attempt++;
                    var ok = await apiClient.RecordProcessAsync(page, courseId, task);
                    uiLog($"   尝试#{attempt}: {(ok ? "成功" : "失败(服务端未确认)")}");
                    logger.Information(
                        "任务上报: Task={TaskId}, Attempt={Attempt}, Success={Success}",
                        task.Id,
                        attempt,
                        ok);
                    if (ok)
                    {
                        break;
                    }

                    await Task.Delay(2000);
                }
            }

            if (tasks.Count > 0)
            {
                uiLog("全部任务已完成，刷新页面...");
                await page.ReloadAsync(new PageReloadOptions
                {
                    Timeout = timeoutMs,
                    WaitUntil = WaitUntilState.DOMContentLoaded
                });
            }

            sw.Stop();
            return new RunResult(true, title, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            logger.Error(ex, "自动化任务执行失败");
            if (page is not null)
            {
                await SaveFailureScreenshotAsync(page, uiLog);
            }

            throw;
        }
    }

    private static async Task SaveFailureScreenshotAsync(IPage page, Action<string> uiLog)
    {
        try
        {
            var artifactsDir = Path.Combine(AppContext.BaseDirectory, "artifacts");
            Directory.CreateDirectory(artifactsDir);
            var screenshotPath = Path.Combine(artifactsDir, $"failed-{DateTime.Now:yyyyMMdd-HHmmss}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = screenshotPath,
                FullPage = true
            });
            uiLog($"已保存失败截图: {screenshotPath}");
        }
        catch (Exception shotEx)
        {
            uiLog($"截图失败: {shotEx.Message}");
        }
    }

    private static string? GetCourseIdFromUrl(string? pageUrl)
    {
        if (string.IsNullOrWhiteSpace(pageUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var query = uri.Query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 0)
            {
                continue;
            }

            if (!string.Equals(Uri.UnescapeDataString(kv[0]), "courseId", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return kv.Length == 2 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
        }

        return null;
    }
}
