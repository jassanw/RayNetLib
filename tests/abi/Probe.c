#include "raylib.h"
#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
#define ABI_EXPORT __declspec(dllexport)
#else
#define ABI_EXPORT __attribute__((visibility("default")))
#endif
#if defined(_MSC_VER)
#define ABI_ALIGNOF(type) __alignof(type)
#else
#define ABI_ALIGNOF(type) _Alignof(type)
#endif

ABI_EXPORT Color abi_color(Color input)
{
    Color output = { input.a, input.b, input.g, input.r };
    return output;
}

ABI_EXPORT Vector3 abi_vector3(Vector3 input)
{
    Vector3 output = { input.z + 1, input.y + 1, input.x + 1 };
    return output;
}
