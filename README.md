# Monster Summon and Ki Framework

Experimental RimWorld creature framework. No playable release yet.

## Build baseline
- RimWorld 1.7.5028: Krafs.Rimworld.Ref 1.7.5028.
- Harmony: Lib.Harmony.Ref 3.0.0-rc.7; installed Harmony supplies runtime.
- .NET 10, AnyCPU.
- Alpha.1 startup passed under 1.7.5028 rev893 on macOS Apple M3 with Waylith and Harmony 3.0.0.0-rc.7.
- Alpha.2 targets 1.7 natively. 1.6 is not shipped in alpha.2; the historical alpha.1 source remains in Git history.

Core package ID: phillipfrei.mskf.core. Core folder: MonsterSummonAndKiFramework.
Optional test profiles: phillipfrei.mskf.testcreatures, folder MonsterSummonAndKiFrameworkTestCreatures.

Alpha.2 adds XML creature profile data and validation, with Golem, Wolf and Dragon examples and an isolated Harmony postfix smoke test. These are not functional pawns. No hit detection, collision, flight or gameplay integration yet.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.
