using Avalonia.Threading;
using InputPulse.Views;

namespace InputPulse;

[EavType(InputPulseConst.PluginTypeId)]
[NodePalette("使用统计")]
public sealed class InputPulsePlugin : PluginBase, IPluginMainWindowFeature, IPluginConfigWindowFeature,
    ISearchableFeature, IInvokeFeature, IInvocationPresentationFeature, IAliasNameFeature,
    IHotkeyFeature, IPinnedFeature, IUseFeature, IResultActionProviderFeature
{
    // Built-in shortcuts stay separate from the user's editable aliases.
    private sealed record Shortcut(string Title, string? Page = null);
    private static readonly Shortcut[] Shortcuts =
    [
        new("InputPulse"), new("输入统计"), new("键鼠统计"), new("键鼠节律"), new("活动总览", "overview"),
        new("应用统计", "apps"), new("应用排行", "apps"), new("应用时长", "apps"),
        new("键盘统计", "keyboard"), new("键位热图", "keyboard"),
        new("鼠标统计", "mouse"), new("点击热图", "mouse"),
        new("统计设置", "settings"), new("应用黑名单", "settings")
    ];

    private readonly Func<string?, CancellationToken, Task> _openWindowAsync;
    private ITextMatcher _matcher = null!;

    public InputPulsePlugin() : base(InputPulseConst.PluginId)
    {
        _openWindowAsync = ShowWindowAsync;
        Name = "使用统计";
        Description = "查看应用前台与活跃时长、键位热图和鼠标点击分布";
        PreloadPropertySource =
        [
            ..PreloadPropertySource,
            AliasNameExtension.AliasNameProperty,
            HotkeyExtension.HotkeyProperty,
            PinnedExtension.IsPinnedProperty,
            PinnedExtension.PinnedOrderProperty,
            RecentExtension.UseCountProperty,
            RecentExtension.LastUseTimeProperty
        ];
    }

    internal InputPulsePlugin(ITextMatcher matcher, Func<string?, CancellationToken, Task> openWindowAsync)
        : this()
    {
        _matcher = matcher;
        _openWindowAsync = openWindowAsync;
    }

    public override Guid MioType => InputPulseConst.PluginType;

    protected override Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _matcher = Context.GetRequiredService<ITextMatcher>();
        return Task.CompletedTask;
    }

    protected override Task StopCoreAsync(CancellationToken cancellationToken) =>
        WindowManager.CloseWindowsByOwnerIdAsync(Id);

    public ValueTask SearchAsync(SearchRequest request, IWriteOnlyResultList<SearchResult> results,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var query = request.SearchText?.Trim();
        if (request.IsEmptySearchText || string.IsNullOrEmpty(query)) return ValueTask.CompletedTask;

        Shortcut? shortcut = null;
        if (!this.TryMatch(query, out var match, out var title))
        {
            foreach (var candidate in Shortcuts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var hit = _matcher.Match(candidate.Title, query);
                if (!hit.IsSuccess) continue;
                shortcut = candidate;
                title = candidate.Title;
                match = hit;
                break;
            }
            if (shortcut is null) return ValueTask.CompletedTask;
        }

        results.Add(new SearchResult(request, this)
        {
            Title = title,
            Description = shortcut?.Page switch
            {
                "apps" => "按前台时长、活跃时长或键鼠次数查看应用排行",
                "keyboard" => "查看键位热图、敲击次数和按住时长",
                "mouse" => "查看点击热图、按键分布、移动距离和滚动量",
                "settings" => "管理应用黑名单或清空统计历史",
                _ => Description
            },
            MatchResult = match!.Value,
            Source = Name,
            Payload = shortcut
        });
        return ValueTask.CompletedTask;
    }

    public ValueTask<IEnumerable<ISearchResultAction>> GetActionAsync(SearchResult searchResult) =>
        ValueTask.FromResult<IEnumerable<ISearchResultAction>>(
        [
            this.GetIsPinned() == true ? CancelPinAction.Instance : PinAction.Instance,
            AliasNameAction.Instance,
            HotKeyAction.Instance
        ]);

    public InvocationPresentation GetPresentation(InvocationPresentationRequest request) =>
        new() { Interaction = InvocationInteraction.CompleteBeforeExecution };

    public async Task InvokeAsync(InvokeContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        var shortcut = context.SearchResult?.Payload as Shortcut;
        await _openWindowAsync(shortcut?.Page, context.CancellationToken).ConfigureAwait(false);

        // The host already counts launches from the pinned and recent sections.
        if (context.Source is not (InvokeSource.Fixed or InvokeSource.RecentUsed))
            await this.IncreaseAsync().ConfigureAwait(false);
    }

    public void OpenPluginMainWindow() => _ = OpenFromManagerAsync(null);
    public void OpenPluginConfigWindow() => _ = OpenFromManagerAsync("settings");

    private async Task OpenFromManagerAsync(string? page)
    {
        try
        {
            await _openWindowAsync(page, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Context.Logger.Error(ex, "无法打开使用统计窗口");
        }
    }

    private async Task ShowWindowAsync(string? page, CancellationToken cancellationToken)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var window = WindowManager.ShowUniqueWindow<InputPulseWindow>(Id, Id, new WindowLifecycleActions<InputPulseWindow>
            {
                OnCreated = created => created.Content = Context.GetRequiredService<PluginWebView>()
            });
            if (page is not null && window.Content is PluginWebView view)
                view.OpenPage(page);
        }, DispatcherPriority.Normal, cancellationToken);
    }
}
