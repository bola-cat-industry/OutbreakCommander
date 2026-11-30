using UnityEngine;

namespace OutbreakCommander.Core
{
    /// <summary>
    /// Single color source for OutbreakCommander (Art Bible: Tactical Clean Low-Poly Sci-Fi City Defense).
    /// Every material, light, particle, tactical icon, and UI surface reads from this palette.
    /// </summary>
    public static class Palette
    {
        // Environment & Terrain
        public static readonly Color GroundUrban     = Hex("#3C4554");
        public static readonly Color GroundRoad      = Hex("#2A303C");
        public static readonly Color GroundPark      = Hex("#39584C");
        public static readonly Color RiverWater      = Hex("#224C6B");
        public static readonly Color BuildingWall    = Hex("#627084");
        public static readonly Color BuildingRoof    = Hex("#465264");
        public static readonly Color BuildingInfected= Hex("#6B2D3E");
        public static readonly Color BridgeDeck      = Hex("#7C889B");
        public static readonly Color BridgeRuin      = Hex("#474D57");

        // Player Military (Commander, T1-T3, Experimentals)
        public static readonly Color PlayerPrimary   = Hex("#29B6F6");
        public static readonly Color PlayerSecondary = Hex("#E4EDF7");
        public static readonly Color PlayerDark      = Hex("#26435A");
        public static readonly Color ShieldCyan      = new Color(0.18f, 0.80f, 1.00f, 0.11f);
        public static readonly Color SelectionRing   = Hex("#53E3FF");

        // Economy & City
        public static readonly Color EnergyAccent    = Hex("#FFE047");
        public static readonly Color AlloyAccent     = Hex("#FF8F2B");
        public static readonly Color CivilianAccent  = Hex("#4DE09B");

        // Zombies & Hive
        public static readonly Color ZombiePrimary   = Hex("#8C273F");
        public static readonly Color ZombieRunner    = Hex("#C93A4B");
        public static readonly Color ZombieBrute     = Hex("#591B2C");
        public static readonly Color ZombieMutant    = Hex("#B8FF38");
        public static readonly Color HiveCore        = Hex("#E6294F");

        // Lighting & Atmosphere
        public static readonly Color KeyLight        = Hex("#DCE9F7");
        public static readonly Color AmbientSky      = Hex("#6D89A8");
        public static readonly Color AmbientEquator  = Hex("#3A4656");
        public static readonly Color AmbientGround   = Hex("#1E242E");
        public static readonly Color FogSlate        = Hex("#1C2533");
        public static readonly Color ShadowDeep      = Hex("#141923");

        // UI & HUD
        public static readonly Color UiPanel         = new Color(0.094f, 0.122f, 0.169f, 0.90f);
        public static readonly Color UiTitleCard     = new Color(0.075f, 0.098f, 0.145f, 0.94f);
        public static readonly Color UiPanelAlt      = new Color(0.133f, 0.173f, 0.235f, 0.92f);
        public static readonly Color UiScrim         = new Color(0.078f, 0.098f, 0.137f, 0.74f);
        public static readonly Color UiBorder        = Hex("#34465E");
        public static readonly Color UiTextLight     = Hex("#EBF2FA");
        public static readonly Color UiTextMuted     = Hex("#93A5BD");
        public static readonly Color UiDanger        = Hex("#FF4D5E");
        public static readonly Color UiWarning       = Hex("#FFB833");
        public static readonly Color UiSuccess       = Hex("#4DE09B");

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.2f, 0.25f, 0.3f, 1f);
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
