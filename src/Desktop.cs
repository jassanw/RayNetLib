using System.Numerics;
using System.Runtime.InteropServices;

namespace RayNetLib;

public readonly record struct MonitorInfo(int Index, string Name, Vector2 Position,
    int Width, int Height, int WidthMillimeters, int HeightMillimeters, int RefreshRate);

public enum FrameControl
{
    Automatic,
    /// <summary>Requires a raylib build with SUPPORT_CUSTOM_FRAME_CONTROL enabled.</summary>
    Manual
}

public sealed partial class Window
{
    private ManualStep _step;
    private enum ManualStep { Automatic, Draw, Swap, Poll }

    public bool IsFullscreen { get { EnsureOpen(); return NativeMethods.IsWindowFullscreen(); } }
    public bool IsHidden { get { EnsureOpen(); return NativeMethods.IsWindowHidden(); } }
    public bool IsMinimized { get { EnsureOpen(); return NativeMethods.IsWindowMinimized(); } }
    public bool IsMaximized { get { EnsureOpen(); return NativeMethods.IsWindowMaximized(); } }
    public bool IsFocused { get { EnsureOpen(); return NativeMethods.IsWindowFocused(); } }
    public bool IsResized { get { EnsureOpen(); return NativeMethods.IsWindowResized(); } }
    public int Width { get { EnsureOpen(); return NativeMethods.GetScreenWidth(); } }
    public int Height { get { EnsureOpen(); return NativeMethods.GetScreenHeight(); } }
    public int RenderWidth { get { EnsureOpen(); return NativeMethods.GetRenderWidth(); } }
    public int RenderHeight { get { EnsureOpen(); return NativeMethods.GetRenderHeight(); } }
    public Vector2 Position { get { EnsureOpen(); return NativeMethods.GetWindowPosition(); } }
    public Vector2 DpiScale { get { EnsureOpen(); return NativeMethods.GetWindowScaleDPI(); } }
    public int MonitorCount { get { EnsureOpen(); return NativeMethods.GetMonitorCount(); } }
    public int CurrentMonitor { get { EnsureOpen(); return NativeMethods.GetCurrentMonitor(); } }
    public unsafe nint Handle { get { EnsureOpen(); return (nint)NativeMethods.GetWindowHandle(); } }
    public float FrameTime { get { EnsureOpen(); return NativeMethods.GetFrameTime(); } }
    public double Time { get { EnsureOpen(); return NativeMethods.GetTime(); } }
    public int Fps { get { EnsureOpen(); return NativeMethods.GetFPS(); } }

    public bool HasState(WindowFlags flags) { EnsureOpen(); return NativeMethods.IsWindowState((uint)flags); }
    public void SetState(WindowFlags flags) { EnsureOpen(); NativeMethods.SetWindowState((uint)flags); }
    public void ClearState(WindowFlags flags) { EnsureOpen(); NativeMethods.ClearWindowState((uint)flags); }
    public void ToggleFullscreen() { EnsureOpen(); NativeMethods.ToggleFullscreen(); }
    public void ToggleBorderless() { EnsureOpen(); NativeMethods.ToggleBorderlessWindowed(); }
    public void Maximize() { EnsureOpen(); NativeMethods.MaximizeWindow(); }
    public void Minimize() { EnsureOpen(); NativeMethods.MinimizeWindow(); }
    public void Restore() { EnsureOpen(); NativeMethods.RestoreWindow(); }
    public void Focus() { EnsureOpen(); NativeMethods.SetWindowFocused(); }
    public void SetPosition(int x, int y) { EnsureOpen(); NativeMethods.SetWindowPosition(x, y); }
    public void SetMinSize(int width, int height) { EnsureOpen(); NativeMethods.SetWindowMinSize(width, height); }
    public void SetMaxSize(int width, int height) { EnsureOpen(); NativeMethods.SetWindowMaxSize(width, height); }

    public void SetSize(int width, int height)
    {
        EnsureOpen();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        NativeMethods.SetWindowSize(width, height);
    }

    public void SetOpacity(float opacity)
    {
        EnsureOpen();
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(opacity));
        }

        NativeMethods.SetWindowOpacity(opacity);
    }

    public unsafe void SetTitle(string title)
    {
        EnsureOpen();
        ArgumentException.ThrowIfNullOrEmpty(title);
        if (title.Contains('\0'))
        {
            throw new ArgumentException("The title cannot contain NUL characters.", nameof(title));
        }

        var next = Marshal.StringToCoTaskMemUTF8(title);
        try
        {
            NativeMethods.SetWindowTitle((byte*)next);
        }
        catch
        {
            Marshal.FreeCoTaskMem(next);
            throw;
        }
        Marshal.FreeCoTaskMem(_title);
        _title = next;
    }

    public void SetMonitor(int index)
    {
        if ((uint)index >= (uint)MonitorCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        NativeMethods.SetWindowMonitor(index);
    }

    public unsafe MonitorInfo GetMonitor(int index)
    {
        if ((uint)index >= (uint)MonitorCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return new(index, Utf8.Decode(NativeMethods.GetMonitorName(index)), NativeMethods.GetMonitorPosition(index),
            NativeMethods.GetMonitorWidth(index), NativeMethods.GetMonitorHeight(index),
            NativeMethods.GetMonitorPhysicalWidth(index), NativeMethods.GetMonitorPhysicalHeight(index),
            NativeMethods.GetMonitorRefreshRate(index));
    }

    public unsafe string ClipboardText
    {
        get { EnsureOpen(); return Utf8.Decode(NativeMethods.GetClipboardText()); }
        set
        {
            EnsureOpen();
            fixed (byte* text = Utf8.Encode(value))
            {
                NativeMethods.SetClipboardText(text);
            }
        }
    }

    public void SetEventWaiting(bool enabled)
    {
        EnsureOpen();
        if (enabled)
        {
            NativeMethods.EnableEventWaiting();
        }
        else
        {
            NativeMethods.DisableEventWaiting();
        }
    }

    public void SwapScreenBuffer()
    {
        EnsureManual(ManualStep.Swap);
        NativeMethods.SwapScreenBuffer();
        _step = ManualStep.Poll;
    }

    public void PollInputEvents()
    {
        EnsureManual(ManualStep.Poll);
        NativeMethods.PollInputEvents();
        _step = ManualStep.Draw;
    }

    public void WaitTime(double seconds)
    {
        EnsureOpen();
        if (!double.IsFinite(seconds) || seconds < 0 || seconds > int.MaxValue / 1000.0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        NativeMethods.WaitTime(seconds);
    }

    private void EnsureManual(ManualStep step)
    {
        EnsureOpen();
        if (_frameActive || _step != step)
        {
            throw new InvalidOperationException("Manual control requires a custom build and one draw, swap and poll in order.");
        }
    }
}
