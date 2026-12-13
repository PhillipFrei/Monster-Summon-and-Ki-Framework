# MSKF Alpha 15 · Stand für den Spieltest

Basis cc595b137f50cf9cbb48379fdb5f8aadbc0bff07. Entwicklung auf dev/alpha15-active-abilities. 15.0.1 bis 15.0.3 sind interne Phasenkennungen, keine späteren Releases. Installationsversion 0.0.1-alpha.15. Kein Merge nach main.

|Phase|Commit|Core grün|Probe grün|Artefakt|SHA-256 des GitHub-Wrappers|
|---|---|---|---|---|---|
|15.0.1|787ed01664d7763734561e87fc46df123559642d|49135740078|49135740077|16684878427|a63bdb4ce69f868ca7f462d41cb8750b62890bc8d82f308ad5fb5cc8560d5d6b|
|15.0.2|75440ea45fd67ad74ebef63e955461bba486f8a7|49135930816|49135930766|16684844873|ecd47221d88137afec9be3e9e2eedde3d2fd5293916323025aad2feccf23ff32|
|15.0.3|22028ac5b2730048e30ce7faaf703c228adde279|49136112354|49136112398|16685173259|e7a8f556cbe93e36a93d45b10d6e9e4727b0af3899b45a44a240f8245c71e5bc|

## Umsetzung und Grenzen

* AP11. ActiveDef mit eigenem JobDef je Aktion und Liste activeSkills im CreatureProfileDef. ActivePawn ist die opt-in Pawn-Klasse. ActiveOrders.Order ist der gemeinsame Einstieg für Spieleraufträge. Aktuell nur ein einzelner eingezogener, unabhängig kontrollierbarer Spieler-Mech. Ein Jobkanal, keine automatische KI. Die Aura läuft separat. Movement bzw. NativeSpecial werden durch Total blockiert.
* AP12. Überroller mit 15 Ticks Vorbereitung, 25 Feldern, 12 Feldern/s entlang des Rasterwegs, drei Feldern Breite und beiden Zwischenflächen einer Diagonale. 50 Blunt, 100 gegen feindliche zerstörbare Blocker oder natürliche Felsen. 1200 Ticks Sperre. Nur nach Freiräumen weiterfahren. Kleine stehende Gegner bei freiem Weg bis drei Felder verschieben. Große Ziele oder unklarer Weg führen zum Stopp. Liegende und Leichen bleiben unbehelligt. Keine Freundschäden als Vorgabe. Die 1.7-Position aktualisiert Raster und Regionen, Notify_Teleported setzt pro geprüftem Schritt den Pather zurück. Kein vollständiger Ersatz der normalen Laufereignisse, insbesondere Fallen im Test prüfen.
* AP13. Eigene prozedurale, rotierende Runenkugel als Platzhalter mit gemeinsamem Material. Wechsel am Ende der Vorbereitung, Rückkehr mit Jobende. Kein interpoliertes Zusammenfalten. Vorläufige Icons. Grün bedeutet frei, gelb Kontakt, roter Rahmen erste betroffene Standfläche, weiß Ziel. Kein globaler Renderpatch.
* AP14. Erdbeben um die eigene Zelle, 45 Ticks Vorbereitung, Radius 6 einschließlich, 35 Blunt, nach wirksamem Schaden bis 120 Ticks über StunHandler.Notify_DamageApplied. Bodeneffekt auch durch Wände. 1080 Ticks Sperre. Native Ringgrafik als provisorische Welle.
* AP15. Felswurf in 40 Ticks auf eine sichtbare Zelle bis 20. Start und Ziel ohne Dach. Flacher nativer Projektilpfad mit Deckung und Abfang, kein Dachsturz. Ein Einschlag mit Radius 3, Sichtlinie und 45 Blunt. 900 Ticks Sperre. Kein Explosions-Zweitschaden. Nach Abwurf eigenständiges Projektil, Schildabfang ohne Flächeneffekt. Beide Flächen verwenden eindeutige Things einschließlich registrierter großer Standflächen. Gebäudeschaden hier standardmäßig null. Kern und ein Arm erforderlich.
* AP16. Zwei erlaubte Granitblöcke aus einem Stapel in gültiger Lagerzone der Heimatkarte, in Sicht und erreichbar innerhalb von drei Feldern. Spieler oder fraktionslos in dieser Zone. Keine Regale oder Inventare. Ein reservierter Stapel, 120 Ticks Vorbereitung, 1200 Ticks Sperre. Bis 10 TP an einer nicht permanenten Verletzung mit größtem reparierbarem Anteil. Kosten auch bei kleinerer Heilung gleich. SplitOff und Heal im selben Aufruf, Rückgabe bei ausbleibender Verringerung. Keine Gliedmaßen, Narben oder Krankheiten. Kernregel wie Aura. Fremde Eingriffe in die Transaktion im Spiel prüfen.
* AP17. Absolute Spielticks ab validiertem Start, kein Erstatten bei Abbruch. Pro Pawn und Def-Name unter mskfCooldownV1, kein globaler Cache. Fehlende Einträge frei, unbekannte inaktiv. Rollen, Vorbereitung und Reparatur brechen beim Laden ab. Bereits bezahlte Wirkung bleibt. Native Projektile speichern Def und Verbrauchsmarker. Keine Migration alter Pawn-Klassen. Für 14.7-Saves neue Golems erzeugen. Fremdsteuerung, Despawn und Tod dürfen keine weiteren Jobschritte bewirken.
* AP18. Build und Prüfsuite siehe Actions des jeweiligen Commits. Alle Werte sind vorläufig in TestCreatures/1.7/Defs/Active.xml. AP08–10, West-Mirror, Fremdmod-Interaktion und alle neuen Ingame-Fälle bleiben offen. Als Nächstes den Testplan durchlaufen und Fehler mit Version, Log, Position und Vorher-Nachher-Werten belegen.

## Abnahme AP18 · 13.12.2026

Installationsbuild vom Commit 81a6246991641e6194fbc7d107d52f20ba2b8dd0, Git-Tree 876896c66a0bcee252a45912019699b7bd72db4d. [Core 49136466353](https://github.com/PhillipFrei/Monster-Summon-and-Ki-Framework/actions/runs/49136466353) und [Probe 49136466414](https://github.com/PhillipFrei/Monster-Summon-and-Ki-Framework/actions/runs/49136466414) erfolgreich. Der lokale Quellbaum entspricht dem Git-Tree des Builds. Die DLL wurde zusätzlich gegen die native Assembly-CSharp 1.7.5028 rev893 kompiliert. Keine Laufzeitabnahme.

|Datei|Bytes|SHA-256|
|---|---:|---|
|GitHub-Artefakt 16686075233 mit äußerer ZIP|–|b0172ce14f61ac24945a125736af6cc11c20cce291166bbe4eddc3fa47665ae8|
|MSKF_0.0.1-alpha.15.zip|244157|4f91aec7520d766d9fa7a4b39d6ced7ef8d6683e9259426898642cbdd48ca413|
|MSKF.Core.dll im Installer|168960|0f41af5901468b8ba89d31d574e196a405f74afe5f117a26fe6681f10a722f56|

Die Actions-Prüfung hat das Artefakt erneut geladen und den Hash des enthaltenen Installers geprüft. Für den Chat wurde diese innere ZIP über das Actions-Protokoll übertragen und der Hash nochmals verglichen. CRC, 19 Dateien in zwei Modordnern, MZ, Versionen, IDs, XML, Sprachschlüssel und Quelle stimmen. Alle sieben PNGs bytegleich. Gegenüber 14.7 sind die Körperdefinitionen, die Rüstung, die Aura und die Proben unverändert. Die vier aktiven Aktionen sind als Prototypen gebaut. Die Ingame-Fälle im [Testplan](TEST-Alpha15.md) stehen aus.
