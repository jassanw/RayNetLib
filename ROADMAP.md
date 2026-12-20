# Roadmap

## Verify the remaining desktop operations

The [raylib to C# mapping](docs/implementation.csv) lists the public operation for each raylib 6.0 function. Filter for an empty `fixture` to find operations without a recorded consumer test.

* Check fullscreen, borderless mode, window state, focus and monitor changes on a desktop. Restore the original window state after each test.
* Test clipboard text and images, cursor capture and mouse positioning.
* Use physical devices to check gamepad axes, mappings and vibration, plus touch positions and IDs.

Record passing [consumer scenarios](docs/consumer-scenarios.csv) by platform and [regenerate the mapping](eng/raylib/README.md#audit-public-operations).

## Validate native resources and performance

* Check decoder cleanup before expanding [music streaming support](docs/Media.md), especially FLAC.
* Measure frame times, GPU memory and audio underruns on real devices. Compare the [bulk operations](docs/Bulk.md) on Arm64 and x64 with the same inputs.

See the [release checklist](docs/Release.md) for package, compatibility and platform checks.
