using System.Runtime.CompilerServices;

[assembly: DisableRuntimeMarshalling]

namespace RayNetLib;

internal static unsafe partial class NativeMethods
{
    private const string LibraryName = "raylib";
}
