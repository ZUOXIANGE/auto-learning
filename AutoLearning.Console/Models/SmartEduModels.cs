namespace AutoLearning.Console.Models;

internal sealed class SmartEduTaskDiscoveryResult
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public List<SmartEduTaskItem>? Tasks { get; set; }
}

internal sealed class SmartEduTaskItem
{
    public string Id { get; set; } = string.Empty;
    public string ChapterId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public int StudyTime { get; set; }
}
