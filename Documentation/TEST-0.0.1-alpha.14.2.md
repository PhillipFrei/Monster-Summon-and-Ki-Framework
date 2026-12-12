# Alpha 14.2 — AP03/AP04
Base alpha 14.1, commit 7c035d854be01a6941173c8d237bc9c931c5a0cd. In-game verification pending.
## AP03
- Native explicit drafted player Goto jobs for independent, valid ground-only multi-cell profiles are converted to MSKF_FootprintMove, preserving the original job object and native order/queue flow. Runtime ordered-job method and pawn field signature checked before installation; on incompatible API the prototype does not install.
- Automatic footprint dimensions for all same opted-in races; the cell-entry gate is automatically scoped to MSKF movement/melee job drivers. Ordinary pawn AI remains native (can still enter a footprint); map-wide debug collision remains separate and opt-in.
- Existing bounded A*, conservative diagonal sweep, native cell steps, retries, and blocked destination rejection reused. No new movement animation, teleport, global pathfinding rewrite, or formation planner. Multiple golems use native distributed destination choices; if too close, issue separate orders.
- Body rules (core and at least one usable leg) checked without DevMode for player jobs. Player job stops when undrafted, loses control, is downed or no longer permitted.
## AP04
- Native explicit hostile Pawn AttackMelee orders from independent drafted golems converted to MSKF_FootprintMelee. Native UI must first offer an attack order; not a new mouse targeting system. Buildings, friendly targets, AI and ranged attacks remain native.
- Existing legal contact ring and bounded approach; three scoped native reach hooks. Repeated native melee submissions for player orders respect full-body stances and native verb cooldown; debug orders remain one-strike. End when target dies/downed/despawns/changes faction, actor loses control or another order interrupts. No artificial damage or double damage.
- For explicit player melee against an opted-in target with mapped zones, native damage packet routing enabled without DevMode. Existing explicit hit parts preserved. Normal target anatomy unchanged. Body rules gate movement and melee, including final cast.
## In-game tests (fresh disposable save; Biotech required)
1. Startup: 6 control hooks, player footprint order hook, movement hook, melee reach hooks, native melee damage hook. Verify no MSKF XML errors. Turn DevMode off after spawn.
2. Own golem drafted: right-click open ground, all 4 directions. Confirm log Player footprint order and planned/arrived. Wall with one-cell vs three-cell gap, diagonal corner, map edge, closed door, standing pawn, blocked destination. Golem must not clip through newly covered obstacles. 
3. Two player golems: overlapping destination refused; distinct destinations work; change orders, queue, undraft, save/load while moving; confirm route recalculated or fails safely.
4. Own golem vs hostile normal pawn and hostile golem: right-click attack, reaches legal footprint edge and submits native attacks repeatedly; target movement triggers replanning. Wall/closed door prevents extended strike; target downed/dead or changed faction stops. Verify zone log for mapped target; check one native damage event per actual strike.
5. Damage rune core below 25%, both legs unusable, head unusable (separate saves); compare movement/melee and repair. Normal colonist and native mech orders unchanged. Native reach pre-validation can still hide an order; record if observed.
6. Repeat with user's modlist, Armor Integrity unchanged. Aura still debug-only; AP05–AP07 pending.
## Unchanged
Rüstung, anatomy, facing, textures, 3x3 collision geometry, aura modes/radius. CI verifies compile/package/reference math, not Mac runtime. No local reference writes.
