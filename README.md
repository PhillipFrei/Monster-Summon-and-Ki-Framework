# Monster Summon and Ki Framework

Experimental RimWorld creature framework. No playable release yet.

## Build baseline
- RimWorld 1.7.5028: Krafs.Rimworld.Ref 1.7.5028.
- Harmony: Lib.Harmony.Ref 3.0.0-rc.7; installed Harmony supplies runtime.
- .NET 10, AnyCPU.
- Alpha.1 startup passed under 1.7.5028 rev893 on macOS Apple M3 with Waylith and Harmony 3.0.0.0-rc.7.
- Alpha.2 through alpha.5 target 1.7 natively. 1.6 is not shipped in current builds; the historical alpha.1 source remains in Git history.

Core package ID: phillipfrei.mskf.core. Core folder: MonsterSummonAndKiFramework.
Optional test profiles: phillipfrei.mskf.testcreatures, folder MonsterSummonAndKiFrameworkTestCreatures.

Alpha.3 adds a spawnable mechanical test golem, rotation-aware point hit detection, native body-part damage via opt-in debug tool, and geometry self-tests. Alpha.4 replaces lancer art with four custom 128x128 RGBA textures extracted from the supplied violet rune guardian concept; side view mirrored for east. Native lancer anatomy and hit-zone logic unchanged. Alpha.4 spawn and textures confirmed in game; facing mismatch reported. Alpha.5 adds an opt-in selected-pawn overlay, mapping validation and movement diagnostics. No facing override; cause still unverified. Alpha.5 runtime verification pending. No automatic weapon interception, physical collision or flight. See Documentation/TEST-0.0.1-alpha.5.md.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.
