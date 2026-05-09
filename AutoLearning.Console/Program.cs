using AutoLearning.Console.Infrastructure;
using AutoLearning.Console.Services;
using AutoLearning.Console.Ui;
using Serilog;

var logger = LoggerBootstrapper.CreateLogger();

try
{
    var browserLauncher = new BrowserLauncher(logger);
    var apiClient = new SmartEduApiClient(logger);
    var automationService = new SmartEduAutomationService(browserLauncher, apiClient, logger);
    var uiApp = new ConsoleUiApp(automationService, logger);
    uiApp.Run();
}
catch (Exception ex)
{
    logger.Fatal(ex, "程序启动失败");
}
finally
{
    Log.CloseAndFlush();
}
