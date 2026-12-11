# Alpha 8 — experimental native melee hit-zone routing
Alpha 8 includes Alpha 5–7. All previous runtime tests remain open. Install both mod folders into a disposable test setup, enable DevMode, spawn a fresh test golem. Do not use a production save.

The separately activated native melee hook redirects unspecified native DamageInfo hit parts using the first circle intersection of a segment from attacker DrawPos to victim DrawPos, transformed by the victim's logical Rot4. It does not choose attack targets, increase melee reach, determine hit chance, cancel misses, spawn proxies or apply additional damage. Native damage type, magnitude, armor, extra packets and explicit hit parts are preserved. Missing mapped body parts use an explicitly logged surviving torso fallback, otherwise native damage is unchanged. No save persistence or global targeting changes. The test golem opts in; the Core has no Test Creatures dependency.

- A8-01: with both gates OFF, native melee attacks on test golem and normal pawn; confirm existing behavior.
- A8-02: enable Debug Actions > MSKF > Toggle experimental melee hit zones; leave collision OFF initially so ordinary attackers can approach native melee reach. Attack from front, rear, left and right; record relative position, logical rotation, zone, mapped part, native injuries and any armor result. Compare overlay and Health. No synthetic debug damage as substitute.
- A8-03: repeat across all four logical rotations; resolve existing facing mismatch separately, do not swap arms or sprites without evidence.
- A8-04: remove a mapped arm/head and attack that side; look for explicit torso fallback or native unchanged warning if no surviving torso. Explicit native hit parts must remain unchanged.
- A8-05: missed/dodged attacks, multiple native damage packets, weapons with different damage types and armor; no extra damage call, no repeated enumeration; verify no added injuries beyond native packet count. Logs are attempted routing, not proof of actual injury.
- A8-06: normal pawns/untoggled maps/disabled DevMode unaffected; disable toggle, save/reload; confirm no persisted activation. Repeat with combat mods and minimal setup, log incompatibilities.
- A8-07: activate collision gate as a separate interaction test. Ordinary melee attackers may be blocked outside native reach: perimeter targeting, approach/path/reservation and true extra reach are deferred; do not mark full multi-cell melee complete.
- A8-08: compile and pure segment-circle tests; metadata check of the actual 1.7 reference signature. These are not game runtime proof. Recheck hook installation in Player.log on Apple M3.

Future work: a scoped native reach/approach prototype is needed before full melee acceptance; no general damage or projectile patch in this version. Geometry uses DrawPos as Alpha 5/6 hit zones do, not the collision raster or the final 3D pose. Native targeting and reach are deliberately unchanged.
