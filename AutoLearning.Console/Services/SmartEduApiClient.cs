using System.Text.Json;
using AutoLearning.Console.Models;
using Microsoft.Playwright;
using Serilog;

namespace AutoLearning.Console.Services;

internal sealed class SmartEduApiClient(ILogger logger)
{
    public async Task<SmartEduTaskDiscoveryResult> DiscoverTasksAsync(IPage page, string courseId)
    {
        try
        {
            var response = await page.APIRequest.GetAsync(
                BuildApiUrl(page.Url, "/studyCourse/getCourseDetails"),
                new APIRequestContextOptions
                {
                    Params = new Dictionary<string, object>
                    {
                        ["courseId"] = courseId
                    }
                });

            if (!response.Ok)
            {
                return new SmartEduTaskDiscoveryResult
                {
                    Ok = false,
                    Error = $"HTTP {(int)response.Status} {response.StatusText}",
                    Tasks = []
                };
            }

            var responseText = await response.TextAsync();
            using var doc = JsonDocument.Parse(responseText);

            var chapters = FindChaptersArray(doc.RootElement);
            if (chapters is null)
            {
                return new SmartEduTaskDiscoveryResult
                {
                    Ok = false,
                    Error = "接口未返回 chapters",
                    Tasks = []
                };
            }

            var tasks = new List<SmartEduTaskItem>();
            foreach (var chapter in chapters.Value.EnumerateArray())
            {
                if (!chapter.TryGetProperty("studySubsections", out var subsections) ||
                    subsections.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var subsection in subsections.EnumerateArray())
                {
                    var state = TryGetNestedString(subsection, "studyFiles", "state");
                    if (state == "3")
                    {
                        continue;
                    }

                    var taskId = TryGetString(subsection, "id");
                    var chapterId = TryGetString(subsection, "chapterId");
                    if (string.IsNullOrWhiteSpace(taskId) || string.IsNullOrWhiteSpace(chapterId))
                    {
                        continue;
                    }

                    var studyTimeRaw = TryGetNestedString(subsection, "studyFiles", "videoTime");
                    var studyTime = int.TryParse(studyTimeRaw, out var parsedStudyTime) ? parsedStudyTime : 60;

                    tasks.Add(new SmartEduTaskItem
                    {
                        Id = taskId,
                        ChapterId = chapterId,
                        Name = TryGetString(subsection, "name") ?? "Task",
                        StudyTime = studyTime
                    });
                }
            }

            return new SmartEduTaskDiscoveryResult
            {
                Ok = true,
                Tasks = tasks
            };
        }
        catch (Exception ex)
        {
            logger.Warning(ex, "发现任务失败");
            return new SmartEduTaskDiscoveryResult
            {
                Ok = false,
                Error = ex.Message,
                Tasks = []
            };
        }
    }

    public async Task<bool> RecordProcessAsync(IPage page, string courseId, SmartEduTaskItem task)
    {
        try
        {
            var response = await page.APIRequest.PostAsync(
                BuildApiUrl(page.Url, "/studyCourseUser/recordProcess"),
                new APIRequestContextOptions
                {
                    DataObject = new
                    {
                        courseId,
                        chapterId = task.ChapterId,
                        subsectionId = task.Id,
                        studyTime = task.StudyTime,
                        state = "2"
                    }
                });

            if (!response.Ok)
            {
                return false;
            }

            var responseText = await response.TextAsync();
            using var doc = JsonDocument.Parse(responseText);
            var returnData = FindReturnData(doc.RootElement);
            return returnData is "1" or "1.0";
        }
        catch (Exception ex)
        {
            logger.Warning(ex, "上报进度失败: Task={TaskId}", task.Id);
            return false;
        }
    }

    private static string BuildApiUrl(string pageUrl, string apiPath)
    {
        var currentUri = new Uri(pageUrl, UriKind.Absolute);
        var rootUri = new Uri(currentUri.GetLeftPart(UriPartial.Authority));
        return new Uri(rootUri, apiPath).ToString();
    }

    private static JsonElement? FindChaptersArray(JsonElement root)
    {
        if (root.TryGetProperty("returnData", out var returnData) &&
            returnData.ValueKind == JsonValueKind.Object &&
            returnData.TryGetProperty("chapters", out var directChapters) &&
            directChapters.ValueKind == JsonValueKind.Array)
        {
            return directChapters;
        }

        if (root.TryGetProperty("data", out var dataNode) &&
            dataNode.ValueKind == JsonValueKind.Object &&
            dataNode.TryGetProperty("returnData", out var dataReturnData) &&
            dataReturnData.ValueKind == JsonValueKind.Object &&
            dataReturnData.TryGetProperty("chapters", out var nestedChapters) &&
            nestedChapters.ValueKind == JsonValueKind.Array)
        {
            return nestedChapters;
        }

        return null;
    }

    private static string? FindReturnData(JsonElement root)
    {
        if (root.TryGetProperty("returnData", out var returnData))
        {
            return JsonElementToString(returnData);
        }

        if (root.TryGetProperty("data", out var dataNode) &&
            dataNode.ValueKind == JsonValueKind.Object &&
            dataNode.TryGetProperty("returnData", out var nestedReturnData))
        {
            return JsonElementToString(nestedReturnData);
        }

        return null;
    }

    private static string? TryGetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return JsonElementToString(value);
    }

    private static string? TryGetNestedString(JsonElement element, string parentProperty, string childProperty)
    {
        if (!element.TryGetProperty(parentProperty, out var parent) || parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return TryGetString(parent, childProperty);
    }

    private static string? JsonElementToString(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => bool.TrueString,
            JsonValueKind.False => bool.FalseString,
            JsonValueKind.Null => null,
            _ => value.GetRawText()
        };
    }
}
