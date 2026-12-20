# Alpha.8 — simplified directional combat

Acceptance checks are recorded for the final combined alpha test session, not run during implementation.

## Design
- Each CreatureProfileDef can opt in using experimentalDirectionalCombat. The four test golem races opt in. Other races and unbound wolf/dragon profiles remain unaffected.
- Default incoming damage multipliers: front 1.25, side 1.15 (both sides), rear 0.60. Override per profile using frontDamageMultiplier, sideDamageMultiplier and rearDamageMultiplier. Allowed finite range 0.05–10. A race needs one unique directional profile.
- Source bearing is based on the current map position of the damage instigator relative to the defender's logical Pawn.Rotation; front/rear each span ±45° inclusive, sides fill the remainder. For ranged attacks this approximates the incoming direction using the shooter's current position, not projectile flight direction. Same-cell or absent/unspawned/off-map sources, invalid rotations, explosions, executions, armor-ignoring or non-physical damage, dead/downed defenders and non-opted-in races are unchanged.
- Single Harmony prefix on the verified RimWorld 1.7 Pawn.PreApplyDamage(ref DamageInfo, out bool); only DamageInfo.Amount changes. Native shield, gene, health, armor, penetration, injury, body-part selection and hit zones remain intact; modified values are raw before native defenses, not guaranteed final damage. Source-position bearing avoids treating DamageInfo.Angle (which can be randomly assigned when unknown) as trustworthy in every modded damage event.
- Explicit Dev Mode activation per map; inactive on load and independent of the footprint toggle. No new saved fields; no patch before activation. Invalid duplicate profiles or exceptions fail closed.
- The previous visual-vs-logical facing mismatch is still unverified in-game; use the alpha.5 overlay to compare the logical facing arrow with the sprite.

## Deferred acceptance checklist
1. Install both mod folders and load a disposable map. Check startup for Alpha.8 and no profile errors.
2. With Dev Mode ON, select/spawn a golem and toggle hit-zone overlay. Debug Actions > MSKF > Toggle experimental directional combat; verify the hook and four eligible races in the log.
3. Arrange a controlled melee or ranged attacker north/east/south/west of a stationary golem. Compare logged sector and adjusted/raw (1.25, 1.15, 0.60), respecting its current logical rotation at impact. Repeat all four rotations and diagonal boundaries. Use a fresh target before death/downing; target rotation may change during combat.
4. Verify native armor, shields, injuries and body-part mapping remain active. Compare logged raw multiplier (not actual injury amounts), and check no duplicate adjustment for one direct damage submission.
5. Check on all four test sizes and against an ordinary nonregistered pawn. Explosions, armor-bypassing damage, debug hit-zone application without an instigator, and environmental damage should not produce directional adjustments.
6. Toggle directional combat OFF, then repeat; no adjustment. Enable again, save/reload; should reset OFF. Confirm collision/pathfinding toggle independently. Complete earlier alpha acceptance checks.
7. Run deferred pure geometry/directional tests in GitHub Actions via Build MSKF Core > Run workflow > run_tests. The workflow builds on push without executing the deferred checks.
