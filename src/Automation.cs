using System.Globalization;
using System.Runtime.InteropServices;
using N = RayNetLib.Interop;

namespace RayNetLib;

public enum EventKind
{
    KeyUp = 1, KeyDown, KeyPressed, KeyReleased, MouseButtonUp, MouseButtonDown,
    MousePosition, MouseWheel, GamepadConnect, GamepadDisconnect, GamepadButtonUp,
    GamepadButtonDown, GamepadAxis, TouchUp, TouchDown, TouchPosition, Gesture,
    Close, Maximize, Minimize, Resize, Screenshot, TargetFps
}

public readonly record struct InputEvent(uint Frame, EventKind Kind, int A, int B = 0, int C = 0, int D = 0)
{
    internal unsafe N.AutomationEvent Native
    {
        get
        {
            bool valid = Kind switch
            {
                EventKind.KeyUp or EventKind.KeyDown or EventKind.KeyPressed or EventKind.KeyReleased => (uint)A < 512,
                EventKind.MouseButtonUp or EventKind.MouseButtonDown => (uint)A < 8,
                EventKind.GamepadConnect or EventKind.GamepadDisconnect => (uint)A < 4,
                EventKind.GamepadButtonUp or EventKind.GamepadButtonDown => (uint)A < 4 && (uint)B < 32,
                EventKind.GamepadAxis => (uint)A < 4 && (uint)B < 8,
                EventKind.TouchUp or EventKind.TouchDown or EventKind.TouchPosition => (uint)A < 8,
                EventKind.Resize => A > 0 && B > 0,
                EventKind.TargetFps => A >= 0,
                _ => Enum.IsDefined(Kind)
            };
            if (!valid)
            {
                throw new ArgumentOutOfRangeException(nameof(Kind), "Invalid automation event or device index.");
            }

            var result = new N.AutomationEvent { frame = Frame, type = (uint)Kind };
            result.@params[0] = A;
            result.@params[1] = B;
            result.@params[2] = C;
            result.@params[3] = D;
            return result;
        }
    }
}

public sealed unsafe class EventList : IDisposable
{
    private readonly Window _owner;
    private N.AutomationEventList* _list;

    public EventList(Window window)
    {
        window.EnsureOpen();
        _owner = window;
        _list = (N.AutomationEventList*)NativeMemory.Alloc((nuint)sizeof(N.AutomationEventList));
        *_list = NativeMethods.LoadAutomationEventList(null);
        if (_list->events == null)
        {
            NativeMemory.Free(_list);
            throw new NotSupportedException("Automation events are unavailable.");
        }
        window.Track(this);
    }

    public int Count => checked((int)Handle->count);

    private N.AutomationEventList* Handle
    {
        get
        {
            _owner.EnsureOpen();
            ObjectDisposedException.ThrowIf(_list == null, this);
            return _list;
        }
    }

    public InputEvent this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            var item = _list->events[index];
            return new(item.frame, (EventKind)item.type, item.@params[0], item.@params[1], item.@params[2], item.@params[3]);
        }
    }

    public void Add(InputEvent item)
    {
        var list = Handle;
        if (list->count >= list->capacity)
        {
            throw new InvalidOperationException("The event list is full.");
        }

        list->events[list->count] = item.Native;
        list->count++;
    }

    public static EventList Load(Window window, string path)
    {
        var list = new EventList(window);
        try
        {
            foreach (string line in File.ReadLines(path))
            {
                if (!line.StartsWith("e ", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length < 7)
                {
                    throw new InvalidDataException("Incomplete automation event.");
                }

                int Read(int i) => int.Parse(fields[i], CultureInfo.InvariantCulture);
                list.Add(new(uint.Parse(fields[1], CultureInfo.InvariantCulture), (EventKind)Read(2),
                    Read(3), Read(4), Read(5), Read(6)));
            }
            return list;
        }
        catch
        {
            list.Dispose();
            throw;
        }
    }

    public void Export(string path)
    {
        fixed (byte* name = Utf8.Encode(path))
        {
            if (!NativeMethods.ExportAutomationEventList(*Handle, name))
            {
                throw new IOException("Unable to export events.");
            }
        }
    }

    public void StartRecording(int baseFrame = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(baseFrame);
        var list = Handle;
        if (_owner.Recording != null)
        {
            throw new InvalidOperationException("Already recording events.");
        }

        NativeMethods.SetAutomationEventList(list);
        NativeMethods.SetAutomationEventBaseFrame(baseFrame);
        NativeMethods.StartAutomationEventRecording();
        _owner.Recording = this;
    }

    public void StopRecording()
    {
        _owner.EnsureOpen();
        if (_owner.Recording != this)
        {
            return;
        }

        NativeMethods.StopAutomationEventRecording();
        NativeMethods.SetAutomationEventList(null);
        _owner.Recording = null;
    }

    public void Dispose()
    {
        if (_list == null)
        {
            return;
        }

        StopRecording();
        NativeMethods.UnloadAutomationEventList(*_list);
        NativeMemory.Free(_list);
        _list = null;
        _owner.Untrack(this);
    }
}

public sealed partial class Window
{
    internal EventList? Recording { get; set; }

    public void Play(InputEvent item)
    {
        EnsureOpen();
        if (Recording != null)
        {
            throw new InvalidOperationException("Stop recording before replay.");
        }

        NativeMethods.PlayAutomationEvent(item.Native);
    }

    public unsafe void OpenUrl(Uri url)
    {
        EnsureOpen();
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https") ||
            url.AbsoluteUri.AsSpan().ContainsAny("'\"&|<>$()!%^\u0060\\;"))
        {
            throw new ArgumentException("Use a plain absolute HTTP or HTTPS URL without shell metacharacters.", nameof(url));
        }

        fixed (byte* name = Utf8.Encode(url.AbsoluteUri))
        {
            NativeMethods.OpenURL(name);
        }
    }
}
