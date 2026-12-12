
using System.Drawing;

namespace InputPulse.Services;

internal readonly record struct Metric(int Hour, string Kind, int Code = 0, string Screen = "", int Cell = -1, int App = 0);
internal readonly record struct MonitorArea(string Name, Rectangle Bounds, string Label = "");
internal sealed record Batch(Dictionary<Metric, double> Values, Dictionary<long, long> Coverage);

/// All mutable fields are owned by the caller's short-lived input lock.
internal sealed class Statistics(TimeProvider clock)
{
    private Dictionary<Metric, double> values = [];
    private Dictionary<long, long> coverage = [];
    private readonly Dictionary<(bool Mouse, int Code), long> pressed = [];
    private Point? lastPoint;
    private long sessionStart, checkpoint;
    private long? lastInput;
    private int appId;
    public int PendingCount => values.Count + coverage.Count;
    public bool Active { get; private set; }
    public MonitorArea[] Monitors { get; private set; } = [];

    public void SetMonitors(MonitorArea[] screens)
    {
        Monitors = screens;
        lastPoint = null;
    }

    internal static int Hour(DateTime local) =>
        ((local.Year * 100 + local.Month) * 100 + local.Day) * 100 + local.Hour;

    private int CurrentHour => Hour(clock.GetLocalNow().DateTime);
    private void Add(Metric key, double amount)
    {
        key = key with { App = appId };
        values.TryGetValue(key, out double previous);
        values[key] = previous + amount;
    }

    public void Begin(int app = 0)
    {
        if (Active && appId == app) return;
        if (Active) Suspend();
        Active = true;
        appId = app;
        sessionStart = clock.GetUtcNow().ToUnixTimeMilliseconds();
        checkpoint = clock.GetTimestamp();
        foreach (var key in pressed.Keys.ToArray()) pressed[key] = checkpoint;
        lastPoint = null;
    }

    public void Suspend()
    {
        Checkpoint();
        Active = false;
        lastPoint = null;
    }

    public void End()
    {
        Suspend();
        pressed.Clear();
        lastInput = null;
    }

    private void MarkInput()
    {
        long now = clock.GetTimestamp();
        if (lastInput is not long last || clock.GetElapsedTime(last, now) > TimeSpan.FromMinutes(5))
            AccountTime(now);
        lastInput = now;
    }

    // Split monotonic elapsed time at local hour boundaries; repeated DST hours share one display bucket.
    private void AccountTime(long end)
    {
        var elapsed = clock.GetElapsedTime(checkpoint, end);
        var until = clock.GetUtcNow();
        var cursor = until - elapsed;
        var activeUntil = lastInput is long last
            ? until - clock.GetElapsedTime(last, end) + TimeSpan.FromMinutes(5) : cursor;
        while (cursor < until)
        {
            var local = TimeZoneInfo.ConvertTime(cursor, clock.LocalTimeZone);
            var boundary = cursor.AddTicks(TimeSpan.TicksPerHour - local.TimeOfDay.Ticks % TimeSpan.TicksPerHour);
            var stop = boundary < until ? boundary : until;
            int hour = Hour(local.DateTime);
            Add(new(hour, "foreground"), (stop - cursor).TotalMilliseconds);
            var activeStop = activeUntil < stop ? activeUntil : stop;
            if (activeStop > cursor) Add(new(hour, "active"), (activeStop - cursor).TotalMilliseconds);
            cursor = stop;
        }
        checkpoint = end;
    }

    public void Edge(bool mouse, int code, bool down, Point? position = null)
    {
        if (!Active)
        {
            if (!down) pressed.Remove((mouse, code));
            return;
        }
        MarkInput();
        int hour = CurrentHour;
        var key = (mouse, code);
        if (!down)
        {
            if (pressed.Remove(key, out long start)) AddDuration(key, start, clock.GetTimestamp());
            return;
        }
        if (!pressed.TryAdd(key, clock.GetTimestamp()))
        {
            if (!mouse) Add(new(hour / 100 * 100, "repeat", code), 1);
            return;
        }
        Add(new(hour, mouse ? "clicks" : "strokes"), 1);
        Add(new(hour / 100 * 100, mouse ? "button" : "key", code), 1);
        if (mouse && position is Point point)
        {
            foreach (var monitor in Monitors)
            {
                var bounds = monitor.Bounds;
                if (!bounds.Contains(point)) continue;
                int x = (int)((long)(point.X - bounds.Left) * 64 / bounds.Width);
                int y = (int)((long)(point.Y - bounds.Top) * 36 / bounds.Height);
                Add(new(hour / 100 * 100, "grid", code, monitor.Name, y * 64 + x), 1);
                break;
            }
        }
    }

    public void Move(Point point)
    {
        if (!Active) return;
        MarkInput();
        if (lastPoint is Point previous && previous != point)
            Add(new(CurrentHour, "distance"), double.Hypot((double)point.X - previous.X, (double)point.Y - previous.Y));
        lastPoint = point;
    }

    public void Wheel(int delta)
    {
        if (!Active || delta == 0) return;
        MarkInput();
        Add(new(CurrentHour, "wheel"), Math.Abs((double)delta) / 120);
    }

    private void AddDuration((bool Mouse, int Code) key, long start, long end)
    {
        var elapsed = clock.GetElapsedTime(start, end);
        var until = clock.GetUtcNow();
        var from = until - elapsed;
        while (from < until)
        {
            var local = TimeZoneInfo.ConvertTime(from, clock.LocalTimeZone);
            var boundary = new DateTimeOffset(local.Date.AddDays(1),
                clock.LocalTimeZone.GetUtcOffset(local.Date.AddDays(1))).ToUniversalTime();
            var stop = boundary < until ? boundary : until;
            Add(new(Hour(local.Date), key.Mouse ? "buttonMs" : "keyMs", key.Code), (stop - from).TotalMilliseconds);
            from = stop;
        }
    }

    private void Checkpoint()
    {
        if (!Active) return;
        long end = clock.GetTimestamp();
        AccountTime(end);
        foreach (var key in pressed.Keys.ToArray())
        {
            AddDuration(key, pressed[key], end);
            pressed[key] = end;
        }
        long now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        if (now < sessionStart) sessionStart = now;
        if (appId == 0) coverage[sessionStart] = now;
    }

    public Batch Drain()
    {
        Checkpoint();
        var batch = new Batch(values, coverage);
        values = [];
        coverage = [];
        return batch;
    }

    public void Restore(Batch batch)
    {
        foreach (var (key, value) in batch.Values)
        {
            values.TryGetValue(key, out var current);
            values[key] = current + value;
        }
        foreach (var (start, end) in batch.Coverage)
        {
            coverage.TryGetValue(start, out long previous);
            coverage[start] = Math.Max(previous, end);
        }
    }
}
