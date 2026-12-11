# Cumulative test index — Alpha 14
Do not use production saves or old Lancer-body golems. Install both updated folders with unchanged IDs. First minimal Harmony + Core + Test Creatures on RimWorld 1.7.5028 M3; add Royalty for psycasts; then previous mod setup. Keep a disposable new save and Player.log. All runtime checks listed below are still open, not certified by CI.

1. Clean startup and fresh custom anatomy: TEST-0.0.1-alpha.11.md A11-01, then native capabilities. Existing facing issue must be checked before interpreting zone mismatch.
2. TEST-0.0.1-alpha.6.md — overlay/facing, point hit, movement and collision. The six-zone body supersedes the older four-zone anatomy; use fresh golems.
3. TEST-0.0.1-alpha.7.md — footprint route, narrow corridors, dynamic blockers.
4. TEST-0.0.1-alpha.8.md — native melee routing; TEST-0.0.1-alpha.8.1.md — explicit perimeter attack, reverse roles, invalid contact.
5. TEST-0.0.1-alpha.9.md — projectile routing, independently gated endpoint extension.
6. TEST-0.0.1-alpha.10.md — explosions, one extension attempt, separate blasts.
7. Remaining TEST-0.0.1-alpha.11.md anatomy tests, then TEST-0.0.1-alpha.12.md part ability thresholds and recovery.
8. TEST-0.0.1-alpha.13.md — armor/resistance OFF/ON comparisons on same build; native armor always active, can affect earlier damage tests.
9. TEST-0.0.1-alpha.14.md — aura mode/filter/range/overlap, Royalty cast execution/UI, ordinary weapon/movement regression.
10. Save/reload of newly spawned golems; no old-body migration; all experimental toggles should reset. Test with original mod set separately, record exceptions and performance.

Record for each test: version, mod set, selected toggles, expected/observed, screenshots/Player.log excerpt. Do not equate compile or a routing log with an actual native injury/cast effect. If startup/anatomy fails, stop dependent runtime tests and fix those first. Previous detailed test documents retain their original scope; use current body/armor values.
