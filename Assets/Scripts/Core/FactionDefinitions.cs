using UnityEngine;
using OutbreakCommander.Units;

namespace OutbreakCommander.Core
{
    public enum FactionId
    {
        Directorate = 0,
        Helix = 1,
        Solaris = 2
    }

    public readonly struct FactionConfig
    {
        public readonly FactionId Id;
        public readonly string Name;
        public readonly string Tagline;
        public readonly string CommanderName;
        public readonly string CommanderTrait;
        public readonly string PortraitResourcePath;
        public readonly string BonusSummary;
        public readonly string ExperimentalName;
        public readonly UnitArchetype SignatureExperimental;

        public readonly Color PrimaryColor;
        public readonly Color SecondaryColor;
        public readonly Color AccentColor;

        public readonly float HpMultiplier;
        public readonly float ShieldMultiplier;
        public readonly float MoveSpeedMultiplier;
        public readonly float BuildSpeedMultiplier;
        public readonly float EnergyIncomeMultiplier;
        public readonly float CivilianBonusMultiplier;
        public readonly float TurretDamageMultiplier;
        public readonly float WeaponRangeMultiplier;
        public readonly bool GroundUnitsHoverWater;
        public readonly bool HasNanoSelfRepair;
        public readonly string ExclusiveSummary;

        public readonly string DeployQuote;
        public readonly string BridgeBlownQuote;
        public readonly string EvolutionQuote;
        public readonly string ExperimentalQuote;

        public FactionConfig(
            FactionId id, string name, string tagline,
            string commanderName, string commanderTrait, string portraitPath,
            string bonusSummary, string exclusiveSummary, string expName, UnitArchetype sigExp,
            Color primary, Color secondary, Color accent,
            float hpMult, float shieldMult, float speedMult, float buildMult, float energyMult, float civMult,
            float turretDmgMult, float rangeMult,
            bool hoverWater, bool nanoRepair,
            string deployQuote, string bridgeQuote, string evoQuote, string expQuote)
        {
            Id = id;
            Name = name;
            Tagline = tagline;
            CommanderName = commanderName;
            CommanderTrait = commanderTrait;
            PortraitResourcePath = portraitPath;
            BonusSummary = bonusSummary;
            ExclusiveSummary = exclusiveSummary;
            ExperimentalName = expName;
            SignatureExperimental = sigExp;
            PrimaryColor = primary;
            SecondaryColor = secondary;
            AccentColor = accent;
            HpMultiplier = hpMult;
            ShieldMultiplier = shieldMult;
            MoveSpeedMultiplier = speedMult;
            BuildSpeedMultiplier = buildMult;
            EnergyIncomeMultiplier = energyMult;
            CivilianBonusMultiplier = civMult;
            TurretDamageMultiplier = turretDmgMult;
            WeaponRangeMultiplier = rangeMult;
            GroundUnitsHoverWater = hoverWater;
            HasNanoSelfRepair = nanoRepair;
            DeployQuote = deployQuote;
            BridgeBlownQuote = bridgeQuote;
            EvolutionQuote = evoQuote;
            ExperimentalQuote = expQuote;
        }
    }

    /// <summary>
    /// The 3 Playable Human Factions of 2120 (100 years post-Corona), each with an Indie Commander,
    /// distinct asymmetric combat/economy perks, exclusive units & buildings, and signature Experimental unit.
    /// </summary>
    public static class FactionDefinitions
    {
        public static FactionId SelectedFaction = FactionId.Directorate;

        public static readonly FactionConfig[] All =
        {
            new FactionConfig(
                FactionId.Directorate,
                "Sanitary Directorate",
                "Quarantäne-Bollwerk & Schweres Plasma",
                "Marschallin Steril-Kowalski",
                "Pflichtbewusst • Liebt Stempel & Thermobar-Desinfektion",
                "Art/Portrait_Directorate",
                "+25% Panzerung • +30% Schilde • +28% Turm-Schaden",
                "Exklusiv: T2 Thermobar-Bunker • T3 Belagerungs-Koloss • T4 Purifier",
                "EXP Purifier Colossus",
                UnitArchetype.ExpTitanAegis,
                Palette.FactionDirectoratePrimary,
                Palette.FactionDirectorateSecondary,
                Palette.FactionDirectorateAccent,
                hpMult: 1.25f, shieldMult: 1.30f, speedMult: 0.96f, buildMult: 1.0f, energyMult: 1.0f, civMult: 1.0f,
                turretDmgMult: 1.28f, rangeMult: 1.0f,
                hoverWater: false, nanoRepair: false,
                "Formular 2120-B abgestempelt! Aufklärung starten – finden wir heraus, wo die Breed steckt.",
                "Brücke ordnungsgemäß gesprengt. 99,99 % keimfreie Wasserbarriere hergestellt!",
                "Neue Mutation im Bio-Scanner! Schilde hochfahren und schwere Geschütze ausrichten!",
                "Purifier Colossus einsatzbereit. Zeit für thermische Tiefenreinigung!"),

            new FactionConfig(
                FactionId.Helix,
                "Helix Collective",
                "Cyber-Biohacker, Drohnen & Nano-Tech",
                "Dr. Vex „Zero-Ping“",
                "Sarkastisches Genie • Steuert Schwärme wie ein E-Sportler",
                "Art/Portrait_Helix",
                "+35% Bau-Tempo • +20% Speed • Auto-Nano-Selbstreparatur",
                "Exklusiv: T2 Nano-Drohnen-Station • T2 Cyber-Stalker • T4 Arachno",
                "EXP Arachno-Kraken",
                UnitArchetype.ExpArachnoKraken,
                Palette.FactionHelixPrimary,
                Palette.FactionHelixSecondary,
                Palette.FactionHelixAccent,
                hpMult: 0.95f, shieldMult: 1.0f, speedMult: 1.20f, buildMult: 1.35f, energyMult: 1.05f, civMult: 1.0f,
                turretDmgMult: 1.0f, rangeMult: 1.0f,
                hoverWater: false, nanoRepair: true,
                "Ping bei 2 ms, Nano-Drohnen geladen. Lass uns die Breed weglöschen, bevor mein Kaffee kalt wird!",
                "Boom! Brücke offline – die Zombies dürfen jetzt gerne einen Umweg googeln.",
                "Whoa, fiese Zufalls-Mutation! Egal, meine Drohnen kontern das live.",
                "Arachno-Kraken online! Läuft über Land UND Ozean – viel Spaß, Zombies!"),

            new FactionConfig(
                FactionId.Solaris,
                "Solaris Ark",
                "Luxus-Hoverflotte & Orbitale Strahlen",
                "Kuratorin Aurelia-9",
                "Zen-ruhige KI-Aristokratin • Verabscheut Schmutz & Biomasse",
                "Art/Portrait_Solaris",
                "Hover über Wasser • +30% Energie • +14% Reichweite • 2× Stadt-Bonus",
                "Exklusiv: T2 Solar-Prisma • T4 Paragon-Kern • T4 Celestial Halo",
                "EXP Celestial Halo",
                UnitArchetype.ExpValkyrie,
                Palette.FactionSolarisPrimary,
                Palette.FactionSolarisSecondary,
                Palette.FactionSolarisAccent,
                hpMult: 1.05f, shieldMult: 1.20f, speedMult: 1.10f, buildMult: 1.05f, energyMult: 1.30f, civMult: 2.0f,
                turretDmgMult: 1.05f, rangeMult: 1.14f,
                hoverWater: true, nanoRepair: false,
                "Willkommen im Jahr 2120. Bitte halten Sie die Biomasse von unseren Marmor-Promenaden fern.",
                "Brücke elegant entfernt. Unsere Hover-Flotte benötigt derlei primitive Übergänge ohnehin nicht.",
                "Wie unkultiviert – eine neue Breed-Evolution. Aktivieren Sie die fokussierten Solar-Linsen.",
                "Celestial Halo im Luftraum. Beginne elegante Dekontamination aus der Stratosphäre.")
        };

        public static FactionConfig Get(FactionId id) => All[(int)id];
        public static FactionConfig Current => Get(SelectedFaction);
    }
}
