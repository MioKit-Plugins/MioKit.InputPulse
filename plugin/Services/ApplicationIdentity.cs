using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace InputPulse.Services;

internal sealed record AppIdentity(string Key, string Path, string Process, string Name);
internal sealed record Exclusion(string Kind, string Value)
{
    public bool Matches(AppIdentity app) => string.Equals(Value, Kind switch
    {
        "app" => app.Key,
        "path" => app.Path,
        "process" => app.Process,
        _ => null
    }, StringComparison.OrdinalIgnoreCase);

    public static Exclusion Create(string kind, string value)
    {
        value = value.Trim();
        if (value.Length is 0 or > 32767) throw new ArgumentException("请输入程序路径或进程名。");
        if (kind == "path" && System.IO.Path.IsPathFullyQualified(value) && value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return new(kind, System.IO.Path.GetFullPath(value).ToUpperInvariant());
        if (kind == "process" && value.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0)
        {
            if (!value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) value += ".exe";
            return new(kind, value.ToUpperInvariant());
        }
        if (kind == "app") return new(kind, value.ToUpperInvariant());
        throw new ArgumentException("请输入有效的 .exe 路径或精确进程名。");
    }
}

// Used only by the single foreground-resolution worker.
internal sealed class ApplicationIdentity
{
    private readonly Dictionary<(uint Pid, long Start), AppIdentity> cache = [];
    private readonly Queue<(uint, long)> order = new();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint rights, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder buffer, ref int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(SafeProcessHandle process, ref uint length, StringBuilder? name);

    public AppIdentity? Resolve(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out uint pid) == 0) return null;
        using var process = OpenProcess(0x1000, false, pid);
        if (process.IsInvalid || !GetProcessTimes(process, out long created, out _, out _, out _)) return null;
        var token = (pid, created);
        if (cache.TryGetValue(token, out var hit)) return hit;
        var pathBuffer = new StringBuilder(32768);
        int size = pathBuffer.Capacity;
        if (!QueryFullProcessImageName(process, 0, pathBuffer, ref size)) return null;
        string path = Path.GetFullPath(pathBuffer.ToString());
        string exe = Path.GetFileName(path);
        string key = path;
        uint length = 0;
        if (GetApplicationUserModelId(process, ref length, null) == 122 && length is > 0 and <= 1024)
        {
            var aumid = new StringBuilder((int)length);
            if (GetApplicationUserModelId(process, ref length, aumid) == 0) key = "aumid:" + aumid;
        }
        // A broker process alone is not enough to identify a packaged window.
        if (key == path && exe.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return null;
        var name = Path.GetFileNameWithoutExtension(exe);
        try { name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } label ? label : name; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
        var app = new AppIdentity(key.ToUpperInvariant(), path.ToUpperInvariant(), exe.ToUpperInvariant(), name);
        if (cache.Count >= 256) cache.Remove(order.Dequeue());
        order.Enqueue(token); cache.Add(token, app);
        return app;
    }
}
