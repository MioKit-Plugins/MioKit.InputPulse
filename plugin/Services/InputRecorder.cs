using Microsoft.Win32;
using System.Text.Json;

namespace InputPulse.Services;

public sealed partial class InputRecorder(IPluginContext context, IKeyboardHook keyboard, IMouseHook mouse, IForegroundWindowMonitor foreground, PanelResources panelResources)
    : IPluginLifecycleComponent, IKeyboardInputHandler, IMouseInputHandler
{
    private readonly object input = new();
    private readonly SemaphoreSlim operation = new(1);
    private readonly Statistics stats = new(TimeProvider.System);
    private PulseStore? store;
    private CancellationTokenSource? timerStop;
    private Task timer = Task.CompletedTask;
    private volatile bool configured;
    private bool attached, locked, asleep, stopping;
    private string fault = "";
    internal event EventHandler? Updated;

    public string InputHandlerId => InputPulseConst.PluginId + ".observer";
    public ushort InputHandlerOrder => 0;
    public bool IsEnableHandler { get; set; } = true;
    public bool SupportKeyUp => true;
    public bool SupportKeyDown => true;
    public bool SupportUp => true;
    public bool SupportDown => true;
    public bool SupportWhere => true;
    public bool SupportMove => true;
    public bool SupportDoubleClick => false;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await operation.WaitAsync(cancellationToken);
        try
        {
            stopping = false;
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.DisplaySettingsChanged += DisplaysChanged;
            lock (input)
            {
                locked = !DesktopState.CanObserve();
                stats.SetMonitors(DesktopState.Screens());
            }
            try
            {
                store = await Task.Run(() => new PulseStore(context.PluginDataPath), cancellationToken);
                appIds.Clear();
                rules = store.Rules();
                configured = store.Enabled;
                if (configured) await AttachAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Report(ex, "加密库或输入服务不可用，请检查宿主版本、账户和原密钥。");
            }
            timerStop = new();
            resolverTask = ResolveLoopAsync(timerStop.Token);
            timer = RunTimerAsync(timerStop.Token);
        }
        finally { operation.Release(); }
    }

    private async Task AttachAsync(CancellationToken token)
    {
        if (!attached)
        {
            await Task.WhenAll(keyboard.StartAsync(token), mouse.StartAsync(token));
            keyboard.RegisterHandler(this);
            try { mouse.RegisterHandler(this); }
            catch { keyboard.UnregisterHandler(this); throw; }
            lock (input) attached = true;
            foreground.Changed += ForegroundChanged;
        }
        lock (input) UpdateActivity();
    }

    private void Detach()
    {
        lock (input)
        {
            if (!attached) return;
            attached = false;
            UpdateActivity();
        }
        foreground.Changed -= ForegroundChanged;
        keyboard.UnregisterHandler(this);
        mouse.UnregisterHandler(this);
    }

    private void UpdateActivity()
    {
        InvalidateLocked(foreground.CurrentHandle, false);
    }

    private void SessionChanged(object sender, SessionSwitchEventArgs args)
    {
        lock (input)
        {
            if (args.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) locked = true;
            else if (args.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect) locked = !DesktopState.CanObserve();
            UpdateActivity();
        }
    }

    private void PowerChanged(object sender, PowerModeChangedEventArgs args)
    {
        lock (input)
        {
            if (args.Mode == PowerModes.Suspend) asleep = true;
            if (args.Mode == PowerModes.Resume) { asleep = false; locked = !DesktopState.CanObserve(); }
            UpdateActivity();
        }
    }

    private void DisplaysChanged(object? sender, EventArgs args)
    {
        var screens = DesktopState.Screens();
        lock (input) stats.SetMonitors(screens);
    }

    private void NotifyUpdated()
    {
        if (!panelResources.HasViewer) return;
        try { Updated?.Invoke(this, EventArgs.Empty); }
        catch (Exception ex) { context.Logger.Warning("统计面板更新未送达 ({Type})", ex.GetType().Name); }
    }

    private void Report(Exception ex, string message)
    {
        fault = message;
        // Exception types are diagnostic; connection strings and sensitive data never enter logs.
        context.Logger.Error("InputPulse: {Message} ({Type})", message, ex.GetType().Name);
    }

    private void Flush()
    {
        if (store == null) return;
        Batch batch;
        lock (input) batch = stats.Drain();
        try { store.Save(batch); }
        catch { lock (input) stats.Restore(batch); throw; }
    }

    private async Task RunTimerAsync(CancellationToken token)
    {

        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!configured && !retryFlush)
                {
                    await wake.WaitAsync(token).ConfigureAwait(false);
                    continue;
                }
                if (await wake.WaitAsync(TimeSpan.FromSeconds(5), token).ConfigureAwait(false)) continue;
                await operation.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    Flush();
                    if (retryFlush && !configured && store != null) store.Enabled = false;
                    retryFlush = false;
                    failedWrites = 0;
                    if (fault.StartsWith("统计写入")) fault = "";
                }
                catch (Exception ex)
                {
                    retryFlush = true;
                    lock (input)
                    {
                        if (++failedWrites >= 3 || stats.PendingCount >= 16384)
                        {
                            configured = false;
                            UpdateActivity();
                        }
                    }
                    if (!configured) Detach();
                    Report(ex, configured ? "统计写入失败，正在重试。" : "写入持续失败，已暂停采集并保留待写数据。");
                }
                finally { operation.Release(); }
                NotifyUpdated();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    internal async Task ConfigureAsync(bool enable)
    {
        await operation.WaitAsync().ConfigureAwait(false);
        try
        {
            if (stopping) throw new InvalidOperationException("插件已停止。");
            if (store == null) { store = new PulseStore(context.PluginDataPath); rules = store.Rules(); }
            if (enable)
            {
                await AttachAsync(default);
                try { store.Enabled = true; }
                catch { Detach(); throw; }
                lock (input) { configured = true; UpdateActivity(); }
                if (wake.CurrentCount == 0) wake.Release();
            }
            else
            {
                lock (input) { configured = false; UpdateActivity(); }
                Detach();
                try { store.Enabled = false; Flush(); }
                catch { retryFlush = true; throw; }
                finally { if (wake.CurrentCount == 0) wake.Release(); }
            }
            fault = "";
        }
        catch (Exception ex)
        {
            Report(ex, "设置失败，请检查输入服务、磁盘与当前账户密钥。");
            throw new InvalidOperationException(fault);
        }
        finally { operation.Release(); }
        NotifyUpdated();
    }

    internal async Task ClearAsync()
    {
        await operation.WaitAsync().ConfigureAwait(false);
        try
        {
            if (stopping || store == null) throw new InvalidOperationException("统计库不可用。");
            Batch discarded;
            lock (input)
            {
                stats.End();
                discarded = stats.Drain();
                UpdateActivity();
            }
            try { store.Clear(); appIds.Clear(); }
            catch { lock (input) stats.Restore(discarded); throw; }
        }
        finally { operation.Release(); }
        NotifyUpdated();
    }

    internal async Task<string> ReadAsync(int days, string page = "all", int[]? ids = null, string screen = "")
    {
        await operation.WaitAsync().ConfigureAwait(false);
        try
        {
            bool active, excluded;
            MonitorArea[] monitors;
            lock (input) { active = stats.Active; excluded = configured && isExcluded; monitors = stats.Monitors; }
            var screens = monitors.Select(m => m.Name).ToArray();
            var labels = monitors.ToDictionary(m => m.Name, m => m.Label);
            if (store == null) return JsonSerializer.Serialize(new { active = false, enabled = false, status = fault, screens, rows = Array.Empty<object>(), spans = Array.Empty<object>(), today = DateTime.Today.ToString("yyyy-MM-dd") });
            Interlocked.Increment(ref queryCount);
            return JsonSerializer.Serialize(store.Page(days, page, ids ?? [], screen, active, configured, fault, screens, labels, excluded));
        }
        finally { operation.Release(); }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        SystemEvents.SessionSwitch -= SessionChanged;
        SystemEvents.PowerModeChanged -= PowerChanged;
        SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
        lock (input) { stopping = true; UpdateActivity(); }
        timerStop?.Cancel();
        await Task.WhenAll(timer, resolverTask).ConfigureAwait(false);
        await operation.WaitAsync().ConfigureAwait(false);
        try { Detach(); Flush(); }
        finally { store?.Dispose(); store = null; timerStop?.Dispose(); operation.Release(); }
    }

    private InputEventHandleResult Key(KeyboardEventArgs e, bool down)
    {
        if (!e.IsSimulator) lock (input) if (observedHandle == foreground.CurrentHandle) stats.Edge(false, (int)e.CurrentKey, down);
        return InputEventHandleResult.None;
    }
    private InputEventHandleResult Button(MouseEventArgs e, bool down)
    {
        if (!e.IsSimulator && e.CurrentKey is MouseKey.Left or MouseKey.Right or MouseKey.Middle or MouseKey.XButton1 or MouseKey.XButton2)
            lock (input) if (observedHandle == foreground.CurrentHandle) stats.Edge(true, (int)e.CurrentKey, down, e.Position);
        return InputEventHandleResult.None;
    }
    public InputEventHandleResult HandleKeyDown(KeyboardEventArgs args) => Key(args, true);
    public InputEventHandleResult HandleKeyUp(KeyboardEventArgs args) => Key(args, false);
    public InputEventHandleResult HandleDown(MouseEventArgs args) => Button(args, true);
    public InputEventHandleResult HandleUp(MouseEventArgs args) => Button(args, false);
    public InputEventHandleResult HandleDoubleClick(MouseEventArgs args) => InputEventHandleResult.None;
    public InputEventHandleResult HandleWheel(MouseEventArgs args)
    {
        if (!args.IsSimulator) lock (input) if (observedHandle == foreground.CurrentHandle) stats.Wheel(args.Delta);
        return InputEventHandleResult.None;
    }
    public InputEventHandleResult HandleMove(MouseEventArgs args)
    {
        if (!args.IsSimulator) lock (input) if (observedHandle == foreground.CurrentHandle) stats.Move(args.Position);
        return InputEventHandleResult.None;
    }
}

[JsService("InputPulse")]
public sealed class DashboardService(InputRecorder recorder, PanelResources panel)
{
    public Task<string> ChooseExecutableAsync() => panel.ChooseExecutableAsync();
    public Task<string> GetAppIconAsync(int id) => Task.Run(() => recorder.IconAsync(id));
    public Task<string> GetDashboardAsync(int days) => Task.Run(() => recorder.ReadAsync(days));
    public Task<string> GetPageAsync(string page, int days, string selected, string screen) =>
        Task.Run(() => recorder.ReadAsync(days, page, JsonSerializer.Deserialize<int[]>(selected), screen));
    public Task ChangeRuleAsync(string kind, string value, bool add, bool erase) =>
        Task.Run(() => recorder.ChangeRuleAsync(Exclusion.Create(kind, value), add, erase));
    public Task SetRecordingAsync(bool enable) => Task.Run(() => recorder.ConfigureAsync(enable));
    public Task ClearHistoryAsync() => Task.Run(recorder.ClearAsync);
    public event EventHandler Updated
    {
        add => recorder.Updated += value;
        remove => recorder.Updated -= value;
    }
}
