# Alpha.7 — native footprint-aware pathfinding

## Setup and acceptance checks (RimWorld 1.7.5028)
Replace both existing mod folders with the ZIP contents. Use a disposable map, not a production save. Enable developer mode.
1. Spawn the MSKF test golem (3x3) and optionally the separately spawnable 5x5, 7x7 and 9x9 variants. Restart the game and check the log for Core 0.0.1-alpha.7 and valid profiles.
2. Select a golem. Debug Actions > MSKF > Toggle hit-zone overlay. Debug Actions > MSKF > Toggle experimental footprint collision. Expect "Native footprint path-request hook installed" and "native clearance pathing ON".
3. Build an obstacle wall with a 1-cell opening and a separate 3-cell opening. On its other side, choose a clear cell at least one cell from obstacles/other pawns. Debug Actions > MSKF > Move selected test creature here. A 3x3 golem should go through the 3-cell opening, not attempt the narrow one. Expect "Native footprint route grid ... 3x3 clearance." If only the narrow opening exists, the path should fail rather than enter it.
4. Repeat with 5x5, 7x7 and 9x9 (opening at least the corresponding width, and full clearance on approach and exit). Test near map edges, diagonal corners, closed/open doors, a standing pawn, and a second golem.
5. Test a new obstacle appearing during movement: Alpha.6's entry gate should prevent entering a newly invalid footprint. The next native path request takes a fresh snapshot; the current debug job may stop.
6. Verify ordinary pawn routing outside monster footprints, toggle collision OFF, and confirm ordinary native movement. Reload the test map; activation is not saved. Leave the game to test map/pathfinder disposal. Report any MSKF errors, especially native container/safety warnings.
7. For facing/hit diagnostics retain the alpha.6 test instructions. No automatic directional damage changes yet.

## Implementation and limits
Native PathFinder.CreateRequest overload (TraverseParms and pawn) is patched only on explicit debug activation. The PathRequest.IPathGridCustomizer marks blocked CENTER cells at 10000 (native impassable custom-grid threshold confirmed in the provided 1.7 Assembly-CSharp.dll); native path costs, traversal and diagonal checks are otherwise kept. Owned immutable NativeArray buffers are released only after the native ForceCompleteScheduledJobs or Dispose calls return. Existing non-null customizers are preserved, not replaced. The separate cell-entry gate still checks live obstacles. Native requests created with no eligible pawn are unchanged.
- Only opted-in square ground monsters (3/5/7/9); default OFF; no global path grid mutation, reachability cache changes, independent hitbox health or spawn collision. Ordinary pawn path requests are unmodified; their entries into a monster footprint can still be stopped by the Alpha.6 gate.
- Closed doors are treated as blocked, even where an ordinary pawn might open them. Dynamic obstacle movement after snapshot may stop a job. Initial placement overlaps can prevent routing; move/spawn on clear terrain. No forced movement/teleport protection or native multi-cell occupancy.
- CPU/memory cost: one clearance snapshot per customized native request, linear in map size; experimental, not yet benchmarked with mass monster populations.
- Automated tests are pure geometry/route-existence checks, not a RimWorld runtime playtest.

## Alpha.8 scope (user decision)
Use simplified directional damage/armor: front and side attacks deal more damage; rear is better armored. Exact multipliers/angles remain open. No further detailed spatial hit-zone system or independent hitbox HP. Existing debug-only point hit zones remain untouched in Alpha.7.
