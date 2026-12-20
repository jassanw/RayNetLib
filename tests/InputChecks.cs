using System.Numerics;
using System.Runtime.CompilerServices;
using RayNetLib;

public static class InputChecks
{
    public static void Windowed(Window window)
    {
        var monitor = window.GetMonitor(window.CurrentMonitor);
        Check(monitor.WidthMillimeters >= 0 && monitor.HeightMillimeters >= 0 && monitor.RefreshRate >= 0);
        Check(float.IsFinite(monitor.Position.X + monitor.Position.Y) && monitor.Name != null);
        Check(window.Handle != 0 && window.DpiScale.X > 0 && window.DpiScale.Y > 0);
        Check(float.IsFinite(window.Position.X + window.Position.Y));
        Check(!(window.IsFullscreen || window.IsHidden || window.IsMinimized || window.IsMaximized));
        _ = window.IsFocused;
        _ = window.IsResized;
        window.SetState(WindowFlags.AlwaysRun);
        Check(window.HasState(WindowFlags.AlwaysRun));
        window.ClearState(WindowFlags.AlwaysRun);
        Check(!window.HasState(WindowFlags.AlwaysRun));
        window.SetEventWaiting(true);
        window.SetEventWaiting(false);
        window.SetOpacity(1);
        window.SetMinSize(64, 64);
        window.SetMaxSize(2048, 2048);
        Check(window.Time >= 0 && window.FrameTime >= 0 && window.Fps >= 0);

        window.SetExitKey(Key.Escape);
        window.Play(new(0, EventKind.KeyDown, (int)Key.B));
        Check(window.IsKeyDown(Key.B) && !window.IsKeyUp(Key.B));
        Check(!window.IsKeyPressedRepeat(Key.B));
        // The backend can return no display name for a key or layout.
        string name = window.GetKeyName(Key.B);
        Check(!name.Contains('\0') && name == window.GetKeyName(Key.B));
        Console.WriteLine($"Key B display name: {(name.Length == 0 ? "(unavailable)" : name)}");
        Check(window.IsKeyPressed(Key.B));
        Span<KeyState> states = stackalloc KeyState[3];
        window.GetKeyStates([Key.B, Key.A, Key.B], states);
        Check(states[0] == new KeyState(true, true, false, false));
        Check(states[1] == window.GetKeyState(Key.A) && states[2] == states[0]);
        try
        {
            window.GetKeyStates([Key.B], []);
            throw new Exception("Accepted a short key state destination.");
        }
        catch (ArgumentException) { }
        bool found = false;
        for (int i = 0; i < 32; i++)
        {
            if (window.ReadKey() == Key.B) { found = true; break; }
        }

        Check(found);
        _ = window.TryReadCharacter(out _);
        window.Play(new(0, EventKind.KeyUp, (int)Key.B));
        Check(window.IsKeyUp(Key.B));
        var released = window.GetKeyState(Key.B);
        Check(states[0].Down && !released.Down && released.Released == window.IsKeyReleased(Key.B));
        using (var frame = window.BeginFrame(Color.Black)) { }
        Check(!window.GetKeyState(Key.B).Pressed && states[0].Pressed);
        window.SetCursor(MouseCursor.Default);
        _ = window.IsCursorOnScreen;
        window.HideCursor();
        try { Check(window.IsCursorHidden); }
        finally { window.ShowCursor(); }
        Check(!window.IsCursorHidden);
        window.Play(new(0, EventKind.MousePosition, 11, 13));
        window.SetMouseOffset(2, -1);
        window.SetMouseScale(new(2, 3));
        Check(window.MousePosition == new Vector2(26, 36) && window.MouseX == 26 && window.MouseY == 36);
        Check(float.IsFinite(window.MouseDelta.Length()));
        window.SetMouseScale(Vector2.One);
        window.SetMouseOffset(0, 0);
        const MouseButton button = MouseButton.Middle;
        window.Play(new(0, EventKind.MouseButtonDown, (int)button));
        Check(window.IsMouseButtonDown(button));
        _ = window.IsMouseButtonPressed(button);
        window.Play(new(0, EventKind.MouseButtonUp, (int)button));
        Check(window.IsMouseButtonUp(button));
        _ = window.IsMouseButtonReleased(button);

        window.Play(new(0, EventKind.MouseWheel, 2, 4));
        Check(window.MouseWheel == new Vector2(2, 4) && window.MouseWheelMove == 4);
        Check(window.TouchCount >= 0);
        _ = window.TouchX;
        _ = window.TouchY;
        window.SetGestures(Gesture.Tap);
        window.Play(new(0, EventKind.Gesture, (int)Gesture.Tap));
        Check(window.LastGesture == Gesture.Tap && window.IsGestureDetected(Gesture.Tap));
        Check(float.IsFinite(window.DragAngle + window.PinchAngle + window.HoldDuration));
        Check(float.IsFinite(window.DragVector.Length() + window.PinchVector.Length()));
        window.SetGestures((Gesture)1023);

        const int pad = 3;
        if (!window.IsGamepadAvailable(pad))
        {
            const GamepadButton face = GamepadButton.RightFaceDown;
            window.Play(new(0, EventKind.GamepadConnect, pad));
            try
            {
                Check(window.IsGamepadAvailable(pad));
                Check(window.GetGamepadName(pad) != null && window.GetGamepadAxisCount(pad) >= 0);
                window.Play(new(0, EventKind.GamepadButtonDown, pad, (int)face));
                Check(window.IsGamepadButtonDown(pad, face) && window.IsGamepadButtonPressed(pad, face));
                _ = window.LastGamepadButton;
                window.Play(new(0, EventKind.GamepadButtonUp, pad, (int)face));
                Check(window.IsGamepadButtonUp(pad, face) && !window.IsGamepadButtonReleased(pad, face));
            }
            finally { window.Play(new(0, EventKind.GamepadDisconnect, pad)); }
            Check(!window.IsGamepadAvailable(pad));
            Console.WriteLine("Simulated gamepad button checks passed.");
        }
        Console.WriteLine("Window, keyboard, mouse and gesture replay checks passed.");
    }

    private static void Check(bool success, [CallerArgumentExpression(nameof(success))] string? expression = null)
    {
        if (!success)
        {
            throw new Exception($"Input check failed: {expression}");
        }
    }
}
