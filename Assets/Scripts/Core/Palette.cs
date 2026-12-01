using UnityEngine;

namespace OutbreakCommander.Core
{
    /// <summary>
    /// Single color source for Outbreak Commander 2120 (Island Archipelago, 3 Human Factions, The Breed).
    /// </summary>
    public static class Palette
    {
        // 2120 Island Archipelago Terrain & Ocean
        public static readonly Color OceanDeep       = Hex("#12314A");
        public static readonly Color OceanShallow    = Hex("#1E5575");
        public static readonly Color BeachSand       = Hex("#7D7867");
        public static readonly Color GroundUrban     = Hex("#3F495A");
        public static readonly Color GroundRoad      = Hex("#2A313E");
        public static readonly Color GroundPark      = Hex("#3A6352");
        public static readonly Color BuildingWall    = Hex("#68768C");
        public static readonly Color BuildingRoof    = Hex("#485568");
        public static readonly Color BuildingGlass   = Hex("#4EC7E8");
        public static readonly Color BuildingInfected= Hex("#6E283B");
        public static readonly Color BridgeDeck      = Hex("#8290A6");
        public static readonly Color BridgeRuin      = Hex("#454B54");

        // Default Player Military (overridden dynamically by chosen Faction!)
        public static readonly Color PlayerPrimary   = Hex("#29B6F6");
        public static readonly Color PlayerSecondary = Hex("#E4EDF7");
        public static readonly Color PlayerDark      = Hex("#26435A");
        public static readonly Color ShieldCyan      = new Color(0.18f, 0.80f, 1.00f, 0.11f);
        public static readonly Color SelectionRing   = Hex("#53E3FF");
        public static readonly Color NanoBeam        = Hex("#4CE8FF");

        // Faction Palettes (3 Human Factions of 2120)
        public static readonly Color FactionDirectoratePrimary   = Hex("#2A9DF4");
        public static readonly Color FactionDirectorateSecondary = Hex("#E5EEF7");
        public static readonly Color FactionDirectorateAccent    = Hex("#FFB833");

        public static readonly Color FactionHelixPrimary         = Hex("#9B5CFF");
        public static readonly Color FactionHelixSecondary       = Hex("#363B48");
        public static readonly Color FactionHelixAccent          = Hex("#3BF0E4");

        public static readonly Color FactionSolarisPrimary       = Hex("#F0F4F8");
        public static readonly Color FactionSolarisSecondary     = Hex("#2AD9C6");
        public static readonly Color FactionSolarisAccent        = Hex("#FFD452");

        // Economy, City & Wreckage
        public static readonly Color EnergyAccent    = Hex("#FFE047");
        public static readonly Color AlloyAccent     = Hex("#FF8F2B");
        public static readonly Color CivilianAccent  = Hex("#4DE09B");
        public static readonly Color WreckageSteel   = Hex("#5A606A");

        // Zombies ("The Breed") & Hive
        public static readonly Color ZombiePrimary   = Hex("#942943");
        public static readonly Color ZombieRunner    = Hex("#D43D51");
        public static readonly Color ZombieBrute     = Hex("#5E1B2F");
        public static readonly Color ZombieMutant    = Hex("#B8FF38");
        public static readonly Color ZombieDeepSea   = Hex("#2EE0A0");
        public static readonly Color HiveCore        = Hex("#F02A55");

        // Lighting & Atmosphere
        public static readonly Color KeyLight        = Hex("#FFF0D8");
        public static readonly Color AmbientSky      = Hex("#84A6C9");
        public static readonly Color AmbientEquator  = Hex("#4B5B70");
        public static readonly Color AmbientGround   = Hex("#262D38");
        public static readonly Color FogSlate        = Hex("#1D2A3B");
        public static readonly Color ShadowDeep      = Hex("#121721");

        // UI & HUD
        public static readonly Color UiPanel         = new Color(0.086f, 0.114f, 0.161f, 0.92f);
        public static readonly Color UiTitleCard     = new Color(0.068f, 0.092f, 0.138f, 0.94f);
        public static readonly Color UiPanelAlt      = new Color(0.125f, 0.165f, 0.228f, 0.94f);
        public static readonly Color UiScrim         = new Color(0.065f, 0.085f, 0.125f, 0.72f);
        public static readonly Color UiBorder        = Hex("#364D69");
        public static readonly Color UiTextLight     = Hex("#EDF4FC");
        public static readonly Color UiTextMuted     = Hex("#93A7C2");
        public static readonly Color UiDanger        = Hex("#FF4D5E");
        public static readonly Color UiWarning       = Hex("#FFB833");
        public static readonly Color UiSuccess       = Hex("#4DE09B");

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.2f, 0.25f, 0.3f, 1f);
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Teamfarben im Koop: Spieler 1 Blau, 2 Orange, 3 Grün, 4 Violett.</summary>
        public static readonly Color[] TeamColors = { Hex("#3FA9F5"), Hex("#FF8A3D"), Hex("#5BD46B"), Hex("#B57CFF") };
        public static Color TeamColor(int playerId) => TeamColors[Mathf.Clamp(playerId, 0, TeamColors.Length - 1)];
    }
}
