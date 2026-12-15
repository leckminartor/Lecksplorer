using System.Runtime.InteropServices;

namespace Lecksplorer.App.Infrastructure;

/// <summary>Windows taskbar progress indicator (ITaskbarList3).</summary>
public sealed class TaskbarProgress : IDisposable
{
    private readonly ITaskbarList3? _taskbar;
    private readonly IntPtr _hwnd;

    public TaskbarProgress(IntPtr hwnd)
    {
        _hwnd = hwnd;
        try
        {
            _taskbar = (ITaskbarList3)new CTaskbarList();
            _taskbar.HrInit();
        }
        catch { _taskbar = null; }
    }

    public void SetValue(ulong value, ulong maximum)
    {
        try { _taskbar?.SetProgressValue(_hwnd, value, maximum); } catch { }
    }

    public void SetState(TaskbarProgressState state)
    {
        try { _taskbar?.SetProgressState(_hwnd, state); } catch { }
    }

    public void Dispose() => SetState(TaskbarProgressState.NoProgress);

    public enum TaskbarProgressState
    {
        NoProgress = 0,
        Indeterminate = 1,
        Normal = 2,
        Error = 4,
        Paused = 8
    }

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    private class CTaskbarList { }

    [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEA84"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, TaskbarProgressState state);
    }
}
