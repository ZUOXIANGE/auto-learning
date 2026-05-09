namespace AutoLearning.Console.Models;

internal sealed record RunResult(bool Success, string? Title, long ElapsedMs);
