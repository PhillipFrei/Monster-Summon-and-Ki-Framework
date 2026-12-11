# Alpha 7 experimental footprint routing
Run all Alpha 6 scenarios first or in the same disposable test save, including facing and body mapping. None of those pending runtime results are implied by CI.
Enable DevMode and the existing per-map footprint collision toggle, select the Golem, then Debug Actions > MSKF > Move via footprint-aware route. The previous Move selected test creature here and native Goto remain control tests.
- A7-01: free straight route and long route around a wall. Observe route planned/arrived and no entry into wall.
- A7-02: 1-, 2- and 3-cell corridors, blocked target, map edge. No route for narrow passages; valid route through 3-cell corridor.
- A7-03: diagonal corner, closed and open doors. Both intermediate footprint placements must be clear.
- A7-04: move another pawn/golem or close a door across a planned route. Expect bounded replan or safe job failure, not repeated unbounded retries.
- A7-05: starting overlap, escape without adding blocked cells, valid goal; cancellation by player job, disabling gate, downing, despawn, save/load. Gate off on load; debug route is not resumed.
- A7-06: normal pawns and native Goto unaffected except existing explicit Alpha 6 collision gate; repeat in minimal setup.
- A7-07: measure actual M3 frame/tick cost on long route and several golems; no performance guarantee.
Implementation: center positions, square ground footprints, shared Alpha 6 collision predicate, strict full destination clearance, octile A* with deterministic tie breaking and 12,000 expansion cap, three bounded retries and 30-tick backoff. Native path follower receives adjacent waypoints; existing entry prefix rejects deviations for this job only. No global path grid changes, no native path-request integration, no custom door opening, no reservation of whole footprint, no flight, spawn/teleport prevention or weapon changes. Native movement/reachability, job lifecycle, path follower hooks and actual throughput require runtime validation. Search costs are geometric, not native terrain-weighted costs.
