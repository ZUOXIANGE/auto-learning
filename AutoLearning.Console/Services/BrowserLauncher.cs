using Microsoft.Playwright;
using Serilog;

namespace AutoLearning.Console.Services;

internal sealed class BrowserLauncher(ILogger logger)
{
    public async Task<IBrowser> LaunchLocalBrowserAsync(IPlaywright playwright)
    {
        var channels = new[] { "msedge", "chrome" };
        Exception? lastException = null;

        foreach (var channel in channels)
        {
            try
            {
                logger.Information("尝试使用本地浏览器通道: {Channel}", channel);
                return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
                {
                    Headless = false,
                    Channel = channel
                });
            }
            catch (Exception ex)
            {
                lastException = ex;
                logger.Warning(ex, "通道 {Channel} 启动失败", channel);
            }
        }

        throw new InvalidOperationException("未能使用本机 Edge/Chrome 启动浏览器。请确认已安装 Edge 或 Chrome。", lastException);
    }
}
