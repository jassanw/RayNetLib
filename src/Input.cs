using System.Numerics;
using System.Text;

namespace RayNetLib;

public readonly record struct KeyState(bool Down, bool Pressed, bool Released, bool Repeated);

public sealed partial class Window
{
    public KeyState GetKeyState(Key key)
    {
        EnsureOpen();
        int index = KeyIndex(key);
        return new(NativeMethods.IsKeyDown(index), NativeMethods.IsKeyPressed(index),
            NativeMethods.IsKeyReleased(index), NativeMethods.IsKeyPressedRepeat(index));
    }

    public void GetKeyStates(ReadOnlySpan<Key> keys, Span<KeyState> destination)
    {
        EnsureOpen();
        if (destination.Length < keys.Length)
        {
            throw new ArgumentException("Provide one state per key.", nameof(destination));
        }

        for (int i = 0; i < keys.Length; i++)
        {
            destination[i] = GetKeyState(keys[i]);
        }
    }

    public bool IsKeyPressed(Key key)
    {
        EnsureOpen();
        return NativeMethods.IsKeyPressed(KeyIndex(key));
    }

    public bool IsKeyPressedRepeat(Key key)
    {
        EnsureOpen();
        return NativeMethods.IsKeyPressedRepeat(KeyIndex(key));
    }

    public bool IsKeyDown(Key key)
    {
        EnsureOpen();
        return NativeMethods.IsKeyDown(KeyIndex(key));
    }

    public bool IsKeyUp(Key key)
    {
        EnsureOpen();
        return NativeMethods.IsKeyUp(KeyIndex(key));
    }

    public bool IsKeyReleased(Key key)
    {
        EnsureOpen();
        return NativeMethods.IsKeyReleased(KeyIndex(key));
    }

    public Key ReadKey() { EnsureOpen(); return (Key)NativeMethods.GetKeyPressed(); }

    public bool TryReadCharacter(out Rune character)
    {
        EnsureOpen();
        int codepoint = NativeMethods.GetCharPressed();
        character = Rune.TryCreate(codepoint, out var rune) ? rune : Rune.ReplacementChar;
        return codepoint != 0;
    }

    public unsafe string GetKeyName(Key key)
    {
        EnsureOpen();
        return Utf8.Decode(NativeMethods.GetKeyName(KeyIndex(key)));
    }

    public void SetExitKey(Key key)
    {
        EnsureOpen();
        NativeMethods.SetExitKey(KeyIndex(key));
    }

    private static int KeyIndex(Key key) =>
        (uint)key <= (uint)Key.KbMenu ? (int)key : throw new ArgumentOutOfRangeException(nameof(key));

    public bool IsCursorHidden { get { EnsureOpen(); return NativeMethods.IsCursorHidden(); } }
    public bool IsCursorOnScreen { get { EnsureOpen(); return NativeMethods.IsCursorOnScreen(); } }
    public void ShowCursor() { EnsureOpen(); NativeMethods.ShowCursor(); }
    public void HideCursor() { EnsureOpen(); NativeMethods.HideCursor(); }
    public void EnableCursor() { EnsureOpen(); NativeMethods.EnableCursor(); }
    public void DisableCursor() { EnsureOpen(); NativeMethods.DisableCursor(); }

    public void SetCursor(MouseCursor cursor)
    {
        EnsureOpen();
        if ((uint)cursor > (uint)MouseCursor.NotAllowed)
        {
            throw new ArgumentOutOfRangeException(nameof(cursor));
        }

        NativeMethods.SetMouseCursor((int)cursor);
    }

    public int MouseX { get { EnsureOpen(); return NativeMethods.GetMouseX(); } }
    public int MouseY { get { EnsureOpen(); return NativeMethods.GetMouseY(); } }
    public Vector2 MouseDelta { get { EnsureOpen(); return NativeMethods.GetMouseDelta(); } }
    public Vector2 MouseWheel { get { EnsureOpen(); return NativeMethods.GetMouseWheelMoveV(); } }
    public float MouseWheelMove { get { EnsureOpen(); return NativeMethods.GetMouseWheelMove(); } }
    public void SetMousePosition(int x, int y) { EnsureOpen(); NativeMethods.SetMousePosition(x, y); }
    public void SetMouseOffset(int x, int y) { EnsureOpen(); NativeMethods.SetMouseOffset(x, y); }
    public void SetMouseScale(Vector2 scale) { EnsureOpen(); NativeMethods.SetMouseScale(scale.X, scale.Y); }

    public bool IsMouseButtonPressed(MouseButton button)
    {
        EnsureOpen();
        return NativeMethods.IsMouseButtonPressed(ButtonIndex(button));
    }

    public bool IsMouseButtonDown(MouseButton button)
    {
        EnsureOpen();
        return NativeMethods.IsMouseButtonDown(ButtonIndex(button));
    }

    public bool IsMouseButtonUp(MouseButton button)
    {
        EnsureOpen();
        return NativeMethods.IsMouseButtonUp(ButtonIndex(button));
    }

    public bool IsMouseButtonReleased(MouseButton button)
    {
        EnsureOpen();
        return NativeMethods.IsMouseButtonReleased(ButtonIndex(button));
    }

    private static int ButtonIndex(MouseButton button) =>
        (uint)button <= (uint)MouseButton.Back ? (int)button : throw new ArgumentOutOfRangeException(nameof(button));

    public int TouchX { get { EnsureOpen(); return NativeMethods.GetTouchX(); } }
    public int TouchY { get { EnsureOpen(); return NativeMethods.GetTouchY(); } }
    public int TouchCount { get { EnsureOpen(); return NativeMethods.GetTouchPointCount(); } }

    public (int Id, Vector2 Position) GetTouch(int index)
    {
        if ((uint)index >= (uint)TouchCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return (NativeMethods.GetTouchPointId(index), NativeMethods.GetTouchPosition(index));
    }

    public void SetGestures(Gesture gestures) { EnsureOpen(); NativeMethods.SetGesturesEnabled((uint)gestures); }
    public bool IsGestureDetected(Gesture gesture) { EnsureOpen(); return NativeMethods.IsGestureDetected((uint)gesture); }
    public Gesture LastGesture { get { EnsureOpen(); return (Gesture)NativeMethods.GetGestureDetected(); } }
    public float HoldDuration { get { EnsureOpen(); return NativeMethods.GetGestureHoldDuration(); } }
    public Vector2 DragVector { get { EnsureOpen(); return NativeMethods.GetGestureDragVector(); } }
    public float DragAngle { get { EnsureOpen(); return NativeMethods.GetGestureDragAngle(); } }
    public Vector2 PinchVector { get { EnsureOpen(); return NativeMethods.GetGesturePinchVector(); } }
    public float PinchAngle { get { EnsureOpen(); return NativeMethods.GetGesturePinchAngle(); } }

    public bool IsGamepadAvailable(int gamepad)
    {
        EnsureOpen();
        ArgumentOutOfRangeException.ThrowIfNegative(gamepad);
        return NativeMethods.IsGamepadAvailable(gamepad);
    }

    public unsafe string GetGamepadName(int gamepad)
    {
        CheckGamepad(gamepad);
        return Utf8.Decode(NativeMethods.GetGamepadName(gamepad));
    }

    public int GetGamepadAxisCount(int gamepad)
    {
        CheckGamepad(gamepad);
        return NativeMethods.GetGamepadAxisCount(gamepad);
    }

    public float GetGamepadAxis(int gamepad, GamepadAxis axis)
    {
        if ((uint)axis > (uint)GamepadAxis.RightTrigger || (int)axis >= GetGamepadAxisCount(gamepad))
        {
            throw new ArgumentOutOfRangeException(nameof(axis));
        }

        return NativeMethods.GetGamepadAxisMovement(gamepad, (int)axis);
    }

    public unsafe int SetGamepadMappings(string mappings)
    {
        EnsureOpen();
        fixed (byte* value = Utf8.Encode(mappings))
        {
            return NativeMethods.SetGamepadMappings(value);
        }
    }

    public void SetGamepadVibration(int gamepad, float leftMotor, float rightMotor, float seconds)
    {
        CheckGamepad(gamepad);
        if (!(leftMotor >= 0 && leftMotor <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(leftMotor));
        }

        if (!(rightMotor >= 0 && rightMotor <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(rightMotor));
        }

        if (!float.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        NativeMethods.SetGamepadVibration(gamepad, leftMotor, rightMotor, seconds);
    }

    public GamepadButton LastGamepadButton
    {
        get { EnsureOpen(); return (GamepadButton)NativeMethods.GetGamepadButtonPressed(); }
    }

    public bool IsGamepadButtonPressed(int gamepad, GamepadButton button)
    {
        CheckGamepad(gamepad, button);
        return NativeMethods.IsGamepadButtonPressed(gamepad, (int)button);
    }

    public bool IsGamepadButtonDown(int gamepad, GamepadButton button)
    {
        CheckGamepad(gamepad, button);
        return NativeMethods.IsGamepadButtonDown(gamepad, (int)button);
    }

    public bool IsGamepadButtonUp(int gamepad, GamepadButton button)
    {
        CheckGamepad(gamepad, button);
        return NativeMethods.IsGamepadButtonUp(gamepad, (int)button);
    }

    public bool IsGamepadButtonReleased(int gamepad, GamepadButton button)
    {
        CheckGamepad(gamepad, button);
        return NativeMethods.IsGamepadButtonReleased(gamepad, (int)button);
    }

    private void CheckGamepad(int gamepad, GamepadButton button = GamepadButton.Unknown)
    {
        if (!IsGamepadAvailable(gamepad))
        {
            throw new InvalidOperationException("Gamepad unavailable.");
        }

        if ((uint)button > (uint)GamepadButton.RightThumb)
        {
            throw new ArgumentOutOfRangeException(nameof(button));
        }
    }
}
