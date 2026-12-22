# Alpha 16.1 – reciprocal native ground melee (deferred)

RimWorld 1.7.5028, Waylith, native Harmony runtime. Keep both mod folder/package names stable. Test with newly spawned creatures on a disposable map. Compiled/package validated only, no cumulative game or mathematical test runs in this work package.

## Tests in later cumulative test phase
1. Inspect Player.log for startup "Unified ground melee ready: 8 configured large races". Failure must retain previous/native behavior. Confirm ordinary native-vs-native combat unchanged.
2. Place hostile 1x1 attacker and 3x3, 5x5, 7x7, 9x9 grounded golem; verify native AI AttackMelee enters MSKF_CombatFootprintMelee and stops at correct contact ring, one native cast per autonomous job, actual armor/injury native. Repeat swapped actor/target and large vs large.
3. Draft an ordinary pawn and order attack on large hostile, then draft independent golem and attack ordinary enemy. Check native playerForced attack repeats, order interruption, native explicit melee verb and attack limit. Verify native UI target acceptance separately; center-based reach checks are not extended yet.
4. Repeat with grounded flight prototypes (damaged wings/native cooldown). If flight possible and selected, Alpha 15.4 flight job must win native fight postfix before ground conversion. Verify after landing new native attack enters unified driver. Do not ground-convert actively flying actor/target.
5. Obstacles and other pawns: block nearest perimeter, test alternate reachable contact; diagonal corner and wall rejection; moving enemy / friendly conversion / despawn / downing end stale melee. Native damage must occur only at legal live contact. No direct damage call. 
6. Set golem head/core and movement parts below their configured thresholds. Confirm attack/approach is blocked for configured unified actor, ordinary pawn remains native.
7. Native failed path or unreachable ring should incur bounded planning plus 180-tick per-target retry (transient); inspect no rapid repeated full-map searches. Old jobs may be interrupted by native job priority or expiry.
8. Save/load mid-approach and during melee stance in fresh save. Check route/index, attack count, native stance and target recover without duplicate strike. Legacy save compatibility is unverified.
9. Normal walkers near grounded large golems: footprint cannot be entered. Native ordinary noncombat pathfinder may repeatedly request blocked destinations; record cases for Alpha 16.2; no blanket route customization for ordinary pawns.
10. Native melee jobs targeting buildings, social fights, hunt-specific jobs, invisible/downed/flying targets, ranged/ability jobs and ordinary pairs not converted. No change to native global target discovery or reachability.
11. Deferred standalone geometry tests extend reciprocal contact across radius pairs 0..4 and structural validation for exactly eight opt-in profiles. Run after approval (workflow_dispatch run_tests=true). Performance and full compatibility remain deferred.

Design decisions retained: future wolf pack short attacks, up to 20 cell native jump with 2 in-game hour cooldown per wolf, native bite and scratch; golem may strategically prioritize psycasters and aura. These are future profile/ability/coordination work, not implemented in Alpha 16.1; no wolf race or auto aura yet.
