# Android reader foundation

## Goal and direction

Start Paperbunkr for Android as a touch-first C# and Avalonia app. Preserve as much desktop functionality as Android can support over time, while measuring size and performance throughout. The first independently useful milestone is an offline CBZ library and reader. Claude Fable 5.2 is intended to implement the reviewed plan.

Use a dedicated mobile shell and share existing Paperbunkr components only where Android compatibility is verified. Adapting the entire desktop shell would carry desktop assumptions into a phone UI; a wholly separate implementation would duplicate more behavior. Rust is not required for this milestone; a later measured bottleneck may justify investigating it.

## Milestone scope

- Phone-first layout, usable on tablets; account for Android system insets, touch targets, and rotation.
- Select local CBZ files with the Android file picker and display a small on-device library with cover thumbnails. Keep the original files in place rather than making permanent duplicate copies.
- Open a selected comic offline, display its pages, navigate by touch in left-to-right and right-to-left modes, pinch to zoom, and persist each comic's current position across app restarts. Allow a reader to choose the reading direction.
- Android file references are not assumed to be filesystem paths. Verify persistent access with the selected provider and across process restart and device reboot. If permission is lost or the file moves or disappears, show a recoverable explanation and allow the reader to reselect it. Do not silently discard progress.
- Handle invalid, empty, unreadable, or unsupported archives and failed page images with understandable errors; avoid crashing or modifying the source file. No network connection or account is required.
- Desktop library/progress synchronization, other formats including CBR and PDF, and full feature parity are later milestones, not exclusions from the product's long-term direction.

## Architecture and compatibility

The Android host owns lifecycle, file-picker access and platform-specific permissions; an Avalonia mobile shell owns the library and reading screens. Keep storage references behind an interface that can open streams and report lost access. Keep catalog and reading progress in app-private persistent storage; retain separate identity and access information so reselecting an inaccessible file can restore its existing entry. Establish how identity and reassociation work in the implementation plan, and test duplicate selection explicitly.

Audit existing code and its complete dependency graph before sharing it with Android. The current CBZ provider defaults to a 7-Zip engine and its SharpCompress alternative accepts filesystem paths; Android content URIs therefore require a verified adaptation. The engine currently references Windows-specific native dependencies, so referencing the entire desktop engine is not assumed safe or size-efficient. If necessary, isolate a minimal compatible reader component or introduce an Android-specific implementation with the same observable behavior. Do not ship Windows binaries in the Android package.

Load only the current page and a bounded amount of nearby image data; release decoded images as the reader navigates and the app backgrounds. Cache thumbnails within a bounded app-private cache. Establish concrete cache limits from measurement, not an invented performance claim. Avoid unpacking whole archives permanently. If a provider supplies a non-seekable stream, handle it using a bounded, temporary strategy and clean up on success and failure; permanent library duplication remains out of scope.

## Parity and behavior

Check every new default or behavior against `_reference/ComicRackCE` and document deliberate deviations. Both CE and Paperbunkr's `ArchiveComicProvider` order archive page names with `ExtendedStringComparer` and `IgnoreCase`; reuse or reproduce the verified comparator, with fixtures covering numbered, mixed-case, and nested names. Do not equate reading direction with archive order.

CE distinguishes the current page from the highest page read and maps ComicInfo's `Manga=YesAndRightToLeft` to right-to-left; `Yes` and `No` map to left-to-right, while unknown remains unknown. Preserve this distinction where supported; verify the existing fallback behavior before choosing an unspecified default. Tests must cover metadata-driven direction, manual override, and reopening a previously read comic. Do not claim complete metadata parity for the first milestone.

## Performance and validation

Measure a release build on a physical Android device when available, and record the device, OS, build settings, and representative CBZ fixtures. Record compressed distribution size and installed size separately, plus cold startup, time to first page, page-turn responsiveness, and memory during sustained reading. Report observations and limitations; do not promise a size or speed target before establishing a baseline. An emulator is useful for functional testing but is not a substitute for physical-device performance measurements.

Verify file selection and retained access, relinking after access loss, library persistence, page ordering, both reading directions, zoom, progress after process restart, rotation, corrupt and empty archives, and bounded behavior with a large comic. Test the app without network access. Automated tests should cover pure ordering, metadata, progress, access-failure and archive logic; device or emulator tests must cover Android picker and lifecycle behavior. A physical-device pass is required before claiming real-world performance validation, but lack of a device must be reported rather than disguised as a failed implementation.

## Delivery

After user review of this design, write an implementation plan with a dependency audit, explicit Android SDK and device prerequisites, small deliverable steps, and verification commands. Preserve the existing working tree and avoid touching the user's real desktop database. The plan should provide Fable with the relevant project instructions, CE parity rule, Avalonia subskills, input-service rule, and the expected evidence for each step. Subsequent milestones require their own scoping and design.
