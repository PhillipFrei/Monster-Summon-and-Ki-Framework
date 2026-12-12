# Alpha 14.3 – Phase 3 (AP05–AP07)
Base alpha 14.2 c36adffd8d2f8c31eeaa737fabfff042c5d7fd3a. Runtime acceptance pending.
## AP05
- One scoped Pawn.GetGizmos postfix appends native Command_Action/Command_Toggle via reusable provider registration. Only valid, explicitly independent-control, player-owned bound profiles. Existing gizmos retained; no changes to other pawns.
- German/English keyed translations, provisional native command textures (verified texture path strings in supplied game assembly, fallback white texture). No custom art included.
## AP06
- Four aura commands: off, PsychicOnly, PsychicAndMagic, AllSupported; selecting active mode toggles off. Native draft remains separate. No DevMode requirement for own player source. Old non-player debug auras remain transient, DevMode-only. Debug commands on own creature use same persistent mode (not duplicate).
- GameComponent serializes source pawn reference, selected mode, absolute expiry/cooldown; no persistent status on targets. No aura while unspawned/downed/dead or required core unavailable; recover automatically if still selected, and allow turning off even when damaged. Losing ownership removes state; new sources default off. No requirement to be drafted for aura.
- Reuse existing native local Ability/Psycast activation and gizmo hooks; query-time relation/range/immunity/exclusion rules. No unsupported foreign subclass assumptions. No effect on normal movement or weapons. 30 cells inclusive, unlimited duration, zero cooldown unchanged.
## AP07
- Selected single source: cell-centered range ring (yellow PsychicOnly, green PsychicAndMagic, red AllSupported); crosses mark visible targets with at least one matched supported native ability. Tooltip shows active/suspended and visible affected units/native ability count, cached up to 15 frames. It is not proof of a blocked cast; adapters/hidden units not counted. Existing native disable reason preserved; otherwise localized aura reason.
- Separate hit-zone toggle for selected own creature, map-local unsaved display state; old debug overlay retained. No change to geometry or damage.
## First integrated playtest
1. Replace both mod folders with alpha 14.3, Harmony/Core/Biotech/Royalty/Core mod/Test Creatures; disposable new game. Check version, startup hooks, no JobDef errors.
2. Debug Actions > MSKF > Spawn player test golem (two), Spawn hostile test golem (one). Disable DevMode. Select own golem; native Draft, four aura gizmos and hit-zone toggle. Move, attack from footprint edge (AP03/04); normal mech unaffected.
3. Switch all modes and off; distinct active indicators and colored ring; two sources independent. Confirm radius 30, no ring off or damaged. Select friendly/enemy with native abilities, compare visual markers/count. Selection of multiple creatures and mixed toggles: record actual native grouping behavior.
4. Save/load in same mode, confirm source restored without DevMode. Test damaged core below 25%, repair, downed/death, faction change, map departure and return. No stale target status. Debug enemy aura in DevMode remains unsaved.
5. Native Royalty actual cast acceptance AP08: use hostile test source (DevMode) and own psycaster, actual cast at 29/30/31, allies unaffected; log Native ability activation BLOCK and actual effects/costs. Compare mode classification/overlapping sources and normal attacks. No claims of universal foreign mod compatibility.
6. Repeat in full mod list; Armor Integrity untouched. Capture log and screenshots. CI only compiles and checks metadata, math/XML/package; it cannot validate native runtime, save/load, rendering or compatibility.
## Unchanged
Armor, anatomy, graphics, orientation, creature profile values, AP01–AP04 movement and melee architecture. No local reference writes.
