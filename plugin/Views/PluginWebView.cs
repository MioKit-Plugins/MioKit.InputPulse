using Avalonia;
using InputPulse.Services;
using Avalonia.Interactivity;
using Microsoft.Web.WebView2.Core;
using MioKit.Webview2;

namespace InputPulse.Views;

public sealed class PluginWebView : UserControl
{
    private readonly IPluginContext _context;
    private readonly IServiceCollection _bridgeServices;
    private readonly IServiceProvider _pluginServices;
    private readonly MioWebview2 _webView;
    private bool _unloaded;
    private readonly PanelResources _panel;
    private string? _pendingPage;
    private bool _pageReady;

    public PluginWebView(IPluginContext context, IServiceCollection bridgeServices, IServiceProvider pluginServices, PanelResources panel)
    {
        _panel = panel;
        _context = context;
        _bridgeServices = bridgeServices;
        _pluginServices = pluginServices;
        _webView = new MioWebview2();
        Content = _webView;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    internal void OpenPage(string page)
    {
        // The first request can arrive before Loaded or while the bridge is starting.
        if (_unloaded) return;
        if (!_pageReady)
        {
            _pendingPage = page;
            return;
        }

        // MioWebview2 maps file:// to a virtual host and drops the original fragment.
        // Navigate on the mapped document to retain Vue state and the bridge.
        var browser = _webView.CoreWebView2!;
        var target = new UriBuilder(browser.Source) { Fragment = "/" + page }.Uri.AbsoluteUri;
        if (browser.Source != target) browser.Navigate(target);
    }

    private void OnPageReady(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
    {
        if (_unloaded) return;
        _webView.CoreWebView2!.DOMContentLoaded -= OnPageReady;
        _pageReady = true;
        if (_pendingPage is not null) OpenPage(_pendingPage);
        _pendingPage = null;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        _panel.Opened();
        try
        {
            if (TopLevel.GetTopLevel(this) is { } top) _panel.Window = new(top);
            var index = GetPageUri();
            await _webView.InitializeBridgeAsync(_bridgeServices, _pluginServices);
            if (_unloaded) return;
            _webView.CoreWebView2!.DOMContentLoaded += OnPageReady;
            _webView.Source = index;
        }
        catch (OperationCanceledException) when (_unloaded)
        {
        }
        catch (Exception exception)
        {
            _context.Logger.Error(exception, "WebView2 页面加载失败");
            if (!_unloaded)
                Content = new TextBlock { Text = "WebView2 页面加载失败，请查看插件日志。", Margin = new Thickness(24) };
        }
    }

    private async void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _unloaded = true;
        _panel.Closed();
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        try
        {
            if (_webView.CoreWebView2 is { } browser)
                browser.DOMContentLoaded -= OnPageReady;
            await _webView.StopAsync();
        }
        catch (Exception exception)
        {
            _context.Logger.Warning(exception, "WebView2 关闭失败");
        }
    }

    private Uri GetPageUri()
    {
        var indexHtml = Path.GetFullPath(Path.Combine(_context.PluginPath, "ui", "dist", "index.html"));
        if (File.Exists(indexHtml))
            return new Uri(indexHtml);

        throw new FileNotFoundException("未找到插件的 WebView2 入口页面。", indexHtml);
    }
}
