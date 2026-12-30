using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DvauiThemeEditor;

/// <summary>
/// Locates After Effects from its running process. This works wherever the application was
/// installed, including folders that neither the Adobe directories nor the registry describe.
/// </summary>
internal static class RunningAfterEffects
{
    internal const string ProcessName = "AfterFX";
    private const uint QueryLimitedInformation = 0x1000;

    /// <summary>
    /// One entry per running AfterFX process: its executable path, or null when Windows will not
    /// reveal it. A null entry still matters to diagnostics, because the process does block installs.
    /// </summary>
    internal static IReadOnlyList<string?> ExecutablePaths()
    {
        var paths = new List<string?>();
        foreach (var process in Process.GetProcessesByName(ProcessName))
            using (process)
                paths.Add(ExecutablePath(process.Id));
        return paths;
    }

    // Process.MainModule needs memory-read access, which is refused when After Effects runs as
    // administrator and AfterThemed does not. The limited query is still allowed in that case.
    private static string? ExecutablePath(int processId)
    {
        using var process = OpenProcess(QueryLimitedInformation, false, processId);
        if (process.IsInvalid) return null;
        var path = new StringBuilder(32768);
        var length = (uint)path.Capacity;
        return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
    }

    /// <summary>
    /// The path with junctions and substituted drives resolved. A process reports its resolved path,
    /// so an installation moved behind a junction would otherwise be listed twice.
    /// </summary>
    internal static string PhysicalPath(string path)
    {
        try
        {
            using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var resolved = new StringBuilder(32768);
            var length = GetFinalPathNameByHandle(file, resolved, (uint)resolved.Capacity, 0);
            return length > 0 && length < resolved.Capacity ? resolved.ToString() : path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return path;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref uint length);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
}
