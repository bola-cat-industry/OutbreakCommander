# Outbreak Commander 2120

[![Lizenz: Apache-2.0](https://img.shields.io/badge/Lizenz-Apache--2.0-29B6F6)](LICENSE)
[![Unity 6](https://img.shields.io/badge/Unity-6000.6-29B6F6?logo=unity)](https://unity.com/)
[![Plattform](https://img.shields.io/badge/Plattform-Windows%20%7C%20macOS-29B6F6)](#herunterladen-und-spielen)
[![Neueste Version](https://img.shields.io/github/v/release/bola-cat-industry/OutbreakCommander?color=29B6F6&label=Version)](https://github.com/bola-cat-industry/OutbreakCommander/releases/latest)

> **In short (English):** Outbreak Commander 2120 is a real-time strategy game where up to four players team up against a growing zombie hive. Build an economy with mass and energy, tech up from T1 to experimental units, and stop the Breed before it builds its own nukes. Made with Unity 6, playable solo or in online co-op. German UI.

**Outbreak Commander 2120** ist ein Echtzeitstrategie-Spiel, in dem du allein oder mit bis zu drei Freunden gegen eine wachsende Zombie-Brut kämpfst: Masse und Energie abbauen, Fabriken hochrüsten, Städte schützen und das Ursprungs-Nest zerstören, bevor die Breed eigene Nukes baut. Kostenlos, ohne Konto und ohne Tracking (Details unter [Sicherheit und Datenschutz](#sicherheit-und-datenschutz)).

![Kampf um die Basis: Panzer, Artillerie und Gunship gegen die anrückende Horde](docs/screenshots/spiel.png)

| Hauptmenü | Einzelspieler | Lobby |
|---|---|---|
| ![Hauptmenü mit Versionsverlauf](docs/screenshots/hauptmenue.png) | ![Kartenwahl, Startpunkt und Fraktionen](docs/screenshots/einzelspieler.png) | ![Mehrspieler-Lobby mit Spielerliste](docs/screenshots/lobby.png) |

<sub>Screenshots aus dem Spiel. Aktuelle Version: 9.1.3.</sub>

## Inhalt

- [Herunterladen und spielen](#herunterladen-und-spielen)
- [Mehrspieler](#mehrspieler)
- [So funktioniert's](#so-funktionierts)
- [Funktionen](#funktionen)
- [Karten](#karten)
- [Steuerung](#steuerung)
- [Architektur](#architektur)
- [Sicherheit und Datenschutz](#sicherheit-und-datenschutz)
- [Entwicklung](#entwicklung)
- [Releases und Versionen](#releases-und-versionen)
- [Projektstruktur](#projektstruktur)
- [Grenzen und Ideen](#grenzen-und-ideen)
- [Entstehung](#entstehung)
- [Lizenz](#lizenz)

## Herunterladen und spielen

Die neueste Version liegt immer unter [**Releases**](https://github.com/bola-cat-industry/OutbreakCommander/releases/latest):

| System | Download | Starten |
|---|---|---|
| Windows 10/11 (64 Bit) | [OutbreakCommander-Windows.zip](https://github.com/bola-cat-industry/OutbreakCommander/releases/latest/download/OutbreakCommander-Windows.zip) | ZIP entpacken, `OutbreakCommander.exe` starten |
| macOS (Apple Silicon und Intel) | [OutbreakCommander-macOS.zip](https://github.com/bola-cat-industry/OutbreakCommander/releases/latest/download/OutbreakCommander-macOS.zip) | ZIP entpacken, `OutbreakCommander.app` starten |

Das Spiel ist nicht bei Microsoft oder Apple signiert. Beim ersten Start erscheint deshalb eine Warnung:

- **Windows:** „Der Computer wurde durch Windows geschützt“ → **Weitere Informationen** → **Trotzdem ausführen**.
- **macOS:** Rechtsklick auf die App → **Öffnen**. Bietet macOS das nicht an: **Systemeinstellungen** → **Datenschutz & Sicherheit** → unten **Trotzdem öffnen**.

Eine Installation ist nicht nötig. Einstellungen (Name, Lautstärke, zuletzt gewählte Karte) speichert das Spiel lokal.

## Mehrspieler

Im Koop spielen bis zu vier Spieler gemeinsam gegen die Breed. Einer erstellt das Spiel (Host), die anderen treten bei.

1. **Mehrspieler** → **Spiel erstellen (Host)**. Oben rechts in der Lobby steht ein Raum-Code.
2. Die anderen geben unter **Mehrspieler** den Code ein und klicken **Beitreten**.
3. In der Lobby wählt jeder seine Fraktion (Wappen in der eigenen Zeile) und seinen Startpunkt (auf der Karte klicken). Der Host wählt Karte und Schwierigkeit und startet das Match.

Im selben Netzwerk geht es auch ohne Internet: **LAN-Spiel erstellen** beim Host, die anderen geben dessen IP-Adresse ein und klicken **Verbinden** (UDP-Port 7777). Alle Spieler brauchen dieselbe Version.

## So funktioniert's

```mermaid
flowchart LR
    A[Commander landet] --> B[Masse und Energie aufbauen]
    B --> C[Fabriken und Techniker hochrüsten]
    C --> D[Städte schützen, Breed-Gebäude zerstören]
    D --> E[Ursprungs-Nest vernichten]
    Z[Breed wächst: Mutationen, Wellen, Spielbeender] -.-> D
```

1. **Aufbauen:** Dein ACU-Commander baut Masse-Extraktoren, Generatoren und die erste Fabrik. In den ersten Minuten lässt die Breed dir Zeit.
2. **Aufrüsten:** Fabriken und Techniker steigen von T1 bis T3 auf, T3-Techniker bauen Experimentals.
3. **Zurückschlagen:** Die Breed mutiert, schickt Wellen, baut Verteidigung und später Sporen-Silos und eine Fernkanone. Gewonnen ist, wenn das Ursprungs-Nest fällt. Verloren ist erst, wenn alle Commander tot sind.

## Funktionen

- **Wirtschaft:** Masse und Energie mit Speichern und Nachbarschafts-Boni, Bauzeit nach Massekosten, Bergen von Wracks, Bäumen und Steinen.
- **86 Einheiten- und Gebäudetypen** zu Land, zu Wasser und in der Luft, von T1 bis zu Experimentals, dazu Nukes, Anti-Nukes, taktische Raketen und Schildkuppeln.
- **Drei Fraktionen** mit eigenen Stärken, exklusiven Einheiten und eigenem Experimental: Sanitary Directorate, Helix Collective, Solaris Ark.
- **Die Breed:** 5 Zombie-Arten, 30 mögliche Mutationen, Zwischenfälle wie Zombie-Regen oder ein goldener Zombie, eine befestigte Nest-Insel und Spielbeender (Sporen-Silos mit eigenen Nukes, Sporen-Kanone mit 520 m Reichweite).
- **Städte:** Zivilisten fliehen, werden infiziert oder evakuiert. Gefallene Städte stärken die Breed und lassen sich zurückerobern.
- **Komfort:** Bauketten mit Shift, Baupläne als durchsichtige Umrisse, Formationen, Reichweiten-Ringe, Gruppen-Kacheln, Anzeige freier Techniker und Fabriken.
- **5 Schwierigkeitsstufen** von Leicht bis Apokalypse, **10 Karten**, **Online- und LAN-Koop** für bis zu 4 Spieler.
- **Präsentation:** eigene Geschoss-Optik je Waffenart, 4 Musikstücke, deutsche Sprachansagen, Fraktionswappen und gerenderte Commander.

## Karten

| Karte | Aufbau | Spieler |
|---|---|---|
| Kontinent-Ring | Landring um ein Binnenmeer, Neo-Zentrum per Seebrücken | 5 |
| Archipel 2120 | Inselwelt, alles hängt an Brücken | 5 |
| Seton-Bucht | Kanal zwischen Nord und Süd, Landbrücke in der Mitte | 4 |
| Zwillingsflüsse | weites Land, zwei Flüsse mit Brücken und Furten | 4 |
| Kraterland | vier Ecken auf Land, Nest auf einer Insel im Kratersee | 4 |
| Sieben Inseln | sechs Inseln im Kreis um eine Mittelinsel | 4 |
| Westfront | alle Spieler im Westen, die Breed im Osten | 4 |
| Halbmond | sichelförmiger Kontinent um eine Bucht | 4 |
| Festung Nord | großer Südkontinent, die Breed auf einer Nordinsel | 4 |
| Großes Grasland | offenes Land ohne Brücken, ein paar Seen | 4 |

Im Koop spielen höchstens 4 Spieler, auch auf Karten mit 5 Startplätzen.

## Steuerung

Die vollständige Liste steht im Spiel unter **Hilfe [F1]**. Die wichtigsten Tasten:

| Taste | Wirkung |
|---|---|
| Linksklick / Ziehen | Auswählen |
| Rechtsklick / Rechts ziehen | Bewegen bzw. Formation mit Breite und Richtung |
| Shift + Klick | Befehle und Bauaufträge aneinanderreihen |
| Pfeiltasten, mittlere Maustaste, Mausrad | Kamera verschieben und zoomen |
| `,` / `.` / `/` | Commander / freien Techniker / freie Fabrik wählen |
| A, P, S | Angriff-Bewegung, Patrouille, Stopp |
| F | Formation wechseln |
| E | Bergen (Reclaim) |
| U, O, N | Tech-Upgrade, Overcharge, Nuke |
| Strg/Cmd + 0–9, dann 0–9 | Gruppe speichern und abrufen |

## Architektur

```mermaid
flowchart LR
    UI[GameHudController<br/>Menüs, HUD] --> CMD[CommandBus]
    INPUT[RtsPlayerController<br/>Eingabe] --> CMD
    CMD --> SIM[MatchSimulation<br/>Wirtschaft, Einheiten, Breed]
    SIM --> NET[CoopNetworkBridge<br/>Snapshots an Mitspieler]
    NET -. Befehle der Mitspieler .-> CMD
    WORLD[MapLibrary + TerrainBuilder<br/>10 Karten] --> SIM
```

| Teil | Technik |
|---|---|
| Engine | Unity 6 (6000.6), Universal Render Pipeline |
| Grafik | Gelände, Modelle, Icons und Wappen werden zur Laufzeit per Code erzeugt |
| Netzwerk | Netcode for GameObjects 2.14, Unity Multiplayer Services 2.5 (Relay, anonyme Anmeldung), LAN direkt |
| Simulation | Host rechnet alles, Mitspieler senden nur Befehle und bekommen Zustands-Snapshots |
| Audio | Musik und Effekte per Synthese, Sprachansagen als WAV |

Mehr Details: [ARCHITEKTUR.md](ARCHITEKTUR.md) und [NETWORKING.md](NETWORKING.md).

## Sicherheit und Datenschutz

- Das Spiel sammelt keine Daten, hat kein Tracking und keine Werbung. Einstellungen bleiben lokal auf deinem Rechner.
- Für den **Online-Koop** nutzt das Spiel Unity Gaming Services. Damit der Koop sofort bereit ist, meldet sich das Spiel schon beim Start anonym an (ohne Konto, ohne Name oder E-Mail); Unity vergibt dabei eine zufällige Spieler-ID. Unity Relay verbindet die Spieler über den Raum-Code. Dabei verarbeitet Unity technische Verbindungsdaten. Unity-Analyse und Absturzberichte sind ausgeschaltet.
- Ohne Internet startet das Spiel trotzdem; Einzelspieler und LAN funktionieren dann normal.
- Sicherheitslücken bitte vertraulich melden, siehe [SECURITY.md](SECURITY.md).

## Entwicklung

Voraussetzung ist **Unity 6000.6.11f1** mit Build-Support für Windows und/oder macOS.

1. Repository klonen und den Ordner im Unity Hub als Projekt öffnen. Unity lädt die Pakete aus `Packages/manifest.json`.
2. Szene `Assets/Scenes/OutbreakBattlefield.unity` öffnen und auf Play drücken. Die ganze Welt entsteht beim Start per Code.
3. Bauen über **File → Build Profiles** (Windows 64 Bit bzw. macOS).

Für den Online-Koop ist das Projekt mit einem Unity-Cloud-Projekt verknüpft. Wer einen eigenen Fork baut, verknüpft ihn unter **Edit → Project Settings → Services** mit einem eigenen Projekt.

Automatische Tests und eine CI gibt es noch nicht. Ein Unity-Build in GitHub Actions bräuchte eine hinterlegte Unity-Lizenz.

## Releases und Versionen

- Die Versionsnummer folgt [Semantic Versioning](https://semver.org/lang/de/). Der Versionsverlauf steht im Spiel (Hauptmenü) und in [`Assets/Scripts/Core/Changelog.cs`](Assets/Scripts/Core/Changelog.cs).
- Jede Version bekommt einen Tag `vX.Y.Z` und ein GitHub Release mit den ZIPs für Windows und macOS. Da die Builds lokal in Unity entstehen, werden Tag und Release nach dem Build von Hand angelegt.
- Die Dateinamen der Downloads bleiben gleich, damit die Links unter [Herunterladen und spielen](#herunterladen-und-spielen) immer auf die neueste Version zeigen.

## Projektstruktur

```
Assets/
  Scripts/
    Audio/        Musik, Effekte, Sprachansagen
    Camera/       Strategische Kamera
    Core/         Paletten, Fraktionen, Schwierigkeit, Einstellungen, Versionsverlauf
    Gameplay/     Simulation, Eingabe, Bootstrap, Breed, Raketen
    Networking/   Lobby, Snapshots, Online- und LAN-Sitzungen
    UI/           Menüs, HUD, Icons, Wappen
    Units/        Einheiten, Waffen, Modelle
    VFX/          Geschosse, Explosionen
    World/        Karten, Gelände, Städte, Brücken, Breed-Gebäude
    Zombies/      Horde und Mutationen
  Resources/      Logo, Materialien, Sprachansagen
  Scenes/         Eine Szene, alles andere entsteht per Code
docs/screenshots/ Bilder für dieses README
ARCHITEKTUR.md    Aufbau des Codes
NETWORKING.md     Netzwerk und Koop
```

## Grenzen und Ideen

- Nur deutsche Oberfläche.
- Keine automatischen Tests, Balance nur von Hand erprobt, besonders auf den neuen Karten.
- Builds sind nicht signiert, daher die Warnung beim ersten Start.
- Kein Spielstand: Ein Match läuft von Anfang bis Ende.
- Ideen: Spieler gegen Spieler, eigener Karten-Editor, Wiederholungen, englische Übersetzung.

## Entstehung

Entwickelt mit KI-Unterstützung (Claude). Idee, Architektur, Anforderungen, Tests und Betrieb liegen bei mir; jede Änderung ist geprüft und versioniert.

## Lizenz

Der Quellcode steht unter der [Apache License 2.0](LICENSE). Name und Logo „Outbreak Commander 2120“ sind davon ausgenommen, Details und Bestandteile von Dritten stehen in [NOTICE](NOTICE).

Das Spiel ist von klassischen Echtzeitstrategie-Spielen wie Supreme Commander inspiriert, aber ein eigenständiges Fan-Projekt ohne Verbindung zu deren Rechteinhabern.
