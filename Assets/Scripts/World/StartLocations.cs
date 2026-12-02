using UnityEngine;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Wählbare Startplätze: jeder auf einer eigenen Landmasse, jeder mit 4 eigenen Start-Masse-Punkten.
    /// Im Koop darf jeder Platz nur von einem Spieler belegt werden.
    /// Die Plätze kommen aus der gewählten Karte (<see cref="MapLibrary"/>); jede Karte wird beim Bau geprüft.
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

        /// <summary>Startplätze der aktuell gewählten Karte.</summary>
        public static StartLocation[] All => MapLibrary.Current.Starts;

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
