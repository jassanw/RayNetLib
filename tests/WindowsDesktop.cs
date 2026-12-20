#!/usr/bin/env dotnet
#:property PublishAot=false
#:property TargetFramework=net11.0-windows
#:property UseWindowsForms=true
#:package RayNetLib@1.1.0

using System.Numerics;
using System.Windows.Forms;
using RayNetLib;
using Color = RayNetLib.Color;

internal static class WindowsDesktop
{
    [STAThread]
    private static void Main()
    {
        var cursor = Cursor.Position;
        try
        {
            using var window = new Window(480, 320, "RayNetLib desktop checks",
                WindowFlags.Resizable | WindowFlags.AlwaysRun);
            window.SetTargetFps(60);
            CheckWindow(window);
        }
        finally
        {
            Cursor.Position = cursor;
        }
    }

    private static void CheckWindow(Window window)
    {
        void WaitFor(Func<bool> ready, string operation)
        {
            for (int i = 0; i < 120; i++)
            {
                using (window.BeginFrame(Color.Black)) { }
                if (ready())
                {
                    return;
                }
            }

            throw new InvalidOperationException($"Timed out checking {operation}.");
        }

        window.Focus();
        WaitFor(() => window.IsFocused, "focus");
        var position = window.Position;
        int monitor = window.CurrentMonitor;
        int width = window.Width, height = window.Height;
        try
        {
            window.SetPosition((int)position.X + 8, (int)position.Y + 8);
            WaitFor(() => window.Position == position + new Vector2(8, 8), "position");
            int other = (monitor + 1) % window.MonitorCount;
            window.SetMonitor(other);
            WaitFor(() => window.CurrentMonitor == other, "monitor");
            window.SetMonitor(monitor);
            WaitFor(() => window.CurrentMonitor == monitor, "original monitor");
            Console.WriteLine($"Checked monitor {monitor} to {other} and back.");
            window.Maximize();
            WaitFor(() => window.IsMaximized, "maximize");
            window.Restore();
            WaitFor(() => !window.IsMaximized, "restore from maximized");
            window.Minimize();
            WaitFor(() => window.IsMinimized, "minimize");
            window.Restore();
            WaitFor(() => !window.IsMinimized, "restore from minimized");
            window.ToggleBorderless();
            WaitFor(() => window.HasState(WindowFlags.BorderlessWindowedMode), "borderless");
            window.ToggleBorderless();
            WaitFor(() => !window.HasState(WindowFlags.BorderlessWindowedMode), "decorated");
            var display = window.GetMonitor(monitor);
            window.SetSize(display.Width, display.Height);
            window.ToggleFullscreen();
            WaitFor(() => window.IsFullscreen, "fullscreen");
            window.ToggleFullscreen();
            WaitFor(() => !window.IsFullscreen, "windowed");
            window.Focus();
            WaitFor(() => window.IsFocused, "focus after restore");
            window.DisableCursor();
            WaitFor(() => window.IsCursorHidden, "cursor capture");
            window.EnableCursor();
            WaitFor(() => !window.IsCursorHidden, "cursor release");
            window.SetMousePosition(48, 65);
            WaitFor(() => window.MousePosition == new Vector2(48, 65), "mouse position");
        }
        finally
        {
            window.EnableCursor();
            if (window.IsFullscreen) { window.ToggleFullscreen(); }
            if (window.HasState(WindowFlags.BorderlessWindowedMode)) { window.ToggleBorderless(); }
            if (window.IsMinimized || window.IsMaximized) { window.Restore(); }
            window.SetMonitor(monitor);
            window.SetSize(width, height);
            window.SetPosition((int)position.X, (int)position.Y);
        }

        WaitFor(() => window.Width == width && window.Height == height && window.Position == position,
            "original bounds");
        Console.WriteLine("Window state, focus, position and cursor checks passed.");
    }
}
