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
        public readonly bool GroundUnitsHoverWater;
        public readonly bool HasNanoSelfRepair;

        public readonly string DeployQuote;
        public readonly string BridgeBlownQuote;
        public readonly string EvolutionQuote;
        public readonly string ExperimentalQuote;

        public FactionConfig(
            FactionId id, string name, string tagline,
            string commanderName, string commanderTrait, string portraitPath,
            string bonusSummary, string expName, UnitArchetype sigExp,
            Color primary, Color secondary, Color accent,
            float hpMult, float shieldMult, float speedMult, float buildMult, float energyMult, float civMult,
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
    /// distinct tactical upgrades, visual palette, and signature Experimental unit.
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
                "+25% Panzerung & Schilde • Schweres Flächenfeuer • Starke Türme",
                "EXP Purifier Colossus",
                UnitArchetype.ExpTitanAegis,
                Palette.FactionDirectoratePrimary,
                Palette.FactionDirectorateSecondary,
                Palette.FactionDirectorateAccent,
                hpMult: 1.25f, shieldMult: 1.30f, speedMult: 0.96f, buildMult: 1.0f, energyMult: 1.0f, civMult: 1.0f,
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
                "+35% Bau-Tempo • +18% Einheiten-Speed • Automatische Nano-Selbstreparatur",
                "EXP Arachno-Kraken",
                UnitArchetype.ExpArachnoKraken,
                Palette.FactionHelixPrimary,
                Palette.FactionHelixSecondary,
                Palette.FactionHelixAccent,
                hpMult: 0.95f, shieldMult: 1.0f, speedMult: 1.18f, buildMult: 1.35f, energyMult: 1.05f, civMult: 1.0f,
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
                "Hover-Panzer (gleiten übers Wasser!) • +25% Energie • 2× Zivilisten-Bonus",
                "EXP Celestial Halo",
                UnitArchetype.ExpValkyrie,
                Palette.FactionSolarisPrimary,
                Palette.FactionSolarisSecondary,
                Palette.FactionSolarisAccent,
                hpMult: 1.05f, shieldMult: 1.20f, speedMult: 1.10f, buildMult: 1.05f, energyMult: 1.25f, civMult: 2.0f,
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
