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

    public enum UnitArchetype
    {
        // Hero Commander
        Commander,

        // Buildings (Economy, Tech, Defense, 3 Domain Factories)
        PowerGenerator,
        AlloyExtractor,
        LandFactory,
        AirFactory,
        NavalShipyard,
        DefenseTurret,
        ShieldGenerator,
        BioScanner,

        // Land Units (T1-T3)
        Pioneer,
        RifleSquad,
        LightTank,
        FlameTank,
        SiegeMech,
        MobileArtillery,

        // Air Units (T1-T3)
        ScoutDrone,
        Gunship,
        PlasmaBomber,

        // Naval / Water Units (T1-T3)
        PatrolBoat,
        MissileFrigate,
        BattleCruiser,

        // Experimental Endgame Units (T4)
        ExpTitanAegis,     // Directorate: Purifier Colossus
        ExpArachnoKraken,  // Helix: Amphibious Spider Mech
        ExpValkyrie,       // Solaris: Celestial Halo Skyfortress
        ExpHellfire        // Universal: Super Siege Platform
    }

    public readonly struct UnitStats
    {
        public readonly UnitArchetype Archetype;
        public readonly string DisplayName;
        public readonly int TechTier; // 1, 2, 3, 4 (Experimental)
        public readonly UnitDomain Domain;
        public readonly bool IsBuilding;
        public readonly bool RequiresAlloyDeposit;
        public readonly bool RequiresCoastWater;
        public readonly bool CanBuild;
        public readonly bool CanRigBridges;

        public readonly float MaxHp;
        public readonly float MaxShield;
        public readonly float MoveSpeed;
        public readonly float AttackRange;
        public readonly float AttackDamage;
        public readonly float AttackCooldown;
        public readonly float SplashRadius;
        public readonly float ShotEnergyCost;

        public readonly float BuildTime;
        public readonly float EnergyCost;
        public readonly float AlloyCost;
        public readonly float EnergyIncome;
        public readonly float AlloyIncome;
        public readonly float EnergyUpkeep;
        public readonly float Radius;

        public bool IsAir => Domain == UnitDomain.Air;
        public bool IsNaval => Domain == UnitDomain.Naval;
        public bool IsAmphibious => Domain == UnitDomain.Amphibious;

        public UnitStats(
            UnitArchetype archetype, string displayName, int techTier, UnitDomain domain,
            bool isBuilding, bool requiresAlloyDeposit, bool requiresCoastWater, bool canBuild, bool canRigBridges,
            float maxHp, float maxShield, float moveSpeed,
            float attackRange, float attackDamage, float attackCooldown, float splashRadius, float shotEnergyCost,
            float buildTime, float energyCost, float alloyCost,
            float energyIncome, float alloyIncome, float energyUpkeep, float radius)
        {
            Archetype = archetype;
            DisplayName = displayName;
            TechTier = techTier;
            Domain = domain;
            IsBuilding = isBuilding;
            RequiresAlloyDeposit = requiresAlloyDeposit;
            RequiresCoastWater = requiresCoastWater;
            CanBuild = canBuild;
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
            [UnitArchetype.Commander] = new UnitStats(
                UnitArchetype.Commander, "ACU Commander", 1, UnitDomain.Amphibious,
                false, false, false, true, true,
                2600f, 450f, 9.5f, 24f, 48f, 0.72f, 1.5f, 0f,
                1f, 0f, 0f, 28f, 5f, 0f, 2.0f),

            [UnitArchetype.PowerGenerator] = new UnitStats(
                UnitArchetype.PowerGenerator, "Energie-Reaktor", 1, UnitDomain.Land,
                true, false, false, false, false,
                460f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                4.5f, 90f, 45f, 40f, 0f, 0f, 2.2f),

            [UnitArchetype.AlloyExtractor] = new UnitStats(
                UnitArchetype.AlloyExtractor, "Legierungs-Extraktor", 1, UnitDomain.Amphibious,
                true, true, false, false, false,
                550f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                5.0f, 110f, 40f, 0f, 10f, 5f, 2.4f),

            [UnitArchetype.LandFactory] = new UnitStats(
                UnitArchetype.LandFactory, "Land-Fabrik", 1, UnitDomain.Land,
                true, false, false, true, false,
                1200f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                6.5f, 210f, 105f, 0f, 0f, 4f, 3.6f),

            [UnitArchetype.AirFactory] = new UnitStats(
                UnitArchetype.AirFactory, "Luft-Fabrik", 1, UnitDomain.Land,
                true, false, false, true, false,
                1050f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                6.5f, 240f, 115f, 0f, 0f, 6f, 3.6f),

            [UnitArchetype.NavalShipyard] = new UnitStats(
                UnitArchetype.NavalShipyard, "Marine-Werft", 1, UnitDomain.Naval,
                true, false, true, true, false,
                1350f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                7.0f, 250f, 130f, 0f, 0f, 6f, 4.0f),

            [UnitArchetype.DefenseTurret] = new UnitStats(
                UnitArchetype.DefenseTurret, "Abwehr-Turm", 1, UnitDomain.Land,
                true, false, false, false, false,
                750f, 0f, 0f, 28f, 28f, 0.42f, 0.8f, 0f,
                4.5f, 135f, 70f, 0f, 0f, 4f, 1.8f),

            [UnitArchetype.ShieldGenerator] = new UnitStats(
                UnitArchetype.ShieldGenerator, "Kuppelschild", 2, UnitDomain.Land,
                true, false, false, false, false,
                620f, 1600f, 0f, 0f, 0f, 99f, 0f, 0f,
                6.5f, 340f, 145f, 0f, 0f, 26f, 2.4f),

            [UnitArchetype.BioScanner] = new UnitStats(
                UnitArchetype.BioScanner, "Bio-Radar", 1, UnitDomain.Land,
                true, false, false, false, false,
                480f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                4.5f, 180f, 75f, 0f, 0f, 10f, 2.0f),

            // Land Units (T1-T3)
            [UnitArchetype.Pioneer] = new UnitStats(
                UnitArchetype.Pioneer, "T1 Pionier", 1, UnitDomain.Amphibious,
                false, false, false, true, true,
                220f, 0f, 11.5f, 13f, 8f, 0.85f, 0f, 0f,
                3.2f, 70f, 32f, 0f, 0f, 0f, 1.1f),

            [UnitArchetype.RifleSquad] = new UnitStats(
                UnitArchetype.RifleSquad, "T1 Puls-Bots", 1, UnitDomain.Land,
                false, false, false, false, false,
                210f, 0f, 10.6f, 19f, 18f, 0.44f, 0f, 0f,
                2.8f, 60f, 28f, 0f, 0f, 0f, 1.0f),

            [UnitArchetype.LightTank] = new UnitStats(
                UnitArchetype.LightTank, "T1 Kampfpanzer", 1, UnitDomain.Land,
                false, false, false, false, false,
                390f, 0f, 9.8f, 22f, 36f, 1.0f, 1.2f, 0f,
                4.0f, 110f, 55f, 0f, 0f, 0f, 1.35f),

            [UnitArchetype.FlameTank] = new UnitStats(
                UnitArchetype.FlameTank, "T2 Horden-Brecher", 2, UnitDomain.Land,
                false, false, false, false, false,
                680f, 0f, 8.8f, 18f, 44f, 0.56f, 5.2f, 0f,
                5.2f, 220f, 100f, 0f, 0f, 0f, 1.55f),

            [UnitArchetype.SiegeMech] = new UnitStats(
                UnitArchetype.SiegeMech, "T3 Sturm-Mech", 3, UnitDomain.Land,
                false, false, false, false, false,
                1450f, 280f, 8.0f, 30f, 90f, 0.70f, 2.6f, 0f,
                7.5f, 450f, 200f, 0f, 0f, 0f, 1.95f),

            [UnitArchetype.MobileArtillery] = new UnitStats(
                UnitArchetype.MobileArtillery, "T3 Artillerie", 3, UnitDomain.Land,
                false, false, false, false, false,
                720f, 0f, 6.6f, 58f, 175f, 2.6f, 8.0f, 10f,
                8.0f, 500f, 230f, 0f, 0f, 0f, 1.85f),

            // Air Units (T1-T3)
            [UnitArchetype.ScoutDrone] = new UnitStats(
                UnitArchetype.ScoutDrone, "T1 Abfang-Drohne", 1, UnitDomain.Air,
                false, false, false, false, false,
                180f, 0f, 21.0f, 22f, 20f, 0.40f, 0f, 0f,
                3.0f, 95f, 42f, 0f, 0f, 0f, 1.2f),

            [UnitArchetype.Gunship] = new UnitStats(
                UnitArchetype.Gunship, "T2 Kampf-Gunship", 2, UnitDomain.Air,
                false, false, false, false, false,
                480f, 0f, 15.2f, 26f, 40f, 0.48f, 2.0f, 0f,
                5.8f, 290f, 120f, 0f, 0f, 0f, 1.6f),

            [UnitArchetype.PlasmaBomber] = new UnitStats(
                UnitArchetype.PlasmaBomber, "T3 Plasma-Bomber", 3, UnitDomain.Air,
                false, false, false, false, false,
                780f, 140f, 16.5f, 28f, 185f, 2.2f, 9.0f, 14f,
                8.0f, 540f, 240f, 0f, 0f, 0f, 2.1f),

            // Naval / Water Units (T1-T3)
            [UnitArchetype.PatrolBoat] = new UnitStats(
                UnitArchetype.PatrolBoat, "T1 Kanonenboot", 1, UnitDomain.Naval,
                false, false, false, false, false,
                440f, 0f, 12.2f, 26f, 30f, 0.65f, 1.5f, 0f,
                4.2f, 120f, 65f, 0f, 0f, 0f, 1.7f),

            [UnitArchetype.MissileFrigate] = new UnitStats(
                UnitArchetype.MissileFrigate, "T2 Raketen-Fregatte", 2, UnitDomain.Naval,
                false, false, false, false, false,
                920f, 180f, 10.4f, 42f, 75f, 1.15f, 4.2f, 0f,
                6.5f, 320f, 155f, 0f, 0f, 0f, 2.3f),

            [UnitArchetype.BattleCruiser] = new UnitStats(
                UnitArchetype.BattleCruiser, "T3 Schlachtkreuzer", 3, UnitDomain.Naval,
                false, false, false, false, false,
                2100f, 480f, 8.2f, 68f, 185f, 1.85f, 7.5f, 12f,
                9.5f, 680f, 340f, 0f, 0f, 0f, 3.2f),

            // Experimental Endgame Units (T4)
            [UnitArchetype.ExpTitanAegis] = new UnitStats(
                UnitArchetype.ExpTitanAegis, "EXP Purifier Colossus", 4, UnitDomain.Land,
                false, false, false, false, false,
                7200f, 2600f, 6.4f, 36f, 230f, 0.72f, 6.0f, 0f,
                15.0f, 1350f, 640f, 0f, 0f, 0f, 3.6f),

            [UnitArchetype.ExpArachnoKraken] = new UnitStats(
                UnitArchetype.ExpArachnoKraken, "EXP Arachno-Kraken", 4, UnitDomain.Amphibious,
                false, false, false, false, false,
                6200f, 1800f, 8.8f, 38f, 200f, 0.52f, 5.2f, 0f,
                15.0f, 1450f, 620f, 0f, 0f, 0f, 3.6f),

            [UnitArchetype.ExpValkyrie] = new UnitStats(
                UnitArchetype.ExpValkyrie, "EXP Celestial Halo", 4, UnitDomain.Air,
                false, false, false, false, false,
                5200f, 1800f, 11.8f, 42f, 195f, 0.50f, 5.5f, 0f,
                15.0f, 1600f, 600f, 0f, 0f, 0f, 3.9f),

            [UnitArchetype.ExpHellfire] = new UnitStats(
                UnitArchetype.ExpHellfire, "EXP Hellfire Sovereign", 4, UnitDomain.Land,
                false, false, false, false, false,
                4600f, 900f, 4.8f, 84f, 450f, 2.5f, 13.0f, 70f,
                17.0f, 1750f, 720f, 0f, 0f, 0f, 3.5f)
        };

        public static UnitStats Get(UnitArchetype archetype) => Table[archetype];

        public static UnitArchetype GetProducerFactory(UnitArchetype unit)
        {
            var st = Get(unit);
            if (st.IsAir) return UnitArchetype.AirFactory;
            if (st.IsNaval) return UnitArchetype.NavalShipyard;
            return UnitArchetype.LandFactory;
        }
    }
}
