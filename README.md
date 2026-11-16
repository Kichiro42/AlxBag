# AlxBag

Eine kategorisierte Inventaransicht für **Final Fantasy XIV / XIVLauncher / Dalamud**, inspiriert von AdiBags und ArkInventory. Zielplattform dieser Version: Windows x64, **Dalamud API 15**, .NET 10.

AlxBag zeigt Gegenstände in einer gemeinsamen, nach Kategorien gegliederten Tasche. Eigene Kategorien, Suchregeln und Favoriten bestimmen die Darstellung. Die Zuordnung verändert die AlxBag-Ansicht; sie verschiebt keine Gegenstände zwischen tatsächlichen Spielslots.

## Funktionen

- Live-Übersicht des Inventars, optional mit Arsenal, angelegter Ausrüstung und geladenen Chocobo-Satteltaschen.
- Dauerhaft sichtbare freie und belegte Taschenplätze; zusätzliche ausgewählte Lagerquellen werden getrennt angezeigt. Die Zählung bleibt unabhängig von Suchfiltern und Kategorien.
- Leere Slot-Felder wie im Spiel unter „Freie Plätze“, nach Lagerquelle getrennt. Der Bereich lässt sich einklappen und über die Seitenleiste direkt auswählen; ausgefilterte Items werden nicht als freie Plätze gezählt.
- Automatische Kategorien anhand der Spieldaten, beispielsweise Ausrüstung, Materialien, Verbrauchsgüter, Materia und Farbstoffe.
- Symbole oder Listenansicht, veränderbare Symbolgröße, Sortierung nach Name, Menge oder Gegenstandsstufe.
- Zusammengefasste Stapel mit Gesamtmenge und Anzeige der ursprünglichen Slots. HQ und NQ bleiben getrennt; Ausrüstung und Sammelstücke bleiben einzeln.
- Favoriten, manuelle Kategoriezuweisung und eigene Kategorien mit Suchregeln.
- Suche nach Namen und Kategorien sowie Qualitäts-, Quellen- und Gegenstandsstufenfilter.
- Markierung neu hinzugekommener Gegenstände, zurücksetzbar über die Oberfläche oder `/alxbag clearnew`.
- Optionales Öffnen zusammen mit dem normalen Inventarfenster.

## Lokal bauen

Benötigt werden das [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) und eine aktualisierte XIVLauncher-/Dalamud-Installation. Eine installierte .NET-Laufzeit allein genügt zum Kompilieren nicht.

Das [Dalamud SDK](https://github.com/goatcorp/Dalamud.NET.Sdk) findet die Bibliotheken unter `%APPDATA%\XIVLauncher\addon\Hooks\dev`. Ein anderer Ordner lässt sich über `DALAMUD_HOME` oder den Parameter `-DalamudHome` angeben.

Im Projektverzeichnis in PowerShell ausführen:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Das Skript nutzt ein vorhandenes SDK unter `.tools\dotnet` bevorzugt, andernfalls `dotnet` aus dem Suchpfad. Es installiert keine Software. `-ExecutionPolicy Bypass` gilt nur für diesen PowerShell-Prozess und ändert keine gespeicherte Richtlinie. Ein expliziter Pfad ist ebenfalls möglich:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1 -DotnetPath 'C:\Program Files\dotnet\dotnet.exe'
```

Es führt zuerst die Kernlogiktests aus, baut anschließend das Plugin und erstellt:

| Datei | Verwendung |
| --- | --- |
| `artifacts\AlxBag\AlxBag.dll` | Lokal in Dalamud laden |
| `artifacts\AlxBag\AlxBag.Core.dll` | Mitgelieferte Plugin-Abhängigkeit |
| `artifacts\AlxBag\AlxBag.json` | Erzeugtes Plugin-Manifest |
| `artifacts\latest.zip` | Verteilbares Plugin-Paket |

Das Paket enthält die eigenen Laufzeitdateien. Die von Dalamud bereitgestellten Bibliotheken werden nicht mitgeliefert. Der GitHub-Workflow baut dasselbe Paket und legt es als Workflow-Artefakt ab; er veröffentlicht kein Release. Das Build-Skript lehnt Dalamud-Bibliotheken mit einer anderen Hauptversion als 15 ab, damit eine spätere Aktualisierung des Downloadkanals nicht stillschweigend ein unpassendes Paket erzeugt.

## In XIVLauncher / Dalamud hinzufügen

1. FFXIV über XIVLauncher mit aktiviertem Dalamud starten.
2. Im Spiel `/xlsettings` öffnen und unter **Experimental / Experimentell → Dev Plugin Locations** den vollständigen Pfad zu `artifacts\AlxBag\AlxBag.dll` hinzufügen.
3. Bei diesem Arbeitsverzeichnis lautet der Pfad `E:\AlxBag\artifacts\AlxBag\AlxBag.dll`.
4. Speichern und das Plugin unter `/xlplugins` bei den Entwicklungsplugins aktivieren. Die DLL und die übrigen Paketdateien müssen im selben Ordner bleiben.
5. Mit `/alxbag` die Taschenübersicht öffnen.

Der Haken **Enabled** neben dem Entwicklerpfad aktiviert nur die Suche nach der DLL. AlxBag muss zusätzlich im Plugin-Installer aktiviert werden. Falls `/alxbag` als unbekannt gemeldet wird, öffne `/xlplugins`, suche unter den installierten beziehungsweise Entwicklungsplugins nach **AlxBag** und wähle **Aktivieren / Enable**. Ein Logeintrag wie `AlxBag ... loadPlugin: false` bedeutet, dass Dalamud die DLL erkannt hat, das Plugin aber noch deaktiviert ist.

Die [Dalamud-Dokumentation zum Laden eigener Plugins](https://dalamud.dev/faq/getting-started/) beschreibt die Entwicklerpfade. Bezeichnungen können je nach Dalamud-Sprache abweichen. Nach einem API-Wechsel muss das Plugin für die neue Dalamud-Version angepasst und neu gebaut werden.

## Bedienung

| Befehl | Wirkung |
| --- | --- |
| `/alxbag` | Fenster öffnen oder schließen |
| `/alxbag config` | Einstellungen und eigene Kategorien öffnen |
| `/alxbag refresh` | Inventar neu einlesen |
| `/alxbag clearnew` | NEU-Markierungen zurücksetzen |
| `/alxbag help` | Kurzhilfe anzeigen |
| `/alxbag dragdebug` | Sichtbare Inventarplätze und deren Spielsortierung unter `/xllog` protokollieren |
| `/alxbag hq ilvl:>=600` | Fenster mit einer Suche öffnen |

Im Fenster lassen sich Quellen, Darstellung und Sortierung auswählen. Die Gegenstände bedienst du so:

| Eingabe | Wirkung |
| --- | --- |
| Rechtsklick | Originales FFXIV-Kontextmenü; bei zusammengefassten Stapeln zuerst den ursprünglichen Platz auswählen |
| Doppelklick links | Einen verwendbaren Gegenstand aus den normalen Taschen benutzen |
| Links ziehen | Nativen Drag starten, beispielsweise zum Ablegen auf einer Hotbar |
| Strg+Rechtsklick | Favoriten und Kategoriezuweisungen |
| Strg+Ziehen | Diesen Itemtyp einer Kategorie in der Seitenleiste zuweisen |

Während eines nativen Menüs oder Ziehvorgangs bleibt AlxBag sichtbar. Die Maus bedient in dieser Zeit das Spiel; unter dem Spielmenü, seinen Dialogen und dem gezogenen Symbol spart AlxBag nur deren jeweilige Fläche aus. Die übrige Übersicht bleibt stehen. Zum Hotbar-Ziehen muss das passende Originalinventar geöffnet sein und den Gegenstand anzeigen; die Hotbar muss entsperrt sein. Ob ein Gegenstand auf einer Hotbar abgelegt oder benutzt werden kann, entscheidet das Spiel. Escape beziehungsweise Loslassen beendet einen Ziehvorgang. Der Doppelklick verwendet einen einzelnen Gegenstand vom angezeigten ursprünglichen Platz, auch bei zusammengefassten Mengen.

Kategorien können eingeklappt werden. In den Einstellungen können eigene Kategorien mit einer optionalen Suchregel angelegt werden. Eine Kategorie ohne Regel dient der manuellen Zuordnung.

Ein automatisch mit dem Spielinventar geöffnetes AlxBag-Fenster schließt sich zusammen mit diesem. Über `/alxbag` manuell geöffnete Fenster bleiben unabhängig davon geöffnet.

Die Reihenfolge bei der Zuordnung ist: **manuelle Zuordnung → erste passende eigene Regel → Favoriten → automatische Kategorie**. Bei mehreren passenden Regeln gewinnt die zuerst angelegte beziehungsweise zuerst gelistete Regel. Favoriten gelten für die Gegenstands-ID und damit für deren HQ- und NQ-Varianten.

### Suche und Regeln

Mehrere Ausdrücke werden mit **UND** verknüpft. Anführungszeichen halten einen Ausdruck zusammen; ein Minuszeichen schließt ihn aus. Suchbegriffe und Namen beziehen sich auf die Sprache deiner FFXIV-Spieldaten.

| Ausdruck | Bedeutung |
| --- | --- |
| `hq`, `nq` | Hohe oder normale Qualität |
| `favorite`, `favorit` | Als Favorit markiert |
| `new`, `neu` | Neu markiert |
| `collectable` | Sammelstück |
| `-collectable` | Sammelstücke ausblenden |
| `id:5333` | Exakte Gegenstands-ID |
| `ilvl:>=600`, `ilvl:<700` | Gegenstandsstufe vergleichen |
| `name:"Gesuchter Name"` | Teil des Gegenstandsnamens |
| `category:materials` | Automatische Kategorie oder Spieldatenkategorie |
| `source:bags` | Normales Inventar |
| `source:armory` | Arsenal |
| `source:equipped` | Angelegte Ausrüstung |
| `source:saddlebag` | Chocobo-Satteltasche |
| `source:premium` | Zusätzliche Satteltasche |
| `source:bags\|saddlebag` | Eine dieser Quellen |

Beispiel für eine eigene Kategorie „HQ-Handwerk“: `hq category:materials`. Beispiel für hochwertige Ausrüstung: `category:equipment ilvl:>=600`. Quellenfilter durchsuchen die in den Einstellungen aktivierten Quellen. `category:` bezieht sich auf die automatische beziehungsweise spielseitige Kategorie, damit Regeln keine rekursive Abhängigkeit von eigenen Kategorien erzeugen.

## Als eigenes Plugin-Repository verteilen

Für den normalen Dalamud-Installer werden ein öffentlich erreichbares ZIP und eine separat gehostete JSON-Liste benötigt. Dieses Projekt enthält **keine bereits veröffentlichte Repository-Adresse**.

1. `artifacts\latest.zip` nach einem erfolgreichen Build als Release-Datei oder auf einem HTTPS-Host bereitstellen.
2. Mit der tatsächlichen direkten Downloadadresse eine Repository-Datei erzeugen:

```powershell
$releaseUrl = Read-Host 'Direkte HTTPS-Downloadadresse von latest.zip'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\New-PluginRepository.ps1 -ReleaseZipUrl $releaseUrl -Version '0.1.7.0'
```

3. Die erzeugte `artifacts\repo.json` ebenfalls öffentlich über HTTPS bereitstellen. Die Version muss mit dem Manifest des gebauten ZIPs übereinstimmen. Das Skript prüft die Adressform; es testet die Erreichbarkeit des Uploads nicht.
4. Die öffentliche **JSON-Adresse** unter `/xlsettings → Experimental → Custom Plugin Repositories` hinzufügen, speichern und anschließend AlxBag über `/xlplugins` installieren.

Die [Manifest- und Paketdokumentation](https://github.com/goatcorp/DalamudPackager) beschreibt die erzeugten Dateien. Das Plugin ist für eigene Tests und ein eigenes Drittanbieter-Repository vorbereitet. Eine Einreichung in das offizielle Repository ist nicht Teil dieses Projekts; hierfür gelten zusätzlich die [Dalamud-Regeln zum KI-Einsatz](https://dalamud.dev/plugin-publishing/ai-policy/).

## Grenzen und Prüfung

Die Version ist eine erste Implementierung. Ein erfolgreicher Build und bestandene Kernlogiktests ersetzen den Test in einer laufenden FFXIV-Sitzung nicht. Der Ablauf dafür steht in [docs/IN_GAME_TESTS.md](docs/IN_GAME_TESTS.md).

Das Plugin liest die lokal verfügbaren Inventardaten. Die vier normalen Taschen sind enthalten; eigene Währungs-, Kristall- und Schlüsselgegenstandscontainer sind ausgeschlossen. Die automatische Kategorie „Kristalle“ greift nur, wenn ein entsprechendes Item in einer der unterstützten Quellen vorkommt. Satteltaschen müssen vom Spiel geladen worden sein; öffne sie bei Bedarf. Nicht mehr geladene Quellen verschwinden aus der Ansicht. Es gibt keine persistente Lagerdatenbank für Retainer oder ausgeloggte Charaktere.

Für das native Spiel-Kontextmenü muss das zugehörige Originalfenster geöffnet sein: Inventar, Arsenal, Charakter oder Satteltasche. Vor dem Öffnen wird der gespeicherte Slot erneut auf Gegenstand, Qualität, Sammelstückstatus und Menge geprüft. Das Menü führt die vom Benutzer gewählte Spielaktion aus. Die Kategorienansicht selbst bewegt, verkauft oder benutzt keine Gegenstände automatisch. Spielinterne Aktionen und native Fenster müssen nach Spielupdates besonders geprüft werden.

Eigene Präferenzen werden über Dalamuds Plugin-Konfiguration gespeichert. Die automatische Kategorieerkennung verwendet Kategorie-IDs aus den Spieldaten; unbekannte neue Kategorien fallen in „Sonstiges“.

Lizenz: [MIT](LICENSE).
