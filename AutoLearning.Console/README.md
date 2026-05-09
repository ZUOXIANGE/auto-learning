# AutoLearning.Console

一个最简控制台程序，基于 `.NET 10 + Microsoft.Playwright + Terminal.Gui`。

## 功能

- 在终端界面输入 URL、超时时间、无头模式参数
- 启动 Playwright 打开页面并读取标题
- 默认 URL 为 `https://www.sc.smartedu.cn/`
- 启动时优先使用本机 Edge(`msedge`)，失败时自动尝试 Chrome(`chrome`)
- 完整覆盖 `platforms/smartedu/index.js` 核心逻辑：
- 自动读取 `courseId`
- 通过 `IPage.APIRequest` 请求 `/studyCourse/getCourseDetails`
- 过滤 `studyFiles.state != "3"` 的未完成小节
- 通过 `IPage.APIRequest` 循环调用 `/studyCourseUser/recordProcess` 直到服务端确认成功
- 实时显示运行日志
- 使用 Serilog 记录日志（控制台 + 文件滚动日志）
- 失败时自动保存截图到 `artifacts/`

## 运行步骤

1. 还原和构建

```bash
dotnet build
```

2. 首次安装浏览器驱动（在项目目录执行）

```powershell
pwsh bin/Debug/net10.0/playwright.ps1 install chromium
```

3. 运行

```bash
dotnet run --project AutoLearning.Console
```

## 说明

- 首次运行如果未安装浏览器，会在日志中看到启动失败信息。
- 截图目录位于程序输出目录下的 `artifacts`，例如：`bin/Debug/net10.0/artifacts`。
- 日志文件目录位于程序输出目录下的 `logs`，例如：`bin/Debug/net10.0/logs`。
- 执行刷课逻辑前，请确保 URL 是带 `courseId` 参数的课程详情页；否则程序会提示无法获取 `courseId`。
