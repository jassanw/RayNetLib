#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Runtime.InteropServices;
using RayNetLib;

if (args.Length != 1 || !Path.IsPathFullyQualified(args[0]) || !File.Exists(args[0]))
{
    throw new ArgumentException("Pass the absolute path to raylib 6.0 built with SUPPORT_CUSTOM_FRAME_CONTROL.");
}

var library = NativeLibrary.Load(args[0]);
NativeLibrary.SetDllImportResolver(typeof(Window).Assembly, (name, _, _) => name == "raylib" ? library : 0);
var swaps = Counter("RayNetTestSwaps");
var polls = Counter("RayNetTestPolls");
using var window = new Window(320, 180, "Manual frames", WindowFlags.None, FrameControl.Manual);
if (Counter("RayNetTestUrl") is { } intercepted)
{
    window.OpenUrl(new Uri("https://example.invalid/fixture"));
    if (intercepted() != 1)
    {
        throw new Exception("Unexpected URL passed to the isolated launcher.");
    }

    Console.WriteLine("Isolated URL launcher passed.");
}
Reject(window.SwapScreenBuffer);
Reject(window.PollInputEvents);
for (int i = 0; i < 3; i++)
{
    int startSwaps = swaps?.Invoke() ?? 0;
    int startPolls = polls?.Invoke() ?? 0;
    using (var frame = window.BeginFrame(i % 2 == 0 ? Color.Black : Color.White))
    {
        frame.DrawRectangle(new Rect(10, 10, 40, 40), new Color(230, 70, 30));
        Reject(window.SwapScreenBuffer);
    }
    Reject(window.PollInputEvents);
    Reject(() => window.BeginFrame(Color.White));
    window.SwapScreenBuffer();
    Reject(window.SwapScreenBuffer);
    window.WaitTime(0.005);
    window.PollInputEvents();
    Reject(window.PollInputEvents);
    if (swaps != null && polls != null)
    {
        int swapCount = swaps() - startSwaps;
        int pollCount = polls() - startPolls;
        Console.WriteLine($"Frame {i + 1} recorded {swapCount} native swaps and {pollCount} native polls.");
        if (swapCount != 1 || pollCount != 1)
        {
            throw new Exception("Manual control must run one native swap and poll per frame.");
        }
    }
}
Console.WriteLine("Three manual draw, swap and poll cycles passed.");

ReadCounter? Counter(string name) =>
    NativeLibrary.TryGetExport(library, name, out var pointer)
        ? Marshal.GetDelegateForFunctionPointer<ReadCounter>(pointer) : null;

static void Reject(Action invalid)
{
    try { invalid(); }
    catch (InvalidOperationException) { return; }
    throw new Exception("Window accepted an out-of-order manual operation.");
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate int ReadCounter();
