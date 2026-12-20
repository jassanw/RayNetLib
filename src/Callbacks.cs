using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RayNetLib;

public enum LogLevel { All, Trace, Debug, Info, Warning, Error, Fatal, None }

public static unsafe partial class RayLog
{
    public static void SetLevel(LogLevel level)
    {
        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        NativeMethods.SetTraceLogLevel((int)level);
    }

    public static void Write(LogLevel level, string message)
    {
        CheckPlatform();
        if (level is < LogLevel.Trace or > LogLevel.Error)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        fixed (byte* format = "%s"u8)
        {
            fixed (byte* text = Utf8.Encode(message))
            {
                WriteString((int)level, format, text);
            }
        }
    }

    internal static void CheckPlatform()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            throw new PlatformNotSupportedException("The native variadic logging adapter requires Windows x64.");
        }
    }

    // Windows x64 passes these three integer/pointer arguments identically for fixed and variadic calls.
    [LibraryImport("raylib", EntryPoint = "TraceLog")]
    private static partial void WriteString(int level, byte* format, byte* message);

    [LibraryImport("ucrtbase", EntryPoint = "__stdio_common_vsprintf")]
    private static partial int Format(ulong options, byte* buffer, nuint capacity, byte* format, nint locale, nint args);

    internal static string Render(byte* format, nint args)
    {
        const int capacity = 4096;
        byte* buffer = stackalloc byte[capacity];
        int written = Format(2, buffer, capacity, format, 0, args);
        return written < 0 ? Utf8.Decode(format) :
            System.Text.Encoding.UTF8.GetString(buffer, Math.Min(written, capacity - 1));
    }
}

public delegate bool SaveBytes(string path, ReadOnlySpan<byte> bytes);

public sealed record RayCallbacks
{
    public Action<LogLevel, string>? Log { get; init; }
    public Func<string, byte[]?>? LoadData { get; init; }
    public SaveBytes? SaveData { get; init; }
    public Func<string, string?>? LoadText { get; init; }
    public Func<string, string, bool>? SaveText { get; init; }

    public CallbackRegistration Register() => new(this);
}

public sealed unsafe class CallbackRegistration : IDisposable
{
    private static readonly object Gate = new();
    private static CallbackRegistration? s_current;
    [ThreadStatic] private static bool s_inside;
    private readonly RayCallbacks _handlers;
    private int _active;
    private Exception? _failure;
    private bool _closing;

    public Exception? LastError => Volatile.Read(ref _failure);

    internal CallbackRegistration(RayCallbacks handlers)
    {
        if (handlers.Log != null)
        {
            RayLog.CheckPlatform();
        }

        _handlers = handlers;
        lock (Gate)
        {
            if (s_current != null)
            {
                throw new InvalidOperationException("raylib already has active callbacks.");
            }

            s_current = this;
            try { Bind(true); }
            catch
            {
                s_current = null;
                Bind(false);
                throw;
            }
        }
    }

    private void Bind(bool enable)
    {
        if (_handlers.LoadData != null)
        {
            NativeMethods.SetLoadFileDataCallback(enable ? &LoadData : null);
        }

        if (_handlers.LoadText != null)
        {
            NativeMethods.SetLoadFileTextCallback(enable ? &LoadText : null);
        }

        if (_handlers.SaveData != null)
        {
            NativeMethods.SetSaveFileDataCallback(enable ? &SaveData : null);
        }

        if (_handlers.SaveText != null)
        {
            NativeMethods.SetSaveFileTextCallback(enable ? &SaveText : null);
        }

        if (_handlers.Log != null)
        {
            NativeMethods.SetTraceLogCallback(enable ? (nint)(delegate* unmanaged[Cdecl]<int, byte*, nint, void>)&Log : 0);
        }
    }

    public void Dispose()
    {
        if (s_inside)
        {
            throw new InvalidOperationException("Detach callbacks outside the handler.");
        }

        lock (Gate)
        {
            if (s_current != this)
            {
                return;
            }

            _closing = true;
            Bind(false);
            while (_active != 0)
            {
                Monitor.Wait(Gate);
            }

            if (s_current == this)
            {
                s_current = null;
            }
        }
    }

    private static CallbackRegistration? Enter()
    {
        lock (Gate)
        {
            if (s_inside || s_current is not { _closing: false } current)
            {
                return null;
            }

            s_inside = true;
            current._active++;
            return current;
        }
    }

    private void Leave()
    {
        lock (Gate)
        {
            s_inside = false;
            if (--_active == 0 && _closing)
            {
                Monitor.PulseAll(Gate);
            }
        }
    }

    private static byte* Copy(ReadOnlySpan<byte> bytes)
    {
        byte* result = (byte*)NativeMethods.MemAlloc((uint)Math.Max(1, bytes.Length));
        if (result == null)
        {
            throw new OutOfMemoryException();
        }

        bytes.CopyTo(new Span<byte>(result, bytes.Length));
        return result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte* LoadData(byte* path, int* size)
    {
        *size = 0;
        if (Enter() is not { } owner)
        {
            return null;
        }

        try
        {
            var data = owner._handlers.LoadData!(Utf8.Decode(path));
            if (data == null)
            {
                return null;
            }

            var buffer = Copy(data);
            *size = data.Length;
            return buffer;
        }
        catch (Exception ex) { Volatile.Write(ref owner._failure, ex); return null; }
        finally { owner.Leave(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte* LoadText(byte* path)
    {
        if (Enter() is not { } owner)
        {
            return null;
        }

        try
        {
            var text = owner._handlers.LoadText!(Utf8.Decode(path));
            return text == null ? null : Copy(Utf8.Encode(text));
        }
        catch (Exception ex) { Volatile.Write(ref owner._failure, ex); return null; }
        finally { owner.Leave(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte SaveData(byte* path, void* data, int size)
    {
        if (Enter() is not { } owner)
        {
            return 0;
        }

        try { return owner._handlers.SaveData!(Utf8.Decode(path), new ReadOnlySpan<byte>(data, size)) ? (byte)1 : (byte)0; }
        catch (Exception ex) { Volatile.Write(ref owner._failure, ex); return 0; }
        finally { owner.Leave(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte SaveText(byte* path, byte* text)
    {
        if (Enter() is not { } owner)
        {
            return 0;
        }

        try { return owner._handlers.SaveText!(Utf8.Decode(path), Utf8.Decode(text)) ? (byte)1 : (byte)0; }
        catch (Exception ex) { Volatile.Write(ref owner._failure, ex); return 0; }
        finally { owner.Leave(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Log(int level, byte* format, nint args)
    {
        if (Enter() is not { } owner)
        {
            return;
        }

        try { owner._handlers.Log!((LogLevel)level, RayLog.Render(format, args)); }
        catch (Exception ex) { Volatile.Write(ref owner._failure, ex); }
        finally { owner.Leave(); }
    }
}
