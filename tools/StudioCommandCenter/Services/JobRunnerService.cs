using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class JobCommand
{
    public string FileName { get; init; } = string.Empty;
    public string Arguments { get; init; } = string.Empty;
    public string? WorkingDirectory { get; init; }
    public string? Label { get; init; }
}

internal sealed class JobState
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..10];
    public string Title { get; init; } = string.Empty;
    public string Status { get; set; } = "running";
    public int? ExitCode { get; set; }
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public DateTime? FinishedAtUtc { get; set; }
    public List<string> Lines { get; } = new();
    public List<Channel<string?>> Subscribers { get; } = new();
    public object Sync { get; } = new();

    public void AppendLine(string line)
    {
        lock (Sync)
        {
            Lines.Add(line);
            if (Lines.Count > 5000)
            {
                Lines.RemoveAt(0);
            }
            foreach (var ch in Subscribers)
            {
                ch.Writer.TryWrite(line);
            }
        }
    }

    public void Complete(int exitCode)
    {
        lock (Sync)
        {
            ExitCode = exitCode;
            Status = exitCode == 0 ? "succeeded" : "failed";
            FinishedAtUtc = DateTime.UtcNow;
            foreach (var ch in Subscribers)
            {
                ch.Writer.TryComplete();
            }
            Subscribers.Clear();
        }
    }

    public JobInfo ToInfo(bool includeLines)
    {
        lock (Sync)
        {
            return new JobInfo
            {
                Id = Id,
                Title = Title,
                Status = Status,
                ExitCode = ExitCode,
                StartedAtUtc = StartedAtUtc,
                FinishedAtUtc = FinishedAtUtc,
                Lines = includeLines ? new List<string>(Lines) : new List<string>()
            };
        }
    }
}

public sealed class JobRunnerService
{
    private readonly WorkspaceLocator _locator;
    private readonly ConcurrentDictionary<string, JobState> _jobs = new();
    private readonly ConcurrentQueue<string> _jobOrder = new();

    public JobRunnerService(WorkspaceLocator locator)
    {
        _locator = locator;
    }

    public JobInfo StartJob(string title, IReadOnlyList<JobCommand> commands)
    {
        var state = new JobState { Title = title };
        _jobs[state.Id] = state;
        _jobOrder.Enqueue(state.Id);
        while (_jobOrder.Count > 40 && _jobOrder.TryDequeue(out var oldId))
        {
            _jobs.TryRemove(oldId, out _);
        }

        _ = Task.Run(async () =>
        {
            state.AppendLine($"=== {title} ===");
            int lastExit = 0;

            foreach (var cmd in commands)
            {
                if (!string.IsNullOrWhiteSpace(cmd.Label))
                {
                    state.AppendLine($"> {cmd.Label}");
                }

                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = cmd.FileName,
                        Arguments = cmd.Arguments,
                        WorkingDirectory = cmd.WorkingDirectory ?? _locator.WorkspaceRoot,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    _locator.ApplyDotnetEnv(psi);

                    using var proc = new Process { StartInfo = psi };
                    proc.OutputDataReceived += (_, e) => { if (e.Data != null) state.AppendLine(e.Data); };
                    proc.ErrorDataReceived += (_, e) => { if (e.Data != null) state.AppendLine($"[ERR] {e.Data}"); };

                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    await proc.WaitForExitAsync();

                    lastExit = proc.ExitCode;
                    if (lastExit != 0)
                    {
                        state.AppendLine($"[FAILED] Step exited with code {lastExit}.");
                        break;
                    }
                }
                catch (Exception ex)
                {
                    state.AppendLine($"[EXCEPTION] {ex.Message}");
                    lastExit = -1;
                    break;
                }
            }

            state.AppendLine(lastExit == 0 ? "=== COMPLETED SUCCESSFULLY ===" : $"=== FAILED (exit {lastExit}) ===");
            state.Complete(lastExit);
        });

        return state.ToInfo(includeLines: false);
    }

    public JobInfo StartCustomJob(string title, Func<Action<string>, Task<int>> runner)
    {
        var state = new JobState { Title = title };
        _jobs[state.Id] = state;
        _jobOrder.Enqueue(state.Id);
        while (_jobOrder.Count > 40 && _jobOrder.TryDequeue(out var oldId))
        {
            _jobs.TryRemove(oldId, out _);
        }

        _ = Task.Run(async () =>
        {
            state.AppendLine($"=== {title} ===");
            int exitCode;
            try
            {
                exitCode = await runner(state.AppendLine);
            }
            catch (Exception ex)
            {
                state.AppendLine($"[EXCEPTION] {ex.Message}");
                exitCode = -1;
            }
            state.AppendLine(exitCode == 0 ? "=== COMPLETED SUCCESSFULLY ===" : $"=== FAILED (exit {exitCode}) ===");
            state.Complete(exitCode);
        });

        return state.ToInfo(includeLines: false);
    }

    public List<JobInfo> ListJobs()
    {
        return _jobs.Values
            .OrderByDescending(j => j.StartedAtUtc)
            .Select(j => j.ToInfo(includeLines: false))
            .ToList();
    }

    public JobInfo? GetJob(string id)
    {
        return _jobs.TryGetValue(id, out var j) ? j.ToInfo(includeLines: true) : null;
    }

    public (List<string> InitialLines, ChannelReader<string?>? LiveReader, bool IsDone) Subscribe(string id)
    {
        if (!_jobs.TryGetValue(id, out var state))
        {
            return (new List<string>(), null, true);
        }

        lock (state.Sync)
        {
            var initial = new List<string>(state.Lines);
            if (state.Status != "running")
            {
                return (initial, null, true);
            }
            var channel = Channel.CreateUnbounded<string?>();
            state.Subscribers.Add(channel);
            return (initial, channel.Reader, false);
        }
    }
}
