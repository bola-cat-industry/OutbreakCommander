using System.Collections.Generic;
using UnityEngine;

namespace OutbreakCommander.Units
{
    public enum UnitDomain
    {
        Land,
        Air,
        Naval,
        Amphibious
    }

    [System.Flags]
    public enum WeaponTargetMask
    {
        None = 0,
        Ground = 1,
        Air = 2,
        Water = 4,
        GroundAndWater = Ground | Water,
        All = Ground | Air | Water
    }

    public enum BuildingPlacementRule
    {
        LandOnly = 0,
        LandOrWater = 1,
        WaterOnly = 2,
        MassDeposit = 3
    }

    public enum UnitArchetype
    {
        // Hero Commander
        Commander,

        // T1 Economy & Storage Buildings
        PowerGenerator,    // T1 Energie-Generator (+22 E/s)
        AlloyExtractor,    // T1 Masse-Extraktor (+2.5 -> T2 +6.5 -> T3 +19 M/s)
        MassStorage,       // T1 Massespeicher (+500 Cap, +12.5% Adjacency!)
        EnergyStorage,     // T1 Energiespeicher (+5000 Cap)
        WallSegment,       // T1 Schutzmauer (1800 HP, günstig!)

        // T2 & T3 Economy, Fabricators & Quantum Gate
        PowerGeneratorT2,  // T2 Kraftwerk (+260 E/s)
        PowerGeneratorT3,  // T3 Fusionsreaktor (+1200 E/s)
        MassFabricatorT2,  // T2 Masse-Fabrikator (-150 E/s -> +3.0 M/s)
        MassFabricatorT3,  // T3 Massen-Replikator (-950 E/s -> +18.0 M/s)

        // 3 Domain Factories + T3 Quantum Gate (SACU)
        LandFactory,
        AirFactory,
        NavalShipyard,
        SupportCommandGate, // T3 Quanten-Portal für SACUs

        // Defense, Artillery, TML & Shields
        DefenseTurret,          // T1 Punkt-Abwehr (Boden)
        AntiAirTurret,          // T1 Flak-Geschütz (Luft, Land & Wasser!)
        TorpedoLauncher,        // T1 Torpedo-Werfer (Wasser, nur im Wasser!)
        HeavyDefenseT2,         // T2 Schwerer Plasma-Turm
        ArtilleryT2,            // T2 Haubitzen-Stellung (140m)
        TacticalMissileLauncher,// T2 Taktischer Raketenwerfer (175m)
        SamLauncherT3,          // T3 SAM-Luftabwehr (95m)
        ShieldGenerator,        // T2 Kuppelschild (26m Flächenschutz)
        ShieldGeneratorT3,      // T3 Schwere Schildkuppel (42m Flächenschutz)
        BioScanner,             // T1 Bio-Radar

        // Strategic Weapons (T3 Nuke Silo & Anti-Nuke Interceptor)
        NukeSilo,          // T3 Strategisches Nuke-Silo
        AntiNukeDefense,   // T3 Strategische Raketenabwehr (90m Schutz)

        // Engineers & SACU
        Pioneer,           // T1 Techniker (BP 5)
        EngineerT2,        // T2 Techniker (BP 12)
        EngineerT3,        // T3 Techniker (BP 25 — builds T3 & Experimentals!)
        SupportCommander,  // T3 Sub-Commander SACU (BP 30 + Heavy Combat!)

        // Land Units (T1-T3)
        RifleSquad,
        LightTank,
        MobileAntiAirT1,   // T1 Mobile Flak
        MobileArtilleryT1, // T1 Mörser-Bot
        FlameTank,         // T2 Horden-Brecher
        MobileShieldT2,    // T2 Mobiler Schildgenerator (18m Kuppel)
        MobileMissileT2,   // T2 Mobiler Raketenwerfer (82m)
        SiegeMech,         // T3 Sturm-Mech
        MobileArtillery,   // T3 Artillerie
        SniperBotT3,       // T3 Railgun-Sniper (74m)

        // Air Units (T1-T3)
        ScoutDrone,        // T1 Abfang-Drohne
        T1Bomber,          // T1 Taktik-Bomber (Flächenschaden)
        Gunship,           // T2 Kampf-Gunship
        AirSuperiorityT3,  // T3 Abfangjäger ASF (Luftüberlegenheit)
        PlasmaBomber,      // T3 Plasma-Bomber

        // Naval Units (T1-T3)
        PatrolBoat,        // T1 Kanonenboot
        AttackSubmarineT1, // T1 Angriffs-U-Boot
        DestroyerT2,       // T2 Zerstörer
        MissileFrigate,    // T2 Raketen-Fregatte
        BattleCruiser,     // T3 Schlachtkreuzer

        // Faction-Exclusive Units & Buildings (2 per Faction!)
        RavagerBunker,     // Directorate T2 Bldg: Thermobar-Bunker (800 Schild, 54m)
        ColossusTankT3,      // Directorate T3 Land: Belagerungs-Koloss
        NanoHiveStation,   // Helix T2 Bldg: Autonome Nano-Drohnen-Station (25 BP / 36m)
        ViperSpiderBot,    // Helix T2 Amphibious: Cyber-Stalker Spinne
        PrismHoverTank,    // Solaris T2 Hover: Solar-Prisma-Panzer
        SolarSunCore,  // Solaris T4 Bldg: Sonnenkern (+6000 E/s, +150 M/s)

        // Experimental Units (T4 — built directly on terrain by T3 Engineers / T3 ACU / SACU!)
        ExpTitanAegis,
        ExpArachnoKraken,
        ExpValkyrie,
        ExpHellfire,
        ExpArtillery,      // T4 Sonnenbrecher (kartenweite Spielbeender-Artillerie)

        // v7.1 SupCom Complete Unit List Expansion (+24 Archetypes)
        // Shared Structures
        MassFabricatorT1,  // T1 Masse-Konverter (-18 E/s -> +1.2 M/s)
        FlakTurretT2,      // T2 Flak-Batterie (AOE Luftabwehr)
        TorpedoDefenseT2,  // T2 Schwere Torpedo-Plattform (WaterOnly)
        HeavyArtilleryT3,  // T3 Schwere Artillerie
        OmniRadarT3,       // T3 Omni-Sensor-Array (BioScanner + +10% Turm-Feuerrate 90m)

        // Shared Land Units
        LandScoutT1,       // T1 Aufklärungs-Buggy
        HeavyTankT2,       // T2 Kampfpanzer
        GatlingBotT2,      // T2 Sturm-Mech
        AmphibiousTankT2,  // T2 Amphibien-Panzer
        MobileFlakT2,      // T2 Mobiles Flak
        MobileSamT3,       // T3 Mobiler SAM-Starter

        // Shared Air Units
        AirScoutT1,        // T1 Luftaufklärer
        FighterBomberT2,   // T2 Jagdbomber
        TorpedoBomberT2,   // T2 Torpedobomber
        HeavyGunshipT3,    // T3 Schweres Gunship

        // Shared Naval Units
        ShieldBoatT2,      // T2 Schild-Boot
        CruiserT2,         // T2 Luftabwehr-Kreuzer
        BattleshipT3,      // T3 Schlachtschiff
        MissileSubT3,      // T3 Raketen-U-Boot

        // Symmetric Faction Exclusives (4 per Faction + legacy T2 Helix/Solaris hover/spider)
        SolarAegisTower,   // Solaris T2 Bldg: Aegis-Schildturm
        HeavyAssaultBotT3,   // Helix T3 Land: Sturmbrecher (amphibischer Belagerungs-Bot)
        HeraldHoverBotT3, // Solaris T3 Land: Herold (Hover-Kampfbot)
        ExpOrbitalLance,    // Directorate T4 Bldg: Orbital-Lanze (kartenweiter Orbitalschlag)
        ExpHailstormArty,    // Helix T4 Bldg: Hagelsturm Schnellfeuer-Artillerie (kartenweit)
        TacticalMissileDefense // T2 Taktische Raketenabwehr (fängt Sporenraketen ab) – immer hinten anhängen
    }

    public readonly struct UnitStats
    {
        public readonly UnitArchetype Archetype;
        public readonly string DisplayName;
        public readonly int TechTier;      // 1, 2, 3, 4
        public readonly int BuilderTier;   // 0 = cannot build, 1/2/3 = max structure tier buildable
        public readonly float BuildPower;  // SupCom Build Power (BP/sec)
        public readonly UnitDomain Domain;
        public readonly bool IsBuilding;
        public readonly bool RequiresAlloyDeposit;
        public readonly bool RequiresCoastWater;
        public readonly bool CanRigBridges;

        public readonly float MaxHp;
        public readonly float MaxShield;
        public readonly float MoveSpeed;
        public readonly float AttackRange;
        public readonly float AttackDamage;
        public readonly float AttackCooldown;
        public readonly float SplashRadius;
        public readonly float ShotEnergyCost;

        public readonly float BuildTime;   // Base build-work units (BuildTime / BuildPower = seconds)
        public readonly float EnergyCost;
        public readonly float AlloyCost;   // Mass cost!
        public readonly float EnergyIncome;
        public readonly float AlloyIncome; // Mass income!
        public readonly float EnergyUpkeep;
        public readonly float Radius;

        public bool IsAir => Domain == UnitDomain.Air;
        public bool IsNaval => Domain == UnitDomain.Naval;
        public bool IsAmphibious => Domain == UnitDomain.Amphibious;
        public bool CanBuild => BuilderTier > 0;
        public bool IsExperimental => TechTier >= 4;

        public UnitStats(
            UnitArchetype archetype, string displayName, int techTier, int builderTier, float buildPower,
            UnitDomain domain, bool isBuilding, bool requiresAlloyDeposit, bool requiresCoastWater, bool canRigBridges,
            float maxHp, float maxShield, float moveSpeed,
            float attackRange, float attackDamage, float attackCooldown, float splashRadius, float shotEnergyCost,
            float buildTime, float energyCost, float alloyCost,
            float energyIncome, float alloyIncome, float energyUpkeep, float radius)
        {
            Archetype = archetype;
            DisplayName = displayName;
            TechTier = techTier;
            BuilderTier = builderTier;
            BuildPower = buildPower;
            Domain = domain;
            IsBuilding = isBuilding;
            RequiresAlloyDeposit = requiresAlloyDeposit;
            RequiresCoastWater = requiresCoastWater;
            CanRigBridges = canRigBridges;
            MaxHp = maxHp;
            MaxShield = maxShield;
            MoveSpeed = moveSpeed;
            AttackRange = attackRange;
            AttackDamage = attackDamage;
            AttackCooldown = attackCooldown;
            SplashRadius = splashRadius;
            ShotEnergyCost = shotEnergyCost;
            BuildTime = buildTime;
            EnergyCost = energyCost;
            AlloyCost = alloyCost;
            EnergyIncome = energyIncome;
            AlloyIncome = alloyIncome;
            EnergyUpkeep = energyUpkeep;
            Radius = radius;
        }
    }

    public static class UnitDefinitions
    {
        private static readonly Dictionary<UnitArchetype, UnitStats> Table = new Dictionary<UnitArchetype, UnitStats>
        {
            // ACU starts at T1 (BuilderTier 1, BP 10) and self-upgrades to T2/T3!
            [UnitArchetype.Commander] = new UnitStats(
                UnitArchetype.Commander, "ACU Commander", 1, 1, 10f, UnitDomain.Amphibious,
                false, false, false, true,
                3200f, 0f, 10.5f, 26f, 52f, 0.72f, 1.5f, 0f,
                1f, 0f, 0f, 20f, 1.5f, 0f, 2.2f),

            // T1 Economy & Storages (3m x 3m SupCom grid -> 3 fit flush on each side of a 9m x 9m Factory!)
            [UnitArchetype.PowerGenerator] = new UnitStats(
                UnitArchetype.PowerGenerator, "T1 Energie-Gen", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                420f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                55f, 750f, 75f, 22f, 0f, 0f, 1.5f),

            [UnitArchetype.AlloyExtractor] = new UnitStats(
                UnitArchetype.AlloyExtractor, "Masse-Extraktor", 1, 0, 0f, UnitDomain.Amphibious,
                true, true, false, false,
                520f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                48f, 360f, 36f, 0f, 2.5f, 2f, 1.5f),

            [UnitArchetype.MassStorage] = new UnitStats(
                UnitArchetype.MassStorage, "Massespeicher", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                580f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                60f, 1200f, 180f, 0f, 0f, 0f, 1.5f),

            [UnitArchetype.EnergyStorage] = new UnitStats(
                UnitArchetype.EnergyStorage, "Energiespeicher", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                520f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                60f, 1200f, 200f, 0f, 0f, 0f, 1.5f),

            // T2 (6m x 6m) & T3 Power Plants (12m x 12m — larger than a 9m Factory like Supreme Commander!)
            [UnitArchetype.PowerGeneratorT2] = new UnitStats(
                UnitArchetype.PowerGeneratorT2, "T2 Kraftwerk", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1100f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                180f, 4500f, 620f, 260f, 0f, 0f, 3.0f),

            [UnitArchetype.PowerGeneratorT3] = new UnitStats(
                UnitArchetype.PowerGeneratorT3, "T3 Fusionsreaktor", 3, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                2200f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                420f, 14000f, 1850f, 1200f, 0f, 0f, 6.0f),

            // 3 Domain Factories (9m x 9m SupCom grid, start T1, self-upgrade T1->T2->T3!)
            [UnitArchetype.LandFactory] = new UnitStats(
                UnitArchetype.LandFactory, "Land-Fabrik", 1, 0, 12f, UnitDomain.Land,
                true, false, false, false,
                1400f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                90f, 1800f, 220f, 0f, 0f, 4f, 4.5f),

            [UnitArchetype.AirFactory] = new UnitStats(
                UnitArchetype.AirFactory, "Luft-Fabrik", 1, 0, 12f, UnitDomain.Land,
                true, false, false, false,
                1250f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                95f, 2100f, 240f, 0f, 0f, 6f, 4.5f),

            [UnitArchetype.NavalShipyard] = new UnitStats(
                UnitArchetype.NavalShipyard, "Marine-Werft", 1, 0, 14f, UnitDomain.Naval,
                true, false, true, false,
                1650f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                105f, 2400f, 280f, 0f, 0f, 6f, 4.5f),

            // Defense Trio & Area Shields
            [UnitArchetype.DefenseTurret] = new UnitStats(
                UnitArchetype.DefenseTurret, "T1 Punkt-Abwehr", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                820f, 0f, 0f, 34f, 30f, 0.42f, 0.9f, 0f,
                65f, 1400f, 190f, 0f, 0f, 5f, 1.5f),

            [UnitArchetype.TacticalMissileDefense] = new UnitStats(
                UnitArchetype.TacticalMissileDefense, "T2 Takt. Raketenabwehr", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1200f, 0f, 0f, 32f, 0f, 99f, 0f, 0f,
                90f, 2000f, 220f, 0f, 0f, 4f, 1.5f),

            [UnitArchetype.AntiAirTurret] = new UnitStats(
                UnitArchetype.AntiAirTurret, "T1 Flak (AA)", 1, 0, 0f, UnitDomain.Amphibious,
                true, false, false, false,
                680f, 0f, 0f, 46f, 42f, 0.36f, 3.2f, 0f,
                60f, 1300f, 165f, 0f, 0f, 6f, 1.5f),

            [UnitArchetype.TorpedoLauncher] = new UnitStats(
                UnitArchetype.TorpedoLauncher, "T1 Torpedo-Werfer", 1, 0, 0f, UnitDomain.Naval,
                true, false, true, false,
                760f, 0f, 0f, 44f, 65f, 0.95f, 2.5f, 0f,
                65f, 1500f, 210f, 0f, 0f, 6f, 1.5f),

            [UnitArchetype.ShieldGenerator] = new UnitStats(
                UnitArchetype.ShieldGenerator, "T2 Kuppelschild", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                750f, 2000f, 0f, 0f, 0f, 99f, 0f, 0f,
                160f, 3800f, 480f, 0f, 0f, 75f, 3.0f),

            [UnitArchetype.ShieldGeneratorT3] = new UnitStats(
                UnitArchetype.ShieldGeneratorT3, "T3 Schwere Kuppel", 3, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1400f, 5500f, 0f, 0f, 0f, 99f, 0f, 0f,
                340f, 12500f, 1650f, 0f, 0f, 220f, 3.0f),

            [UnitArchetype.BioScanner] = new UnitStats(
                UnitArchetype.BioScanner, "T1 Bio-Radar", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                500f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                55f, 900f, 110f, 0f, 0f, 18f, 1.5f),

            // Strategic Nuke & Anti-Nuke (T3)
            [UnitArchetype.NukeSilo] = new UnitStats(
                UnitArchetype.NukeSilo, "T3 Nuke-Silo", 3, 0, 18f, UnitDomain.Land,
                true, false, false, false,
                3600f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                650f, 180000f, 12000f, 0f, 0f, 40f, 3.0f),

            [UnitArchetype.AntiNukeDefense] = new UnitStats(
                UnitArchetype.AntiNukeDefense, "T3 Anti-Nuke", 3, 0, 14f, UnitDomain.Land,
                true, false, false, false,
                2800f, 0f, 0f, 90f, 0f, 99f, 0f, 0f,
                300f, 36000f, 2400f, 0f, 0f, 35f, 3.0f),

            // Engineers T1 / T2 / T3
            [UnitArchetype.Pioneer] = new UnitStats(
                UnitArchetype.Pioneer, "T1 Techniker", 1, 1, 5f, UnitDomain.Amphibious,
                false, false, false, true,
                210f, 0f, 13.5f, 14f, 8f, 0.9f, 0f, 0f,
                40f, 260f, 52f, 0f, 0f, 0f, 1.3f),

            [UnitArchetype.EngineerT2] = new UnitStats(
                UnitArchetype.EngineerT2, "T2 Techniker", 2, 2, 12f, UnitDomain.Amphibious,
                false, false, false, true,
                380f, 80f, 14.2f, 16f, 12f, 0.85f, 0f, 0f,
                85f, 650f, 130f, 0f, 0f, 0f, 1.5f),

            [UnitArchetype.EngineerT3] = new UnitStats(
                UnitArchetype.EngineerT3, "T3 Techniker", 3, 3, 25f, UnitDomain.Amphibious,
                false, false, false, true,
                620f, 180f, 15.0f, 18f, 18f, 0.8f, 0f, 0f,
                150f, 1550f, 310f, 0f, 0f, 0f, 1.7f),

            // Land Combat Units
            [UnitArchetype.RifleSquad] = new UnitStats(
                UnitArchetype.RifleSquad, "T1 Puls-Bots", 1, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                220f, 0f, 12.8f, 22f, 18f, 0.44f, 0f, 0f,
                38f, 240f, 48f, 0f, 0f, 0f, 1.2f),

            [UnitArchetype.LightTank] = new UnitStats(
                UnitArchetype.LightTank, "T1 Kampfpanzer", 1, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                420f, 0f, 11.8f, 26f, 38f, 0.95f, 1.2f, 0f,
                55f, 420f, 84f, 0f, 0f, 0f, 1.5f),

            [UnitArchetype.FlameTank] = new UnitStats(
                UnitArchetype.FlameTank, "T2 Horden-Brecher", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                820f, 0f, 10.6f, 24f, 52f, 0.54f, 5.8f, 0f,
                110f, 1400f, 260f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.SiegeMech] = new UnitStats(
                UnitArchetype.SiegeMech, "T3 Sturm-Mech", 3, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                1950f, 420f, 9.6f, 36f, 105f, 0.68f, 3.0f, 0f,
                220f, 4800f, 720f, 0f, 0f, 0f, 2.2f),

            [UnitArchetype.MobileArtillery] = new UnitStats(
                UnitArchetype.MobileArtillery, "T3 Artillerie", 3, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                920f, 0f, 8.2f, 78f, 210f, 2.5f, 9.5f, 45f,
                240f, 5400f, 820f, 0f, 0f, 0f, 2.1f),

            // Air Units
            [UnitArchetype.ScoutDrone] = new UnitStats(
                UnitArchetype.ScoutDrone, "T1 Abfang-Drohne", 1, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                210f, 0f, 28.0f, 28f, 22f, 0.40f, 0f, 0f,
                45f, 650f, 70f, 0f, 0f, 0f, 1.4f),

            [UnitArchetype.Gunship] = new UnitStats(
                UnitArchetype.Gunship, "T2 Kampf-Gunship", 2, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                580f, 0f, 21.0f, 32f, 46f, 0.46f, 2.4f, 0f,
                125f, 2600f, 300f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.PlasmaBomber] = new UnitStats(
                UnitArchetype.PlasmaBomber, "T3 Plasma-Bomber", 3, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                1100f, 220f, 24.0f, 38f, 230f, 2.0f, 10.5f, 60f,
                260f, 8200f, 920f, 0f, 0f, 0f, 2.4f),

            // Naval Units
            [UnitArchetype.PatrolBoat] = new UnitStats(
                UnitArchetype.PatrolBoat, "T1 Kanonenboot", 1, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                520f, 0f, 15.5f, 34f, 34f, 0.62f, 1.8f, 0f,
                65f, 1100f, 145f, 0f, 0f, 0f, 2.0f),

            [UnitArchetype.MissileFrigate] = new UnitStats(
                UnitArchetype.MissileFrigate, "T2 Raketen-Fregatte", 2, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                1250f, 260f, 13.0f, 76f, 88f, 1.1f, 4.8f, 0f,
                160f, 3600f, 480f, 0f, 0f, 0f, 2.6f),

            [UnitArchetype.BattleCruiser] = new UnitStats(
                UnitArchetype.BattleCruiser, "T3 Schlachtkreuzer", 3, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                3600f, 900f, 10.5f, 140f, 260f, 1.8f, 8.5f, 50f,
                340f, 11500f, 1450f, 0f, 0f, 0f, 3.6f),

            // T4 Experimentals (built directly on terrain/coast by T3 Engineers or T3 ACU!)
            [UnitArchetype.ExpTitanAegis] = new UnitStats(
                UnitArchetype.ExpTitanAegis, "EXP Purifier Colossus", 4, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                15500f, 5000f, 7.6f, 50f, 360f, 0.70f, 7.5f, 0f,
                680f, 95000f, 7000f, 0f, 0f, 0f, 4.2f),

            [UnitArchetype.ExpArachnoKraken] = new UnitStats(
                UnitArchetype.ExpArachnoKraken, "EXP Arachno-Kraken", 4, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                13500f, 3600f, 10.2f, 50f, 310f, 0.50f, 6.5f, 0f,
                680f, 92000f, 6600f, 0f, 0f, 0f, 4.2f),

            [UnitArchetype.ExpValkyrie] = new UnitStats(
                UnitArchetype.ExpValkyrie, "EXP Celestial Halo", 4, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                11000f, 3600f, 14.5f, 55f, 295f, 0.48f, 7.0f, 0f,
                720f, 100000f, 7200f, 0f, 0f, 0f, 4.6f),

            [UnitArchetype.ExpHellfire] = new UnitStats(
                UnitArchetype.ExpHellfire, "EXP Hellfire Sovereign", 4, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                10000f, 2200f, 6.0f, 140f, 680f, 2.4f, 15.0f, 220f,
                760f, 105000f, 7600f, 0f, 0f, 0f, 4.0f),

            [UnitArchetype.ExpArtillery] = new UnitStats(
                UnitArchetype.ExpArtillery, "T4 Sonnenbrecher Arty", 4, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                4800f, 0f, 0f, GameEnderRange, 1800f, 8.0f, 18.0f, 2000f,
                900f, 220000f, 14000f, 0f, 0f, 80f, 4.5f),

            // --- v7.0 SupCom Roster Extensions ---
            [UnitArchetype.WallSegment] = new UnitStats(
                UnitArchetype.WallSegment, "T1 Schutzmauer", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1800f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                18f, 60f, 20f, 0f, 0f, 0f, 1.5f),

            [UnitArchetype.MassFabricatorT2] = new UnitStats(
                UnitArchetype.MassFabricatorT2, "T2 Masse-Fabrikator", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                480f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                110f, 3800f, 260f, 0f, 3.0f, 150f, 1.5f),

            [UnitArchetype.MassFabricatorT3] = new UnitStats(
                UnitArchetype.MassFabricatorT3, "T3 Massen-Replikator", 3, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1450f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                280f, 22000f, 1600f, 0f, 18.0f, 950f, 3.0f),

            [UnitArchetype.HeavyDefenseT2] = new UnitStats(
                UnitArchetype.HeavyDefenseT2, "T2 Plasma-Turm", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1850f, 0f, 0f, 48f, 95f, 0.55f, 2.5f, 0f,
                125f, 3600f, 460f, 0f, 0f, 15f, 1.5f),

            [UnitArchetype.ArtilleryT2] = new UnitStats(
                UnitArchetype.ArtilleryT2, "T2 Haubitze", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1500f, 0f, 0f, 140f, 260f, 3.2f, 8.5f, 45f,
                240f, 12000f, 1250f, 0f, 0f, 25f, 3.0f),

            [UnitArchetype.TacticalMissileLauncher] = new UnitStats(
                UnitArchetype.TacticalMissileLauncher, "T2 TML-Werfer", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1400f, 0f, 0f, 175f, 420f, 4.8f, 10.0f, 120f,
                220f, 10500f, 1100f, 0f, 0f, 20f, 3.0f),

            [UnitArchetype.SamLauncherT3] = new UnitStats(
                UnitArchetype.SamLauncherT3, "T3 SAM-Luftabwehr", 3, 0, 0f, UnitDomain.Amphibious,
                true, false, false, false,
                2100f, 0f, 0f, 95f, 185f, 0.90f, 5.0f, 0f,
                190f, 9200f, 950f, 0f, 0f, 25f, 3.0f),

            [UnitArchetype.SupportCommandGate] = new UnitStats(
                UnitArchetype.SupportCommandGate, "T3 Quanten-Portal", 3, 0, 28f, UnitDomain.Land,
                true, false, false, false,
                3800f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                320f, 18000f, 1900f, 0f, 0f, 80f, 4.5f),

            [UnitArchetype.SupportCommander] = new UnitStats(
                UnitArchetype.SupportCommander, "T3 Sub-Commander (SACU)", 3, 3, 30f, UnitDomain.Amphibious,
                false, false, false, true,
                5200f, 1200f, 10.5f, 34f, 140f, 0.62f, 2.8f, 0f,
                420f, 38000f, 3200f, 30f, 2.5f, 0f, 2.0f),

            [UnitArchetype.MobileAntiAirT1] = new UnitStats(
                UnitArchetype.MobileAntiAirT1, "T1 Mobile Flak", 1, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                290f, 0f, 13.2f, 38f, 28f, 0.38f, 2.2f, 0f,
                45f, 360f, 68f, 0f, 0f, 0f, 1.4f),

            [UnitArchetype.MobileArtilleryT1] = new UnitStats(
                UnitArchetype.MobileArtilleryT1, "T1 Mörser-Bot", 1, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                240f, 0f, 10.5f, 52f, 58f, 2.2f, 4.2f, 0f,
                52f, 420f, 78f, 0f, 0f, 0f, 1.4f),

            [UnitArchetype.MobileShieldT2] = new UnitStats(
                UnitArchetype.MobileShieldT2, "T2 Mobil-Schild", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                520f, 1800f, 11.0f, 0f, 0f, 99f, 0f, 0f,
                115f, 2200f, 240f, 0f, 0f, 30f, 1.6f),

            [UnitArchetype.MobileMissileT2] = new UnitStats(
                UnitArchetype.MobileMissileT2, "T2 Raketen-Werfer", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                540f, 0f, 10.2f, 82f, 155f, 2.6f, 6.5f, 0f,
                120f, 2100f, 280f, 0f, 0f, 0f, 1.7f),

            [UnitArchetype.SniperBotT3] = new UnitStats(
                UnitArchetype.SniperBotT3, "T3 Railgun-Sniper", 3, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                720f, 0f, 9.8f, 74f, 360f, 2.4f, 1.2f, 30f,
                210f, 6400f, 780f, 0f, 0f, 0f, 1.7f),

            [UnitArchetype.T1Bomber] = new UnitStats(
                UnitArchetype.T1Bomber, "T1 Taktik-Bomber", 1, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                280f, 0f, 25.5f, 34f, 95f, 1.8f, 6.5f, 0f,
                58f, 950f, 95f, 0f, 0f, 0f, 1.6f),

            [UnitArchetype.AirSuperiorityT3] = new UnitStats(
                UnitArchetype.AirSuperiorityT3, "T3 Abfangjäger (ASF)", 3, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                680f, 180f, 38.0f, 42f, 115f, 0.45f, 2.0f, 0f,
                145f, 4200f, 360f, 0f, 0f, 0f, 1.7f),

            [UnitArchetype.AttackSubmarineT1] = new UnitStats(
                UnitArchetype.AttackSubmarineT1, "T1 Angriffs-U-Boot", 1, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                460f, 0f, 16.2f, 38f, 88f, 1.2f, 2.5f, 0f,
                72f, 1450f, 185f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.DestroyerT2] = new UnitStats(
                UnitArchetype.DestroyerT2, "T2 Zerstörer", 2, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                1650f, 220f, 12.6f, 82f, 145f, 1.15f, 4.8f, 0f,
                180f, 4400f, 580f, 0f, 0f, 0f, 2.8f),

            // --- Faction Exclusives ---
            [UnitArchetype.RavagerBunker] = new UnitStats(
                UnitArchetype.RavagerBunker, "♦ T2 Thermobar-Bunker", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                3400f, 800f, 0f, 54f, 120f, 0.48f, 7.5f, 0f,
                175f, 6400f, 720f, 0f, 0f, 30f, 3.0f),

            [UnitArchetype.ColossusTankT3] = new UnitStats(
                UnitArchetype.ColossusTankT3, "♦ T3 Belagerungs-Koloss", 3, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                3300f, 900f, 8.6f, 48f, 235f, 0.95f, 4.2f, 0f,
                245f, 6800f, 840f, 0f, 0f, 0f, 2.2f),

            [UnitArchetype.NanoHiveStation] = new UnitStats(
                UnitArchetype.NanoHiveStation, "♦ T2 Nano-Station", 2, 2, 25f, UnitDomain.Land,
                true, false, false, false,
                900f, 0f, 0f, 36f, 0f, 99f, 0f, 0f,
                120f, 3400f, 380f, 0f, 0f, 25f, 1.5f),

            [UnitArchetype.ViperSpiderBot] = new UnitStats(
                UnitArchetype.ViperSpiderBot, "♦ T2 Cyber-Stalker", 2, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                780f, 0f, 15.5f, 34f, 64f, 0.38f, 2.0f, 0f,
                110f, 2200f, 290f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.PrismHoverTank] = new UnitStats(
                UnitArchetype.PrismHoverTank, "♦ T2 Solar-Prisma", 2, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                760f, 550f, 14.5f, 56f, 130f, 1.15f, 4.5f, 0f,
                125f, 3100f, 340f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.SolarSunCore] = new UnitStats(
                UnitArchetype.SolarSunCore, "♦ T4 Sonnenkern", 4, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                5200f, 2500f, 0f, 0f, 0f, 99f, 0f, 0f,
                950f, 220000f, 16000f, 2400f, 65f, 0f, 4.5f),

            // ── v7.1 SupCom Complete Unit List Expansion ─────────────────────────────────────────
            // Shared Structures
            [UnitArchetype.MassFabricatorT1] = new UnitStats(
                UnitArchetype.MassFabricatorT1, "T1 Masse-Konverter", 1, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                280f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                28f, 600f, 45f, 0f, 1.2f, 18f, 1.3f),

            [UnitArchetype.FlakTurretT2] = new UnitStats(
                UnitArchetype.FlakTurretT2, "T2 Flak-Batterie", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                980f, 0f, 0f, 68f, 62f, 0.45f, 5.5f, 0f,
                55f, 1800f, 240f, 0f, 0f, 0f, 1.7f),

            [UnitArchetype.TorpedoDefenseT2] = new UnitStats(
                UnitArchetype.TorpedoDefenseT2, "T2 Schw. Torpedo-Plattf.", 2, 0, 0f, UnitDomain.Naval,
                true, false, true, false,
                1400f, 0f, 0f, 58f, 140f, 1.20f, 2.0f, 0f,
                65f, 2200f, 280f, 0f, 0f, 0f, 1.8f),

            [UnitArchetype.HeavyArtilleryT3] = new UnitStats(
                UnitArchetype.HeavyArtilleryT3, "T3 Schwere Artillerie", 3, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                3400f, 0f, 0f, 290f, 520f, 4.8f, 11.0f, 240f,
                320f, 24000f, 2600f, 0f, 0f, 0f, 2.8f),

            [UnitArchetype.OmniRadarT3] = new UnitStats(
                UnitArchetype.OmniRadarT3, "T3 Omni-Sensor-Array", 3, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1600f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                145f, 12000f, 1100f, 0f, 0f, 180f, 2.2f),

            // Shared Land Units
            [UnitArchetype.LandScoutT1] = new UnitStats(
                UnitArchetype.LandScoutT1, "T1 Aufklärer-Buggy", 1, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                95f, 0f, 24.5f, 16f, 10f, 0.45f, 0f, 0f,
                12f, 180f, 32f, 0f, 0f, 0f, 0.9f),

            [UnitArchetype.HeavyTankT2] = new UnitStats(
                UnitArchetype.HeavyTankT2, "T2 Kampfpanzer", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                860f, 0f, 12.2f, 34f, 88f, 0.85f, 2.0f, 0f,
                58f, 1350f, 195f, 0f, 0f, 0f, 1.45f),

            [UnitArchetype.GatlingBotT2] = new UnitStats(
                UnitArchetype.GatlingBotT2, "T2 Gatling-Bot", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                580f, 0f, 14.5f, 30f, 22f, 0.18f, 0f, 0f,
                48f, 1050f, 155f, 0f, 0f, 0f, 1.25f),

            [UnitArchetype.AmphibiousTankT2] = new UnitStats(
                UnitArchetype.AmphibiousTankT2, "T2 Amphibien-Panzer", 2, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                800f, 0f, 13.0f, 33f, 74f, 0.72f, 1.5f, 0f,
                62f, 1550f, 220f, 0f, 0f, 0f, 1.45f),

            [UnitArchetype.MobileFlakT2] = new UnitStats(
                UnitArchetype.MobileFlakT2, "T2 Mobiles Flak", 2, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                540f, 0f, 13.5f, 56f, 46f, 0.48f, 4.8f, 0f,
                52f, 1300f, 165f, 0f, 0f, 0f, 1.35f),

            [UnitArchetype.MobileSamT3] = new UnitStats(
                UnitArchetype.MobileSamT3, "T3 Mobiler SAM", 3, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                1050f, 0f, 12.0f, 84f, 155f, 1.05f, 3.5f, 0f,
                105f, 3800f, 420f, 0f, 0f, 0f, 1.65f),

            // Shared Air Units
            [UnitArchetype.AirScoutT1] = new UnitStats(
                UnitArchetype.AirScoutT1, "T1 Luftaufklärer", 1, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                110f, 0f, 34.0f, 0f, 0f, 99f, 0f, 0f,
                14f, 280f, 36f, 0f, 0f, 0f, 0.95f),

            [UnitArchetype.FighterBomberT2] = new UnitStats(
                UnitArchetype.FighterBomberT2, "T2 Jagdbomber", 2, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                620f, 0f, 25.0f, 36f, 95f, 1.35f, 5.0f, 0f,
                64f, 2600f, 240f, 0f, 0f, 0f, 1.4f),

            [UnitArchetype.TorpedoBomberT2] = new UnitStats(
                UnitArchetype.TorpedoBomberT2, "T2 Torpedobomber", 2, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                580f, 0f, 22.0f, 34f, 160f, 1.65f, 3.0f, 0f,
                68f, 2800f, 255f, 0f, 0f, 0f, 1.45f),

            [UnitArchetype.HeavyGunshipT3] = new UnitStats(
                UnitArchetype.HeavyGunshipT3, "T3 Schweres Gunship", 3, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                1950f, 0f, 18.0f, 38f, 135f, 0.55f, 3.0f, 0f,
                140f, 9200f, 820f, 0f, 0f, 0f, 2.1f),

            // Shared Naval Units
            [UnitArchetype.ShieldBoatT2] = new UnitStats(
                UnitArchetype.ShieldBoatT2, "T2 Schild-Boot", 2, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                1400f, 2600f, 10.5f, 0f, 0f, 99f, 0f, 0f,
                88f, 3600f, 420f, 0f, 0f, 16f, 2.0f),

            [UnitArchetype.CruiserT2] = new UnitStats(
                UnitArchetype.CruiserT2, "T2 Luftabwehr-Kreuzer", 2, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                2600f, 0f, 11.2f, 85f, 125f, 0.65f, 3.5f, 0f,
                115f, 4800f, 620f, 0f, 0f, 0f, 2.3f),

            [UnitArchetype.BattleshipT3] = new UnitStats(
                UnitArchetype.BattleshipT3, "T3 Schlachtschiff", 3, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                9000f, 0f, 9.5f, 175f, 600f, 1.90f, 8.0f, 0f,
                250f, 22000f, 2600f, 0f, 0f, 0f, 3.4f),

            [UnitArchetype.MissileSubT3] = new UnitStats(
                UnitArchetype.MissileSubT3, "T3 Raketen-U-Boot", 3, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                3800f, 0f, 10.2f, 190f, 410f, 3.20f, 7.5f, 0f,
                210f, 16000f, 1850f, 0f, 0f, 0f, 2.6f),

            // Symmetric Faction Exclusives (v7.1)
            [UnitArchetype.SolarAegisTower] = new UnitStats(
                UnitArchetype.SolarAegisTower, "♦ T2 Aegis-Turm", 2, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                1350f, 1800f, 0f, 42f, 72f, 0.65f, 2.0f, 0f,
                72f, 2800f, 340f, 0f, 0f, 14f, 1.9f),

            [UnitArchetype.HeavyAssaultBotT3] = new UnitStats(
                UnitArchetype.HeavyAssaultBotT3, "♦ T3 Sturmbrecher", 3, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                3400f, 0f, 10.5f, 34f, 210f, 0.72f, 2.5f, 0f,
                145f, 6200f, 740f, 0f, 0f, 0f, 2.05f),

            [UnitArchetype.HeraldHoverBotT3] = new UnitStats(
                UnitArchetype.HeraldHoverBotT3, "♦ T3 Herold", 3, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                2450f, 1150f, 12.8f, 38f, 235f, 0.85f, 2.8f, 0f,
                140f, 6400f, 720f, 0f, 0f, 0f, 1.95f),

            [UnitArchetype.ExpOrbitalLance] = new UnitStats(
                UnitArchetype.ExpOrbitalLance, "♦ T4 Orbital-Lanze", 4, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                6200f, 2200f, 0f, GameEnderRange, 1450f, 5.2f, 12.0f, 950f,
                720f, 145000f, 11500f, 0f, 0f, 120f, 4.2f),

            [UnitArchetype.ExpHailstormArty] = new UnitStats(
                UnitArchetype.ExpHailstormArty, "♦ T4 Hagelsturm-Arty", 4, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                5400f, 1400f, 0f, GameEnderRange, 460f, 1.15f, 9.5f, 380f,
                680f, 135000f, 11000f, 0f, 0f, 90f, 4.0f)
        };

        public static UnitStats Get(UnitArchetype archetype) => Table[archetype];

        /// <summary>
        /// Reichweite der Spielbeender (stationäre T4-Artillerie der Spieler und Sporen-Kanone der Breed):
        /// die Karte ist 1000 × 1000 m, die Diagonale gut 1414 m. 1500 m erreichen von überall jeden Punkt.
        /// </summary>
        public const float GameEnderRange = 1500f;

        /// <summary>Stationäre T4-Artillerie der Spieler: kartenweit, zielt zuerst auf Breed-Bauten und Nester.</summary>
        public static bool IsGameEnder(UnitArchetype a) =>
            a == UnitArchetype.ExpArtillery || a == UnitArchetype.ExpOrbitalLance || a == UnitArchetype.ExpHailstormArty;

        /// <summary>True for archetypes that exist in the table (guards values received over the network).</summary>
        public static bool IsKnown(UnitArchetype archetype) => Table.ContainsKey(archetype);

        /// <summary>Can an engineer or ACU place this as a blueprint? Buildings and experimentals only, never commanders.</summary>
        public static bool IsEngineerBuildable(UnitArchetype a)
        {
            if (!IsKnown(a) || a == UnitArchetype.Commander || a == UnitArchetype.SupportCommander) return false;
            var s = Table[a];
            return s.IsBuilding || s.IsExperimental;
        }

        /// <summary>Can a factory or the quantum gate produce this? Mobile, non-experimental units only, never the ACU.</summary>
        public static bool IsFactoryProducible(UnitArchetype a)
        {
            if (!IsKnown(a) || a == UnitArchetype.Commander) return false;
            var s = Table[a];
            return !s.IsBuilding && !s.IsExperimental;
        }

        // ---------------------------------------------------------------------------------
        // Bau-Balance nach Supreme-Commander-Vorbild: Bauzeit hängt an den Massekosten,
        // Sekunden = Bauzeit / Bauleistung. Die Tabelle oben liefert Kosten und Kampfwerte,
        // Bauzeit und Bauleistung werden hier einheitlich gesetzt.
        // ---------------------------------------------------------------------------------
        static UnitDefinitions()
        {
            var keys = new List<UnitArchetype>(Table.Keys);
            foreach (var k in keys)
                Table[k] = ApplySupComBuildBalance(Table[k]);
        }

        private static UnitStats ApplySupComBuildBalance(UnitStats s)
        {
            if (s.Archetype == UnitArchetype.Commander) return s;

            float buildTime;
            float m = Mathf.Max(1f, s.AlloyCost);
            if (!s.IsBuilding)
                buildTime = s.IsExperimental ? 2.0f * m : 4.0f * m;
            else if (s.Archetype == UnitArchetype.WallSegment)
                buildTime = 1.0f * m;
            else if (s.IsExperimental)
                buildTime = 2.0f * m;
            else if (IsStandardFactory(s.Archetype) || s.Archetype == UnitArchetype.SupportCommandGate)
                buildTime = 1.3f * m;
            else if (s.AttackRange > 0f || s.MaxShield > 0f || s.Archetype == UnitArchetype.ShieldGenerator || s.Archetype == UnitArchetype.ShieldGeneratorT3)
                buildTime = 1.5f * m;
            else
                buildTime = 1.6f * m;

            float buildPower = s.Archetype switch
            {
                UnitArchetype.LandFactory => 20f,
                UnitArchetype.AirFactory => 20f,
                UnitArchetype.NavalShipyard => 20f,
                UnitArchetype.SupportCommandGate => 100f,
                UnitArchetype.Pioneer => 5f,
                UnitArchetype.EngineerT2 => 12.5f,
                UnitArchetype.EngineerT3 => 30f,
                UnitArchetype.SupportCommander => 56f,
                UnitArchetype.TacticalMissileLauncher => 12f, // baut seine Raketen selbst
                UnitArchetype.NanoHiveStation => 20f,
                _ => s.BuildPower
            };

            return new UnitStats(
                s.Archetype, s.DisplayName, s.TechTier, s.BuilderTier, buildPower,
                s.Domain, s.IsBuilding, s.RequiresAlloyDeposit, s.RequiresCoastWater, s.CanRigBridges,
                s.MaxHp, s.MaxShield, s.MoveSpeed,
                s.AttackRange, s.AttackDamage, s.AttackCooldown, s.SplashRadius, s.ShotEnergyCost,
                buildTime, s.EnergyCost, s.AlloyCost,
                s.EnergyIncome, s.AlloyIncome, s.EnergyUpkeep, s.Radius);
        }

        public static Core.FactionId? GetExclusiveFaction(UnitArchetype a)
        {
            return a switch
            {
                UnitArchetype.RavagerBunker => Core.FactionId.Directorate,
                UnitArchetype.ColossusTankT3 => Core.FactionId.Directorate,
                UnitArchetype.ExpTitanAegis => Core.FactionId.Directorate,
                UnitArchetype.ExpOrbitalLance => Core.FactionId.Directorate,
                UnitArchetype.NanoHiveStation => Core.FactionId.Helix,
                UnitArchetype.ViperSpiderBot => Core.FactionId.Helix,
                UnitArchetype.HeavyAssaultBotT3 => Core.FactionId.Helix,
                UnitArchetype.ExpArachnoKraken => Core.FactionId.Helix,
                UnitArchetype.ExpHailstormArty => Core.FactionId.Helix,
                UnitArchetype.SolarAegisTower => Core.FactionId.Solaris,
                UnitArchetype.PrismHoverTank => Core.FactionId.Solaris,
                UnitArchetype.HeraldHoverBotT3 => Core.FactionId.Solaris,
                UnitArchetype.ExpValkyrie => Core.FactionId.Solaris,
                UnitArchetype.SolarSunCore => Core.FactionId.Solaris,
                _ => null
            };
        }

        public static BuildingPlacementRule GetPlacementRule(UnitArchetype a)
        {
            return a switch
            {
                UnitArchetype.AlloyExtractor => BuildingPlacementRule.MassDeposit,
                UnitArchetype.NavalShipyard => BuildingPlacementRule.WaterOnly,
                UnitArchetype.TorpedoLauncher => BuildingPlacementRule.WaterOnly,
                UnitArchetype.TorpedoDefenseT2 => BuildingPlacementRule.WaterOnly,
                UnitArchetype.AntiAirTurret => BuildingPlacementRule.LandOrWater,
                UnitArchetype.FlakTurretT2 => BuildingPlacementRule.LandOrWater,
                UnitArchetype.SamLauncherT3 => BuildingPlacementRule.LandOrWater,
                _ => BuildingPlacementRule.LandOnly
            };
        }

        public static WeaponTargetMask GetTargetMask(UnitArchetype a)
        {
            return a switch
            {
                UnitArchetype.AntiAirTurret => WeaponTargetMask.Air,
                UnitArchetype.FlakTurretT2 => WeaponTargetMask.Air,
                UnitArchetype.SamLauncherT3 => WeaponTargetMask.Air,
                UnitArchetype.MobileAntiAirT1 => WeaponTargetMask.Air,
                UnitArchetype.MobileFlakT2 => WeaponTargetMask.Air,
                UnitArchetype.MobileSamT3 => WeaponTargetMask.Air,
                UnitArchetype.AirSuperiorityT3 => WeaponTargetMask.Air,
                UnitArchetype.TorpedoLauncher => WeaponTargetMask.Water,
                UnitArchetype.TorpedoDefenseT2 => WeaponTargetMask.Water,
                UnitArchetype.TorpedoBomberT2 => WeaponTargetMask.Water,
                UnitArchetype.DefenseTurret => WeaponTargetMask.Ground,
                UnitArchetype.HeavyDefenseT2 => WeaponTargetMask.Ground,
                UnitArchetype.ArtilleryT2 => WeaponTargetMask.Ground,
                UnitArchetype.HeavyArtilleryT3 => WeaponTargetMask.Ground,
                UnitArchetype.TacticalMissileLauncher => WeaponTargetMask.Ground,
                UnitArchetype.RavagerBunker => WeaponTargetMask.Ground,
                UnitArchetype.SolarAegisTower => WeaponTargetMask.Ground,
                UnitArchetype.LandScoutT1 => WeaponTargetMask.Ground,
                UnitArchetype.LightTank => WeaponTargetMask.Ground,
                UnitArchetype.FlameTank => WeaponTargetMask.Ground,
                UnitArchetype.HeavyTankT2 => WeaponTargetMask.Ground,
                UnitArchetype.GatlingBotT2 => WeaponTargetMask.Ground,
                UnitArchetype.MobileArtilleryT1 => WeaponTargetMask.Ground,
                UnitArchetype.MobileMissileT2 => WeaponTargetMask.Ground,
                UnitArchetype.MobileArtillery => WeaponTargetMask.Ground,
                UnitArchetype.SniperBotT3 => WeaponTargetMask.Ground,
                UnitArchetype.ColossusTankT3 => WeaponTargetMask.Ground,
                UnitArchetype.HeavyAssaultBotT3 => WeaponTargetMask.Ground,
                UnitArchetype.HeraldHoverBotT3 => WeaponTargetMask.Ground,
                UnitArchetype.T1Bomber => WeaponTargetMask.Ground,
                UnitArchetype.ExpHellfire => WeaponTargetMask.Ground,
                UnitArchetype.ExpArtillery => WeaponTargetMask.Ground,
                UnitArchetype.ExpOrbitalLance => WeaponTargetMask.Ground,
                UnitArchetype.ExpHailstormArty => WeaponTargetMask.Ground,
                UnitArchetype.Commander => WeaponTargetMask.All,
                UnitArchetype.SupportCommander => WeaponTargetMask.All,
                UnitArchetype.PatrolBoat => WeaponTargetMask.All,
                UnitArchetype.CruiserT2 => WeaponTargetMask.All,
                UnitArchetype.MissileFrigate => WeaponTargetMask.All,
                UnitArchetype.BattleCruiser => WeaponTargetMask.All,
                UnitArchetype.BattleshipT3 => WeaponTargetMask.All,
                UnitArchetype.DestroyerT2 => WeaponTargetMask.All,
                UnitArchetype.ScoutDrone => WeaponTargetMask.All,
                UnitArchetype.FighterBomberT2 => WeaponTargetMask.All,
                UnitArchetype.Gunship => WeaponTargetMask.All,
                UnitArchetype.HeavyGunshipT3 => WeaponTargetMask.All,
                UnitArchetype.PlasmaBomber => WeaponTargetMask.All,
                UnitArchetype.ExpValkyrie => WeaponTargetMask.All,
                _ => WeaponTargetMask.GroundAndWater
            };
        }

        public static string GetTargetMaskLabel(UnitArchetype a)
        {
            return GetTargetMask(a) switch
            {
                WeaponTargetMask.Air => "Luft",
                WeaponTargetMask.Water => "Wasser",
                WeaponTargetMask.Ground => "Boden",
                WeaponTargetMask.All => "Alle Ziele",
                _ => "Boden & Wasser"
            };
        }

        public static bool IsEngineer(UnitArchetype unit) =>
            unit == UnitArchetype.Pioneer || unit == UnitArchetype.EngineerT2 || unit == UnitArchetype.EngineerT3;

        public static bool IsStandardFactory(UnitArchetype building) =>
            building == UnitArchetype.LandFactory || building == UnitArchetype.AirFactory || building == UnitArchetype.NavalShipyard;

        /// <summary>
        /// Darf diese Fabrik die Einheit bauen? Techniker (amphibisch) kommen aus jeder Land-, Luft- und
        /// Marine-Fabrik, alles andere nur aus der passenden Fabrik.
        /// </summary>
        public static bool CanFactoryProduce(UnitArchetype factory, UnitArchetype unit)
        {
            if (IsEngineer(unit)) return IsStandardFactory(factory);
            return GetProducerFactory(unit) == factory;
        }

        public static UnitArchetype GetProducerFactory(UnitArchetype unit)
        {
            if (unit == UnitArchetype.SupportCommander) return UnitArchetype.SupportCommandGate;
            var st = Get(unit);
            if (st.IsAir) return UnitArchetype.AirFactory;
            if (st.IsNaval) return UnitArchetype.NavalShipyard;
            return UnitArchetype.LandFactory;
        }
    }
}
