# Monster Summon and Ki Framework

Experimental RimWorld creature framework. No playable release yet.

## Build baseline
- RimWorld 1.7.5028: Krafs.Rimworld.Ref 1.7.5028.
- Harmony: Lib.Harmony.Ref 3.0.0-rc.7; installed Harmony supplies runtime.
- .NET 10, AnyCPU.
- Alpha.1 startup passed under 1.7.5028 rev893 on macOS Apple M3 with Waylith and Harmony 3.0.0.0-rc.7.
- Alpha.2 through alpha.10 target 1.7 natively. 1.6 is not shipped in current builds; the historical alpha.1 source remains in Git history.

Core package ID: phillipfrei.mskf.core. Core folder: MonsterSummonAndKiFramework.
Optional test profiles: phillipfrei.mskf.testcreatures, folder MonsterSummonAndKiFrameworkTestCreatures.

Alpha.3 adds a spawnable mechanical test golem, rotation-aware point hit detection, native body-part damage via opt-in debug tool, and geometry self-tests. Alpha.4 replaces lancer art with four custom 128x128 RGBA textures extracted from the supplied violet rune guardian concept; side view mirrored for east. Native lancer anatomy and hit-zone logic unchanged. Alpha.4 spawn and textures confirmed in game; facing mismatch reported. Alpha.5 adds an opt-in selected-pawn overlay, mapping validation and movement diagnostics. No facing override; cause still unverified. Alpha.6 adds an opt-in per-map cell-entry collision gate for odd-square ground footprints, a 3x3 golem test footprint, footprint grid overlay, a debug movement order, and 16 independent geometry checks. No pathfinder replacement, spawn/teleport prevention, flight or weapon interception. The user reported success after alpha.6; individual test outcomes were not recorded. Alpha.7 adds native, request-local footprint-aware pathfinding for eligible ground monsters, keeps the cell-entry gate, and adds 5x5, 7x7 and 9x9 spawnable test profiles. Runtime verification pending; see Documentation/TEST-0.0.1-alpha.7.md.

## Alpha.8 — directional combat (experimental)
Adds opt-in per-map damage scaling for direct sharp/blunt attacks against configured races. Front 125%, side 115%, rear 60% of the incoming damage amount before native defenses; each profile can override these values. Source position relative to logical pawn rotation defines direction (not independent hitboxes or projectile paths). Activate via developer-mode MSKF > Toggle experimental directional combat. No persistent state, no new automatic body-part selection, no replacement of native armor. Runtime testing deferred until all alpha packages are implemented. See Documentation/TEST-0.0.1-alpha.8.md.

## Alpha.8.1 — perimeter melee (experimental)
With footprint collision enabled, select a standing attacker and use Dev Mode > MSKF > Melee attack selected pawn at footprint on an unambiguous cell of a target. At least one participant must have an active square footprint. Reuses Alpha.7 clearance geometry for bounded perimeter goal search, executes adjacent steps with native movement, and submits one native melee cast from valid eight-neighbor perimeter contact. Scoped native touch and melee shoot-line hooks do not affect ordinary jobs or route damage to body parts. Dynamic obstacles and target movement are revalidated. Normal AI and drafted attack commands are unchanged. Alpha.8 directional damage remains an independent opt-in. Runtime and pure geometry checks deferred; see Documentation/TEST-0.0.1-alpha.8.1.md.

## Alpha.9 — projectile footprint contact (experimental)
Adds opt-in vanilla Bullet impact context for the four 3/5/7/9 ground profiles. Dev Mode > MSKF > Toggle experimental projectile footprints supplies the verified launch-to-destination bearing to Alpha.8's directional damage for one matched primary injury packet, without adding damage or selecting a body part. Separately enable Toggle experimental projectile endpoint extension to permit a completed, unshielded, empty cell-target endpoint inside the intended standing creature's outer footprint, only when native CanHit permits it and terrain/cover/other pawns or footprints do not block it. Existing native impacts are never reassigned. No swept interception during flight, unrestricted edge targeting, custom/explosive projectile routing or new hitboxes. These toggles are nonpersistent; runtime testing deferred. See Documentation/TEST-0.0.1-alpha.9.md.

## Alpha.10 — whole-footprint explosion contact (experimental)
Adds an independent opt-in Dev Mode > MSKF > Toggle experimental explosion footprints for the four ground monsters. Only actual native affected outer cells that were clear before and after the native cell pass can forward an eligible standing pawn to the same native ExplosionDamageThing worker. Native damaged/ignored lists and a weak per-explosion claim ensure at most one forwarded attempt and prevent a later native center duplicate. First eligible affected cell wins; native damage falloff and penetration at that cell, armor and body-part selection remain native. A scoped native blast damage context prevents Alpha.8 direction factors on the eligible blast packets even for non-explosive physical DamageDefs. No per-cell damage stacking, synthetic explosions or anatomical routing. Builtin workers inheriting base ExplosionDamageThing only; no custom AoE. Runtime testing deferred. See Documentation/TEST-0.0.1-alpha.10.md.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.
