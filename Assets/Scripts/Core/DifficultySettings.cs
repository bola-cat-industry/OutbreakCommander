namespace OutbreakCommander.Core
{
    public enum Difficulty
    {
        Leicht = 0,
        Normal = 1,
        Schwer = 2,
        Albtraum = 3,
        Apokalypse = 4
    }

    /// <summary>
    /// Zombie-Einstellungen je Schwierigkeitsstufe. Der Host (bzw. Solo-Spieler) wählt sie im Titelbildschirm;
    /// im Koop wird sie beim Match-Start an alle Clients geschickt.
    /// </summary>
    public readonly struct DifficultyProfile
    {
        public readonly Difficulty Level;
        public readonly string Name;
        public readonly string Summary;
        /// <summary>Multiplikator auf Zombie-Lebenspunkte.</summary>
        public readonly float ZombieHp;
        /// <summary>Multiplikator auf Zombie-Schaden.</summary>
        public readonly float ZombieDamage;
        /// <summary>Multiplikator auf die Spawn-Geschwindigkeit der Nester.</summary>
        public readonly float SpawnRate;
        /// <summary>Höchstzahl gleichzeitig aktiver Zombies.</summary>
        public readonly int MaxActiveZombies;
        /// <summary>Aufbauphase ohne Angriffswellen (Sekunden).</summary>
        public readonly float BuildupGrace;
        /// <summary>Erste Breed-Evolution nach so vielen Sekunden.</summary>
        public readonly float FirstEvolution;
        /// <summary>Abstand zwischen Evolutionen (Sekunden), sinkt pro Evolution leicht bis zum Minimum.</summary>
        public readonly float EvolutionInterval;
        public readonly float EvolutionMinInterval;
        /// <summary>Stärke-Bonus der Breed pro überrannter Stadt (0,2 = +20 % HP, Schaden und Nachschub).</summary>
        public readonly float FallenCityBoost;
        /// <summary>Alle so viele Sekunden setzt die Breed ein neues Gebäude (Brutstätte, Flak, Turm, Anti-Nuke).</summary>
        public readonly float BreedBuildInterval;
        /// <summary>Höchstzahl gleichzeitiger Breed-Gebäude.</summary>
        public readonly int BreedMaxStructures;

        public DifficultyProfile(Difficulty level, string name, string summary, float zombieHp, float zombieDamage, float spawnRate,
            int maxActive, float grace, float firstEvo, float evoInterval, float evoMin, float fallenCityBoost,
            float breedBuildInterval, int breedMaxStructures)
        {
            BreedBuildInterval = breedBuildInterval;
            BreedMaxStructures = breedMaxStructures;
            Level = level;
            Name = name;
            Summary = summary;
            ZombieHp = zombieHp;
            ZombieDamage = zombieDamage;
            SpawnRate = spawnRate;
            MaxActiveZombies = maxActive;
            BuildupGrace = grace;
            FirstEvolution = firstEvo;
            EvolutionInterval = evoInterval;
            EvolutionMinInterval = evoMin;
            FallenCityBoost = fallenCityBoost;
        }
    }

    public static class DifficultySettings
    {
        public static readonly DifficultyProfile[] All =
        {
            // Werte deutlich angehoben (v8.6): Zombies sind auf jeder Stufe stärker, die Breed baut eigene Gebäude
            new DifficultyProfile(Difficulty.Leicht, "LEICHT", "Zum Kennenlernen", 0.90f, 0.85f, 0.90f, 130, 210f, 420f, 330f, 210f, 0.12f, 160f, 6),
            new DifficultyProfile(Difficulty.Normal, "NORMAL", "Fordernd", 1.40f, 1.30f, 1.30f, 180, 150f, 330f, 260f, 170f, 0.20f, 120f, 10),
            new DifficultyProfile(Difficulty.Schwer, "SCHWER", "Doppelte HP, viele Wellen", 2.00f, 1.70f, 1.70f, 240, 120f, 270f, 220f, 140f, 0.28f, 90f, 14),
            new DifficultyProfile(Difficulty.Albtraum, "ALBTRAUM", "Fast 3× HP, Breed baut schnell", 2.80f, 2.10f, 2.10f, 300, 100f, 220f, 180f, 110f, 0.35f, 70f, 18),
            new DifficultyProfile(Difficulty.Apokalypse, "APOKALYPSE", "4× HP, Dauerdruck", 4.00f, 2.70f, 2.60f, 360, 75f, 180f, 150f, 90f, 0.45f, 55f, 24)
        };

        /// <summary>Aktuelle Stufe. Wird im Titel gewählt und beim Match-Start festgeschrieben.</summary>
        public static Difficulty Selected { get; set; } = Difficulty.Normal;

        public static DifficultyProfile Current => Get(Selected);

        public static DifficultyProfile Get(Difficulty d)
        {
            int i = (int)d;
            if (i < 0) i = 0;
            if (i >= All.Length) i = All.Length - 1;
            return All[i];
        }
    }
}
