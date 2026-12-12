using System.Threading.Channels;

namespace InputPulse.Services;

public sealed partial class InputRecorder
{
    private readonly ApplicationIdentity identities = new();
    private readonly Channel<(long Generation, nint Handle)> requests = Channel.CreateBounded<(long, nint)>(
        new BoundedChannelOptions(1) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });
    private readonly SemaphoreSlim wake = new(0, 1);
    private List<Exclusion> rules = [];
    private Task resolverTask = Task.CompletedTask;
    // Accessed under operation; IDs are invalidated when catalog rows can be deleted.
    private readonly Dictionary<string, int> appIds = new();
    private long generation, queryCount;
    private int failedWrites;
    private volatile bool isExcluded, retryFlush;
    private nint observedHandle;
    private bool CanRecord => configured && attached && !locked && !asleep && !stopping;

    private void ForegroundChanged(object? sender, ForegroundWindowChangedEventArgs e)
    {
        lock (input) InvalidateLocked(e.Handle, true);
    }

    private void InvalidateLocked(nint hwnd, bool switching)
    {
        long current = ++generation;
        observedHandle = hwnd;
        isExcluded = false;
        if (!CanRecord || hwnd == 0) { stats.End(); return; }
        if (switching) stats.Suspend(); else stats.End();
        requests.Writer.TryWrite((current, hwnd));
    }

    private async Task ResolveLoopAsync(CancellationToken token)
    {
        try
        {
            await foreach (var request in requests.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                try
                {
                    var identity = identities.Resolve(request.Handle);
                    await operation.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        bool blocked = identity != null && rules.Any(r => r.Matches(identity));
                        lock (input)
                        {
                            if (request.Generation != generation || !CanRecord || foreground.CurrentHandle != request.Handle) continue;
                            if (identity == null || blocked) { isExcluded = blocked; stats.End(); continue; }
                        }
                        if (!appIds.TryGetValue(identity.Key, out int id))
                        {
                            id = store!.Identify(identity);
                            if (appIds.Count >= 256) appIds.Remove(appIds.Keys.First());
                            appIds[identity.Key] = id;
                        }
                        lock (input)
                            if (request.Generation == generation && CanRecord && foreground.CurrentHandle == request.Handle) stats.Begin(id);
                    }
                    finally { operation.Release(); }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lock (input) if (request.Generation == generation) stats.End();
                    Report(ex, "无法识别前台应用或访问统计库。");
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    internal async Task<string> IconAsync(int id)
    {
        string? path;
        await operation.WaitAsync().ConfigureAwait(false);
        try { path = store?.IconPath(id); }
        finally { operation.Release(); }
        return path == null ? "" : PanelResources.LoadIcon(path);
    }

    internal async Task ChangeRuleAsync(Exclusion rule, bool add, bool erase)
    {
        await operation.WaitAsync().ConfigureAwait(false);
        try
        {
            if (stopping || store == null) throw new InvalidOperationException("统计库不可用。");
            // Stop attribution before draining. The resolver serializes behind this transaction.
            lock (input) { ++generation; stats.End(); }
            try
            {
                Flush();
                store.ChangeRule(rule, add, erase);
                rules = store.Rules();
                if (add && erase) appIds.Clear();
            }
            finally { lock (input) UpdateActivity(); }
        }
        finally { operation.Release(); }
        NotifyUpdated();
    }
}
