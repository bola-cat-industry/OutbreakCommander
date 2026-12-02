# Code-Aufbau

Wo was liegt in `Assets/Scripts`. Mehrspieler-Details stehen in [NETWORKING.md](NETWORKING.md).

## Grundprinzip

- **Alles läuft über Befehle.** Klicks und Hotkeys erzeugen ein `GameCommand` (`Core/GameCommand.cs`). Solo landet es direkt im `CommandBus`, im Koop geht es erst zum Host. Nur `MatchSimulation` verändert den Spielzustand. **Nie** Einheiten direkt aus Steuerung oder HUD ändern (z. B. `unit.IssueMove(...)`): Das wirkt nur lokal, im Koop sieht der Host es nicht. Neue Befehlstypen immer hinten an `CommandType` anhängen, der Wert geht als Byte übers Netz.
- **Formationen** berechnet `Gameplay/FormationPlanner.cs` (Linie, Block, Keil). Nahkämpfer vorne, Techniker hinten, jede Einheit behält ihre Seite.
- **Eine Szene, alles per Code.** `BattlefieldBootstrap` baut Terrain, Brücken, Städte, Masse-Punkte und alle Manager. Die Oberfläche erzeugt `GameHudController` komplett im Code (keine Prefabs).
- **Große Klassen sind `partial`.** Eine Klasse, mehrere Dateien nach Thema. `Klasse.cs` enthält Felder, Lebenszyklus (`Awake`, `Update`) und den Überblick.

## Die großen Klassen

| Klasse | Datei | Inhalt |
|---|---|---|
| **MatchSimulation** (Spiellogik) | `.cs` | Felder, `Update`, Registrierung von Brücken/Städten/Nestern |
| | `.Setup.cs` | Match-Start Solo/Koop, Startplätze, Einheiten erzeugen/entfernen |
| | `.Tick.cs` | Wirtschaft je Spieler, Nachbarschaftsboni, Bauleistung, Feuer |
| | `.Commands.cs` | Ausführung aller Befehle (mit Besitzprüfung) |
| | `.WorldEvents.cs` | Brücken, Städte, Evolution, Nester, Siegbedingungen, Zombie-Wege |
| | `.Queries.cs` | Einheiten-Suche, Bauplatz-Prüfung, Andock-Raster |
| **RtsPlayerController** (Steuerung) | `.cs` | Felder, `Update` |
| | `.Input.cs` | Hotkeys, Maus, Rechtsklick-Befehle |
| | `.Selection.cs` | Auswahl, Schnellwahl, Kontrollgruppen |
| | `.Orders.cs` | Befehle an die Auswahl (vom HUD aufgerufen) |
| | `.Placement.cs` | Bau-Vorschau und Andock-Linien |
| **UnitActor** (eine Einheit) | `.cs` | Werte, Initialisierung, `TickUnit` |
| | `.Orders.cs` | Bewegen, Bauaufträge, Assist, Reparieren, Bergen |
| | `.Upgrades.cs` | Bau-Fortschritt, Gebäude- und ACU-Upgrades |
| | `.Combat.cs` | Schaden, Zerstörung, Wrack, EMP |
| | `.Missiles.cs` | Raketensilo, Raketenabwehr |
| | `.Network.cs` | Zustand vom Host übernehmen |
| **GameHudController** (Oberfläche) | `.cs` | Canvas, Bildschirmwechsel, `Update` |
| | `.TitleLobby.cs` | Titelbildschirm, Startpunkte, Lobby |
| | `.TopBar.cs` | Ressourcen-Leiste, Funkspruch, Meilenstein-Banner |
| | `.CommandDeck.cs` | Befehlsleiste: Auswahl-Info, Mehrfachauswahl, Warteschlange |
| | `.ContextActions.cs` | Bau-/Aktionsknöpfe je Auswahl (ACU, Fabrik, Gebäude …) |
| | `.Minimap.cs` | Minimap, Schnellwahl-Leiste |
| | `.WorldOverlays.cs` | Strategische Icons, Fortschrittsbalken, Auswahlrahmen |
| | `.Screens.cs` | Hilfe (F1), Pause, Spielende |
| | `.Widgets.cs` | Bausteine: Panel, Text, Knopf, Eingabefeld |
| **CoopNetworkBridge** (Netzwerk) | `.cs` | Netzwerk-Variablen, Spawn/Despawn |
| | `.Lobby.cs` | Plätze, Fraktion, Startpunkt, Match-Start |
| | `.Commands.cs` | Befehle Client → Host, Meldungen Host → Clients |
| | `.Snapshots.cs` | Zustands-Snapshots Host → Clients |
| | `.Debug.cs` | `-netdebug` |

## Spielregeln an einer Stelle

| Thema | Datei | Kurz |
|---|---|---|
| Schwierigkeit | `Core/DifficultySettings.cs` | 5 Stufen: Zombie-HP/-Schaden, Nachschub, max. Zombies, Aufbauzeit, Evolutions-Takt, Bonus je gefallener Stadt |
| Bauzeiten | `Units/UnitDefinitions.cs` → `ApplySupComBuildBalance` | Bauzeit aus Massekosten (Einheiten 4×, Experimentals 2×, Gebäude 1,3–1,6×), Bauleistung wie SupCom |
| Waffen | `Units/WeaponProfiles.cs` | Waffenart je Einheit, Flugzeit, Treffsicherheit, Streuung; Ausgleich für Fehlschüsse |
| Geschosse | `Gameplay/MatchSimulation.Projectiles.cs`, `VFX/ProjectileVfx.cs` | Schaden beim Einschlag (Host), Aussehen auf allen Rechnern |
| Baupläne | `Units/UnitActor.Ownership.cs` | Plan nur für den Besitzer sichtbar, blockiert niemanden; wird erst Gebäude, wenn ein Techniker anfängt; bis dahin durchsichtiger Umriss ohne Gerüst |
| Pläne aufräumen | `Gameplay/MatchSimulation.PlannedBuilds.cs` | „ALLE ABBRECHEN“ (Befehl `CancelAllBuildOrders`) und Entfernen verwaister Pläne nach Stopp/Tod des Technikers |
| Nest-Festung | `Gameplay/MatchSimulation.HiveFortress.cs` | Verteidigungsring ums Ursprungs-Nest (Anzahl je Schwierigkeit + Bedrohung), wächst nach, zählt nicht gegen das Breed-Bau-Limit |
| Landbrücken | `World/TerrainBuilder2120.cs` (`LandCorridors`) | Landring zwischen den äußeren Kontinenten; Binnenmeer + Seebrücken bleiben |
| Spielbeender der Breed | `Gameplay/MatchSimulation.BreedGameEnders.cs` | Sporen-Silos (eigene Nukes, 60-s-Warnung) und Sporen-Kanone (520 m Artillerie); Freischaltung nach Zeit/Schwierigkeit |
| Geschoss-Optik | `VFX/ProjectileVfx.cs`, `VFX/CombatVfxManager.cs` | eigenes Aussehen je Waffenart: Mündungsfeuer, Leuchtspur, Rauchfahne, Laserkern, Flammenstrahl, Kielwasser, Einschläge |
| Karten | `World/MapLibrary.cs`, `World/TerrainBuilder2120.cs` | 10 Karten als Daten (Grundland, Lappen, Seen/Flüsse, Regionen, Landbrücken, Brücken, Starts); `BattlefieldBootstrap.LoadMap` baut die Welt unter einem World-Knoten neu |
| Titel & Lobby | `UI/GameHudController.TitleLobby.cs` | Seiten Hauptmenü (mit Versionsverlauf aus `Core/Changelog.cs`), Einzelspieler, Mehrspieler, Lobby, Einstellungen (`Core/GameSettings.cs`) |
| Fraktionsbilder | `UI/FactionVisuals.cs` | gezeichnete Wappen und per Kamera gerenderte ACU-Modelle statt Personen-Porträts |
| Städte | `World/CityDistrict.cs`, `MatchSimulation.WorldEvents.cs` | Gefallene Städte stärken die Breed und werden zu kleinen Nestern; 20 s halten ohne Zombies = zurückerobert |
| Breed-Gebäude | `World/BreedStructure.cs`, `MatchSimulation.Breed.cs` | Brutstätte, Sporen-Flak, Säureturm, Anti-Nuke-Knoten; Bauabstand und Höchstzahl je Schwierigkeit |
| Bergen | `MatchSimulation.Reclaim.cs`, `UnitActor.Orders.cs` | IDs für Gelände-Objekte/Wracks, Wracks verschwinden nach 4 min, Bereichs-Bergen, Patrouille sammelt mit |
| Explosionen | `UnitActor.Combat.cs` → `TryGetDeathExplosion` | Kraftwerke, Energiespeicher, Masse-Fabrikatoren explodieren beim Zerstören |
| Bomber | `UnitActor.AirRuns.cs` | Anflüge mit Wendekreis statt Schweben, Abwurf beim Überflug |
| Musik & Stimme | `Audio/MusicLibrary.cs`, `SynthAudioManager.Music.cs`, `Resources/Audio/Voice/` | 4 Stücke mit Überblendung; Sprachansagen (macOS-Stimme „Anna“) |
| Bedrohung & Überraschungen | `ZombieHordeManager.cs` (ThreatLevel), `MatchSimulation.Surprises.cs` | Zombies alle 2 min stärker; Horden-Ansturm ~alle 5 min (30 s Vorwarnung); Zwischenfälle (Zombie-Regen, Goldener Zombie, Versorgungsabwurf, Schluckauf, Riesen-Brutes) |
| Mutationen | `ZombieEvolutionManager.cs` (Katalog), Effekte in `ZombieHordeManager.cs` und `MatchSimulation.Surprises.cs` | 30 Mutationen, als Bitmaske übertragen (max. 31) |
| Taktische Raketen | `MatchSimulation.Tactical.cs` | TML mit Vorrat (Auto/Taste N), Breed-Sporen-Werfer, Taktische Raketenabwehr (32 m) |
| Teilen | `MatchSimulation.Sharing.cs`, Menü in `GameHudController.TopBar.cs` | Masse/Energie schicken (Überlauf zurück), Einheiten übergeben (nicht ACU) |
| Niederlage | `MatchSimulation.WorldEvents.cs` → `CheckEndConditions` | erst wenn alle ACUs zerstört sind |
| Meldungen | `MatchSimulation.cs` | Banner nur für Breed-Evolution; `Notice` (lokal), `AnnounceToAll`, `NotifyPlayer` (nur der betroffene Spieler) |

## Leistung

Gemessen mit 4 Spielern und 400 Einheiten im Editor (01.12.2026):

- Bildzeit im Mittel 4,7 ms, kein Bild über 16,7 ms.
- Bauleistung wird einmal pro Schritt vorberechnet (`RebuildAssistPowerCache`) statt für jede Einheit über alle Einheiten. Das senkte den Schritt von 13,5 ms auf 0,1 ms.
- Strategische Icons nutzen Zahlen- statt Text-Schlüssel. Das senkte den neuen Speicher von 90 KB auf 0 KB pro Bild.
- Was jedes Bild läuft, legt keine neuen Listen an, sondern nutzt wiederverwendete Puffer (`_newlyProduced`, `_msGrouped`, `_seenUnitIds`, `_netZombieIndex`).

Selbst messen: Im Editor über das Pipeline-Paket `unity command diagnostics profiler_record --frames 240`.

## Fallen

- **Play Mode ohne Domain-Reload:** `static`-Felder überleben das Beenden des Play Mode, von Unity erzeugte Objekte (Sprites, Materialien) aber nicht. Caches deshalb immer mit `existing != null` prüfen (siehe `BuildCardIconAtlas`, `MaterialLibrary`).
- **Schrift:** LiberationSans hat kein ★ und kein ⌘ (erscheinen als Kästchen). ♦, •, ·, → funktionieren.
