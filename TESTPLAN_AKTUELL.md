# Gemeinsamer Test · 0.0.1-alpha.16

**Nur in einem entbehrlichen neuen Spielstand.** Die Testbefehle erzeugen echte Gegner, Pawns und Material. Vor dem Aufbau speichern. Danach zum Rücksetzen den Ausgangsstand laden. Keine alten Lancer-Golems verwenden.

## 1 · Installation und regulärer Einstieg

1. Alte Kopien beider Modordner vollständig ersetzen. Nur Alpha 16 aktivieren. Reihenfolge Harmony, Core, Biotech, optional Royalty, MSKF Core, MSKF Test Creatures. Für unabhängige Spieler-Mechs ist Biotech nötig. Core allein ohne Testinhalte separat starten.
2. Log auf Version, drei Profile, sechs Zuordnungen, Steuerung, Bewegung, lokale und globale Aura-Hooks sowie XML-Fehler prüfen. VEF nur im entsprechenden Modlauf erwarten.
3. Ohne Entwicklermodus auf der Heimatkarte über **Architekt → Sonstiges (Misc) → Runenplatz** einen Platz setzen. 30 erlaubte Granitblöcke in einem unreservierten Stapel einer Lagerzone innerhalb von zwölf Feldern bereithalten. Platz auswählen, **Golem erschaffen**, Ziel innerhalb zwölf Feldern mit freier 3×3-Fläche wählen. Nach 600 Ticks müssen genau 30 fehlen. Golem ohne Mechanitor einziehen und einzeln wählen.
4. Mit 29 Blöcken, gesperrtem oder abgeholtem Stapel, zwei Plätzen, belegter Ecke, nachträglich besetztem Ziel, Abbruch und Laden während der Wartezeit wiederholen. Keine Bezahlung für einen Fehlschlag. Bei Materialfehlern anhalten und Vorher-Nachher-Save sichern.

## 2 · Aufbau mit drei Debug-Befehlen

Unter **Entwicklermodus → Debug Actions → MSKF** auf einer freien, sichtbaren Heimatkarte testen.

- **Alpha 16: set up encounter (test save only)** wählen, einmal auf freie Fläche klicken und Rechtsklick. Das Spiel pausiert bei erfolgreicher Vorprüfung. Ausgangsgolem im Zentrum, zweiter fünf Felder nördlich, gegnerischer Golem zehn östlich, zwei feindliche Menschen bei (+2,0) und (+5,+1), Verbündeter drei südlich, Granitlager zwei westlich. Eine feindliche menschliche Fraktion ist erforderlich. Bei fehlender Fraktion die bisherigen Spawn-Befehle nutzen. Für jeden Versuchsblock neu laden.
- **Alpha 16: snapshot** protokolliert Tick, Karte, Position, freie Standfläche, Auftrag, Modus, Schutzperson, Körperteilwerte, Timer, Griffe und Granitbestand auf der Karte. Vor und nach Änderungen aufrufen. Der Granitwert zählt auch nicht verwendbare Stapel.
- **Alpha 16: five effect probes on nearest hostile** bei ausgewähltem eigenen Golem prüft die tatsächliche native Aktivierung und Effektzähler am nächsten geeigneten Gegner. Jeweils nur eine Aura aktivieren, dann Überlappung testen. Erwartet werden fünf bestandene Vergleiche bei jeder Einstellung.

|Modus|Erwartete durchgelassene Effekte innerhalb 30|
|---|---|
|Aus|Alle fünf|
|Psycasts|Magie, Technik, Biologie, sonstige Spezialfähigkeit|
|Psycasts und Magie|Technik, Biologie, sonstige Spezialfähigkeit|
|Total|Keine|

## 3 · Bewegung, Kampf und Wechselwirkungen

|Fall|Aktion und Kontrollpunkt|
|---|---|
|Laufen|Gerade und diagonal, 1/2/3 Felder breite Gänge, Kartenrand, Tür, beweglicher Blocker und zwei entgegenkommende Golems. Keine neuen Überlappungen. Auch Kolonisten in die Standfläche schicken. Ziel und Anzahl der Replans protokollieren.|
|West|Trace selected creature facing aktivieren. Ost und West mit identischer Kamera aufnehmen. FACING TRACE Bewegung und Rot4 sowie FACING MATERIAL prüfen. Trefferzonen und normale Nahkampfanweisung testen.|
|Überroller|Zielwahl abbrechen, dann 25 gegen 26 Felder, diagonal, Engstelle, eigene und feindliche Wand, Fels, Verbündeter, großer Gegner und freie Rückstoßfläche. Pro ID höchstens ein Treffer. Abwählen, unterdrücken und laden.|
|Erdbeben und Felswurf|5/6/7 Felder und Betäubung, 20/21 Felder Wurfweite, Einschlagradius 3/4, Dach, Deckung, Schild und Flug-Save. Nur feindliche stehende Ziele.|
|Greifen und Schleudern|Kleinen Gegner am Rand wählen, freie Landezelle bis sieben Felder von ihm anklicken. Zu schwere Ziele, Ecke, Wand, Belegung, Widerstand, Armverlust und Abbruch prüfen. Nach Laden niemand festgehalten.|
|Reparatur|Damage hit zone (5 blunt) am beschädigbaren Teil mehrfach einsetzen. Gelber Riss, roter Riss bei höchstens 25 Prozent, rotes Kreuz bei Verlust. Selbstrekonstruktion auf zwei Granitblöcke innerhalb drei Feldern. Maximal zehn TP an einer Verletzung. Voll, fehlend, konkurrierende Aufträge und Abbruch prüfen.|
|Festung|Wiederholt umschalten. Keine Bewegung oder Rolle, weiterhin Aura. Schadenseingang mit und ohne Modus vergleichen, native Rüstung und Streuung beachten. Modus jederzeit lösen.|
|Wache|Verbündeten auswählen, versetzen, angreifen lassen, wechseln und Schutz beenden. Unerreichbar, Tod und Kartenwechsel prüfen. Kampf-KI aus und an vergleichen.|
|Kampf-KI|Standard aus. Eingezogen im Leerlauf Gegner einzeln und in Gruppen testen. Manuellen Befehl und Warteschlange priorisieren. Kein Angriff auf Verbündete. Bei Körperteilausfall, Total oder Cooldown keine neue Spezialaktion.|
|Aura|29/30/31, zwei Quellen, Kernschaden, lila Feld, X und Fraktionsfilter. Aura: Prepare selected colonist for psycast test, echten Royalty-Cast außerhalb und innerhalb gegnerischer Aura prüfen. Bei feindlicher Debug-Aura DevMode anlassen. Effekt, Kosten, Wärme und Warmup messen. Normale Bewegung und gewöhnliche Waffen bleiben verfügbar.|
|Speichern|Zweimal laden während Rolle, Griff, Wurfvorbereitung, fliegendem Projektil, Erschaffung, Reparatur und nach Zahlung. Laufende Spezialaufträge abbrechen, Timer erhalten, keine zweite Wirkung. Wache, Aura, KI und Festung separat prüfen. Tod, Fraktionswechsel, Despawn und Rückkehr.|
|Modliste|Erst nach Minimaltest. PCL10, SHG, UIG und echte VEF-Aktion bei Aus und Total. Logs GLOBAL BLOCK bzw. VEF BLOCK mit realem Ausbleiben des Effekts abgleichen. Auch ohne Quelle prüfen. Animationen und Rüstungsmods einzeln zuschalten.|

## 4 · Messprotokoll

1/2/10 Golems jeweils dieselbe Strecke und 600 Ticks Leerlauf sowie Kampf vergleichen. TPS, FPS, Loghäufigkeit und Replans protokollieren. Je Fehler Version, Modliste, DLC, Debug-Schalter, Tick, Position, HP, Bestandsdifferenz, Screenshot und Player.log sichern. Ergebnis je Fall bestanden, fehlgeschlagen, blockiert oder ungetestet. Die ursprünglichen Einzeltests in Documentation bleiben als Ergänzung erhalten.
