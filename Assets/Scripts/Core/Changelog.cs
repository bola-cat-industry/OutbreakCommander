namespace OutbreakCommander.Core
{
    /// <summary>Versionsverlauf für den Startbildschirm (neueste zuerst). Bei jeder Version oben ergänzen.</summary>
    public static class Changelog
    {
        public const string CurrentVersion = "v9.4";

        public static readonly (string version, string date, string text)[] Entries =
        {
            ("v9.4", "02.12.2026", "Angriffsbefehl: Rechtsklick auf Zombie, Nest oder Breed-Bau, roter Zielring und Ziellinien zeigen, worauf die Einheiten schießen. Geplante Bauten mit Shift-Klick verschieben. Fabriken nehmen schon während des Baus Aufträge an. T2/T3-Masse-Extraktoren direkt bauen. Upgrade-Karte immer vorne und in Gold, aufgerüstete Gebäude zeigen ihre neue Tech-Stufe. Koop-Farben klar getrennt, auch an den Modellen. Schüsse und Explosionen nur hörbar, wo die Kamera hinschaut. Zombies kollidieren mit Einheiten, Treffer sitzen auf den Modellen. Neu: Kraken (Seezombies) greifen Küsten und Flotten an, mehr fliegende Zombies ab Minute 2,5. Teilen-Fenster liegt nicht mehr unter der Techniker-Anzeige. Behoben: ESC im Koop hält die Welt nicht mehr für alle an, Overcharge nur noch in Reichweite und mit eigener Abklingzeit je Spieler, Evakuierung kostet nichts mehr, wenn sie nicht möglich ist."),
            ("v9.3", "02.12.2026", "Kollision: Einheiten und Zombies laufen nicht mehr durch Gebäude, Einheiten weichen aus und stehen nicht mehr ineinander. Zombies gehen um Mauern herum und greifen sie nur an, wenn sie nicht vorbeikommen. Radar T1 bis T3 (aufrüstbar), Radarweite immer größer als die Sicht, Radar-Kontakte als blasse Punkte. Im Koop hat jeder Spieler auch bei Masse und Energie seine Teamfarbe. Leichteres Anwählen (größere Fangzone, Masse-Extraktoren, Hervorhebung unter der Maus). Doppel-Rechtsklick auf T2/T3-Masse-Extraktor baut 4 Massespeicher. Techniker öffnen direkt ihre höchste Tech-Stufe."),
            ("v9.2", "02.12.2026", "Nebel des Krieges (im Menü einschaltbar, im Koop wählt der Host): Aufklärer und Radare werden wichtig, Radare brauchen Strom und Baustellen decken nichts auf, Sichtweiten stehen auf den Baukarten. Spielbeender erreichen die ganze Karte und zielen zuerst auf Silos und Sporen-Kanonen. Klarere Icons: T1 bis T4 an Größe und Balken erkennbar, eigene Symbole für Bots, Sniper und Flammenpanzer, Speicher und Mauern dezent. Sprachansage nur noch bei „Strategischer Start geortet“. Falsche Werte auf Baukarten korrigiert. Balance: T1-Kampfpanzer, T3 Sturm-Mech, T2 Flak-Batterie und T3 Schlachtkreuzer stärker, T1-Flak schwächer, T3 Artillerie mit 110 m Reichweite. Experimentals mit deutschen Namen (Reiniger-Titan, Sternen-Halo, Höllenfeuer)."),
            ("v9.1.3", "02.12.2026", "Mehrspieler-Lobby: Gäste drücken BEREIT, der Host startet mit KOOP-MATCH STARTEN. Enter startet in der Lobby kein Solo-Spiel mehr. Klick auf die Kartenvorschau wählt den nächsten Startpunkt. Menü passt auf jedes Fenster, untere Leiste kleiner."),
            ("v9.1.2", "02.12.2026", "Koop abgesichert: Der Host prüft alle Befehle von Gästen (Bauaufträge, Positionen, Befehlsflut). Ressourcen-Teilen als Gast repariert, Spielernamen mit Umlauten führen nicht mehr zum Absturz."),
            ("v9.1.1", "02.12.2026", "Eigene Namen für fünf Fraktions-Einheiten (Sturmbrecher, Herold, Orbital-Lanze, Hagelsturm, Sonnenkern). Erste Veröffentlichung auf GitHub mit Download für Windows und Mac."),
            ("v9.1", "02.12.2026", "Neues Hauptmenü (Einzelspieler, Mehrspieler, Einstellungen), Lobby mit Kartenvorschau, 10 Karten, Fraktionswappen und echte Commander-Bilder, Versionsverlauf."),
            ("v9.0", "02.12.2026", "Spielbeender der Breed: Sporen-Silos mit eigenen Nukes und die Sporen-Kanone (520 m). Neue Geschoss-Optik für jede Waffenart."),
            ("v8.9", "02.12.2026", "Landbrücken-Karte, Nest-Festung der Breed, Balance (Experimentals, Schiffsreichweiten, T3-Fabrik), freie Techniker oben rechts."),
            ("v8.8", "02.12.2026", "Baupläne als durchsichtige Umrisse, alle Bauaufträge auf einmal abbrechen."),
            ("v8.7", "02.12.2026", "Eskalierende Breed, 19 neue Mutationen, Zwischenfälle, Teilen im Koop, taktische Raketen."),
            ("v8.6", "02.12.2026", "Breed baut Gebäude, Bomber-Anflüge, Bereichs-Bergen, Generator-Explosionen, mehr Musik, Sprachansagen."),
            ("v8.5", "01.12.2026", "Baupläne, Teamfarben, Reichweiten-Ringe, sichtbare Geschosse, 5 Schwierigkeitsstufen, Bauzeiten nach Massekosten, Städte zurückerobern."),
            ("v8.4", "01.12.2026", "Koop-Client sieht Bau-Anzeigen, Formationen, Techniker aus jeder Fabrik."),
            ("v8.3", "01.12.2026", "Hintergrundmusik als Melodie."),
            ("v8.2", "01.12.2026", "Code aufgeteilt, aufgeräumt und optimiert."),
            ("v8.1", "01.12.2026", "Wählbare Startpunkte für Solo und Koop."),
            ("v8.0", "01.12.2026", "Online-Koop für bis zu 4 Spieler (Raum-Code über Unity Relay oder LAN)."),
            ("v7.1", "01.12.2026", "Komplette Einheitenliste (85 Typen), ausgeglichene Fraktionen."),
            ("v7.0", "01.12.2026", "Volles Arsenal: Fabrikatoren, Quantentor, SACU, Mauern, Artillerie, TML, SAM, U-Boote."),
            ("v6.x", "01.12.2026", "Strategische Icons, Nukes und Anti-Nukes, Abriss und Bergung, klassische RTS-Steuerung, kompakte Befehlsleiste."),
            ("v5.0", "30.11.2026", "3-m-Bauraster, Schildkuppeln, Tech-Reiter T1–T4, Reichweiten-Vorschau."),
            ("v4.x", "30.11.2026", "1000-m-Kontinente, Bauketten mit Shift, Nachbarschafts-Boni, lebende Zivilisten."),
            ("v3.0", "30.11.2026", "3D-Gelände mit Wäldern, T1–T3 Techniker, Fabrik-Upgrades, Brücken."),
            ("v2.0", "30.11.2026", "Drei Fraktionen, Land/Luft/See."),
            ("v1.0", "30.11.2026", "Erste spielbare Version.")
        };
    }
}
