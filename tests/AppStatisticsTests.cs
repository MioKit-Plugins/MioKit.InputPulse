using System.Drawing;
using System.Text.Json;
using InputPulse.Services;
using Xunit;

namespace InputPulse.Tests;

public sealed class AppStatisticsTests
{
    private sealed class TestClock : TimeProvider
    {
        private long elapsed;
        public override long TimestampFrequency => 1000;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override long GetTimestamp() => elapsed;
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 12, 8, 9, 59, 59, TimeSpan.Zero).AddMilliseconds(elapsed);
        public void Step(int ms) => elapsed += ms;
    }

    [Fact]
    public void ForegroundActivityAndHeldKeySplitAcrossApplicationsAndHours()
    {
        var clock = new TestClock(); var stats = new Statistics(clock);
        stats.Begin(1); stats.Edge(false, 65, true);
        clock.Step(2000); stats.Suspend(); clock.Step(100); stats.Begin(2);
        clock.Step(1000); stats.Edge(false, 65, false);
        clock.Step(600000); stats.End();
        clock.Step(5000); stats.Begin(1); clock.Step(2000); stats.End();
        var batch = stats.Drain();
        double Total(int app, string kind) => batch.Values.Where(p => p.Key.App == app && p.Key.Kind == kind).Sum(p => p.Value);
        Assert.Equal(1, Total(1, "strokes")); Assert.Equal(0, Total(2, "strokes"));
        Assert.Equal(2000, Total(1, "keyMs")); Assert.Equal(1000, Total(2, "keyMs"));
        Assert.Equal(4000, Total(1, "foreground")); Assert.Equal(2000, Total(1, "active"));
        Assert.Equal(601000, Total(2, "foreground")); Assert.Equal(301000, Total(2, "active"));
        Assert.Equal(1000, batch.Values[new(2026120809, "foreground", App: 1)]);
        Assert.Equal(3000, batch.Values[new(2026120810, "foreground", App: 1)]);
    }

    [Fact]
    public void AfterIdleNewInputDoesNotBackfillIdleTime()
    {
        var clock = new TestClock(); var stats = new Statistics(clock);
        stats.Begin(10); clock.Step(15000); stats.Wheel(120); clock.Step(420000);
        stats.Move(new Point(8, 9)); clock.Step(1000); stats.End();
        var batch = stats.Drain();
        Assert.Equal(301000, batch.Values.Where(p => p.Key.Kind == "active").Sum(p => p.Value));
        Assert.Equal(436000, batch.Values.Where(p => p.Key.Kind == "foreground").Sum(p => p.Value));
        stats.Restore(batch); Assert.All(stats.Drain().Values, p => Assert.Equal(10, p.Key.App));
    }

    [Fact]
    public void QueryFiltersAndExclusionsPreserveUnattributedHistory()
    {
        var dir = Directory.CreateTempSubdirectory("usage-filter-");
        try
        {
            using var store = new PulseStore(dir.FullName);
            var editor = new AppIdentity("CODE", "C:/APP/CODE.EXE", "CODE.EXE", "编辑器");
            var browser = new AppIdentity("EDGE", "C:/APP/EDGE.EXE", "EDGE.EXE", "浏览器");
            int a = store.Identify(editor), b = store.Identify(browser), h = Statistics.Hour(DateTime.Now);
            store.Save(new(new()
            {
                [new(h, "clicks")] = 3,
                [new(h, "clicks", App: a)] = 7,
                [new(h, "clicks", App: b)] = 11,
                [new(h, "foreground", App: a)] = 500,
                [new(h, "foreground", App: b)] = 900,
                [new(h, "grid", 257, "ONE", 6, a)] = 7,
                [new(h, "grid", 257, "TWO", 10, b)] = 11
            }, new()));
            JsonElement Page(string page, int[] ids, string screen = "ONE") => JsonSerializer.SerializeToElement(store.Page(1, page, ids, screen, true, true, "", [], null));
            double Sum(string page, int[] ids, string kind) => Page(page, ids).GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("kind").GetString() == kind).Sum(r => r.GetProperty("value").GetDouble());
            Assert.Equal(21, Sum("overview", [], "clicks")); Assert.Equal(18, Sum("overview", [a, b], "clicks")); Assert.Equal(3, Sum("overview", [0], "clicks"));
            Assert.Equal(0, Sum("overview", [], "grid")); Assert.Equal(7, Sum("mouse", [], "grid"));
            var rule = Exclusion.Create("process", "Code"); Assert.True(rule.Matches(editor)); Assert.False(rule.Matches(browser));
            store.ChangeRule(rule, true, false); Assert.Equal(7, Sum("overview", [a], "clicks"));
            store.ChangeRule(rule, true, true); Assert.Equal(14, Sum("overview", [], "clicks")); Assert.Equal(0, Sum("mouse", [a], "grid"));
            store.Enabled = true; store.Clear(); Assert.Empty(store.Catalog()); Assert.True(store.Enabled); Assert.Single(store.Rules());
            store.ChangeRule(rule, false, false); Assert.Empty(store.Rules());
        }
        finally { dir.Delete(true); }
    }
}
