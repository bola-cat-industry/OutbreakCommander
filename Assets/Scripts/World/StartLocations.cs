using UnityEngine;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Wählbare Startplätze: jeder auf einer eigenen Landmasse, jeder mit 4 eigenen Start-Masse-Punkten.
    /// Im Koop darf jeder Platz nur von einem Spieler belegt werden.
    /// Alle Positionen und Masse-Punkte sind auf festem Land geprüft (01.12.2026).
    /// </summary>
    public static class StartLocations
    {
        public readonly struct StartLocation
        {
            public readonly string Name;
            public readonly string ShortName;
            public readonly Vector2 Position;
            /// <summary>Index in <see cref="TerrainBuilder2120.Regions"/>, auf dem der Platz liegt.</summary>
            public readonly int RegionIndex;

            public StartLocation(string name, string shortName, Vector2 position, int regionIndex)
            {
                Name = name;
                ShortName = shortName;
                Position = position;
                RegionIndex = regionIndex;
            }
        }

        public static readonly StartLocation[] All =
        {
            new StartLocation("Kommando-Kontinent", "Südwest", new Vector2(-315f, -300f), 0),
            new StartLocation("Nord-Hafen", "Nordwest", new Vector2(-280f, 330f), 2),
            new StartLocation("Süd-Hygiene-Park", "Südost", new Vector2(320f, -330f), 3),
            new StartLocation("Ost-Quarantäne", "Nordost", new Vector2(340f, 320f), 4),
            new StartLocation("Neo-Zentrum", "Mitte", new Vector2(-70f, 60f), 1)
        };

        public static int Count => All.Length;

        /// <summary>Lage der 4 Start-Masse-Punkte relativ zum Startplatz (klassisches SupCom-Quadrat).</summary>
        public static readonly Vector2[] StartMassOffsets =
        {
            new Vector2(-30f, -22f),
            new Vector2(-30f, 22f),
            new Vector2(33f, -28f),
            new Vector2(35f, 26f)
        };

        /// <summary>Gewählter Startplatz im Titelbildschirm (Solo) bzw. Wunsch für die Lobby.</summary>
        public static int SelectedIndex { get; set; } = 0;

        public static int Clamp(int index) => Mathf.Clamp(index, 0, All.Length - 1);

        public static StartLocation Get(int index) => All[Clamp(index)];
    }
}
