#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Diagnostics;
using RayNetLib;

using var window = new Window(128, 128, "Keyboard replay");
Key[] keys = [Key.A, Key.B, Key.C, Key.D, Key.E, Key.F, Key.G, Key.H];
window.Play(new(0, EventKind.KeyDown, (int)Key.D));
const int iterations = 10000;
int expected = Run(0);
if (expected == 0)
{
    throw new Exception("No simulated key.");
}

for (int round = 0; round <= 6; round++)
{
    for (int i = 0; i < 3; i++)
    {
        int mode = (round % 2 == 0 ? i : 2 - i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        int sum = Run(mode);
        long end = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (sum != expected || allocated != 0)
        {
            throw new Exception("Changed input or allocations.");
        }

        if (round != 0)
        {
            Console.WriteLine($"keys,{round},{mode},{sum},{allocated},{Stopwatch.GetElapsedTime(start, end).TotalMicroseconds:F2}");
        }
    }
}

int Run(int mode)
{
    int sum = 0;
    Span<KeyState> states = stackalloc KeyState[keys.Length];
    for (int step = 0; step < iterations; step++)
    {
        if (mode == 1)
        {
            window.GetKeyStates(keys, states);
        }

        uint sampled = 0;
        for (int reader = 0; reader < 8; reader++)
        {
            for (int k = 0; k < keys.Length; k++)
            {
                if (mode == 2 && (sampled & (1u << k)) == 0)
                {
                    states[k] = window.GetKeyState(keys[k]);
                    sampled |= 1u << k;
                }
                var key = keys[k];
                var state = mode == 0
                    ? new KeyState(window.IsKeyDown(key), window.IsKeyPressed(key), window.IsKeyReleased(key), window.IsKeyPressedRepeat(key))
                    : states[k];
                sum += (state.Down ? 1 : 0) + (state.Pressed ? 2 : 0) + (state.Released ? 4 : 0) + (state.Repeated ? 8 : 0);
            }
        }
    }
    return sum;
}
