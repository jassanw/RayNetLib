using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;

namespace RayNetLib;

public sealed partial class Window : IDisposable
{
    private static int s_windowOpen;

    private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;
    private nint _title;
    private ulong _frameGeneration;
    private bool _frameActive;

    public Window(int width, int height, string title)
        : this(width, height, title, WindowFlags.None) { }

    public unsafe Window(int width, int height, string title, WindowFlags flags,
        FrameControl frameControl = FrameControl.Automatic)
    {
        if (frameControl is not (FrameControl.Automatic or FrameControl.Manual))
        {
            throw new ArgumentOutOfRangeException(nameof(frameControl));
        }

        _step = frameControl == FrameControl.Manual ? ManualStep.Draw : ManualStep.Automatic;
        ArgumentException.ThrowIfNullOrEmpty(title);
        if (title.Contains('\0'))
        {
            throw new ArgumentException("The window title cannot contain NUL characters.", nameof(title));
        }

        if (Interlocked.CompareExchange(ref s_windowOpen, 1, 0) != 0)
        {
            throw new InvalidOperationException("Only one raylib window can be open at a time.");
        }

        try
        {
            // raylib keeps this pointer for the lifetime of the window.
            _title = Marshal.StringToCoTaskMemUTF8(title);
            NativeMethods.SetConfigFlags((uint)flags);
            NativeMethods.InitWindow(width, height, (byte*)_title);
            if (!NativeMethods.IsWindowReady())
            {
                throw new InvalidOperationException("raylib could not initialize the window.");
            }
        }
        catch
        {
            ReleaseWindow();
            throw;
        }
    }

    public bool ShouldClose
    {
        get
        {
            EnsureOpen();
            return NativeMethods.WindowShouldClose();
        }
    }

    public Vector2 MousePosition
    {
        get
        {
            EnsureOpen();
            return NativeMethods.GetMousePosition();
        }
    }

    public void SetTargetFps(int fps)
    {
        EnsureOpen();
        NativeMethods.SetTargetFPS(fps);
    }

    public Frame BeginFrame(Color background)
    {
        EnsureOpen();
        if (_step != ManualStep.Automatic)
        {
            EnsureManual(ManualStep.Draw);
        }

        if (_frameActive)
        {
            throw new InvalidOperationException("A frame is already active.");
        }

        NativeMethods.BeginDrawing();
        _frameGeneration = unchecked(_frameGeneration + 1);
        _frameActive = true;

        try
        {
            NativeMethods.ClearBackground(background);
            return new Frame(this, _frameGeneration);
        }
        catch
        {
            EndFrame(_frameGeneration);
            throw;
        }
    }

    public void Dispose()
    {
        EnsureOwnerThread();
        if (_title == 0)
        {
            return;
        }

        try
        {
            try
            {
                EndFrame(_frameGeneration);
                _resources.DisposeAll();
            }
            finally
            {
                NativeMethods.CloseWindow();
            }
        }
        finally
        {
            ReleaseWindow();
        }
    }

    internal void EnsureFrameActive(ulong generation)
    {
        EnsureOpen();
        if (!_frameActive || generation != _frameGeneration)
        {
            throw new InvalidOperationException("The frame is no longer active.");
        }
    }

    internal void EndFrame(ulong generation)
    {
        EnsureOwnerThread();
        if (_frameActive && generation == _frameGeneration)
        {
            while (_depth > 0)
            {
                PopMode();
            }

            _frameActive = false;
            NativeMethods.EndDrawing();
            if (_step != ManualStep.Automatic)
            {
                _step = ManualStep.Swap;
            }
        }
    }

    internal void EnsureOpen()
    {
        EnsureOwnerThread();
        ObjectDisposedException.ThrowIf(_title == 0, this);
    }

    private void EnsureOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
        {
            throw new InvalidOperationException("The window can only be used on the thread that created it.");
        }
    }

    private void ReleaseWindow()
    {
        Marshal.FreeCoTaskMem(_title);
        _title = 0;
        Volatile.Write(ref s_windowOpen, 0);
    }
}
