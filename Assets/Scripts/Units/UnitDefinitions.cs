using System.Collections.Generic;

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
        PowerGenerator,    // T1 Energie-Generator (+20 E/s)
        AlloyExtractor,    // T1 Masse-Extraktor (+2 -> T2 +6 -> T3 +18 M/s)
        MassStorage,       // T1 Massespeicher (+500 Cap, +12.5% Adjacency!)
        EnergyStorage,     // T1 Energiespeicher (+5000 Cap)

        // T2 & T3 Economy Buildings
        PowerGeneratorT2,  // T2 Kraftwerk (+250 E/s)
        PowerGeneratorT3,  // T3 Fusionsreaktor (+1200 E/s)

        // 3 Domain Factories (each individually upgradeable T1 -> T2 -> T3!)
        LandFactory,
        AirFactory,
        NavalShipyard,

        // Defense & Intel
        DefenseTurret,     // T1 -> T2 -> T3 Punkt-Abwehr (Boden)
        AntiAirTurret,     // T1 -> T2 -> T3 Flak-Geschütz (Luft, Land & Wasser!)
        TorpedoLauncher,   // T1 -> T2 -> T3 Torpedo-Werfer (Wasser, nur im Wasser!)
        ShieldGenerator,   // T2 Kuppelschild (26m Flächenschutz)
        ShieldGeneratorT3, // T3 Schwere Schildkuppel (42m Flächenschutz)
        BioScanner,        // T1 Bio-Radar

        // Strategic Weapons (T3 Nuke Silo & Anti-Nuke Interceptor)
        NukeSilo,          // T3 Strategisches Nuke-Silo
        AntiNukeDefense,   // T3 Strategische Raketenabwehr (90m Schutz)

        // Engineers (T1, T2, T3 — core SupCom tech unlocking!)
        Pioneer,           // T1 Techniker (BP 5)
        EngineerT2,        // T2 Techniker (BP 12)
        EngineerT3,        // T3 Techniker (BP 25 — builds T3 & Experimentals!)

        // Land Units (T1-T3)
        RifleSquad,
        LightTank,
        FlameTank,
        SiegeMech,
        MobileArtillery,

        // Air Units (T1-T3)
        ScoutDrone,
        Gunship,
        PlasmaBomber,

        // Naval Units (T1-T3)
        PatrolBoat,
        MissileFrigate,
        BattleCruiser,

        // Experimental Units (T4 — built directly on terrain by T3 Engineers / T3 ACU!)
        ExpTitanAegis,
        ExpArachnoKraken,
        ExpValkyrie,
        ExpHellfire,
        ExpArtillery       // T4 Sonnenbrecher (550m Spielbeender-Artillerie!)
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
                1250f, 260f, 13.0f, 56f, 88f, 1.1f, 4.8f, 0f,
                160f, 3600f, 480f, 0f, 0f, 0f, 2.6f),

            [UnitArchetype.BattleCruiser] = new UnitStats(
                UnitArchetype.BattleCruiser, "T3 Schlachtkreuzer", 3, 0, 0f, UnitDomain.Naval,
                false, false, false, false,
                2900f, 750f, 10.5f, 92f, 230f, 1.8f, 8.5f, 50f,
                340f, 11500f, 1450f, 0f, 0f, 0f, 3.6f),

            // T4 Experimentals (built directly on terrain/coast by T3 Engineers or T3 ACU!)
            [UnitArchetype.ExpTitanAegis] = new UnitStats(
                UnitArchetype.ExpTitanAegis, "EXP Purifier Colossus", 4, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                9500f, 3500f, 7.6f, 46f, 280f, 0.70f, 7.0f, 0f,
                680f, 24000f, 3200f, 0f, 0f, 0f, 4.2f),

            [UnitArchetype.ExpArachnoKraken] = new UnitStats(
                UnitArchetype.ExpArachnoKraken, "EXP Arachno-Kraken", 4, 0, 0f, UnitDomain.Amphibious,
                false, false, false, false,
                8400f, 2400f, 10.2f, 48f, 240f, 0.50f, 6.0f, 0f,
                680f, 25000f, 3100f, 0f, 0f, 0f, 4.2f),

            [UnitArchetype.ExpValkyrie] = new UnitStats(
                UnitArchetype.ExpValkyrie, "EXP Celestial Halo", 4, 0, 0f, UnitDomain.Air,
                false, false, false, false,
                6800f, 2600f, 14.5f, 52f, 230f, 0.48f, 6.5f, 0f,
                720f, 28000f, 3400f, 0f, 0f, 0f, 4.6f),

            [UnitArchetype.ExpHellfire] = new UnitStats(
                UnitArchetype.ExpHellfire, "EXP Hellfire Sovereign", 4, 0, 0f, UnitDomain.Land,
                false, false, false, false,
                6200f, 1400f, 6.0f, 115f, 520f, 2.4f, 15.0f, 220f,
                760f, 30000f, 3800f, 0f, 0f, 0f, 4.0f),

            [UnitArchetype.ExpArtillery] = new UnitStats(
                UnitArchetype.ExpArtillery, "T4 Sonnenbrecher Arty", 4, 0, 0f, UnitDomain.Land,
                true, false, false, false,
                4800f, 0f, 0f, 550f, 1800f, 8.0f, 18.0f, 2000f,
                900f, 220000f, 14000f, 0f, 0f, 80f, 4.5f)
        };

        public static UnitStats Get(UnitArchetype archetype) => Table[archetype];

        public static BuildingPlacementRule GetPlacementRule(UnitArchetype a)
        {
            return a switch
            {
                UnitArchetype.AlloyExtractor => BuildingPlacementRule.MassDeposit,
                UnitArchetype.NavalShipyard => BuildingPlacementRule.WaterOnly,
                UnitArchetype.TorpedoLauncher => BuildingPlacementRule.WaterOnly,
                UnitArchetype.AntiAirTurret => BuildingPlacementRule.LandOrWater,
                _ => BuildingPlacementRule.LandOnly
            };
        }

        public static WeaponTargetMask GetTargetMask(UnitArchetype a)
        {
            return a switch
            {
                UnitArchetype.AntiAirTurret => WeaponTargetMask.Air,
                UnitArchetype.TorpedoLauncher => WeaponTargetMask.Water,
                UnitArchetype.DefenseTurret => WeaponTargetMask.Ground,
                UnitArchetype.LightTank => WeaponTargetMask.Ground,
                UnitArchetype.FlameTank => WeaponTargetMask.Ground,
                UnitArchetype.MobileArtillery => WeaponTargetMask.Ground,
                UnitArchetype.ExpHellfire => WeaponTargetMask.Ground,
                UnitArchetype.ExpArtillery => WeaponTargetMask.Ground,
                UnitArchetype.Commander => WeaponTargetMask.All,
                UnitArchetype.PatrolBoat => WeaponTargetMask.All,
                UnitArchetype.MissileFrigate => WeaponTargetMask.All,
                UnitArchetype.BattleCruiser => WeaponTargetMask.All,
                UnitArchetype.ScoutDrone => WeaponTargetMask.All,
                UnitArchetype.Gunship => WeaponTargetMask.All,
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

        public static UnitArchetype GetProducerFactory(UnitArchetype unit)
        {
            var st = Get(unit);
            if (st.IsAir) return UnitArchetype.AirFactory;
            if (st.IsNaval) return UnitArchetype.NavalShipyard;
            return UnitArchetype.LandFactory;
        }
    }
}
