# Monster Summon and Ki Framework

Experimental RimWorld creature framework. No playable release yet.

## Build baseline
- RimWorld 1.7.5028: Krafs.Rimworld.Ref 1.7.5028.
- Harmony: Lib.Harmony.Ref 3.0.0-rc.7; installed Harmony supplies runtime.
- .NET 10, AnyCPU.
- Alpha.1 startup passed under 1.7.5028 rev893 on macOS Apple M3 with Waylith and Harmony 3.0.0.0-rc.7.
- Alpha.2 through alpha.7 target 1.7 natively. 1.6 is not shipped in current builds; the historical alpha.1 source remains in Git history.

Core package ID: phillipfrei.mskf.core. Core folder: MonsterSummonAndKiFramework.
Optional test profiles: phillipfrei.mskf.testcreatures, folder MonsterSummonAndKiFrameworkTestCreatures.

Alpha.3 adds a spawnable mechanical test golem, rotation-aware point hit detection, native body-part damage via opt-in debug tool, and geometry self-tests. Alpha.4 replaces lancer art with four custom 128x128 RGBA textures extracted from the supplied violet rune guardian concept; side view mirrored for east. Native lancer anatomy and hit-zone logic unchanged. Alpha.4 spawn and textures confirmed in game; facing mismatch reported. Alpha.5 adds an opt-in selected-pawn overlay, mapping validation and movement diagnostics. No facing override; cause still unverified. Alpha.6 adds an opt-in per-map cell-entry collision gate for odd-square ground footprints, a 3x3 golem test footprint, footprint grid overlay, a debug movement order, and 16 independent geometry checks. No pathfinder replacement, spawn/teleport prevention, flight or weapon interception. The user reported success after alpha.6; individual test outcomes were not recorded. Alpha.7 adds native, request-local footprint-aware pathfinding for eligible ground monsters, keeps the cell-entry gate, and adds 5x5, 7x7 and 9x9 spawnable test profiles. Runtime verification pending; see Documentation/TEST-0.0.1-alpha.7.md.

## Next design decision: alpha.8
Simplified directional combat only: damage/armor based on incoming attack direction relative to the monster (front and side take more damage; rear has better armor). Exact values, angle boundaries and damage pipeline are to be planned. Do not extend per-body-part spatial hit zones or independent hitbox health; retain existing diagnostic hit zones for now without automatic interference in native combat.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.
