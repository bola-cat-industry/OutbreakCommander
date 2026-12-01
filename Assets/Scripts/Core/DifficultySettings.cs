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

        public DifficultyProfile(Difficulty level, string name, string summary, float zombieHp, float zombieDamage, float spawnRate,
            int maxActive, float grace, float firstEvo, float evoInterval, float evoMin, float fallenCityBoost)
        {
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
            new DifficultyProfile(Difficulty.Leicht, "LEICHT", "Zum Kennenlernen", 0.70f, 0.70f, 0.70f, 110, 210f, 420f, 330f, 210f, 0.10f),
            new DifficultyProfile(Difficulty.Normal, "NORMAL", "Ausgewogen", 1.00f, 1.00f, 1.00f, 150, 150f, 330f, 260f, 170f, 0.18f),
            new DifficultyProfile(Difficulty.Schwer, "SCHWER", "+50 % HP, mehr Wellen", 1.50f, 1.30f, 1.35f, 200, 120f, 270f, 220f, 140f, 0.25f),
            new DifficultyProfile(Difficulty.Albtraum, "ALBTRAUM", "Doppelte HP, schnelle Evolution", 2.10f, 1.60f, 1.70f, 260, 100f, 220f, 180f, 110f, 0.32f),
            new DifficultyProfile(Difficulty.Apokalypse, "APOKALYPSE", "Dreifache HP, Dauerdruck", 3.00f, 2.00f, 2.20f, 320, 75f, 180f, 150f, 90f, 0.40f)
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
