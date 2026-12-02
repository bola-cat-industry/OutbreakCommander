using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Units
{
    public enum WeaponKind : byte
    {
        Bullet = 0,
        Cannon = 1,
        Artillery = 2,
        Missile = 3,
        Flak = 4,
        Flame = 5,
        Laser = 6,
        Bomb = 7,
        Torpedo = 8,
        Overcharge = 9,
        /// <summary>Explosion eines Gebäudes (Clients: Flugzeit-Feld trägt Radius / 10).</summary>
        Explosion = 10,
        /// <summary>Taktische Rakete (TML oder Sporen-Werfer): langsamer Marschflug, großer Einschlag.</summary>
        TacticalMissile = 11
    }

    /// <summary>Ballistik einer Waffenart: Flug, Treffsicherheit, Streuung, Aussehen.</summary>
    public readonly struct WeaponProfile
    {
        public readonly WeaponKind Kind;
        /// <summary>Fluggeschwindigkeit in m/s (0 = sofort, z. B. Laser).</summary>
        public readonly float Speed;
        public readonly float MinFlight;
        /// <summary>Grund-Trefferchance gegen einen normalen Zombie.</summary>
        public readonly float Accuracy;
        /// <summary>Streuradius eines Fehlschusses: fest + pro Meter Entfernung.</summary>
        public readonly float Spread;
        public readonly float SpreadPerMeter;
        /// <summary>Bogenhöhe als Anteil der Entfernung (Artillerie hoch, MG flach).</summary>
        public readonly float Arc;
        public readonly Color Color;
        public readonly float Size;

        public WeaponProfile(WeaponKind kind, float speed, float minFlight, float accuracy, float spread, float spreadPerMeter, float arc, Color color, float size)
        {
            Kind = kind;
            Speed = speed;
            MinFlight = minFlight;
            Accuracy = accuracy;
            Spread = spread;
            SpreadPerMeter = spreadPerMeter;
            Arc = arc;
            Color = color;
            Size = size;
        }
    }

    /// <summary>
    /// Welche Einheit welche Waffe hat und wie sie fliegt. Fehlschüsse bei Direktwaffen werden über
    /// <see cref="DamageScale"/> ausgeglichen, damit die Einheiten im Mittel etwa 95 % ihres bisherigen
    /// Schadens pro Sekunde behalten. Flächenwaffen (Artillerie, Flak, Bomben) treffen am Einschlagort
    /// trotzdem, was dort steht, und werden nicht skaliert.
    /// </summary>
    public static class WeaponProfiles
    {
        private static readonly WeaponProfile[] Profiles =
        {
            new WeaponProfile(WeaponKind.Bullet, 150f, 0.05f, 0.88f, 1.4f, 0.010f, 0.00f, Palette.Hex("#FFE08A"), 0.22f),
            new WeaponProfile(WeaponKind.Cannon, 70f, 0.10f, 0.80f, 2.0f, 0.020f, 0.05f, Palette.Hex("#FFB347"), 0.40f),
            new WeaponProfile(WeaponKind.Artillery, 38f, 0.90f, 0.40f, 3.0f, 0.050f, 0.35f, Palette.Hex("#FF7A3D"), 0.70f),
            new WeaponProfile(WeaponKind.Missile, 42f, 0.30f, 0.95f, 1.5f, 0.000f, 0.15f, Palette.Hex("#E8F6FF"), 0.45f),
            new WeaponProfile(WeaponKind.Flak, 110f, 0.10f, 0.85f, 2.5f, 0.020f, 0.00f, Palette.Hex("#FFD24A"), 0.35f),
            new WeaponProfile(WeaponKind.Flame, 30f, 0.15f, 1.00f, 0.8f, 0.000f, 0.02f, Palette.Hex("#FF8C1A"), 0.90f),
            new WeaponProfile(WeaponKind.Laser, 0f, 0f, 0.97f, 1.0f, 0.000f, 0.00f, Palette.Hex("#6FF3FF"), 0.35f),
            new WeaponProfile(WeaponKind.Bomb, 22f, 0.60f, 0.70f, 2.5f, 0.000f, -0.05f, Palette.Hex("#FF6A3D"), 0.60f),
            new WeaponProfile(WeaponKind.Torpedo, 25f, 0.40f, 0.90f, 1.5f, 0.000f, 0.00f, Palette.Hex("#9FE6FF"), 0.40f),
            new WeaponProfile(WeaponKind.Overcharge, 0f, 0f, 1.00f, 0f, 0f, 0f, Palette.Hex("#FFE14A"), 0.90f),
            new WeaponProfile(WeaponKind.Explosion, 0f, 0f, 1.00f, 0f, 0f, 0f, Palette.Hex("#FFD46A"), 1.00f),
            new WeaponProfile(WeaponKind.TacticalMissile, 32f, 1.5f, 1.00f, 0f, 0f, 0.28f, Palette.Hex("#FFF2D0"), 0.70f)
        };

        /// <summary>Mutation „Gummihaut“: so viel geringere Trefferchance für alle Spielerwaffen.</summary>
        public static float GlobalHitPenalty { get; set; }

        public static WeaponProfile Get(WeaponKind kind) => Profiles[Mathf.Clamp((int)kind, 0, Profiles.Length - 1)];

        public static WeaponKind KindOf(UnitArchetype a, UnitStats s)
        {
            switch (a)
            {
                case UnitArchetype.FlameTank:
                    return WeaponKind.Flame;

                case UnitArchetype.MobileArtilleryT1:
                case UnitArchetype.MobileArtillery:
                case UnitArchetype.ArtilleryT2:
                case UnitArchetype.HeavyArtilleryT3:
                case UnitArchetype.ExpArtillery:
                case UnitArchetype.BattleshipT3:   // schwere Schiffsgranaten im Bogen
                case UnitArchetype.BattleCruiser:
                case UnitArchetype.ExpHailstormArty:
                case UnitArchetype.ExpHellfire:
                    return WeaponKind.Artillery;

                case UnitArchetype.MobileMissileT2:
                case UnitArchetype.TacticalMissileLauncher:
                case UnitArchetype.SamLauncherT3:
                case UnitArchetype.MobileSamT3:
                case UnitArchetype.MissileFrigate:
                case UnitArchetype.MissileSubT3:
                case UnitArchetype.AntiAirTurret:
                    return WeaponKind.Missile;

                case UnitArchetype.MobileAntiAirT1:
                case UnitArchetype.MobileFlakT2:
                case UnitArchetype.FlakTurretT2:
                case UnitArchetype.CruiserT2:
                    return WeaponKind.Flak;

                case UnitArchetype.SniperBotT3:
                case UnitArchetype.ExpOrbitalLance:
                case UnitArchetype.PrismHoverTank:
                case UnitArchetype.SolarAegisTower:
                case UnitArchetype.SupportCommander:
                    return WeaponKind.Laser;

                case UnitArchetype.AirSuperiorityT3:
                    return WeaponKind.Missile;

                case UnitArchetype.T1Bomber:
                case UnitArchetype.PlasmaBomber:
                case UnitArchetype.FighterBomberT2:
                    return WeaponKind.Bomb;

                case UnitArchetype.TorpedoLauncher:
                case UnitArchetype.TorpedoDefenseT2:
                case UnitArchetype.AttackSubmarineT1:
                case UnitArchetype.TorpedoBomberT2:
                    return WeaponKind.Torpedo;

                case UnitArchetype.RifleSquad:
                case UnitArchetype.GatlingBotT2:
                case UnitArchetype.Gunship:
                case UnitArchetype.HeavyGunshipT3:
                case UnitArchetype.ScoutDrone:
                case UnitArchetype.ViperSpiderBot:
                case UnitArchetype.LandScoutT1:
                case UnitArchetype.Pioneer:
                case UnitArchetype.EngineerT2:
                case UnitArchetype.EngineerT3:
                case UnitArchetype.PatrolBoat:
                    return WeaponKind.Bullet;
            }
            return s.IsAir ? WeaponKind.Bullet : WeaponKind.Cannon;
        }

        /// <summary>Gleicht die geringere Trefferchance aus, damit Direktwaffen im Mittel ~95 % Schaden behalten.</summary>
        public static float DamageScale(WeaponKind kind, float splashRadius)
        {
            if (splashRadius >= 2.5f || kind == WeaponKind.Artillery || kind == WeaponKind.Flak || kind == WeaponKind.Bomb)
                return 1f;
            var p = Get(kind);
            return Mathf.Clamp(0.95f / Mathf.Max(0.3f, p.Accuracy), 1f, 1.4f);
        }

        /// <summary>Trefferchance gegen eine bestimmte Zombie-Art: große leichter, schnelle schwerer.</summary>
        public static float HitChance(WeaponKind kind, Zombies.ZombieKind target)
        {
            var p = Get(kind);
            float acc = p.Accuracy;
            switch (target)
            {
                case Zombies.ZombieKind.Behemoth: acc += 0.15f; break;
                case Zombies.ZombieKind.Brute: acc += 0.05f; break;
                case Zombies.ZombieKind.Runner: acc -= 0.12f; break;
                case Zombies.ZombieKind.Flyer:
                    if (kind != WeaponKind.Flak && kind != WeaponKind.Missile) acc -= 0.08f;
                    break;
            }
            return Mathf.Clamp(acc - GlobalHitPenalty, 0.05f, 0.99f);
        }
    }
}
