using System.Drawing;
using InputPulse.Services;
using Xunit;

namespace InputPulse.Tests;

public sealed class StatisticsTests
{
    private sealed class Clock : TimeProvider
    {
        private long elapsed;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => elapsed;
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 12, 8, 23, 59, 59, TimeSpan.Zero).AddMilliseconds(elapsed);
        public void Advance(int milliseconds) => elapsed += milliseconds;
    }

    [Fact]
    public void KeyCountsAndHeldTimeSplitAcrossMidnight()
    {
        var clock = new Clock();
        var stats = new Statistics(clock);
        stats.Begin();
        stats.Edge(false, 162, true);
        stats.Edge(false, 65, true);
        stats.Edge(false, 65, true);
        clock.Advance(2000);
        stats.Edge(false, 65, false);
        stats.End();
        var batch = stats.Drain();
        Assert.Equal(2, batch.Values[new(2026120823, "strokes")]);
        Assert.Equal(1, batch.Values[new(2026120800, "repeat", 65)]);
        foreach (int code in new[] { 65, 162 })
            foreach (int day in new[] { 2026120800, 2026120900 })
                Assert.Equal(1000, batch.Values[new(day, "keyMs", code)]);
    }

    [Fact]
    public void PauseAndDisplayChangesResetPointerAndSplitCoverage()
    {
        var clock = new Clock();
        var stats = new Statistics(clock);
        stats.Begin();
        stats.Move(new(-3, 0));
        stats.Move(new(0, 4));
        stats.Wheel(60);
        stats.Wheel(-60);
        clock.Advance(500);
        stats.End();
        clock.Advance(20000);
        stats.Move(new(300, 300));
        stats.Begin();
        stats.Move(new(100, 100));
        stats.SetMonitors([]);
        stats.Move(new(1000, 2000));
        clock.Advance(1000);
        var batch = stats.Drain();
        Assert.Equal(5, batch.Values.Single(p => p.Key.Kind == "distance").Value);
        Assert.Equal(1, batch.Values.Single(p => p.Key.Kind == "wheel").Value);
        Assert.Equal(1500, batch.Coverage.Sum(p => p.Value - p.Key));
        Assert.Equal(2, batch.Coverage.Count);
    }

    [Fact]
    public void ClicksUseDisplayLocalGridAndRetriedBatchesRetainCounts()
    {
        var stats = new Statistics(new Clock());
        stats.SetMonitors([new("left", new Rectangle(-1920, 0, 1920, 1080)), new("right", new Rectangle(0, 0, 1280, 720))]);
        stats.Begin();
        foreach (var point in new[] { new Point(-1920, 0), new Point(-1, 1079), new Point(0, 0) })
        {
            stats.Edge(true, 262, true, point);
            stats.Edge(true, 262, false);
        }
        var batch = stats.Drain();
        stats.Wheel(120);
        stats.Restore(batch);
        var values = stats.Drain().Values;
        Assert.Equal(3, values.Single(p => p.Key.Kind == "clicks").Value);
        Assert.Equal(1, values[new(2026120800, "grid", 262, "left", 2303)]);
        Assert.Equal(1, values[new(2026120800, "grid", 262, "left", 0)]);
        Assert.Equal(1, values[new(2026120800, "grid", 262, "right", 0)]);
        Assert.Equal(1, values.Single(p => p.Key.Kind == "wheel").Value);
    }
}
