# Mehrspieler (Koop bis 4 Spieler)

Outbreak Commander 2120 kann mit bis zu 4 Spielern gemeinsam gegen die Zombie-Horde gespielt werden. Jeder Spieler hat einen eigenen ACU, eine eigene Wirtschaft (Masse/Energie) und eine eigene Fraktion.

![Host-Ansicht](Docs/Screenshots/koop-host.png)
![Client-Ansicht](Docs/Screenshots/koop-client.png)

## Zwei Wege zum Verbinden

| Weg | Wann | Wie |
|---|---|---|
| **Online (Raum-Code)** | Freunde sind woanders | Host klickt **ONLINE HOSTEN (CODE)**, bekommt einen 6-stelligen Code. Mitspieler tippen den Code ein und klicken **BEITRETEN**. Läuft über Unity Relay, keine Portfreigabe nötig. |
| **LAN / Direkt-IP** | Alle im selben Netz (oder per Tailscale) | Host klickt **LAN / DIREKT-IP** → **HOST** (Port 7777/UDP). Mitspieler klicken **LAN / DIREKT-IP**, geben die IP des Hosts ein und klicken **JOIN**. |

Der Host startet das Match mit **KOOP-MATCH STARTEN**, sobald alle in der Lobby sind. Nach dem Start kann niemand mehr beitreten.

## Startpunkte

![Lobby mit Startpunkten](Docs/Screenshots/lobby-startpunkte.png)

Unter den Fraktionskarten wählt jeder Spieler seinen **STARTPUNKT**, solo wie im Koop. Jeder Platz liegt auf einer eigenen Landmasse und hat 4 eigene Start-Masse-Punkte (definiert in `Assets/Scripts/World/StartLocations.cs`):

| Platz | Lage |
|---|---|
| Kommando-Kontinent | Südwest |
| Nord-Hafen | Nordwest |
| Süd-Hygiene-Park | Südost |
| Ost-Quarantäne | Nordost |
| Neo-Zentrum | Mitte |

- Im Koop ist jeder Platz nur einmal vergebbar. Belegte Plätze sind abgedunkelt und zeigen, wer dort steht. Der Host prüft das, nicht der Client.
- Wer der Lobby beitritt, bekommt automatisch den ersten freien Platz und kann danach wechseln.
- Die Titelkamera kreist über dem gewählten Platz.
- Der Zombie-Ausbruch wird nach der Platzwahl ausgelost: nie auf einer Insel mit einem Spieler und möglichst weit von allen weg.

## Aufbau

```
Assets/Scripts/Networking/
  MultiplayerSessionManager.cs   Cloud-Anmeldung, Online-Sitzung (Lobby + Relay), LAN, Verbindungsabbruch
  CoopNetworkBridge.cs           Lobby-Slots, Match-Start, Befehle Client→Host, Zustands-Snapshots Host→Clients
Assets/PlayerAuthentication/     Anonyme Anmeldung beim Spielstart (liest -profile)
```

**Host ist die Autorität.** Nur der Host simuliert (Einheiten, Wirtschaft, Zombies, Welt). Clients schicken ihre Befehle per RPC an den Host (`SubmitCommandServerRpc`) und zeigen an, was der Host zurückschickt:

| Snapshot | Rate | Inhalt |
|---|---|---|
| Einheiten | ~12 Hz | Position, HP, Schild, Bau-Fortschritt, Status, Tech-Stufe, dazu der Befehls-Zustand: Bauziel, Bau- und Fabrik-Warteschlange, Reparatur-/Bergeziel, Sammelpunkt, Wege, Upgrade-/Produktions-/Raketen-Fortschritt. Daraus zeichnet der Client Bau-Strahlen, Befehlslinien und Fortschrittsbalken selbst. |
| Wirtschaft | ~8 Hz | Masse/Energie je Spieler, Spielzeit, Kills |
| Zombies | ~7 Hz | ID, Typ, Position, HP (max. 150 aktiv) |
| Welt | 2 Hz | Brücken, Stadtviertel, Nester, Evolution |

Der Host prüft bei jedem Befehl, dass die Einheiten dem sendenden Spieler gehören. Spieler ohne Lobby-Platz werden abgewiesen.

## Testen auf einem Rechner

Editor hostet, der Build tritt bei:

```bash
# 1. Im Editor: Play → ONLINE HOSTEN, Code merken (z. B. HNLD7Q)
# 2. Build als zweiter Spieler starten:
open -n Builds/macOS/OutbreakCommander.app --args \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
  -profile client2 -netdebug -join HNLD7Q
# LAN statt Online: -lan 127.0.0.1 statt -join CODE
```

| Startoption | Wirkung |
|---|---|
| `-join CODE` | tritt direkt der Online-Lobby bei |
| `-lan IP` | verbindet direkt per LAN |
| `-profile NAME` | eigener anonymer Spieler. **Pflicht** für eine zweite Instanz auf demselben Rechner, sonst teilen sich Editor und Build dieselbe Spieler-ID |
| `-autostart [-fog] [-iconsample] [-collisiontest] [-shots ORDNER]` | startet ohne Klicken ein Solo-Spiel (optional mit Nebel des Krieges und einer Reihe T1–T4-Testeinheiten), speichert Bilder nah und aus der Draufsicht in ORDNER und beendet sich. `-collisiontest` lässt 8 Panzer um eine Fabrik herumfahren und schreibt das Ergebnis ins Log. Verändert keine gespeicherten Einstellungen |
| `-netdebug` | schreibt alle 5 s den Zustand ins Player.log; ein Client prüft einmal automatisch den Befehlsweg (ACU-Bewegung) und speichert `coop-client.png` neben das Log |

Player.log auf dem Mac: `~/Library/Logs/DefaultCompany/Outbreak Commander 2120/Player.log`

## Stolperfallen

- **Online-Hosten bleibt bei „Erstelle Online-Sitzung…“ stehen:** Fast immer steht der Editor auf **Pause** (Pause-Knopf oder „Error Pause“ in der Konsole). Dann läuft die Netzwerk-Schleife nicht. Nach 30 s bricht der Versuch jetzt mit Meldung ab.
- **Pause im Koop** öffnet nur das Menü. Die Zeit läuft weiter, sonst würden alle Mitspieler einfrieren.
- **NEU STARTEN** verlässt erst die Sitzung und lädt dann die Szene neu. Danach muss neu gehostet werden.
- **Firewall:** Beim LAN-Hosten fragt macOS/Windows nach Netzwerkzugriff → erlauben.
- **Unity Cloud:** Projekt-ID `ee265a6f-…`. Lobby und Relay müssen im Unity-Dashboard aktiv sein (sind sie, Stand 01.12.2026).

## Bekannte Grenzen

- Kein Beitritt in ein laufendes Match, kein Wiederverbinden.
- Verlässt der Host das Spiel, endet es für alle („Der Host hat das Spiel beendet.“).
- Snapshots laufen über zuverlässige RPCs. Bei sehr vielen Einheiten (mehrere Hundert) steigt der Datenverkehr spürbar; dann auf Delta-Snapshots oder `NetworkVariable`s umstellen.
- Clients sehen Meldungen wie „Hier nicht baubar!“ für ihre eigenen Befehle nicht, weil sie auf dem Host entstehen. Umgekehrt sehen Clients einige Hinweise, die für den Host gedacht sind.
- Der Overcharge-Cooldown gilt nur für den Host.

## Getestet (01.12.2026, Unity 6000.6.11f1, NGO 2.14, Multiplayer Services 2.5)

| Test | Ergebnis |
|---|---|
| Online-Lobby erstellen (Relay) | Code in ~3 s |
| Build tritt per Code bei | 2 Spieler in der Lobby |
| Match-Start | 2 ACUs, Spieler 2 bekommt eigenen ACU und eigene Kamera |
| Wirtschaft auf dem Client | läuft synchron mit dem Host |
| Befehl Client → Host | ACU von Spieler 2 läuft 23 m, Position kommt zurück |
| Gleiches über LAN (127.0.0.1) | identisch |
| Host verlässt | Client zeigt „Der Host hat das Spiel beendet.“ |

Nicht getestet: echte zweite Maschine, 3–4 Spieler, Windows-Build im Mehrspieler.

## Karte und Lobby (ab v9.1)

- `NetMapIndex` (NetworkVariable): Karte, die der Host in der Lobby wählt. Clients rufen bei Änderung
  `BattlefieldBootstrap.LoadMap` auf; der Weltaufbau ist deterministisch (gleiche Bäume, Masse-Punkte, Brücken, IDs).
  `StartMatchClientRpc` schickt den Kartenindex zusätzlich mit.
- Lobby-Wünsche (Name, Fraktion, Startpunkt), die vor dem Connect-Callback ankommen, puffert der Host und wendet sie
  beim Anlegen des Platzes an.
- Die Lobby fasst so viele Spieler, wie die Karte Startplätze hat (höchstens 4).
