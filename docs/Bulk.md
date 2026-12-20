# Bulk audio, geometry and matrix conversion

`AudioSamples.ApplyGain` multiplies a writable block in place. Use a finite gain, including negative factors for polarity inversion. The operation preserves ordinary floating point multiplication behavior, including overflow, signed zeros and NaNs. It leaves clipping to the caller. `AudioSamples.ConvertPcm16` converts signed 16-bit PCM to float by dividing by 32,768, so the endpoints are −1 and 32,767/32,768. Every PCM result is exactly representable. Source and output bytes must be disjoint. Both operations preserve interleaving. A stereo block of 256 frames has 512 samples.

```csharp
Span<float> samples = stackalloc float[4];
AudioSamples.ConvertPcm16([32767, 0, -32768, 42], samples);
AudioSamples.ApplyGain(samples, 0.5f);
```

`Transform2D.Points` applies a `Matrix3x2` with translation. `Transform2D.Directions` omits translation. The order follows [System.Numerics.Vector2](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Numerics/Vector2.cs), including platform-dependent multiply-add rounding. A destination may start at the source or be disjoint. Shifted overlaps are rejected before writing. All three out-of-place operations accept an oversized destination and leave its unused tail unchanged.

```csharp
Span<Vector2> points = [new(1, 1), new(4, 3)];
Transform2D.Points(points, Matrix3x2.CreateTranslation(2, 3), points);
int first = Collision.IndexOfContainedPoint(new Rect(0, 0, 4, 5), points);
```

The search returns the first matching index or −1. As in [raylib 6.0](https://github.com/raysan5/raylib/blob/6.0/src/rshapes.c#L2049), the left and top edges are included and the opposite edges are excluded. Empty or inverted rectangles have no hits. A NaN coordinate fails its comparison.

`Frame.DrawInstances` takes the same `Matrix4x4` span as before. The vectorized path transposes each matrix to raylib's field order. With hardware intrinsics disabled, it uses the original field mapping. The software transpose prototype lost every pair for both batch sizes on Windows x64, so the scalar path keeps the field assignments.

## Verification

Run [Bulk.cs](../benchmarks/Bulk.cs) from the repository root with the native package in the feed. It includes the wrapper sources to measure the internal conversion without a graphics context. [BulkChecks](../tests/BulkChecks.cs) also runs in the package consumer.

```powershell
dotnet build benchmarks/Bulk.cs -c Release -o artifacts/bulk
$env:DOTNET_TieredCompilation = '0'
dotnet artifacts/bulk/Bulk.dll
$env:DOTNET_EnableHWIntrinsic = '0'
dotnet artifacts/bulk/Bulk.dll
```

Use a new shell for subsequent runs. Differential checks cover lengths 0 through 65, invalid buffers, guard values, nonfinite inputs and raylib rectangle queries. They check floats bitwise except for the payload of a NaN. Instance conversion compares all bytes against the field mapping, using random bit patterns for every matrix element.

The CPU workloads compare scalar span loops for audio, `Vector2` loops for transforms, repeated `Collision.ContainsPoint` calls for a final-element hit and the former field mapping for instancing. The transform and search batches have 4,097 points. Audio uses 256 and 512 samples. Each timed run checks every output byte and rejects any managed allocation on the calling thread. It excludes audio scheduling, graphics submission, native heap use and GPU work. The existing audio callback and native lifetime tests cover separate scenarios.

## Windows results

.NET 11.0.0, SDK 11.0.100, official raylib 6.0 libraries with SHA-256 prefixes `C62606798C3F` on x64 and `24490BF2753B` on x86. Each table reports median nanoseconds per complete batch with minimum and maximum in parentheses. Each workload warms up 64 times per side, then runs six pairs with alternating order. Lower is better. The CSV records the loop count and allocated bytes for each timing sample. All samples below reported zero managed bytes.

### Windows x64

| Workload | Reference | Bulk | Faster pairs |
| --- | ---: | ---: | ---: |
| pcm256 | 499 (408 to 574) | 122 (112 to 155) | 6/6 |
| gain256 | 297 (224 to 330) | 50 (38 to 62) | 6/6 |
| pcm512 | 933 (829 to 1166) | 262 (197 to 308) | 6/6 |
| gain512 | 587 (541 to 671) | 97 (86 to 117) | 6/6 |
| points | 8015 (7395 to 8738) | 4015 (3341 to 5189) | 6/6 |
| directions | 6528 (6084 to 8465) | 3454 (3108 to 4854) | 6/6 |
| search | 77007 (46342 to 135342) | 7843 (3713 to 34201) | 6/6 |
| matrices32 | 933 (720 to 1054) | 228 (198 to 241) | 6/6 |
| matrices1024 | 23692 (22263 to 27323) | 6194 (5841 to 7353) | 6/6 |

A separate x64 run during concurrent builds had wider ranges. The bulk paths still had lower medians and won at least five of six pairs in each workload. Treat the times above as local observations. The scalar control passed identical checks. With hardware intrinsics disabled, the two matrix loops used the same conversion and had overlapping ranges. The bulk loop medians were 7.5% and 5.5% higher in that control, indicating that small differences in this environment are inconclusive.

In a separate x64 disassembly run, float gain used `vmulps`, PCM decoding used `vpmovsxwd` and `vcvtdq2ps`, and the point loop used `vfmadd231ps`. The rectangle search compared two points per step and tested `vmovmskps` output instead of crossing the native boundary for each point. The matrix loop used packed unpack instructions to reorder fields. The timing includes the span traversal and result writes. It does not isolate individual instruction costs.

### Windows x86

| Workload | Reference | Bulk | Faster pairs |
| --- | ---: | ---: | ---: |
| pcm256 | 400 (361 to 706) | 130 (122 to 146) | 6/6 |
| gain256 | 209 (198 to 245) | 38 (36 to 48) | 6/6 |
| pcm512 | 1035 (739 to 3646) | 224 (194 to 478) | 6/6 |
| gain512 | 395 (363 to 401) | 84 (81 to 108) | 6/6 |
| points | 8652 (5917 to 20077) | 6110 (5731 to 14457) | 4/6 |
| directions | 8006 (5535 to 12336) | 8145 (5708 to 9218) | 3/6 |
| search | 107740 (93990 to 242858) | 3931 (3604 to 8721) | 6/6 |
| matrices32 | 1394 (885 to 2720) | 295 (250 to 507) | 6/6 |
| matrices1024 | 80300 (33840 to 117825) | 14048 (5588 to 27023) | 6/6 |

Point and direction results on x86 are inconclusive. No speedup is claimed for these transforms or for unmeasured architectures.
