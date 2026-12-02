using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Units;

namespace OutbreakCommander.UI
{
    /// <summary>
    /// Procedural 64x64 Miniature UI Card & Build-Queue Icon Atlas (crisp high-contrast silhouettes):
    /// Gives every structure, factory, unit, and tactical action button a distinct visual silhouette
    /// in the compact bottom HUD deck and Build-Order Queue Strip!
    /// </summary>
    public static class BuildCardIconAtlas
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite GetArchetypeIcon(UnitArchetype arch)
        {
            string key = $"ARCH_{(int)arch}";
            // "existing != null" erkennt auch von Unity zerstörte Sprites (Play Mode ohne Domain-Reload).
            if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const int N = 64;
            var pixels = InitPlate(N, new Color(0.09f, 0.12f, 0.18f, 0.94f), new Color(0.35f, 0.45f, 0.60f, 0.9f));
            Color hi = new Color(1f, 1f, 1f, 1f);
            Color mid = new Color(0.74f, 0.84f, 0.95f, 1f);
            Color dark = new Color(0.24f, 0.30f, 0.40f, 1f);

            switch (arch)
            {
                case UnitArchetype.AlloyExtractor:
                case UnitArchetype.MassFabricatorT2:
                case UnitArchetype.MassFabricatorT3:
                    FillRect(pixels, N, 14, 10, 50, 18, mid);
                    FillRect(pixels, N, 20, 18, 44, 28, dark);
                    FillRect(pixels, N, 26, 28, 38, 52, hi); // Drill rig / Mass converter tower
                    FillRect(pixels, N, 18, 42, 46, 47, hi);
                    FillRect(pixels, N, 29, 10, 35, 28, hi);
                    if (arch != UnitArchetype.AlloyExtractor)
                        DrawDisc(pixels, N, 32f, 34f, arch == UnitArchetype.MassFabricatorT3 ? 12f : 8f, hi);
                    break;

                case UnitArchetype.WallSegment:
                    FillRect(pixels, N, 10, 18, 54, 42, mid);
                    FillRect(pixels, N, 12, 26, 52, 34, hi);
                    FillRect(pixels, N, 20, 18, 24, 42, dark);
                    FillRect(pixels, N, 40, 18, 44, 42, dark);
                    break;

                case UnitArchetype.PowerGenerator:
                    FillRect(pixels, N, 16, 12, 48, 22, dark);
                    FillRect(pixels, N, 20, 22, 27, 48, hi);
                    FillRect(pixels, N, 37, 22, 44, 48, hi);
                    FillRect(pixels, N, 28, 30, 36, 38, mid);
                    break;

                case UnitArchetype.PowerGeneratorT2:
                    FillRect(pixels, N, 12, 12, 52, 22, dark);
                    FillRect(pixels, N, 16, 22, 24, 52, hi);
                    FillRect(pixels, N, 28, 22, 36, 52, hi);
                    FillRect(pixels, N, 40, 22, 48, 52, hi);
                    FillRect(pixels, N, 14, 34, 50, 39, mid);
                    break;

                case UnitArchetype.PowerGeneratorT3:
                case UnitArchetype.SolarSunCore:
                    DrawDisc(pixels, N, 32f, 32f, 20f, mid);
                    DrawDisc(pixels, N, 32f, 32f, 14f, dark);
                    DrawDisc(pixels, N, 32f, 32f, 8f, hi);
                    FillRect(pixels, N, 8, 30, 56, 34, hi);
                    FillRect(pixels, N, 30, 8, 34, 56, hi);
                    break;

                case UnitArchetype.MassStorage:
                    FillRect(pixels, N, 12, 14, 29, 48, hi);
                    FillRect(pixels, N, 35, 14, 52, 48, hi);
                    FillRect(pixels, N, 16, 20, 25, 42, mid);
                    FillRect(pixels, N, 39, 20, 48, 42, mid);
                    FillRect(pixels, N, 10, 10, 54, 15, dark);
                    break;

                case UnitArchetype.EnergyStorage:
                    DrawDisc(pixels, N, 22f, 32f, 12f, hi);
                    DrawDisc(pixels, N, 42f, 32f, 12f, hi);
                    DrawDisc(pixels, N, 22f, 32f, 6f, dark);
                    DrawDisc(pixels, N, 42f, 32f, 6f, dark);
                    FillRect(pixels, N, 18, 12, 46, 17, mid);
                    break;

                case UnitArchetype.LandFactory:
                case UnitArchetype.SupportCommandGate:
                    FillRect(pixels, N, 10, 12, 54, 22, dark);
                    FillRect(pixels, N, 10, 22, 18, 50, hi);
                    FillRect(pixels, N, 46, 22, 54, 50, hi);
                    FillRect(pixels, N, 12, 46, 52, 52, hi); // Gantry roof
                    if (arch == UnitArchetype.SupportCommandGate)
                    {
                        DrawArc(pixels, N, 32f, 22f, 15f, 3.2f, hi);
                        DrawDisc(pixels, N, 32f, 28f, 6f, mid);
                    }
                    else
                    {
                        FillRect(pixels, N, 23, 20, 41, 32, mid);
                        FillRect(pixels, N, 32, 27, 45, 30, hi);
                    }
                    break;

                case UnitArchetype.AirFactory:
                    FillRect(pixels, N, 10, 12, 54, 18, mid); // Runway apron
                    FillRect(pixels, N, 10, 18, 17, 48, hi);
                    FillRect(pixels, N, 47, 18, 54, 48, hi);
                    FillRect(pixels, N, 12, 44, 52, 50, hi);
                    DrawTriangle(pixels, N, 32, 38, 22, 22, 42, 22, mid); // Wing silhouette
                    break;

                case UnitArchetype.NavalShipyard:
                    FillRect(pixels, N, 10, 14, 54, 20, dark);
                    FillRect(pixels, N, 12, 16, 19, 50, hi);
                    FillRect(pixels, N, 45, 16, 52, 50, hi);
                    FillRect(pixels, N, 14, 44, 50, 49, hi);
                    DrawTrapezoidHull(pixels, N, 32, 22, 18, 10, mid); // Ship hull inside dock
                    break;

                case UnitArchetype.DefenseTurret:
                case UnitArchetype.HeavyDefenseT2:
                case UnitArchetype.RavagerBunker:
                case UnitArchetype.SolarAegisTower:
                    FillRect(pixels, N, 16, 12, 48, 22, dark);
                    FillRect(pixels, N, 20, 22, 42, 38, hi);
                    FillRect(pixels, N, 34, 30, 56, 35, hi);
                    FillRect(pixels, N, 34, 25, 53, 28, mid);
                    if (arch != UnitArchetype.DefenseTurret)
                        FillRect(pixels, N, 18, 38, 44, 44, mid);
                    if (arch == UnitArchetype.SolarAegisTower)
                        DrawArc(pixels, N, 32f, 24f, 22f, 2.5f, hi);
                    break;

                case UnitArchetype.TacticalMissileDefense:
                case UnitArchetype.AntiAirTurret:
                case UnitArchetype.FlakTurretT2:
                case UnitArchetype.SamLauncherT3:
                case UnitArchetype.MobileAntiAirT1:
                case UnitArchetype.MobileFlakT2:
                case UnitArchetype.MobileSamT3:
                    FillRect(pixels, N, 16, 12, 48, 22, dark);
                    FillRect(pixels, N, 22, 22, 42, 34, mid);
                    DrawThickLine(pixels, N, 28, 32, 18, 52, 3, hi);
                    DrawThickLine(pixels, N, 36, 32, 46, 52, 3, hi);
                    if (arch == UnitArchetype.FlakTurretT2 || arch == UnitArchetype.MobileFlakT2)
                        DrawDisc(pixels, N, 32f, 44f, 5f, hi);
                    break;

                case UnitArchetype.TorpedoLauncher:
                case UnitArchetype.TorpedoDefenseT2:
                case UnitArchetype.AttackSubmarineT1:
                case UnitArchetype.MissileSubT3:
                    FillRect(pixels, N, 10, 14, 54, 20, dark);
                    FillRect(pixels, N, 22, 22, 42, 38, hi);
                    FillRect(pixels, N, 14, 30, 52, 34, mid);
                    DrawTriangle(pixels, N, 56, 32, 46, 26, 46, 38, hi);
                    if (arch == UnitArchetype.MissileSubT3) FillRect(pixels, N, 28, 38, 36, 48, hi);
                    break;

                case UnitArchetype.ShieldGenerator:
                case UnitArchetype.ShieldGeneratorT3:
                case UnitArchetype.MobileShieldT2:
                case UnitArchetype.ShieldBoatT2:
                    DrawArc(pixels, N, 32f, 20f, arch == UnitArchetype.ShieldGeneratorT3 ? 24f : 20f, 3.2f, hi);
                    FillRect(pixels, N, 22, 12, 42, 24, mid);
                    FillRect(pixels, N, 28, 24, 36, 38, hi);
                    if (arch == UnitArchetype.ShieldBoatT2) DrawTrapezoidHull(pixels, N, 32, 12, 22, 8, hi);
                    break;

                case UnitArchetype.BioScanner:
                case UnitArchetype.OmniRadarT3:
                    FillRect(pixels, N, 26, 12, 38, 30, mid);
                    DrawArc(pixels, N, 32f, 32f, 18f, 3f, hi);
                    DrawDisc(pixels, N, 32f, 38f, 5f, hi);
                    if (arch == UnitArchetype.OmniRadarT3) DrawArc(pixels, N, 32f, 32f, 24f, 2f, mid);
                    break;

                case UnitArchetype.NukeSilo:
                case UnitArchetype.TacticalMissileLauncher:
                case UnitArchetype.MobileMissileT2:
                case UnitArchetype.ExpOrbitalLance:
                    FillRect(pixels, N, 12, 12, 52, 24, dark);
                    FillRect(pixels, N, 26, 20, 38, 46, hi); // Warhead body
                    DrawTriangle(pixels, N, 32, 56, 25, 45, 39, 45, hi); // Nose cone
                    FillRect(pixels, N, 18, 16, 26, 28, mid);
                    FillRect(pixels, N, 38, 16, 46, 28, mid);
                    if (arch == UnitArchetype.ExpOrbitalLance) DrawArc(pixels, N, 32f, 36f, 22f, 2.5f, hi);
                    break;

                case UnitArchetype.AntiNukeDefense:
                    DrawArc(pixels, N, 32f, 16f, 22f, 2.5f, mid);
                    DrawThickLine(pixels, N, 20, 16, 36, 46, 3, hi);
                    DrawTriangle(pixels, N, 38, 52, 31, 44, 42, 42, hi);
                    break;

                case UnitArchetype.Pioneer:
                case UnitArchetype.EngineerT2:
                case UnitArchetype.EngineerT3:
                case UnitArchetype.NanoHiveStation:
                    FillRect(pixels, N, 16, 14, 48, 24, mid);
                    FillRect(pixels, N, 24, 24, 40, 38, hi);
                    DrawThickLine(pixels, N, 36, 34, 50, 48, 3, hi);
                    FillRect(pixels, N, 46, 38, 52, 48, mid);
                    if (arch == UnitArchetype.NanoHiveStation) DrawDisc(pixels, N, 24f, 44f, 6f, hi);
                    break;

                case UnitArchetype.MassFabricatorT1:
                    FillRect(pixels, N, 16, 14, 48, 22, dark);
                    DrawDisc(pixels, N, 32f, 34f, 12f, mid);
                    DrawDisc(pixels, N, 32f, 34f, 6f, hi);
                    break;

                case UnitArchetype.RifleSquad:
                case UnitArchetype.GatlingBotT2:
                    FillRect(pixels, N, 16, 14, 24, 32, hi);
                    FillRect(pixels, N, 28, 18, 36, 38, hi);
                    FillRect(pixels, N, 40, 14, 48, 32, hi);
                    FillRect(pixels, N, 14, 34, 50, 40, mid);
                    break;

                case UnitArchetype.LandScoutT1:
                    FillRect(pixels, N, 14, 18, 48, 28, mid);
                    FillRect(pixels, N, 22, 28, 38, 38, hi);
                    DrawArc(pixels, N, 24f, 42f, 12f, 2.5f, hi);
                    break;

                case UnitArchetype.LightTank:
                case UnitArchetype.HeavyTankT2:
                case UnitArchetype.AmphibiousTankT2:
                case UnitArchetype.FlameTank:
                case UnitArchetype.PrismHoverTank:
                case UnitArchetype.ColossusTankT3:
                    FillRect(pixels, N, 12, 16, 46, 28, mid);
                    FillRect(pixels, N, 20, 28, 38, 38, hi);
                    FillRect(pixels, N, 36, 31, 55, 35, hi);
                    if (arch == UnitArchetype.ColossusTankT3 || arch == UnitArchetype.HeavyTankT2) FillRect(pixels, N, 36, 25, 53, 29, mid);
                    if (arch == UnitArchetype.AmphibiousTankT2) DrawArc(pixels, N, 32f, 14f, 18f, 2f, hi);
                    break;

                case UnitArchetype.SiegeMech:
                case UnitArchetype.SupportCommander:
                case UnitArchetype.ExpTitanAegis:
                case UnitArchetype.ExpArachnoKraken:
                case UnitArchetype.ViperSpiderBot:
                case UnitArchetype.HeavyAssaultBotT3:
                case UnitArchetype.HeraldHoverBotT3:
                    FillRect(pixels, N, 18, 12, 26, 28, mid);
                    FillRect(pixels, N, 38, 12, 46, 28, mid);
                    FillRect(pixels, N, 18, 28, 46, 46, hi);
                    FillRect(pixels, N, 44, 34, 56, 39, hi);
                    FillRect(pixels, N, 8, 34, 20, 39, hi);
                    if (arch == UnitArchetype.HeraldHoverBotT3) DrawArc(pixels, N, 32f, 14f, 18f, 2.5f, hi);
                    break;

                case UnitArchetype.MobileArtillery:
                case UnitArchetype.MobileArtilleryT1:
                case UnitArchetype.ArtilleryT2:
                case UnitArchetype.HeavyArtilleryT3:
                case UnitArchetype.SniperBotT3:
                case UnitArchetype.ExpHellfire:
                case UnitArchetype.ExpArtillery:
                case UnitArchetype.ExpHailstormArty:
                    FillRect(pixels, N, 14, 14, 48, 24, mid);
                    FillRect(pixels, N, 20, 24, 36, 36, hi);
                    DrawThickLine(pixels, N, 26, 32, 54, 52, 4, hi);
                    if (arch == UnitArchetype.ExpHailstormArty) DrawThickLine(pixels, N, 18, 36, 46, 54, 3, mid);
                    break;

                case UnitArchetype.ScoutDrone:
                case UnitArchetype.AirScoutT1:
                case UnitArchetype.AirSuperiorityT3:
                case UnitArchetype.FighterBomberT2:
                    DrawTriangle(pixels, N, 32, 52, 14, 16, 50, 16, hi);
                    FillRect(pixels, N, 28, 22, 36, 36, mid);
                    if (arch == UnitArchetype.AirSuperiorityT3 || arch == UnitArchetype.FighterBomberT2) FillRect(pixels, N, 10, 18, 54, 24, hi);
                    break;

                case UnitArchetype.Gunship:
                case UnitArchetype.HeavyGunshipT3:
                case UnitArchetype.ExpValkyrie:
                    FillRect(pixels, N, 10, 32, 54, 38, hi);
                    FillRect(pixels, N, 26, 16, 38, 48, mid);
                    DrawTriangle(pixels, N, 32, 54, 24, 40, 40, 40, hi);
                    if (arch == UnitArchetype.HeavyGunshipT3) FillRect(pixels, N, 14, 24, 50, 28, mid);
                    break;

                case UnitArchetype.PlasmaBomber:
                case UnitArchetype.T1Bomber:
                case UnitArchetype.TorpedoBomberT2:
                    DrawTriangle(pixels, N, 32, 52, 8, 20, 56, 20, hi);
                    DrawDisc(pixels, N, 32f, 24f, 6f, mid);
                    if (arch == UnitArchetype.TorpedoBomberT2) FillRect(pixels, N, 24, 12, 40, 17, hi);
                    break;

                case UnitArchetype.PatrolBoat:
                case UnitArchetype.DestroyerT2:
                case UnitArchetype.CruiserT2:
                case UnitArchetype.MissileFrigate:
                case UnitArchetype.BattleCruiser:
                case UnitArchetype.BattleshipT3:
                    DrawTrapezoidHull(pixels, N, 32, 20, 22, 12, mid);
                    FillRect(pixels, N, 24, 30, 40, 42, hi);
                    FillRect(pixels, N, 30, 42, 35, 52, hi);
                    if (arch == UnitArchetype.BattleshipT3) FillRect(pixels, N, 18, 34, 46, 40, hi);
                    break;

                default:
                    DrawDisc(pixels, N, 32f, 32f, 16f, hi);
                    break;
            }

            Cache[key] = BuildSprite(pixels, N);
            return Cache[key];
        }

        public static Sprite GetActionIcon(string actionKey)
        {
            string key = $"ACT_{actionKey}";
            // "existing != null" erkennt auch von Unity zerstörte Sprites (Play Mode ohne Domain-Reload).
            if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const int N = 64;
            var pixels = InitPlate(N, new Color(0.09f, 0.12f, 0.18f, 0.94f), new Color(0.45f, 0.55f, 0.70f, 0.9f));
            Color hi = new Color(1f, 1f, 1f, 1f);
            Color mid = new Color(0.80f, 0.88f, 0.98f, 1f);

            switch (actionKey)
            {
                case "overcharge":
                    DrawDisc(pixels, N, 32f, 32f, 18f, mid);
                    DrawDisc(pixels, N, 32f, 32f, 10f, hi);
                    FillRect(pixels, N, 10, 30, 54, 34, hi);
                    FillRect(pixels, N, 30, 10, 34, 54, hi);
                    break;
                case "upgrade":
                    FillRect(pixels, N, 26, 12, 38, 36, hi);
                    DrawTriangle(pixels, N, 32, 54, 14, 34, 50, 34, hi);
                    break;
                case "pause":
                    FillRect(pixels, N, 18, 16, 28, 48, hi);
                    FillRect(pixels, N, 36, 16, 46, 48, hi);
                    break;
                case "repeat":
                    DrawArc(pixels, N, 32f, 32f, 16f, 4f, hi);
                    FillRect(pixels, N, 14, 18, 50, 24, mid);
                    DrawTriangle(pixels, N, 52, 32, 42, 24, 42, 40, hi);
                    break;
                case "cancel":
                case "demolish":
                    DrawThickLine(pixels, N, 16, 16, 48, 48, 4, hi);
                    DrawThickLine(pixels, N, 16, 48, 48, 16, 4, hi);
                    break;
                case "nuke_launch":
                    DrawDisc(pixels, N, 32f, 32f, 20f, mid);
                    DrawDisc(pixels, N, 32f, 32f, 12f, new Color(0.10f, 0.12f, 0.16f, 1f));
                    DrawDisc(pixels, N, 32f, 32f, 6f, hi);
                    FillRect(pixels, N, 30, 10, 34, 54, hi);
                    FillRect(pixels, N, 10, 30, 54, 34, hi);
                    break;
                case "shield":
                    DrawArc(pixels, N, 32f, 18f, 22f, 3.5f, hi);
                    DrawDisc(pixels, N, 32f, 26f, 8f, mid);
                    break;
                default:
                    DrawDisc(pixels, N, 32f, 32f, 14f, hi);
                    break;
            }

            Cache[key] = BuildSprite(pixels, N);
            return Cache[key];
        }

        private static Color[] InitPlate(int n, Color bg, Color rim)
        {
            var p = new Color[n * n];
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                    bool cornerCut = (x < 4 || x >= n - 4) && (y < 4 || y >= n - 4);
                    if (cornerCut) p[y * n + x] = clear;
                    else if (edge <= 2) p[y * n + x] = rim;
                    else p[y * n + x] = bg;
                }
            }
            return p;
        }

        private static Sprite BuildSprite(Color[] p, int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(p);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static void FillRect(Color[] p, int n, int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(n - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(n - 1, x1); x++)
                    p[y * n + x] = c;
        }

        private static void DrawDisc(Color[] p, int n, float cx, float cy, float r, Color c)
        {
            float rSqr = r * r;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= rSqr) p[y * n + x] = c;
        }

        private static void DrawArc(Color[] p, int n, float cx, float cy, float r, float thickness, Color c)
        {
            for (int y = Mathf.RoundToInt(cy); y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (Mathf.Abs(d - r) <= thickness) p[y * n + x] = c;
                }
            }
        }

        private static void DrawTriangle(Color[] p, int n, float x1, float y1, float x2, float y2, float x3, float y3, Color c)
        {
            float Cross(float ax, float ay, float bx, float by, float cx, float cy) => (cx - ax) * (by - ay) - (cy - ay) * (bx - ax);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d1 = Cross(x1, y1, x2, y2, x, y);
                    float d2 = Cross(x2, y2, x3, y3, x, y);
                    float d3 = Cross(x3, y3, x1, y1, x, y);
                    bool neg = (d1 < 0) || (d2 < 0) || (d3 < 0);
                    bool pos = (d1 > 0) || (d2 > 0) || (d3 > 0);
                    if (!(neg && pos)) p[y * n + x] = c;
                }
            }
        }

        private static void DrawTrapezoidHull(Color[] p, int n, int cx, int y0, int halfTop, int height, Color c)
        {
            for (int dy = 0; dy <= height; dy++)
            {
                float t = dy / (float)Mathf.Max(1, height);
                int hw = Mathf.RoundToInt(Mathf.Lerp(halfTop * 0.55f, halfTop, t));
                FillRect(p, n, cx - hw, y0 + dy, cx + hw, y0 + dy, c);
            }
        }

        private static void DrawThickLine(Color[] p, int n, float x0, float y0, float x1, float y1, float radius, Color c)
        {
            int steps = 40;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                DrawDisc(p, n, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), radius, c);
            }
        }
    }
}
