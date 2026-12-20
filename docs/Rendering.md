# RayNetLib 1.1 rendering measurements

Submitting 1,440 small RGBA8 updates took **13.9% less CPU time for packed tiles** and **15.8% less for strided tiles** than RayNetLib 1.0.0. Both paths were faster in all 12 pairs. Time through readback changed by less than 0.5% for these workloads. The frame probe showed no repeatable speedup.

## Setup

Windows x64 build 26300, Ryzen 7 7800X3D, Radeon RX 7900 XTX, 2560 × 1440 desktop, OpenGL 3.3 core driver 26.12.1.261207. Release builds used SDK 11.0.101 and runtime 11.0.1 with tiered compilation off. The [comparison driver](Performance.md#compare-revisions) used the same probes and official raylib 6.0 DLL for both assemblies. All readback hashes matched.

* Published RayNetLib 1.0.0 package SHA-256 `3C33B65C2FCEA8EA06B50FE7AA99C20A546129ECB6E14F22884475B6AD567F23`
* Development assembly SHA-256 `9878B9E606FCD01D55CCF4436463BB3ADCACA55506A6D0E56988F2B542BE2944`
* Windows x64 raylib SHA-256 `C62606798C3F736B479DB7721AED884102060541B743FD81BE3E687AC6DE3E67`

Times are **microseconds per workload**, shown as the median across 12 alternating pairs with the minimum and maximum in parentheses. Each draw or upload run used four warmup rounds and the median of 24 measured rounds. Through-readback time includes submission, swap, polling and the read. No GPU execution time was measured.

## Texture updates

Before the change, a dotnet-trace sampling run spent most of its samples in window initialization and texture readback. The update path included `Texture.UpdateBytes`. Strided updates rechecked the same region and texture state after packing. The RGBA8 code now checks the texture and region once and uses the validated pixel count. Raw byte uploads still check the native format size.

| Update | 1.0 CPU | 1.1 CPU | 1.0 through readback | 1.1 through readback |
|---|---:|---:|---:|---:|
| 1,440 packed tiles | 148.8 (148.1–177.9) | 128.2 (126.3–138.7) | 4074.4 (3933.0–4206.8) | 4093.5 (3997.2–4251.9) |
| 1,440 strided tiles | 198.8 (195.1–214.3) | 167.3 (166.1–180.3) | 4103.2 (3950.8–4298.7) | 4119.7 (4018.1–4207.9) |
| Full texture | 22.3 (19.9–25.1) | 21.2 (19.4–26.9) | 365.9 (355.6–537.0) | 377.6 (355.9–501.6) |
| Packed region | 1.40 (1.30–1.50) | 1.33 (1.30–1.50) | 367.8 (323.6–497.0) | 362.1 (340.6–406.9) |
| Strided region | 1.90 (1.80–2.10) | 1.80 (1.70–2.00) | 366.4 (331.3–405.1) | 363.6 (330.1–395.6) |

The source is a seeded 401 × 243 RGBA8 image. Single regions cover 75 × 41 pixels. The grid covers 48 × 30 distinct tiles of 8 × 8 pixels each. Strided input uses a 401-pixel row pitch. Clearing the texture and preparing packed input happen outside the timer. Strided packing happens inside it. Each case draws once after updating. The single-region differences are close to timer resolution.

## Sprites, text and primitives

Each sprite or primitive case submits 10,000 items to a 320 × 180 target. Each text case draws 256 labels. Sprite spans still issue one native draw per item. The results do not establish a material change in drawing speed between revisions.

| Draw | 1.0 CPU | 1.1 CPU | 1.0 through readback | 1.1 through readback |
|---|---:|---:|---:|---:|
| Individual sprites | 763.4 (756.8–775.8) | 771.2 (759.1–807.9) | 1099.4 (1075.5–1173.3) | 1127.8 (1094.3–1230.3) |
| Sprite span | 732.3 (719.0–743.8) | 734.1 (725.6–756.9) | 1079.6 (1021.6–1113.5) | 1065.4 (1037.7–1251.5) |
| Fixed string | 246.3 (243.3–248.5) | 248.0 (244.5–256.4) | 565.1 (557.8–577.2) | 566.5 (557.8–584.3) |
| Prepared text | 239.3 (237.1–241.6) | 238.6 (237.8–247.9) | 562.1 (558.0–576.5) | 561.6 (551.6–579.8) |
| Interpolated string | 263.3 (259.6–267.3) | 263.6 (259.9–272.6) | 573.6 (557.4–604.6) | 573.9 (560.3–625.5) |
| UTF-8 scratch buffer | 254.7 (251.5–259.2) | 253.9 (251.6–267.6) | 570.2 (553.7–620.8) | 565.0 (554.8–593.6) |
| Individual rectangles | 749.0 (738.6–756.0) | 753.8 (739.3–773.6) | 1087.1 (1048.5–1116.5) | 1084.3 (1057.1–1114.0) |
| Rectangle span | 718.5 (709.9–732.0) | 724.2 (712.4–757.3) | 1051.0 (1020.3–1098.3) | 1057.2 (1029.3–1094.4) |
| Individual pixels | 690.0 (680.6–697.0) | 691.7 (684.4–725.6) | 1019.7 (981.9–1100.3) | 1028.8 (992.5–1067.4) |
| Pixel span | 663.5 (657.2–673.5) | 666.9 (655.8–701.7) | 994.3 (960.1–1033.8) | 1000.9 (965.4–1053.2) |

## Frame latency

Each run measured 1,500 uncapped frames after 100 warmups. The visible 320 × 180 scene draws a circle, line strip and UTF-8 label. It includes swaps and event polling and has no texture updates. The first p95 comparison was 5.7% slower. A separate 12-pair run starting with the opposite revision was 3.7% faster. The direction did not repeat.

| Run | p50 | p95 | p99 |
|---|---:|---:|---:|
| 1.0 | 117.05 (110.2–127.0) | 345.0 (295.0–385.9) | 538.35 (519.7–587.1) |
| 1.1 | 120.0 (110.5–131.8) | 364.6 (325.2–558.5) | 547.3 (498.3–832.3) |
| 1.0 frame-only repeat | 121.05 (107.4–135.3) | 355.9 (280.8–382.2) | 558.55 (481.8–584.7) |
| 1.1 frame-only repeat | 116.85 (112.2–128.0) | 342.8 (299.3–386.1) | 547.8 (500.7–645.4) |

## Managed allocations and limits

Both revisions allocated 10,240 bytes per 256 interpolated strings and zero bytes using `TryDrawText` with caller scratch space. All other timed submissions and the 1,500-frame loops allocated zero bytes on the calling thread. Readback image creation, setup, native allocations and GPU memory are outside those counts.

An initial six-pair run had wider ranges. Packed and strided tile submission medians improved by 2.2% and 12.0% respectively, with overlapping ranges. Apparent slowdowns above 5% in formatted text, single regions and some readbacks did not persist in the 12-pair comparison. The measurements apply to this desktop and driver. Swap scheduling and driver queues can dominate the end-to-end timings.

After restoring the 1.0 exception for disposed cubemaps, a six-pair repeat with the versioned candidate matched all readback hashes. Packed tile submission measured 153.1 µs (149.9–183.5) on 1.0 and 135.0 µs (134.1–255.1) on 1.1. Strided tiles measured 206.1 µs (199.1–322.8) and 180.1 µs (176.7–377.5) respectively. Both paths allocated zero managed bytes. These ranges overlap, so the earlier 12-pair result describes that run only.
