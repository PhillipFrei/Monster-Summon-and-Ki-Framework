# Alpha 16.1 — Golem playtest correction

See [Alpha 16.1 test and change notes](Documentation/TEST-Alpha16.1.md). Experimental RimWorld 1.7.5028, .NET 10 AnyCPU. Same two mod folders and package IDs; runtime acceptance pending. No new exotic abilities.

# Monster Summon and Ki Framework

Alpha 16 • Experimental build for RimWorld 1.7.5028, .NET 10 AnyCPU. Use a disposable save.

Extract the two mod folders into Mods after removing older copies. Load Harmony, Core, Biotech, optionally Royalty, MSKF Core and MSKF Test Creatures in order. Under Architect → Misc, place Runenplatz and use its creation command. Keep a stack of 30 allowed granite blocks in a home stockpile within 12 cells. Select an open 3×3 area. After 600 ticks, draft the new golem and select it alone. Try Overrun, Earthquake, Rock throw and Self-reconstruction. The last action needs two granite blocks in a nearby home stockpile. New in Alpha 16 are continuous footprint movement, guard and fortress stances, optional combat AI, targeted grab and hurl, injury overlays and optional VEF cast gates. See [test plan](TESTPLAN_AKTUELL.md), [implementation notes](UEBERGABE.md) and [status](ROADMAP.md). Runtime verification pending.

## Build baseline
- RimWorld 1.7.5028: Krafs.Rimworld.Ref 1.7.5028.
- Harmony: Lib.Harmony.Ref 3.0.0-rc.7; installed Harmony supplies runtime.
- .NET 10, AnyCPU.
- Alpha.1 startup passed under 1.7.5028 rev893 on macOS Apple M3 with Waylith and Harmony 3.0.0.0-rc.7.
- Alpha.2 through alpha.14 target 1.7 natively. 1.6 is not shipped in current builds; the historical alpha.1 source remains in Git history.

Core package ID: phillipfrei.mskf.core. Core folder: MonsterSummonAndKiFramework.
Optional test profiles: phillipfrei.mskf.testcreatures, folder MonsterSummonAndKiFrameworkTestCreatures.

Alpha.3 adds a spawnable mechanical test golem, rotation-aware point hit detection, native body-part damage via opt-in debug tool, and geometry self-tests. Alpha.4 replaces lancer art with four custom 128x128 RGBA textures extracted from the supplied violet rune guardian concept; side view mirrored for east. Native lancer anatomy and hit-zone logic unchanged. Alpha.4 spawn and textures confirmed in game; facing mismatch reported. Alpha.5 adds an opt-in selected-pawn overlay, mapping validation and movement diagnostics. No facing override; cause still unverified. Alpha.6 adds an opt-in per-map cell-entry collision gate for odd-square ground footprints, a 3x3 golem test footprint, footprint grid overlay, a debug movement order, and 16 independent geometry checks. No pathfinder replacement, spawn/teleport prevention, flight or weapon interception. Alpha.5 and alpha.6 runtime verification pending. See Documentation/TEST-0.0.1-alpha.6.md.

Only original project code and distributable assets belong here. Do not commit proprietary game DLLs, decompiled third-party code or private reference archives.

Alpha.7 prototype: explicit debug-only footprint-aware A* route, native movement per adjacent waypoint, bounded replanning and unchanged native Goto. See Documentation/TEST-0.0.1-alpha.7.md. Runtime unverified.

Alpha.8: opt-in native melee hit-part routing via checked damage-info enumeration and ray/circle first contact, preserving native damage and explicit hit parts. Native reach and approach unchanged. See Documentation/TEST-0.0.1-alpha.8.md. Runtime unverified.

Alpha.8.1: explicit debug footprint melee job, bounded multi-goal approach, reciprocal perimeter contact and scoped native melee reach hooks. Normal AI/target selection unchanged. See Documentation/TEST-0.0.1-alpha.8.1.md; runtime unverified.

Alpha.9: opt-in native vanilla Bullet primary hit-part routing at actual impact, plus separately gated eligible empty terminal endpoint extension. No swept interception or outer-cell targeting, no explosive routing. See Documentation/TEST-0.0.1-alpha.9.md; runtime unverified.

Alpha.10: opt-in native explosion affected-cell/rotated hit-zone overlap with per-explosion native-list and weak-key dedup. One native attempt per eligible creature, first qualifying cell, native body-part selection; no custom AoE/worker integration. See Documentation/TEST-0.0.1-alpha.10.md; runtime unverified.

Alpha.11: Test Creatures uses original custom stone BodyDef/12 BodyPartDefs and six mapped external hit zones. Native health and existing mechanoid race base retained; provisional anatomy and HP. New save/newly spawned golems only, no old Lancer save migration. See Documentation/TEST-0.0.1-alpha.11.md; runtime unverified.

Alpha.12: configurable native part health/presence rules, opt-in enforcement for explicit framework movement/approach and native melee casts, future arm and aura ability queries. No global movement override or additional attacks. See Documentation/TEST-0.0.1-alpha.12.md; runtime unverified.

Alpha.13: native stone armor ratings, opt-in exact DamageDef resistance/weakness and supplemental explicit body-part armor before native armor, immunity configuration and CI math/XML/API checks. Provisional values; random native body-part selection unchanged. See Documentation/TEST-0.0.1-alpha.13.md; runtime unverified.

Alpha.14: opt-in 30-cell moving suppression aura, three modes, live union/filter/part requirements, native local Ability/Psycast activation and gizmo checks, explicit adapter API. No automatic third-party magic integration. See Documentation/TEST-0.0.1-alpha.14.md and Documentation/TEST-CUMULATIVE-alpha.14.md. Runtime unverified.

## Alpha17.6 – AP40 Korrekturen (Nutzerentscheidung)
Selbstrekonstruktion einschließlich zerstörter Teile ist zurückgestellt; keine Änderung ihrer Mechanik. Native Anatomie/Gesundheitsfolgen bleiben, keine zusätzlichen geometrischen Treffer- oder Körperteilgates. Rechte Maustaste für eine ausgewählte eingezogene eigene Kreatur über bestehende MotionAPI; Shift-/Mehrfachauswahl und weitere native Kontextaktionen nicht neu implementiert. Waffenlosigkeit explizit nur für Golem und acht Testgrößen, keine globale Waffenregel oder Entwaffnung alter Saves. Überroller Basisschaden Pawns 100, feste Gebäude 200; Rüstung/Penetration und übrige Mechanik unverändert. Log-Diagnose unterscheidet native Kampfunfähigkeit, Mentalzustand, Betäubung, native Kampfstance und laufenden MSKF-Job. Frühere Alpha17.1-Logdiagnose belegt verfügbare Angriffe nach Faustverlust und später Busy nach Roll; echte Alpha17.6-Laufzeit noch zu prüfen. Frostbite-Konfigurationsmeldung (Steinkörper ohne erfrierbare Teile) bleibt offen, keine künstliche Vulnerabilität. Armor Integrity separat mit/ohne Mod prüfen, nicht umgehen. AP40 bleibt offen. Diese Ergänzung hat für AP40 Vorrang vor früherer Repair-Planung.

## Alpha17.7 – AP40 gezielte Korrektur (17.12.2026)
Auswertung Alpha17.6: Nutzer bestätigt Rechtsklick-Bewegung und waffenlose Spawns im Log; Ablehnung neutraler Ziele durch die alten Hostility-Filter belegt. Quake meldete hits=0 (der bisherige Quake-Zähler war zudem nicht mit der Impact-Transaktion verbunden); Roll gegen Neutrale hits=0. Gegen feindlichen Golem wurden Felswurf 45 und Überroller 100 von Armor Integrity vollständig abgefangen (D 45->0 und D 100->0), getrennt von Zielwahl. Keine Änderung der Rüstung/Penetration/Basisschäden. Manuell sind jetzt feindliche, neutrale und fraktionslose Pawns für Nahkampf, Roll, Quake, Felswurf-Fläche und Greifen/Schleudern zugelassen. Eigene, verbündete und von eigener Fraktion gehaltene Pawns geschützt (bei friendlyFire=false); automatische Zielsuche/Guard und bisherige autonome Schadensregeln unverändert. Native diplomatische Folgen sind nicht umgangen. Gebäude-, Reichweiten-, LOS-, Grip-, Downed- und Treffer-Dedup-Regeln grundsätzlich unverändert. Native Körperteil-Dev-Aktionen im ausgewählten MSKF Dev-Menü auch ohne geometrische Trefferzonen verfügbar; nur im DevMode, Bestätigung, direkte native Health-Operation ohne Rüstung, keine neuen Körperteilgates. Alte geometrische Debugtools als Legacy bezeichnet. Quake protokolliert tatsächliche Kontakt-/Filter-/Schadensversuche und positive Schadensresultate; Roll protokolliert eindeutige Pawn-Kontakte und Eligibility. Alte freigesetzte Projektile ohne neuen Manual-Speicherwert behalten konservativ den alten Filter. Selbstrekonstruktion bleibt vertagt. Keine Phase2-Freigabe; reale Spielabnahme ausstehend. Siehe Documentation/TEST-Alpha17.7.md.
