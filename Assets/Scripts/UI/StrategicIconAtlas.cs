using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Units;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.UI
{
    public enum StrategicShape
    {
        LandCircle,
        AirTriangle,
        NavalBoat,
        BuildingSquare,
        HeroDiamond
    }

    public enum StrategicRole
    {
        None,
        DirectFire,
        Engineer,
        Artillery,
        AntiAir,
        Torpedo,
        Shield,
        Mass,
        Energy,
        Factory,
        Radar,
        Nuke,
        AntiNuke,
        Commander,
        ZombieBasic,
        ZombieFast,
        ZombieHeavy,
        ZombieAir,
        ZombieHive
    }

    /// <summary>
    /// Procedural Supreme Commander Strategic Zoom Icon Atlas (32x32 crisp UI Sprites):
    /// - Frame Shape = Domain (Circle=Land, Triangle=Air, U-Hull=Naval, Square=Building, Diamond=ACU/T4/Hive)
    /// - Inner Glyph = Role (Engineer, DirectFire, Artillery, AA, Torpedo, Shield, Mass, Energy, Factory, Nuke, AntiNuke)
    /// - Bottom Pips = Tech Tier (T1=1 dot, T2=2 dots, T3=3 dots, T4=solid bar)
    /// </summary>
    public static class StrategicIconAtlas
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static Sprite _nukeMissileSprite;

        public static Sprite GetUnitIcon(UnitArchetype archetype, int tier)
        {
            StrategicShape shape;
            StrategicRole role;
            int clampedTier = Mathf.Clamp(tier, 1, 4);

            switch (archetype)
            {
                case UnitArchetype.Commander:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Commander;
                    break;
                case UnitArchetype.Pioneer:
                case UnitArchetype.EngineerT2:
                case UnitArchetype.EngineerT3:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Engineer;
                    break;
                case UnitArchetype.PowerGenerator:
                case UnitArchetype.PowerGeneratorT2:
                case UnitArchetype.PowerGeneratorT3:
                case UnitArchetype.EnergyStorage:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Energy;
                    break;
                case UnitArchetype.AlloyExtractor:
                case UnitArchetype.MassStorage:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Mass;
                    break;
                case UnitArchetype.LandFactory:
                case UnitArchetype.AirFactory:
                case UnitArchetype.NavalShipyard:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Factory;
                    break;
                case UnitArchetype.DefenseTurret:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.DirectFire;
                    break;
                case UnitArchetype.AntiAirTurret:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.AntiAir;
                    break;
                case UnitArchetype.TorpedoLauncher:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.Torpedo;
                    break;
                case UnitArchetype.ShieldGenerator:
                case UnitArchetype.ShieldGeneratorT3:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Shield;
                    break;
                case UnitArchetype.BioScanner:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Radar;
                    break;
                case UnitArchetype.NukeSilo:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Nuke;
                    break;
                case UnitArchetype.AntiNukeDefense:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.AntiNuke;
                    break;
                case UnitArchetype.ExpArtillery:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Artillery;
                    clampedTier = 4;
                    break;
                case UnitArchetype.ExpTitanAegis:
                case UnitArchetype.ExpArachnoKraken:
                case UnitArchetype.ExpHellfire:
                    shape = StrategicShape.HeroDiamond;
                    role = archetype == UnitArchetype.ExpHellfire ? StrategicRole.Artillery : StrategicRole.DirectFire;
                    clampedTier = 4;
                    break;
                case UnitArchetype.ExpValkyrie:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.AntiAir;
                    clampedTier = 4;
                    break;
                case UnitArchetype.MobileArtillery:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Artillery;
                    break;
                case UnitArchetype.ScoutDrone:
                case UnitArchetype.Gunship:
                case UnitArchetype.PlasmaBomber:
                    shape = StrategicShape.AirTriangle;
                    role = archetype == UnitArchetype.PlasmaBomber ? StrategicRole.Artillery : (archetype == UnitArchetype.ScoutDrone ? StrategicRole.AntiAir : StrategicRole.DirectFire);
                    break;
                case UnitArchetype.PatrolBoat:
                case UnitArchetype.MissileFrigate:
                case UnitArchetype.BattleCruiser:
                    shape = StrategicShape.NavalBoat;
                    role = archetype == UnitArchetype.MissileFrigate ? StrategicRole.Torpedo : StrategicRole.DirectFire;
                    break;
                default:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.DirectFire;
                    break;
            }

            return GetOrBuild(shape, role, clampedTier);
        }

        public static Sprite GetZombieIcon(ZombieKind kind)
        {
            return kind switch
            {
                ZombieKind.Flyer => GetOrBuild(StrategicShape.AirTriangle, StrategicRole.ZombieAir, 1),
                ZombieKind.Runner => GetOrBuild(StrategicShape.LandCircle, StrategicRole.ZombieFast, 1),
                ZombieKind.Brute => GetOrBuild(StrategicShape.LandCircle, StrategicRole.ZombieHeavy, 2),
                ZombieKind.Behemoth => GetOrBuild(StrategicShape.HeroDiamond, StrategicRole.ZombieHeavy, 4),
                _ => GetOrBuild(StrategicShape.LandCircle, StrategicRole.ZombieBasic, 1)
            };
        }

        public static Sprite GetHiveIcon() => GetOrBuild(StrategicShape.HeroDiamond, StrategicRole.ZombieHive, 4);

        public static Sprite GetNukeMissileIcon()
        {
            if (_nukeMissileSprite == null)
                _nukeMissileSprite = GetOrBuild(StrategicShape.HeroDiamond, StrategicRole.Nuke, 4);
            return _nukeMissileSprite;
        }

        private static Sprite GetOrBuild(StrategicShape shape, StrategicRole role, int tier)
        {
            string key = $"{shape}_{role}_{tier}";
            if (Cache.TryGetValue(key, out var existing)) return existing;

            const int N = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color bright = new Color(1f, 1f, 1f, 1f);
            Color fill = new Color(0.20f, 0.22f, 0.28f, 0.90f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            var pixels = new Color[N * N];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            // 1. Draw Frame Shape + Dark Interior Backing (leave bottom 4px for Tech Pips)
            for (int y = 5; y < N - 1; y++)
            {
                for (int x = 1; x < N - 1; x++)
                {
                    ClassifyShapePixel(shape, x, y, out bool inside, out bool border);
                    if (border) pixels[y * N + x] = bright;
                    else if (inside) pixels[y * N + x] = fill;
                }
            }

            // 2. Draw Role Glyph inside center (around 16, 18)
            DrawRoleGlyph(pixels, N, role, bright);

            // 3. Draw Tech Pips at bottom (y = 1..3)
            DrawTechPips(pixels, N, tier, bright);

            tex.SetPixels(pixels);
            tex.Apply(false);
            var sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 32f);
            Cache[key] = sp;
            return sp;
        }

        private static void ClassifyShapePixel(StrategicShape shape, int x, int y, out bool inside, out bool border)
        {
            inside = false;
            border = false;
            float cx = 15.5f;
            float cy = 18.0f;

            switch (shape)
            {
                case StrategicShape.LandCircle:
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    inside = r <= 11.5f;
                    border = r <= 11.5f && r >= 9.4f;
                    break;
                }
                case StrategicShape.AirTriangle:
                {
                    // Apex at (15.5, 29), base at y = 7 from x=4..27
                    if (y >= 7 && y <= 29)
                    {
                        float t = (y - 7f) / 22f;
                        float halfW = (1f - t) * 11.5f;
                        float dx = Mathf.Abs(x - cx);
                        inside = dx <= halfW;
                        border = inside && (y <= 8 || dx >= halfW - 2.1f);
                    }
                    break;
                }
                case StrategicShape.NavalBoat:
                {
                    // Inverted U-hull / Boat shape: flat deck top at y=26, curved hull below down to y=7
                    if (y >= 7 && y <= 26)
                    {
                        float t = (26f - y) / 19f; // 0 at top deck, 1 at keel
                        float halfW = 11.5f * Mathf.Sqrt(Mathf.Max(0.05f, 1f - t * t * 0.78f));
                        float dx = Mathf.Abs(x - cx);
                        inside = dx <= halfW;
                        border = inside && (y >= 25 || y <= 8 || dx >= halfW - 2.1f);
                    }
                    break;
                }
                case StrategicShape.BuildingSquare:
                {
                    inside = x >= 4 && x <= 27 && y >= 7 && y <= 29;
                    border = inside && (x <= 5 || x >= 26 || y <= 8 || y >= 28);
                    break;
                }
                case StrategicShape.HeroDiamond:
                {
                    float manh = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                    inside = manh <= 12.2f;
                    border = manh <= 12.2f && manh >= 9.6f;
                    break;
                }
            }
        }

        private static void SetPx(Color[] p, int n, int x, int y, Color col)
        {
            if (x >= 0 && x < n && y >= 0 && y < n) p[y * n + x] = col;
        }

        private static void RectPx(Color[] p, int n, int x0, int y0, int x1, int y1, Color col)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    SetPx(p, n, x, y, col);
        }

        private static void DrawRoleGlyph(Color[] p, int n, StrategicRole role, Color c)
        {
            switch (role)
            {
                case StrategicRole.DirectFire:
                case StrategicRole.ZombieBasic:
                    RectPx(p, n, 14, 16, 17, 19, c);
                    break;

                case StrategicRole.Engineer:
                    RectPx(p, n, 14, 12, 17, 23, c);
                    RectPx(p, n, 10, 16, 21, 19, c);
                    break;

                case StrategicRole.Artillery:
                    RectPx(p, n, 11, 15, 20, 16, c);
                    RectPx(p, n, 12, 17, 19, 19, c);
                    RectPx(p, n, 14, 20, 17, 22, c);
                    break;

                case StrategicRole.AntiAir:
                case StrategicRole.ZombieAir:
                    for (int k = 0; k < 5; k++)
                    {
                        RectPx(p, n, 15 - k, 21 - k, 16 - k, 22 - k, c);
                        RectPx(p, n, 15 + k, 21 - k, 16 + k, 22 - k, c);
                    }
                    RectPx(p, n, 15, 13, 16, 20, c);
                    break;

                case StrategicRole.Torpedo:
                    RectPx(p, n, 10, 18, 21, 19, c);
                    RectPx(p, n, 10, 14, 21, 15, c);
                    RectPx(p, n, 19, 17, 22, 20, c);
                    break;

                case StrategicRole.Shield:
                    RectPx(p, n, 11, 19, 20, 21, c);
                    RectPx(p, n, 11, 16, 12, 20, c);
                    RectPx(p, n, 19, 16, 20, 20, c);
                    RectPx(p, n, 13, 13, 18, 15, c);
                    break;

                case StrategicRole.Mass:
                    RectPx(p, n, 11, 13, 12, 22, c);
                    RectPx(p, n, 19, 13, 20, 22, c);
                    RectPx(p, n, 13, 19, 14, 21, c);
                    RectPx(p, n, 17, 19, 18, 21, c);
                    RectPx(p, n, 15, 16, 16, 19, c);
                    break;

                case StrategicRole.Energy:
                    RectPx(p, n, 15, 19, 19, 22, c);
                    RectPx(p, n, 12, 17, 19, 18, c);
                    RectPx(p, n, 13, 13, 16, 16, c);
                    break;

                case StrategicRole.Factory:
                    RectPx(p, n, 11, 13, 20, 14, c);
                    RectPx(p, n, 11, 21, 20, 22, c);
                    RectPx(p, n, 11, 13, 12, 22, c);
                    RectPx(p, n, 19, 13, 20, 22, c);
                    RectPx(p, n, 14, 16, 17, 19, c);
                    break;

                case StrategicRole.Radar:
                    RectPx(p, n, 15, 13, 16, 22, c);
                    RectPx(p, n, 11, 18, 20, 20, c);
                    break;

                case StrategicRole.Nuke:
                case StrategicRole.ZombieHive:
                    for (int k = -4; k <= 4; k++)
                    {
                        RectPx(p, n, 15 + k, 17 + k, 16 + k, 18 + k, c);
                        RectPx(p, n, 15 + k, 17 - k, 16 + k, 18 - k, c);
                    }
                    break;

                case StrategicRole.AntiNuke:
                    RectPx(p, n, 14, 12, 17, 23, c);
                    RectPx(p, n, 10, 17, 21, 18, c);
                    RectPx(p, n, 12, 14, 19, 21, c);
                    break;

                case StrategicRole.Commander:
                    RectPx(p, n, 13, 15, 18, 20, c);
                    RectPx(p, n, 15, 12, 16, 23, c);
                    RectPx(p, n, 10, 17, 21, 18, c);
                    break;

                case StrategicRole.ZombieFast:
                    RectPx(p, n, 12, 17, 19, 18, c);
                    RectPx(p, n, 16, 15, 20, 20, c);
                    break;

                case StrategicRole.ZombieHeavy:
                    RectPx(p, n, 12, 14, 19, 21, c);
                    break;
            }
        }

        private static void DrawTechPips(Color[] p, int n, int tier, Color c)
        {
            if (tier >= 4)
            {
                RectPx(p, n, 8, 1, 23, 3, c);
                return;
            }
            if (tier == 1)
            {
                RectPx(p, n, 14, 1, 17, 3, c);
            }
            else if (tier == 2)
            {
                RectPx(p, n, 10, 1, 13, 3, c);
                RectPx(p, n, 18, 1, 21, 3, c);
            }
            else
            {
                RectPx(p, n, 8, 1, 10, 3, c);
                RectPx(p, n, 14, 1, 17, 3, c);
                RectPx(p, n, 21, 1, 23, 3, c);
            }
        }
    }
}
