using System.Collections.Generic;
using UnityEngine;

namespace OutbreakCommander.Units
{
    public enum UnitArchetype
    {
        // Hero Commander
        Commander,

        // Buildings (Economy, Tech, Defense)
        PowerGenerator,
        AlloyExtractor,
        LandFactory,
        DefenseTurret,
        ShieldGenerator,
        BioScanner,

        // Tech 1 Mobile Units
        Pioneer,
        RifleSquad,
        LightTank,

        // Tech 2 Mobile Units
        FlameTank,
        Gunship,

        // Tech 3 Mobile Units
        SiegeMech,
        MobileArtillery,

        // 3 Experimental Endgame Units (T4)
        ExpTitanAegis,
        ExpValkyrie,
        ExpHellfire
    }

    public readonly struct UnitStats
    {
        public readonly UnitArchetype Archetype;
        public readonly string DisplayName;
        public readonly int TechTier; // 1, 2, 3, 4 (Experimental)
        public readonly bool IsBuilding;
        public readonly bool IsAir;
        public readonly bool RequiresAlloyDeposit;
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

        public UnitStats(
            UnitArchetype archetype, string displayName, int techTier,
            bool isBuilding, bool isAir, bool requiresAlloyDeposit, bool canBuild, bool canRigBridges,
            float maxHp, float maxShield, float moveSpeed,
            float attackRange, float attackDamage, float attackCooldown, float splashRadius, float shotEnergyCost,
            float buildTime, float energyCost, float alloyCost,
            float energyIncome, float alloyIncome, float energyUpkeep, float radius)
        {
            Archetype = archetype;
            DisplayName = displayName;
            TechTier = techTier;
            IsBuilding = isBuilding;
            IsAir = isAir;
            RequiresAlloyDeposit = requiresAlloyDeposit;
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
                UnitArchetype.Commander, "ACU Commander", 1,
                false, false, false, true, true,
                2200f, 350f, 8.8f, 22f, 45f, 0.75f, 1.5f, 0f,
                1f, 0f, 0f, 25f, 4f, 0f, 2.0f),

            [UnitArchetype.PowerGenerator] = new UnitStats(
                UnitArchetype.PowerGenerator, "Power Generator", 1,
                true, false, false, false, false,
                420f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                4.5f, 90f, 45f, 36f, 0f, 0f, 2.2f),

            [UnitArchetype.AlloyExtractor] = new UnitStats(
                UnitArchetype.AlloyExtractor, "Alloy Extractor", 1,
                true, false, true, false, false,
                520f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                5.0f, 120f, 40f, 0f, 9f, 6f, 2.4f),

            [UnitArchetype.LandFactory] = new UnitStats(
                UnitArchetype.LandFactory, "War Factory", 1,
                true, false, false, true, false,
                1100f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                7.0f, 220f, 110f, 0f, 0f, 4f, 3.6f),

            [UnitArchetype.DefenseTurret] = new UnitStats(
                UnitArchetype.DefenseTurret, "Point Defense", 1,
                true, false, false, false, false,
                680f, 0f, 0f, 26f, 26f, 0.42f, 0.5f, 0f,
                4.5f, 140f, 75f, 0f, 0f, 4f, 1.8f),

            [UnitArchetype.ShieldGenerator] = new UnitStats(
                UnitArchetype.ShieldGenerator, "Shield Dome", 2,
                true, false, false, false, false,
                560f, 1400f, 0f, 0f, 0f, 99f, 0f, 0f,
                6.5f, 340f, 145f, 0f, 0f, 28f, 2.4f),

            [UnitArchetype.BioScanner] = new UnitStats(
                UnitArchetype.BioScanner, "Bio-Scanner Array", 1,
                true, false, false, false, false,
                460f, 0f, 0f, 0f, 0f, 99f, 0f, 0f,
                5.0f, 200f, 80f, 0f, 0f, 12f, 2.0f),

            // Tech 1
            [UnitArchetype.Pioneer] = new UnitStats(
                UnitArchetype.Pioneer, "T1 Pioneer", 1,
                false, false, false, true, true,
                210f, 0f, 11.0f, 13f, 8f, 0.85f, 0f, 0f,
                3.5f, 75f, 35f, 0f, 0f, 0f, 1.1f),

            [UnitArchetype.RifleSquad] = new UnitStats(
                UnitArchetype.RifleSquad, "T1 Vanguard Squad", 1,
                false, false, false, false, false,
                190f, 0f, 10.2f, 18f, 16f, 0.45f, 0f, 0f,
                3.0f, 65f, 30f, 0f, 0f, 0f, 1.0f),

            [UnitArchetype.LightTank] = new UnitStats(
                UnitArchetype.LightTank, "T1 Striker Tank", 1,
                false, false, false, false, false,
                360f, 0f, 9.6f, 21f, 34f, 1.05f, 1.0f, 0f,
                4.2f, 115f, 58f, 0f, 0f, 0f, 1.35f),

            // Tech 2
            [UnitArchetype.FlameTank] = new UnitStats(
                UnitArchetype.FlameTank, "T2 Inferno Tank", 2,
                false, false, false, false, false,
                620f, 0f, 8.6f, 17f, 38f, 0.60f, 4.8f, 0f,
                5.5f, 230f, 105f, 0f, 0f, 0f, 1.55f),

            [UnitArchetype.Gunship] = new UnitStats(
                UnitArchetype.Gunship, "T2 Raptor Gunship", 2,
                false, true, false, false, false,
                440f, 0f, 14.5f, 24f, 36f, 0.52f, 1.8f, 0f,
                6.0f, 310f, 125f, 0f, 0f, 0f, 1.6f),

            // Tech 3
            [UnitArchetype.SiegeMech] = new UnitStats(
                UnitArchetype.SiegeMech, "T3 Paladin Mech", 3,
                false, false, false, false, false,
                1350f, 240f, 7.8f, 28f, 85f, 0.72f, 2.4f, 0f,
                8.0f, 460f, 210f, 0f, 0f, 0f, 1.95f),

            [UnitArchetype.MobileArtillery] = new UnitStats(
                UnitArchetype.MobileArtillery, "T3 Tempest Artillery", 3,
                false, false, false, false, false,
                680f, 0f, 6.4f, 54f, 165f, 2.8f, 7.5f, 12f,
                8.5f, 520f, 240f, 0f, 0f, 0f, 1.85f),

            // 3 Experimental Units (T4 Endgame)
            [UnitArchetype.ExpTitanAegis] = new UnitStats(
                UnitArchetype.ExpTitanAegis, "EXP Titan Aegis", 4,
                false, false, false, false, false,
                6500f, 2200f, 6.2f, 34f, 210f, 0.75f, 5.5f, 0f,
                16.0f, 1400f, 680f, 0f, 0f, 0f, 3.6f),

            [UnitArchetype.ExpValkyrie] = new UnitStats(
                UnitArchetype.ExpValkyrie, "EXP Skyfortress Valkyrie", 4,
                false, true, false, false, false,
                4800f, 1400f, 11.2f, 38f, 175f, 0.55f, 5.0f, 0f,
                16.0f, 1650f, 620f, 0f, 0f, 0f, 3.8f),

            [UnitArchetype.ExpHellfire] = new UnitStats(
                UnitArchetype.ExpHellfire, "EXP Hellfire Sovereign", 4,
                false, false, false, false, false,
                4200f, 800f, 4.6f, 78f, 420f, 2.6f, 12.0f, 80f,
                18.0f, 1800f, 760f, 0f, 0f, 0f, 3.5f)
        };

        public static UnitStats Get(UnitArchetype archetype) => Table[archetype];
    }
}
