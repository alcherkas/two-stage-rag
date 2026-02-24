using System.Diagnostics;

namespace TwoStageRag.Shared.Tracing;

public sealed class PipelineTracer
{
    private readonly Dictionary<string, Stopwatch> _timers = new();

    public event Action<StageEvent>? OnStageStarted;
    public event Action<StageEvent>? OnStageCompleted;

    public void Start(string stageName)
    {
        var sw = Stopwatch.StartNew();
        _timers[stageName] = sw;
        OnStageStarted?.Invoke(new StageEvent(stageName, StageStatus.Running, null, null));
    }

    public void Complete(string stageName, object? detail = null)
    {
        TimeSpan? elapsed = null;
        if (_timers.Remove(stageName, out var sw))
        {
            sw.Stop();
            elapsed = sw.Elapsed;
        }

        OnStageCompleted?.Invoke(new StageEvent(stageName, StageStatus.Completed, elapsed, detail));
    }

    public void Fail(string stageName, string error)
    {
        TimeSpan? elapsed = null;
        if (_timers.Remove(stageName, out var sw))
        {
            sw.Stop();
            elapsed = sw.Elapsed;
        }

        OnStageCompleted?.Invoke(new StageEvent(stageName, StageStatus.Failed, elapsed, error));
    }
}

public record StageEvent(
    string StageName,
    StageStatus Status,
    TimeSpan? Duration,
    object? Detail);

public enum StageStatus
{
    Pending,
    Running,
    Completed,
    Failed
}
