using System.Reflection;
using MioKit.Sdk;
using Xunit;

namespace InputPulse.Tests;

[CollectionDefinition("InputPulse SDK", DisableParallelization = true)]
public sealed class PluginEntryCollection;

[Collection("InputPulse SDK")]
public sealed class PluginEntryTests : IDisposable
{
    // The host normally supplies both SDK globals before constructing a plugin.
    private static readonly PropertyInfo StoreFactory = typeof(MioObject).Assembly
        .GetType("MioKit.Sdk.StoreFactory", throwOnError: true)!
        .GetProperty("StoreFactoryFunc", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo TextMatcher = typeof(SearchHelper)
        .GetProperty("TextMatcher", BindingFlags.Static | BindingFlags.NonPublic)!;
    private readonly object? originalFactory = StoreFactory.GetValue(null);
    private readonly object? originalMatcher = TextMatcher.GetValue(null);
    private readonly ContainsMatcher matcher = new();
    private readonly List<string?> opened = [];

    public PluginEntryTests()
    {
        Func<MioObject, DesignMioStore> factory = owner => new DesignMioStore(owner);
        StoreFactory.SetValue(null, factory);
        TextMatcher.SetValue(null, matcher);
    }

    public void Dispose()
    {
        TextMatcher.SetValue(null, originalMatcher);
        StoreFactory.SetValue(null, originalFactory);
    }

    private InputPulsePlugin CreatePlugin() => new(matcher, (page, _) =>
    {
        opened.Add(page);
        return Task.CompletedTask;
    });

    private static async Task<Results> Search(InputPulsePlugin plugin, string? text, CancellationToken ct = default)
    {
        var results = new Results();
        await plugin.SearchAsync(new SearchRequest { SearchText = text, Context = new InvocationSnapshot() }, results, ct);
        return results;
    }

    [Theory]
    [InlineData("使用统计", null)]
    [InlineData("输入统计", null)]
    [InlineData("键鼠节律", null)]
    [InlineData("键鼠统计", null)]
    [InlineData("InputPulse", null)]
    [InlineData("pULs", null)]
    [InlineData("  活动总览  ", "overview")]
    [InlineData("应用统计", "apps")]
    [InlineData("应用排行", "apps")]
    [InlineData("应用时长", "apps")]
    [InlineData("键盘统计", "keyboard")]
    [InlineData("键位热图", "keyboard")]
    [InlineData("鼠标统计", "mouse")]
    [InlineData("点击热图", "mouse")]
    [InlineData("统计设置", "settings")]
    [InlineData("应用黑名单", "settings")]
    public async Task SearchOpensOnlyTheRequestedPage(string query, string? page)
    {
        var plugin = CreatePlugin();
        var result = Assert.Single(await Search(plugin, query));
        Assert.Same(plugin, result.OwnerObject);
        Assert.True(result.MatchResult.IsSuccess);
        var highlighted = new string(result.MatchResult.MatchedIndexes.Select(i => result.Title[i]).ToArray());
        Assert.Equal(query.Trim(), highlighted, ignoreCase: true);
        Assert.False(string.IsNullOrWhiteSpace(result.Description));
        Assert.Equal(plugin.Name, result.Source);
        Assert.Empty(opened);
        await plugin.InvokeAsync(InvokeContext.FromSearchBox(result));
        Assert.Equal(page, Assert.Single(opened));
        Assert.Equal(1, plugin.GetUseCount());
        Assert.True(plugin.GetLastUseTime() > DateTime.MinValue);
    }

    [Fact]
    public async Task SharedTermsOnlyShowOneResultAndUserAliasesArePreserved()
    {
        var plugin = CreatePlugin();
        plugin.SetAliasName(["我的统计"]);
        var result = Assert.Single(await Search(plugin, "统计"));
        Assert.Contains("统计", result.Title);
        Assert.Equal(["我的统计"], plugin.GetAliasName());
        Assert.Empty(opened);
    }

    [Fact]
    public async Task AliasKeepsBuiltInSearchAndHostActions()
    {
        var plugin = CreatePlugin();
        plugin.SetAliasName(["我的仪表盘"]);
        var result = Assert.Single(await Search(plugin, "仪表盘"));
        Assert.Equal("我的仪表盘", result.Title);
        Assert.Single(await Search(plugin, "InputPulse"));
        var menu = (IResultActionProviderFeature)plugin;
        Assert.Equal<ISearchResultAction>([PinAction.Instance, AliasNameAction.Instance, HotKeyAction.Instance],
            await menu.GetActionAsync(result));
        plugin.SetIsPinned(true);
        Assert.Equal<ISearchResultAction>([CancelPinAction.Instance, AliasNameAction.Instance, HotKeyAction.Instance],
            await menu.GetActionAsync(result));
        await plugin.InvokeAsync(InvokeContext.FromSearchBox(result));
        Assert.Null(Assert.Single(opened));
    }

    [Fact]
    public async Task HostEntriesShareWindowAndAvoidCountingFixedAndRecentTwice()
    {
        var plugin = CreatePlugin();
        var presentation = ((IInvocationPresentationFeature)plugin).GetPresentation(new InvocationPresentationRequest());
        Assert.Equal(InvocationInteraction.CompleteBeforeExecution, presentation.Interaction);
        Assert.Empty(opened);
        ((IPluginMainWindowFeature)plugin).OpenPluginMainWindow();
        ((IPluginConfigWindowFeature)plugin).OpenPluginConfigWindow();
        Assert.Equal(new string?[] { null, "settings" }, opened);

        await plugin.InvokeAsync(InvokeContext.FromHotKey());
        Assert.Equal(1, plugin.GetUseCount());
        await plugin.InvokeAsync(InvokeContext.FromFixed());
        await plugin.InvokeAsync(InvokeContext.FromRecentUsed());
        Assert.Equal(1, plugin.GetUseCount());
        Assert.Equal(new string?[] { null, null, null }, opened.Skip(2));
    }

    [Fact]
    public async Task EmptyUnrelatedAndCanceledRequestsNeverOpenOrCount()
    {
        var plugin = CreatePlugin();
        foreach (var query in new[] { null, "", "   ", "天气预报" })
            Assert.Empty(await Search(plugin, query));
        var canceled = new CancellationToken(canceled: true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Search(plugin, "使用统计", canceled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            plugin.InvokeAsync(new InvokeContext { CancellationToken = canceled }));
        Assert.Empty(opened);
        Assert.Equal(0, plugin.GetUseCount());
    }

    [Fact]
    public async Task FailedOpenDoesNotCount()
    {
        var plugin = new InputPulsePlugin(matcher, (_, _) => Task.FromException(new InvalidOperationException()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.InvokeAsync(new InvokeContext()));
        Assert.Equal(0, plugin.GetUseCount());
    }

    private sealed class Results : List<SearchResult>, IWriteOnlyResultList<SearchResult>
    {
        public bool IsEmpty => Count == 0;
        List<SearchResult> IWriteOnlyResultList<SearchResult>.ToList() => [.. this];
    }

    private sealed class ContainsMatcher : ITextMatcher
    {
        public TextMatchResult Match(string text, string query, MatchOptions? options = null)
        {
            int start = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return TextMatchResult.Failure();
            var type = text.Length == query.Length ? TextMatchType.Exact : TextMatchType.Succession;
            return TextMatchResult.Success(type, Enumerable.Range(start, query.Length).Select(i => (byte)i).ToArray());
        }

        public Task<TextMatchResult> MatchAsync(string text, string query, MatchOptions? options = null) =>
            throw new InvalidOperationException("Search should match synchronously.");
        public void CacheKey(string key) { }
        public void CacheKeys(IEnumerable<string>? keys) { }
        public void ClearCache() { }
    }
}
