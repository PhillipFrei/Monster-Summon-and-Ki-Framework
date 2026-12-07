# Monster Summon and Ki Framework

Experimental RimWorld creature framework. No playable release or in-game compatibility claim yet.

## Build baseline
- RimWorld 1.6.4871: `Krafs.Rimworld.Ref` 1.6.4871 (compile-time only).
- Harmony: `Lib.Harmony.Ref` 2.4.3 (compile-time only); installed Harmony mod supplies runtime.
- .NET Framework 4.7.2, AnyCPU.
- Local analysis baseline: game archive rev595. Installed rev597 compatibility and exact revision of the standalone assembly remain unverified.
- macOS Apple M3 runtime testing remains required.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.

First milestone: compile-only dependency probe; then a minimal mod load test, hitboxes, collision, sustained flight and moving attacks. Permanent mod package IDs and distribution folder names are not yet fixed.
