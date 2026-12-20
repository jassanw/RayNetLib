#include <crtdbg.h>

#if !defined(_DEBUG) || defined(_DLL)
#error The heap probe requires the static debug CRT (/MTd).
#endif

__declspec(dllexport) size_t RayNetHeapSnapshot(size_t *bytes)
{
    _CrtMemState state;
    _CrtMemCheckpoint(&state);
    *bytes = state.lSizes[_NORMAL_BLOCK];
    return state.lCounts[_NORMAL_BLOCK];
}
