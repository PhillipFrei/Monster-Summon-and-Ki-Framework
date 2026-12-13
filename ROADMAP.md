# MSKF · Alpha 16 · Bearbeitungsstand

Die Spalte Prüfung nennt automatisierte Nachweise oder den Umfang der Implementierung. Alle 18 Pakete sind im kumulativen Quellstand enthalten. Kein neuer Spieltest wurde durchgeführt. Ein grüner Build belegt keine Laufzeitabnahme.

|AP|Im Build enthalten|Prüfung und offene Spielbeobachtung|
|---|---|---|
|11|Aktive XML-Defs, zentraler Auftrag, DE/EN|Bindungen und Texte geprüft. Eingezogene Einzelauswahl testen.|
|12|Überroller mit Sweep, Rückstoß und Hindernissen|Raster und Trefferliste geprüft. Dynamische Kollision und Türen offen.|
|13|Prozedurale Runenkugel, Vorschau|Kompiliert. Platzhalter, keine interpolierte Faltanimation.|
|14|Schockwelle und native Betäubung|Radius und API geprüft. Immunitäten und Effekte offen.|
|15|Felswurf über natives Projektil|Impact-Signatur geprüft. Flug, Deckung, Abfang und Laden offen.|
|16|Reparatur aus reserviertem Stein|Kosten und HP-Grenzen geprüft. Konkurrenz und Rückgabe offen.|
|17|Abklingzeit pro Pawn und Def, Abbruch beim Laden|Tickgrenzen und Einmalverwendung geprüft. Echte Speicherzyklen offen.|
|18|Alpha 15 separat erhalten|Historischer Build, Installer und Prüfsummen in Documentation/UEBERGABE.md.|
|19|Zusammenhängender nativer Mehrfeldweg|A*, API und Gänge geprüft. Umwege, Stau und Bewegung im Spiel messen.|
|20|Beidseitige Eintrittskontrolle für Standflächen|1–4 Felder Radius und Diagonalen geprüft. Keine Garantie für Fremdteleports.|
|21|Abschaltbare Kampf-KI|Wertung und Zielgrenzen geprüft. Manuelle Priorität und Taktik testen.|
|22|Runenplatz ohne Debugmodus|Rezept und Kosten geprüft. Steuerung, Rückabwicklung und Platzierung offen.|
|23|Festung mit einfachem Schadensfaktor|XML und Kompilierung geprüft. Vergleich bei gleicher Trefferart ausstehend.|
|24|Schutzperson und Abwehr|Kompiliert. Wechsel, Abbruch und Verfolgung prüfen.|
|25|Greifen, Landezelle und Widerstand|Gemeinsame Geometrie und Armregeln geprüft. Bewegungsfreigabe offen.|
|26|Sechs Schadensmarkierungen und Westdiagnose|Schwellen geprüft. Keine abtrennbaren Sprite-Segmente.|
|27|Native globale Aktivierung, optionale VEF-Anbindung und klassifizierte Defs|Signaturen und Kategorien geprüft. Echte Fremdwirkungen und separates Magiesystem offen.|
|28|Debug-Begegnung, Statusbericht, fünf Effektproben und Paketprüfung|Automatische Tests im Build. Gemeinsamer Spieltest gemäß TESTPLAN_AKTUELL.md.|
 
## Reihenfolge nach dem Build

1. Minimaler Start und reguläre Erschaffung, dann Testbegegnung und Sicherungszyklen. Zuerst Blocker beheben, die Steuerung, Positionen, Material oder Spielstände betreffen.
2. AP08–10 und Alpha 14.7 weiterführen. Bewegung und Nahkampf, Trefferzuordnung, Rüstung, Westansicht, Aura-Persistenz, echte Royalty-Kosten sowie die ursprünglichen drei Effektproben bleiben im Test. Historische Frostbite- und Fremdmodfehler getrennt beurteilen.
3. Volle Modliste mit VEF, PCL10, SHG und UIG separat. Reale Messwerte vor Optimierung. Zusätzliche Adapter nur nach Prüfung konkreter aktiver Implementierungen.
4. Die ursprünglichen A01–A13 und T01–T27 bleiben gültig. Wolf, Drache, Flug, Reiter und spätere Beschwörung kleiner Golems aus neun belegten Steinfeldern sind eigene Ausbauschritte.
