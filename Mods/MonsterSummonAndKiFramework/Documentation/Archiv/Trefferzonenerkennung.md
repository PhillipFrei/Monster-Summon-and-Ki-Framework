# Archiv – geometrische Trefferzonenerkennung (Alpha 17.1)

## Gesicherter Stand
Vollständiger GitHub-Quellstand: `2eabc31942602f2826f8933ed472a6f6c4d96ee4`.
Archivzweig: `archive/alpha17.1-hit-zones` – unveränderte Momentaufnahme des erfolgreichen Alpha-17.1-Builds.
https://github.com/PhillipFrei/Monster-Summon-and-Ki-Framework/tree/archive/alpha17.1-hit-zones
CI: https://github.com/PhillipFrei/Monster-Summon-and-Ki-Framework/actions/runs/49290123946

Die Momentaufnahme enthält alle Quellen, XML-Definitionen, Grafiken, Debug-Funktionen, Tests, Projekt- und Build-Dateien des damaligen Repository-Stands. Sie bewahrt auch die Abhängigkeiten zwischen Kollision, Bewegung, Angriffen und anatomischer Auswertung; es wurde nichts aus dem Archiv herausgeschnitten. Die CI war erfolgreich, eine Spielabnahme lag noch nicht vor.

## Inhalt und Einstiegspunkte
- `Source/Core/HitZoneResolver.cs`: geometrische Trefferzonenauswahl, lokale/Weltkoordinaten, Annäherungs- und Segmenttests.
- `Source/Core/BodyPartMapping.cs`: Zuordnung zu nativen BodyPartRecords.
- `Source/Core/CreatureProfileDef.cs`: HitZoneSpec, Trefferzonen, experimentelle Opt-ins für Nahkampf, Geschosse und Explosionen.
- `Source/Core/PartAbilityRules.cs`: körperteilabhängige Fähigkeitsbedingungen.
- `Source/Core/HitZoneOverlay.cs`: Debug-Anzeige von Zonen, Rumpffläche und Pfad.
- `Mods/MonsterSummonAndKiFrameworkTestCreatures/1.7/Defs/CreatureProfiles.xml`: Referenzkonfigurationen, Körperteilregeln und Zonen.
- `Source/FootprintTests/`: damalige Regressionstests.
- `Documentation/TEST-Alpha17.1.md`: Spieltestanforderungen.

## Neue Entwicklungsentscheidung (14.12.2026)
Kreaturen als zusammenhängende Einheit mit einer Rumpf-Kollisionsfläche behandeln. Der Rumpf berücksichtigt Türen, Wände und Hindernisse; überstehende Körperteile erhalten keine eigenen Kollisionsflächen. Treffer werden nativ und gewichtet anatomisch verteilt, statt nach exakten geometrischen Trefferzonen. Körperteile können weiterhin definierte Angriffe darstellen. Präzise Trefferzonen, körperteilabhängige Sperren und erweiterte Schadensdarstellung werden bis nach Kreaturenfundament und KI zurückgestellt. Native Körperdefinitionen und grundlegende Gesundheit bleiben erhalten.

Die Archivierung selbst verändert kein Laufzeitverhalten. Im Alpha-17.1-Profil sind die experimentellen Trefferzonen noch aktiviert. In einem gesonderten Folge-Arbeitspaket sind `experimentalMeleeHitZones`, `experimentalProjectileHitZones`, `experimentalExplosionHitZones`, `partVisuals` sowie körperteilabhängige Bedingungen und ihre Aufrufer zu prüfen und geeignet zu deaktivieren; die Kollisions-, Bewegungs-, Angriffs- und Reparaturfunktionen dürfen dabei nicht versehentlich entfallen. Kein einfaches Löschen der Körperteilregeln ohne Prüfung ihrer Verbraucher.

## Spätere Reaktivierung
Den Archivzweig nicht für die laufende Entwicklung verwenden und nicht in den aktuellen Branch zurückmergen. Bei Bedarf einen neuen Arbeitszweig vom dann aktuellen Stand erstellen, die archivierten Module und Abhängigkeiten einzeln vergleichen und portieren. Native RimWorld-APIs und aktuelle Profile neu prüfen, Regressionstests und Spieltests durchführen. Die archivierten Opt-in-Flags dokumentieren das alte Verhalten, garantieren keine spätere Kompatibilität.

Dieses Dokument ist ein Verweis im Core-Modordner; der vollständige Quellcode-Snapshot liegt auf GitHub, nicht als zusätzliche aktive DLL im Mod.

## Alpha 17.2
AP31a setzt die geometrischen Routing-Flags, `experimentalAnatomyEffects` und `partVisuals` im ausgelieferten Golem auf false. Die historischen Definitionen bleiben erhalten, aber lokale Schutzregeln, eigene Körperteil-Gates, Griff-HP-Prüfung, gezielte Anatomie-Dev-Aktionen und geometrisches Overlay sind im vereinfachten Profil nicht aktiv. Rumpf-Kollision, native Anatomie und Fähigkeiten bleiben. Archivbranch bleibt unverändert. Spätere Portierung muss auch die neue Flag prüfen; nicht blind zurückmergen. Die ZIP enthält dieses Dokument, nicht eine zweite aktive DLL.
