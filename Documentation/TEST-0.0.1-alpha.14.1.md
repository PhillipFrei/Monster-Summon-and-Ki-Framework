# Alpha 14.1 – Phase 1 (AP01/AP02)
Base: Alpha 14, 0d353f19ffebebd98c4eb77ee7133da489eb5b03. This is a staged prototype, not a game acceptance report.
## AP01
- 12 December logs: core initialized, 3/3 profiles valid, six body mappings; geometry and private Harmony probe passed.
- User spawned three golems and reported correct facing; no change to graphics/rotation, armor or anatomy.
- Removed checkOverrideOnExpire from both JobDefs, rejected by actual RimWorld 1.7.5028 rev893.
- Aura: four native hooks installed 12:39:31; PsychicOnly radius 30, later PsychicAndMagic and AllSupported. One invalid selection warning. Activation alone is not evidence that a cast was blocked. Aura remains dev-mode only in this phase.
## AP02
- Profile opt-in independentPlayerControl for exactly one valid bound mechanical race; native Biotech colony mech classification retained. No synthetic overseer, new link refused for opted-in colony mechs. Existing genuine overseer relation not rewritten. Native low-energy and downed limits retained.
- Six scoped native hooks: player control, no overseer requirement, draft allowance, command range, draft gizmo, new mech link refusal. Method signatures and native decision paths inspected in uploaded actual game assembly; build against pinned public references. Actual Harmony execution still needs acceptance.
- Debug Actions > MSKF > Spawn player test golem / Spawn neutral test golem / Spawn hostile test golem, then click free ground. Existing neutral/hostile faction selected; no diplomacy changes. Spawn checks 3x3 and other pawn footprints. No generic spawn/teleport change. Player control needs Biotech in this prototype.
- Native selection, draft, move and attack orders (center-based) are reused. True footprint routing/edge attacks are AP03/AP04, not implemented here. Aura gizmos, persistence and visuals are AP05–AP07, not implemented here.
## In-game acceptance on a fresh disposable save
1. Harmony/Core/Biotech/MSKF Core/Test Creatures; Royalty optional for aura. Confirm version and independent control installed (6 hooks, 1 race), no JobDef errors.
2. Spawn player, neutral, hostile on clear separated ground; check faction and playerControlled/drafter log. Only own golem controllable. Test no mechanitor present and no control-group assignment.
3. Draft two own golems individually and together; move on open ground (all directions); undraft, redraft. Check normal attack, no expectation of edge reach yet. Verify downed/energy constraints; no feral transition for independent player golem.
4. Ordinary mech with and without overseer: previous limits unchanged; regular colonist draft unchanged. Existing genuine overseer relationship untouched.
5. Save/reload, confirm faction and draft state. Repeat in user's mod list. Log and screenshot needed for actual acceptance.
6. Aura remains debug-only; separately test actual native Royalty cast blocked 29/30, unblocked at 31 cells; friendly unaffected; repeat after source moves. No claims about foreign subclasses.
## Unchanged
Armor .9/.6/.8 and existing mod interactions, facing, original art/anatomy, radius 30, three aura modes, default off. No local reference writes or proprietary DLLs in repository.
