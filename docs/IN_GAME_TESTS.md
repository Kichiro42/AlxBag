# Test in FFXIV

Diese Liste dient der Prüfung nach dem Build und nach FFXIV-/Dalamud-Updates. Sie dokumentiert erforderliche manuelle Tests und behauptet keine bereits erfolgte Prüfung im Spiel.

## Laden und Lebenszyklus

- [ ] `AlxBag.dll`, `AlxBag.Core.dll` und `AlxBag.json` liegen gemeinsam im Plugin-Ordner.
- [ ] Plugin über die Entwicklerpfade aktivieren; `/xllog` zeigt keine AlxBag-Ladefehler.
- [ ] `/alxbag`, `/alxbag config` und `/alxbag help` funktionieren.
- [ ] Plugin bei geöffnetem Fenster deaktivieren und wieder aktivieren; keine doppelten Fenster oder Befehlseinträge.
- [ ] Ausloggen und mit einem anderen Charakter einloggen; keine Gegenstände des vorherigen Charakters sichtbar.
- [ ] Zonenwechsel und Ladebildschirme verursachen keine Fehler oder neuen Phantomgegenstände.

## Inventar und Darstellung

- [ ] Normale Taschen mit dem Spielinventar vergleichen: Menge, HQ/NQ und ursprünglicher Slot stimmen überein.
- [ ] Die Kapazitätszeile zeigt freie Plätze und belegt/gesamt korrekt. Suche, Kategorien und zusammengefasste Stapel ändern diese tatsächliche Kapazität nicht; Erwerb/Verbrauch eines vollständigen Stapels aktualisiert sie.
- [ ] Unter „Freie Plätze“ erscheinen genau so viele leere Slot-Felder wie tatsächlich frei sind. Über die Seitenleiste den Bereich auswählen; Suche und Kategorieauswahl erzeugen keine zusätzlichen Leerfelder. Erwerb und vollständiger Verbrauch eines Stapels ändern die Anzahl korrekt.
- [ ] Ein vorhandenes Item innerhalb des Inventars verschieben; die Übersicht aktualisiert sich.
- [ ] Eine Menge aufteilen und wieder zusammenlegen; Gesamtmenge bleibt korrekt.
- [ ] HQ- und NQ-Stapel desselben Items erscheinen getrennt.
- [ ] Ausrüstungsgegenstände und Sammelstücke mit identischer Gegenstands-ID bleiben einzeln.
- [ ] Quellen für Arsenal und angelegte Ausrüstung einzeln aktivieren; Darstellung mit dem Spiel vergleichen.
- [ ] Satteltaschen öffnen und als Quelle aktivieren; verfügbare Daten und Mengen vergleichen. Zusätzliche Satteltaschen nur mit entsprechendem Zugang prüfen.
- [ ] Symbolgröße, Raster-/Listenansicht, Sortierung und eingeklappte Kategorien ändern; Konfiguration nach Neuladen erhalten.
- [ ] Automatisches Öffnen aktivieren: Öffnen und Schließen des Spielinventars synchronisiert AlxBag. Ein mit `/alxbag` manuell geöffnetes Fenster bleibt unabhängig.

## Kategorien und Suche

- [ ] Einen Gegenstand favorisieren; er erscheint in „Favoriten“, sofern keine eigene Zuordnung greift.
- [ ] Einen Gegenstand einer eigenen Kategorie zuordnen; Zuordnung nach Plugin-Neuladen erhalten.
- [ ] Ein Symbol mit gedrückter Strg-Taste auf eine Kategorie in der Seitenleiste ziehen; Zuordnung gilt für diesen Itemtyp und bleibt nach Neuladen erhalten.
- [ ] Eigene Kategorie mit `hq category:materials` anlegen; passende Gegenstände erscheinen dort.
- [ ] Zwei passende Regeln anlegen; die erste gewinnt. Eine manuelle Zuordnung hat Vorrang.
- [ ] Leere Suchregel beansprucht keine Gegenstände automatisch.
- [ ] `hq`, `nq`, `favorite`, `id:`, `ilvl:>=`, `source:` und `-collectable` einzeln prüfen.
- [ ] Eine ungültige oder unvollständige Suche eingeben; keine Ausnahme im Log.
- [ ] Gegenstand neu erhalten; NEU-Markierung erscheint. `/alxbag clearnew` entfernt sie.
- [ ] Vorhandene Gegenstände nur umsortieren; dies erzeugt keine NEU-Markierung.

## Native Interaktion und Paket

- [ ] Mit Rechtsklick auf ein Symbol das Originalmenü öffnen: AlxBag bleibt sichtbar und das Menü ist darüber lesbar und bedienbar. Beim Schließen verschwindet ausschließlich das Menü.
- [ ] Ein Untermenü sowie „Aufteilen“ und „Wegwerfen“ bis zum Dialog öffnen; AlxBag bleibt sichtbar und gibt nur die jeweilige Menü-/Dialogfläche frei. Dialog abbrechen; das Inventar bleibt an derselben Position.
- [ ] Mit Strg+Rechtsklick Favoriten und Kategorien bearbeiten; es öffnet sich dabei kein Spielmenü.
- [ ] Einen verwendbaren Gegenstand aus den Taschen doppelklicken; genau eine Verwendung. HQ und NQ getrennt prüfen. Ein nicht verwendbarer Gegenstand wird vom Spiel abgewiesen.
- [ ] Ein verwendbares NQ-Item und sein HQ-Gegenstück aus AlxBag auf eine entsperrte Hotbar ziehen; das Spiel übernimmt jeweils den passenden Itemtyp und die Qualität. AlxBag bleibt währenddessen durchgehend sichtbar.
- [ ] Das Originalinventar im Spiel umsortieren und Items aus allen vier Taschen auf die Hotbar ziehen; die Zuordnung folgt der Spielsortierung und übernimmt weiterhin das ausgewählte Item.
- [ ] Originalinventar und AlxBag weit auseinander positionieren; das gezogene Symbol bleibt dicht am Mauszeiger. Mit unterschiedlicher Spiel-UI-Skalierung wiederholen.
- [ ] Ein Item über die Mitte, Kategorien, Fensterkante und Titelleiste von AlxBag ziehen; eine kleine Aussparung folgt dem sichtbaren Symbol einschließlich Mengenanzeige. Beim Ablegen oder Abbrechen verschwindet ausschließlich die Aussparung.
- [ ] Einen großen Spielcursor verwenden: Während des Ziehens erscheint ausschließlich der Spielcursor, ohne zusätzlichen flackernden Pfeil. Das Item liegt nordwestlich des Cursor-Hotspots; nach Ablegen, Abbrechen und Plugin-Entladen ist die vorherige Cursorsteuerung wiederhergestellt.
- [ ] Auch ohne Ziehen nur ein Cursor: Hand über Items, Textcursor über dem Suchfeld, Pfeil über freien Flächen und passende Größenänderungspfeile am Fensterrand. Beim Verlassen von AlxBag, Öffnen nativer Menüs und Entladen wird die Cursorsteuerung korrekt übergeben; auch den FFXIV-Softwarecursor prüfen.
- [ ] Ein Ziehen abbrechen, indem außerhalb einer Hotbar losgelassen beziehungsweise Escape gedrückt wird; AlxBag bleibt sichtbar und kein Item wird bewegt oder verwendet.
- [ ] Den Hotbar-Drag bei geschlossenem Originalinventar oder einem nicht sichtbaren Item versuchen; nachvollziehbare Meldung, keine verbleibende Eingabesperre.
- [ ] Während eines offenen Menüs beziehungsweise Ziehvorgangs ausloggen oder Plugin deaktivieren; keine verbleibenden Eingabesperren oder verspäteten Aktionen.
- [ ] Gegenstand nach einer Aktualisierung verschieben und eine zuvor dargestellte Aktion auslösen; veraltete Slotdaten werden abgewiesen.
- [ ] Aus `artifacts/latest.zip` in einen separaten lokalen Ordner entpacken und diesen Build als Entwicklerplugin laden.
- [ ] Für eine Repository-Verteilung ZIP-Adresse und JSON-Adresse unabhängig in einem Browser prüfen; danach Installation über das eigene Repository testen.

Bei Fehlern die genaue Aktion, FFXIV-/Dalamud-Version und relevante AlxBag-Zeilen aus `/xllog` dokumentieren.
