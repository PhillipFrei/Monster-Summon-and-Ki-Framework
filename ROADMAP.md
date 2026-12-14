# MSKF – Verbindliche Roadmap, Revision 14.12.2026
Nutzerentscheidung: zuerst zuverlässige Kreaturen, Bewegung und KI. Eine Kreatur ist eine zusammenhängende Einheit mit Rumpfkollision und nativer gewichteter Trefferwahl. Flügel, Schwanz, Kopf usw. bleiben native Anatomie und mögliche Träger von Angriffen, keine separaten geometrischen Kollisionsflächen. Präzise Trefferzonen und zusätzliche Körperteil-Funktionsverluste werden vertagt. Archiv: archive/alpha17.1-hit-zones (2eabc31942602f2826f8933ed472a6f6c4d96ee4). AP11–31 als Basis, nicht vollständig spielabgenommen.
| Version | AP | Ziel |
|---|---|---|
| Alpha 17.2 | AP31a (neu) | Vereinfachung des Fundaments |
| Alpha 17.3 | AP32–33 | Variable Rumpfflächen, Bewegung, Wegfindung, Rotation |
| Alpha 17.4 | AP37–38 | Universelle Schnittstellen für Bewegung, Angriffe, Fähigkeiten und Bestandsintegration |
| Alpha 17.5 | AP39–40 | Stabilität, Speicherung, Performance, integrierte Abnahme |
| Alpha 17.6 | AP40 Korrektur | Maussteuerung, Waffenlosigkeit, Sperrdiagnose, Überroller-Schaden; Repair vertagt |
| Alpha 18 | Phase 2 | Golem, Monsterwolf, Drache als Referenzen; manuelle Mechaniken |
| Alpha 19 | Phase 3 | Universelle konfigurierbare Kampf-KI |
| Alpha 20 | Phase 4 | Individuelle Spezialfähigkeiten und Ausbau der Angriffs-/Bewegungsmechaniken |
| Später | AP34–36 (vertagt) | Optionale präzise Trefferzonen, Anatomie/Funktionsverlust und Schadensdarstellung |
| Danach | Folgephase | Missionen und Kreaturenbegegnungen (Monsterjagden, Rudel, Drachenhöhlen, Bosskämpfe) |
Nach jeder Teilversion GitHub-Build, installierbare ZIP, Spieltest. Alpha17.4/17.5 erhalten die bereits vereinbarten Schnittstellen- und Stabilitätspakete; AP34–36 behalten ihre IDs, werden nicht als erledigt gewertet. Wolf-/Drachenwerte bleiben vorläufig. Keine neuen Monsterassets in Alpha17.2. Details: ARBEITSPAKETE_AKTUELL.md. Alte Planungen bleiben historische Quellen, diese Revision hat Vorrang. Keine Änderungen an main oder privaten Referenzen.

## Alpha17.3 – Implementierungsstand
AP32/33: Rumpf-Rechteck (1–9 je Achse), Anker und Richtungen, Flächenkontakt, konservative Drehhülle, diagonale Sweeps, orientierte bounded A*-Suche für explizite Bewegung/Nahkampf, acht feste Testvarianten mit vorhandener Grafik. Native Laufzeitprüfung und vorherige Alpha17.2-Spielabnahme bleiben offen. Alpha17.4/AP37–38 erst nach Test und Fehlerauswertung. Siehe TESTPLAN_AKTUELL.md.

## Alpha17.4 – Implementierungsstand
AP37: gemeinsame nebenwirkungsfreie Abfragen und Startpfade für aktive Fähigkeiten, Bewegung/Nahkampf und Aura, jobbezogene Ergebnisse und Abbruch. AP38: Reparaturdiagnose und beobachtungsbasierte Materialabrechnung, Roll-Sweep auf tatsächlicher Rumpffläche, Rumpf-Kontakt für begrenzte native Geschossendpunkte/Explosionszellen; Runenplatz- und Bestandsintegration. Reale Abnahme der bisherigen Alpha17.2–17.4 bleibt offen. Frostbite-Warnung und ursprüngliche Ursache der Selbstrekonstruktion nicht als behoben deklarieren. AP39–40 nächste geplante Version; Fehlerreproduktion und Laufzeitprüfung vor Referenzkreaturen/KI.

## Alpha17.5 – AP39/40 Implementierungsstand
AP39: persistente Job-Ergebnisprotokolle, sichere Abbruchpolitik für laufende eigene Fähigkeiten und Rumpfjobs beim Laden, Automation-Verzögerung nach Load, begrenzte Suchzulassung je Karte, Performance-Messung in DevMode, Golem-Testgruppen und synthetische Regression. AP40: kumulative Spielabnahme vorbereitet, nicht bestanden oder als erledigt markiert. Tatsächlicher RimWorld/M3-Spieltest, Save-Migration, vollständige Modliste und reale TPS/FPS ausstehend. Phase2/Alpha18 erst nach dokumentierter Spielabnahme und Fehlerpriorisierung. Keine neuen Monster oder KI vorgezogen.

## Alpha17.6 – AP40 Korrekturen (Nutzerentscheidung)
Selbstrekonstruktion einschließlich zerstörter Teile ist zurückgestellt; keine Änderung ihrer Mechanik. Native Anatomie/Gesundheitsfolgen bleiben, keine zusätzlichen geometrischen Treffer- oder Körperteilgates. Rechte Maustaste für eine ausgewählte eingezogene eigene Kreatur über bestehende MotionAPI; Shift-/Mehrfachauswahl und weitere native Kontextaktionen nicht neu implementiert. Waffenlosigkeit explizit nur für Golem und acht Testgrößen, keine globale Waffenregel oder Entwaffnung alter Saves. Überroller Basisschaden Pawns 100, feste Gebäude 200; Rüstung/Penetration und übrige Mechanik unverändert. Log-Diagnose unterscheidet native Kampfunfähigkeit, Mentalzustand, Betäubung, native Kampfstance und laufenden MSKF-Job. Frühere Alpha17.1-Logdiagnose belegt verfügbare Angriffe nach Faustverlust und später Busy nach Roll; echte Alpha17.6-Laufzeit noch zu prüfen. Frostbite-Konfigurationsmeldung (Steinkörper ohne erfrierbare Teile) bleibt offen, keine künstliche Vulnerabilität. Armor Integrity separat mit/ohne Mod prüfen, nicht umgehen. AP40 bleibt offen. Diese Ergänzung hat für AP40 Vorrang vor früherer Repair-Planung.
