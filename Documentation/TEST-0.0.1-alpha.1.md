# Core load smoke test
Install the built MonsterSummonAndKiFramework folder in RimWorld's Mods directory (not the Steam Workshop directory). Enable Harmony before MSKF. Start RimWorld 1.6, inspect the startup log and verify that both messages appear:
- [MSKF] Core 0.0.1-alpha.1 initialized; Harmony assembly ...
- [MSKF] Core startup callback reached. Load smoke test only; no gameplay patches installed.

Check for MSKF-related errors and load a disposable test map. No gameplay changes are expected. Send Player.log and the actual game revision. A successful build alone is not a passed runtime test.

Proposed stable identity: phillipfrei.mskf.core; folder MonsterSummonAndKiFramework. Test creatures will be a separate mod. No game DLLs or Harmony runtime DLLs are distributed.
