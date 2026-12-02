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
        FactoryLand,
        FactoryAir,
        FactoryNaval,
        AirFighter,
        AirGunship,
        AirBomber,
        NavalSurface,
        NavalMissile,
        StorageMass,
        StorageEnergy,
        Radar,
        Nuke,
        AntiNuke,
        Commander,
        ZombieBasic,
        ZombieFast,
        ZombieHeavy,
        ZombieAir,
        ZombieHive,
        Bot,
        Sniper,
        Flame
    }

    /// <summary>
    /// Procedural Supreme Commander Strategic Zoom Icon Atlas (48x48 crisp dark-haloed UI Sprites):
    /// - Frame Shape = Domain (Land Shield-Pentagon, Air Chevron Wing, Naval U-Hull, Square=Building, Diamond=ACU/T4/Hive)
    /// - Inner Glyph = Authentic SupCom Role (Engineer Cross, Tank Turret, Air Interceptor/Gunship/Bomber, Naval Bow/Missile, Land/Air/Naval Factories, Mass/Energy/Storage, Shields, Nukes)
    /// - Bottom Pips = Tech Tier (T1=1 bar, T2=2 bars, T3=3 bars, T4=solid bar)
    /// </summary>
    public static class StrategicIconAtlas
    {
        // Zahlen-Schlüssel statt Text: GetOrBuild läuft für jedes Icon in jedem Bild.
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();
        private static Sprite _nukeMissileSprite;

        public static Sprite GetUnitIcon(UnitArchetype archetype, int tier)
        {
            StrategicShape shape;
            StrategicRole role;
            int clampedTier = Mathf.Clamp(tier, 1, 4);

            switch (archetype)
            {
                case UnitArchetype.Commander:
                case UnitArchetype.SupportCommander:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Commander;
                    break;
                case UnitArchetype.Pioneer:
                case UnitArchetype.EngineerT2:
                case UnitArchetype.EngineerT3:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Engineer;
                    break;
                case UnitArchetype.NanoHiveStation:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Engineer;
                    break;
                case UnitArchetype.PowerGenerator:
                case UnitArchetype.PowerGeneratorT2:
                case UnitArchetype.PowerGeneratorT3:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Energy;
                    break;
                case UnitArchetype.SolarSunCore:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Energy;
                    clampedTier = 4;
                    break;
                case UnitArchetype.EnergyStorage:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.StorageEnergy;
                    break;
                case UnitArchetype.AlloyExtractor:
                case UnitArchetype.MassFabricatorT2:
                case UnitArchetype.MassFabricatorT3:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Mass;
                    break;
                case UnitArchetype.MassStorage:
                case UnitArchetype.WallSegment:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.StorageMass;
                    break;
                case UnitArchetype.LandFactory:
                case UnitArchetype.SupportCommandGate:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.FactoryLand;
                    break;
                case UnitArchetype.AirFactory:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.FactoryAir;
                    break;
                case UnitArchetype.NavalShipyard:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.FactoryNaval;
                    break;
                case UnitArchetype.DefenseTurret:
                case UnitArchetype.HeavyDefenseT2:
                case UnitArchetype.RavagerBunker:
                case UnitArchetype.SolarAegisTower:
                    shape = StrategicShape.BuildingSquare;
                    role = archetype == UnitArchetype.SolarAegisTower ? StrategicRole.Shield : StrategicRole.DirectFire;
                    break;
                case UnitArchetype.ArtilleryT2:
                case UnitArchetype.HeavyArtilleryT3:
                case UnitArchetype.TacticalMissileLauncher:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Artillery;
                    break;
                case UnitArchetype.TacticalMissileDefense:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.AntiNuke; // Raketenabwehr wie die Anti-Nuke, nur T2
                    break;
                case UnitArchetype.AntiAirTurret:
                case UnitArchetype.FlakTurretT2:
                case UnitArchetype.SamLauncherT3:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.AntiAir;
                    break;
                case UnitArchetype.TorpedoLauncher:
                case UnitArchetype.TorpedoDefenseT2:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.Torpedo;
                    break;
                case UnitArchetype.MassFabricatorT1:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Mass;
                    break;
                case UnitArchetype.ShieldGenerator:
                case UnitArchetype.ShieldGeneratorT3:
                    shape = StrategicShape.BuildingSquare;
                    role = StrategicRole.Shield;
                    break;
                case UnitArchetype.BioScanner:
                case UnitArchetype.OmniRadarT3:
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
                case UnitArchetype.ExpHailstormArty:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Artillery;
                    clampedTier = 4;
                    break;
                case UnitArchetype.ExpOrbitalLance:
                    shape = StrategicShape.HeroDiamond;
                    role = StrategicRole.Nuke;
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
                    role = StrategicRole.AirGunship;
                    clampedTier = 4;
                    break;
                case UnitArchetype.LandScoutT1:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Radar;
                    break;
                case UnitArchetype.MobileShieldT2:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Shield;
                    break;
                case UnitArchetype.MobileAntiAirT1:
                case UnitArchetype.MobileFlakT2:
                case UnitArchetype.MobileSamT3:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.AntiAir;
                    break;
                case UnitArchetype.MobileArtillery:
                case UnitArchetype.MobileArtilleryT1:
                case UnitArchetype.MobileMissileT2:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Artillery;
                    break;
                case UnitArchetype.AirScoutT1:
                    shape = StrategicShape.AirTriangle;
                    role = StrategicRole.Radar;
                    break;
                case UnitArchetype.ScoutDrone:
                case UnitArchetype.AirSuperiorityT3:
                    shape = StrategicShape.AirTriangle;
                    role = StrategicRole.AirFighter;
                    break;
                case UnitArchetype.Gunship:
                case UnitArchetype.HeavyGunshipT3:
                    shape = StrategicShape.AirTriangle;
                    role = StrategicRole.AirGunship;
                    break;
                case UnitArchetype.T1Bomber:
                case UnitArchetype.FighterBomberT2:
                case UnitArchetype.TorpedoBomberT2:
                case UnitArchetype.PlasmaBomber:
                    shape = StrategicShape.AirTriangle;
                    role = archetype == UnitArchetype.TorpedoBomberT2 ? StrategicRole.Torpedo : StrategicRole.AirBomber;
                    break;
                case UnitArchetype.PatrolBoat:
                case UnitArchetype.DestroyerT2:
                case UnitArchetype.CruiserT2:
                    shape = StrategicShape.NavalBoat;
                    role = archetype == UnitArchetype.CruiserT2 ? StrategicRole.AntiAir : StrategicRole.NavalSurface;
                    break;
                case UnitArchetype.ShieldBoatT2:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.Shield;
                    break;
                case UnitArchetype.AttackSubmarineT1:
                case UnitArchetype.MissileSubT3:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.Torpedo;
                    break;
                case UnitArchetype.MissileFrigate:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.NavalMissile;
                    break;
                case UnitArchetype.BattleCruiser:
                case UnitArchetype.BattleshipT3:
                    shape = StrategicShape.NavalBoat;
                    role = StrategicRole.Artillery;
                    break;
                // Bots (zweibeinig) vs. Panzer (Kanone) unterscheidbar
                case UnitArchetype.RifleSquad:
                case UnitArchetype.GatlingBotT2:
                case UnitArchetype.ViperSpiderBot:
                case UnitArchetype.SiegeMech:
                case UnitArchetype.HeavyAssaultBotT3:
                case UnitArchetype.HeraldHoverBotT3:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Bot;
                    break;
                case UnitArchetype.SniperBotT3:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Sniper;
                    break;
                case UnitArchetype.FlameTank:
                    shape = StrategicShape.LandCircle;
                    role = StrategicRole.Flame;
                    break;
                default: // Panzer: LightTank, HeavyTankT2, AmphibiousTankT2, ColossusTankT3, PrismHoverTank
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
                ZombieKind.Kraken => GetOrBuild(StrategicShape.NavalBoat, StrategicRole.ZombieHeavy, 2),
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
            int key = ((int)shape << 16) | ((int)role << 8) | (tier & 0xFF);
            // "existing != null" erkennt auch von Unity zerstörte Sprites (Play Mode ohne Domain-Reload).
            if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const int N = 48;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color bright = new Color(1f, 1f, 1f, 1f);
            Color fill = new Color(0.16f, 0.20f, 0.27f, 0.94f);
            Color halo = new Color(0.03f, 0.05f, 0.08f, 0.96f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            var pixels = new Color[N * N];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            // 1. Pass 1: 2px Dark Halo Silhouette for crisp contrast over grass/water/explosions
            var shapeInside = new bool[N * N];
            var shapeBorder = new bool[N * N];
            for (int y = 7; y < N - 2; y++)
            {
                for (int x = 2; x < N - 2; x++)
                {
                    ClassifyShapePixel(shape, x, y, out bool inside, out bool border);
                    shapeInside[y * N + x] = inside;
                    shapeBorder[y * N + x] = border;
                }
            }
            for (int y = 6; y < N - 1; y++)
            {
                for (int x = 1; x < N - 1; x++)
                {
                    if (shapeInside[y * N + x]) continue;
                    bool near = false;
                    for (int dy = -2; dy <= 2 && !near; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && nx < N && ny >= 0 && ny < N && shapeInside[ny * N + nx]) { near = true; break; }
                        }
                    if (near) pixels[y * N + x] = halo;
                }
            }

            // 2. Draw Bright Frame & Dark Interior Backing
            for (int y = 7; y < N - 2; y++)
            {
                for (int x = 2; x < N - 2; x++)
                {
                    if (shapeBorder[y * N + x]) pixels[y * N + x] = bright;
                    else if (shapeInside[y * N + x]) pixels[y * N + x] = fill;
                }
            }

            // 3. Draw High-Contrast Inner Role Glyph (scaled to 48x48 around center 23.5, 27)
            DrawRoleGlyph(pixels, N, role, bright);

            // 4. Draw Crisp Tech Pips at bottom (y = 1..5)
            DrawTechPips(pixels, N, tier, bright, halo);

            tex.SetPixels(pixels);
            tex.Apply(false);
            var sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            Cache[key] = sp;
            return sp;
        }

        private static void ClassifyShapePixel(StrategicShape shape, int x, int y, out bool inside, out bool border)
        {
            inside = false;
            border = false;
            float cx = 23.5f;
            float cy = 26.5f;

            switch (shape)
            {
                case StrategicShape.LandCircle:
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    inside = r <= 17.2f;
                    border = inside && r >= 14.2f;
                    break;
                }
                case StrategicShape.AirTriangle:
                {
                    // SupCom Upward Air Wing Chevron (apex at y=44, base y=10)
                    if (y >= 10 && y <= 44)
                    {
                        float t = (y - 10f) / 34f;
                        float halfW = (1f - t) * 18.0f;
                        float dx = Mathf.Abs(x - cx);
                        inside = dx <= halfW;
                        border = inside && (y <= 12 || dx >= halfW - 3.0f);
                    }
                    break;
                }
                case StrategicShape.NavalBoat:
                {
                    // SupCom Inverted Boat Hull (flat deck y=39, keeled bottom y=10)
                    if (y >= 10 && y <= 39)
                    {
                        float t = (39f - y) / 29f;
                        float halfW = 18.0f * Mathf.Sqrt(Mathf.Max(0.08f, 1f - t * t * 0.78f));
                        float dx = Mathf.Abs(x - cx);
                        inside = dx <= halfW;
                        border = inside && (y >= 37 || y <= 12 || dx >= halfW - 3.0f);
                    }
                    break;
                }
                case StrategicShape.BuildingSquare:
                {
                    inside = x >= 6 && x <= 41 && y >= 10 && y <= 44;
                    border = inside && (x <= 8 || x >= 39 || y <= 12 || y >= 42);
                    break;
                }
                case StrategicShape.HeroDiamond:
                {
                    float manh = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                    inside = manh <= 18.5f;
                    border = manh <= 18.5f && manh >= 15.0f;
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
                    RectPx(p, n, 20, 23, 27, 30, c);
                    RectPx(p, n, 24, 25, 34, 28, c); // Turret barrel
                    break;

                case StrategicRole.Engineer:
                    RectPx(p, n, 21, 18, 26, 35, c);
                    RectPx(p, n, 15, 24, 32, 29, c);
                    break;

                case StrategicRole.Artillery:
                    RectPx(p, n, 16, 21, 31, 24, c);
                    RectPx(p, n, 18, 25, 29, 28, c);
                    RectPx(p, n, 21, 29, 26, 33, c);
                    break;

                case StrategicRole.AntiAir:
                case StrategicRole.ZombieAir:
                    for (int k = 0; k < 7; k++)
                    {
                        RectPx(p, n, 22 - k, 32 - k, 24 - k, 34 - k, c);
                        RectPx(p, n, 23 + k, 32 - k, 25 + k, 34 - k, c);
                    }
                    RectPx(p, n, 22, 18, 25, 30, c);
                    break;

                case StrategicRole.AirFighter:
                    RectPx(p, n, 22, 18, 25, 33, c);
                    RectPx(p, n, 17, 22, 30, 25, c);
                    break;

                case StrategicRole.AirGunship:
                    RectPx(p, n, 15, 24, 32, 28, c);
                    RectPx(p, n, 21, 19, 26, 31, c);
                    break;

                case StrategicRole.AirBomber:
                    RectPx(p, n, 15, 22, 32, 26, c);
                    RectPx(p, n, 20, 17, 27, 21, c);
                    break;

                case StrategicRole.Torpedo:
                case StrategicRole.NavalSurface:
                    RectPx(p, n, 15, 26, 32, 29, c);
                    RectPx(p, n, 16, 20, 31, 23, c);
                    RectPx(p, n, 28, 24, 33, 30, c);
                    break;

                case StrategicRole.NavalMissile:
                    RectPx(p, n, 21, 18, 26, 32, c);
                    RectPx(p, n, 17, 26, 30, 29, c);
                    break;

                case StrategicRole.Shield:
                    RectPx(p, n, 16, 29, 31, 33, c);
                    RectPx(p, n, 16, 23, 19, 30, c);
                    RectPx(p, n, 28, 23, 31, 30, c);
                    RectPx(p, n, 19, 19, 28, 22, c);
                    break;

                case StrategicRole.Mass:
                    RectPx(p, n, 16, 19, 19, 34, c);
                    RectPx(p, n, 28, 19, 31, 34, c);
                    RectPx(p, n, 19, 28, 22, 32, c);
                    RectPx(p, n, 25, 28, 28, 32, c);
                    RectPx(p, n, 22, 24, 25, 28, c);
                    break;

                case StrategicRole.StorageMass:
                    RectPx(p, n, 16, 20, 22, 33, c);
                    RectPx(p, n, 25, 20, 31, 33, c);
                    break;

                case StrategicRole.Energy:
                    RectPx(p, n, 22, 29, 29, 34, c);
                    RectPx(p, n, 18, 25, 29, 28, c);
                    RectPx(p, n, 19, 19, 25, 24, c);
                    break;

                case StrategicRole.StorageEnergy:
                    RectPx(p, n, 18, 21, 29, 32, c);
                    RectPx(p, n, 22, 18, 25, 35, c);
                    break;

                case StrategicRole.FactoryLand:
                    RectPx(p, n, 16, 19, 31, 22, c);
                    RectPx(p, n, 16, 31, 31, 34, c);
                    RectPx(p, n, 16, 19, 19, 34, c);
                    RectPx(p, n, 28, 19, 31, 34, c);
                    RectPx(p, n, 21, 24, 26, 29, c);
                    break;

                case StrategicRole.FactoryAir:
                    RectPx(p, n, 16, 19, 31, 22, c);
                    RectPx(p, n, 16, 31, 31, 34, c);
                    RectPx(p, n, 16, 19, 19, 34, c);
                    RectPx(p, n, 28, 19, 31, 34, c);
                    for (int k = 0; k <= 3; k++) RectPx(p, n, 23 - k, 28 - k, 24 + k, 29 - k, c);
                    break;

                case StrategicRole.FactoryNaval:
                    RectPx(p, n, 16, 19, 31, 22, c);
                    RectPx(p, n, 16, 31, 31, 34, c);
                    RectPx(p, n, 16, 19, 19, 34, c);
                    RectPx(p, n, 28, 19, 31, 34, c);
                    RectPx(p, n, 20, 25, 27, 29, c);
                    break;

                case StrategicRole.Radar:
                    RectPx(p, n, 22, 19, 25, 34, c);
                    RectPx(p, n, 16, 28, 31, 31, c);
                    break;

                case StrategicRole.Nuke:
                case StrategicRole.ZombieHive:
                    for (int k = -6; k <= 6; k++)
                    {
                        RectPx(p, n, 23 + k, 26 + k, 25 + k, 28 + k, c);
                        RectPx(p, n, 23 + k, 26 - k, 25 + k, 28 - k, c);
                    }
                    break;

                case StrategicRole.AntiNuke:
                    RectPx(p, n, 21, 18, 26, 35, c);
                    RectPx(p, n, 15, 25, 32, 28, c);
                    RectPx(p, n, 18, 21, 29, 32, c);
                    break;

                case StrategicRole.Commander:
                    RectPx(p, n, 19, 23, 28, 31, c);
                    RectPx(p, n, 22, 18, 25, 35, c);
                    RectPx(p, n, 15, 25, 32, 28, c);
                    break;

                case StrategicRole.ZombieFast:
                    RectPx(p, n, 18, 25, 29, 28, c);
                    RectPx(p, n, 24, 22, 31, 31, c);
                    break;

                case StrategicRole.ZombieHeavy:
                    RectPx(p, n, 18, 21, 29, 32, c);
                    break;

                case StrategicRole.Bot:
                    RectPx(p, n, 19, 27, 28, 34, c); // Rumpf
                    RectPx(p, n, 18, 18, 21, 26, c); // Beine
                    RectPx(p, n, 26, 18, 29, 26, c);
                    break;

                case StrategicRole.Sniper:
                    RectPx(p, n, 13, 25, 34, 27, c); // langer Lauf
                    RectPx(p, n, 16, 21, 22, 30, c); // Schaft
                    RectPx(p, n, 27, 28, 29, 31, c); // Zielfernrohr
                    break;

                case StrategicRole.Flame:
                    RectPx(p, n, 17, 18, 30, 22, c); // Flamme, nach oben schmaler
                    RectPx(p, n, 19, 23, 28, 27, c);
                    RectPx(p, n, 21, 28, 26, 32, c);
                    RectPx(p, n, 23, 33, 24, 36, c);
                    break;
            }
        }

        private static void DrawTechPips(Color[] p, int n, int tier, Color c, Color halo)
        {
            void PipBar(int x0, int y0, int x1, int y1)
            {
                RectPx(p, n, x0 - 1, y0 - 1, x1 + 1, y1 + 1, halo);
                RectPx(p, n, x0, y0, x1, y1, c);
            }

            // Größere Balken (5 px hoch): T1 = 1, T2 = 2, T3 = 3, T4 = durchgehend
            if (tier >= 4)
            {
                PipBar(8, 1, 39, 5);
                return;
            }
            if (tier == 1)
            {
                PipBar(19, 1, 28, 5);
            }
            else if (tier == 2)
            {
                PipBar(12, 1, 21, 5);
                PipBar(26, 1, 35, 5);
            }
            else
            {
                PipBar(7, 1, 15, 5);
                PipBar(19, 1, 28, 5);
                PipBar(32, 1, 40, 5);
            }
        }
    }
}
