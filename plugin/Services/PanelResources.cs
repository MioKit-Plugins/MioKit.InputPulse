using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Drawing;
using System.Drawing.Imaging;

namespace InputPulse.Services;

public sealed class PanelResources
{
    private int viewerCount;
    internal bool HasViewer => Volatile.Read(ref viewerCount) > 0;
    internal void Opened() => Interlocked.Increment(ref viewerCount);
    internal void Closed() => Interlocked.Decrement(ref viewerCount);
    internal WeakReference<TopLevel>? Window { get; set; }

    public async Task<string> ChooseExecutableAsync()
    {
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Window == null || !Window.TryGetTarget(out var panel)) return "";
            var files = await panel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择要排除的应用",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Windows 应用") { Patterns = ["*.exe"] }]
            });
            return files.FirstOrDefault()?.TryGetLocalPath() ?? "";
        });
    }

    internal static string LoadIcon(string path)
    {
        // Only local executables known to the encrypted catalog can be requested by the page.
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || !File.Exists(path)) return "";
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon == null) return "";
            using var bitmap = icon.ToBitmap();
            using var output = new MemoryStream();
            bitmap.Save(output, ImageFormat.Png);
            return "data:image/png;base64," + Convert.ToBase64String(output.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException) { return ""; }
    }
}
