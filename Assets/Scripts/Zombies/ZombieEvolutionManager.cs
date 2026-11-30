using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;

namespace OutbreakCommander.Zombies
{
    public enum EvolutionSeverity
    {
        YellowAdaptation = 1,
        OrangeMutation = 2,
        RedApexCatastrophe = 3
    }

    public enum EvolutionId
    {
        ChitinArmor,
        FrenzyAdrenaline,
        SwarmSurge,
        AcidSpitters,
        AmphibiousStrain,
        SporeShroud,
        WingedFlyers,
        EmpShriekers,
        ApexBehemoths
    }

    public readonly struct EvolutionInfo
    {
        public readonly EvolutionId Id;
        public readonly EvolutionSeverity Severity;
        public readonly string Title;
        public readonly string Description;

        public EvolutionInfo(EvolutionId id, EvolutionSeverity severity, string title, string description)
        {
            Id = id;
            Severity = severity;
            Title = title;
            Description = description;
        }
    }

    /// <summary>
    /// Random Zombie Evolution Engine: periodically rolls unpredictable mutations across 3 severity tiers
    /// (Yellow / Orange / Red). Infected city civilians feed Biomass that accelerates upcoming mutations!
    /// Bio-Scanner structures reveal the next mutation early so players can counter-build.
    /// </summary>
    public class ZombieEvolutionManager : MonoBehaviour
    {
        public static readonly EvolutionInfo[] Catalog =
        {
            new EvolutionInfo(EvolutionId.ChitinArmor, EvolutionSeverity.YellowAdaptation, "Chitin Armor", "+35% Zombie HP & tougher hides"),
            new EvolutionInfo(EvolutionId.FrenzyAdrenaline, EvolutionSeverity.YellowAdaptation, "Frenzy Adrenaline", "+22% Horde movement speed"),
            new EvolutionInfo(EvolutionId.SwarmSurge, EvolutionSeverity.YellowAdaptation, "Swarm Surge", "+40% faster Hive spawn rate"),

            new EvolutionInfo(EvolutionId.AcidSpitters, EvolutionSeverity.OrangeMutation, "Acid Spitters", "Zombies spit corrosive acid at range"),
            new EvolutionInfo(EvolutionId.AmphibiousStrain, EvolutionSeverity.OrangeMutation, "Amphibious Strain", "Zombies swim across rivers despite blown bridges"),
            new EvolutionInfo(EvolutionId.SporeShroud, EvolutionSeverity.OrangeMutation, "Spore Shroud", "Toxic mist dampens Energy output by 15%"),

            new EvolutionInfo(EvolutionId.WingedFlyers, EvolutionSeverity.RedApexCatastrophe, "Winged Flyers", "Airborne mutants fly over walls & rivers"),
            new EvolutionInfo(EvolutionId.EmpShriekers, EvolutionSeverity.RedApexCatastrophe, "EMP Shriekers", "Heavy zombies disrupt shields & turrets on death"),
            new EvolutionInfo(EvolutionId.ApexBehemoths, EvolutionSeverity.RedApexCatastrophe, "Apex Behemoths", "Colossal T3-grade juggernauts emerge from the Hive")
        };

        public float EvolutionIntervalSeconds = 75f;
        public float TimeUntilNextEvolution { get; private set; }
        public float BiomassCollected { get; private set; }
        public EvolutionInfo? UpcomingEvolution { get; private set; }

        private readonly List<EvolutionInfo> _active = new List<EvolutionInfo>();
        private readonly HashSet<EvolutionId> _activeSet = new HashSet<EvolutionId>();

        public IReadOnlyList<EvolutionInfo> ActiveEvolutions => _active;

        public event Action<EvolutionInfo> EvolutionTriggered;

        public void Initialize()
        {
            _active.Clear();
            _activeSet.Clear();
            BiomassCollected = 0f;
            TimeUntilNextEvolution = EvolutionIntervalSeconds;
            RollNextUpcoming();
        }

        public bool Has(EvolutionId id) => _activeSet.Contains(id);

        public float HpMultiplier => Has(EvolutionId.ChitinArmor) ? 1.35f : 1f;
        public float SpeedMultiplier => Has(EvolutionId.FrenzyAdrenaline) ? 1.22f : 1f;
        public float SpawnRateMultiplier => Has(EvolutionId.SwarmSurge) ? 1.40f : 1f;
        public float EnergyDampenMultiplier => Has(EvolutionId.SporeShroud) ? 0.85f : 1f;

        public void AddInfectionBiomass(int infectedCivilians)
        {
            BiomassCollected += infectedCivilians;
            // Every infected civilian shaves 0.65 seconds off the next random evolution!
            TimeUntilNextEvolution = Mathf.Max(2f, TimeUntilNextEvolution - infectedCivilians * 0.65f);
        }

        public void TickEvolution(float dt)
        {
            if (!UpcomingEvolution.HasValue) return;

            TimeUntilNextEvolution -= dt;
            if (TimeUntilNextEvolution <= 0f)
            {
                TriggerEvolution(UpcomingEvolution.Value);
                TimeUntilNextEvolution = Mathf.Max(45f, EvolutionIntervalSeconds - _active.Count * 4f);
                RollNextUpcoming();
            }
        }

        public void ForceTriggerNextEvolution()
        {
            if (UpcomingEvolution.HasValue)
            {
                TimeUntilNextEvolution = 0f;
                TickEvolution(0.01f);
            }
        }

        private void TriggerEvolution(EvolutionInfo info)
        {
            if (_activeSet.Add(info.Id))
            {
                _active.Add(info);
                SynthAudioManager.Instance?.PlayEvolutionAlert();
                EvolutionTriggered?.Invoke(info);
            }
        }

        private void RollNextUpcoming()
        {
            var candidates = new List<EvolutionInfo>();
            int count = _active.Count;

            // Early game favors Yellow/Orange; later mutations unlock Red Apex Catastrophes randomly!
            EvolutionSeverity maxSeverity = count < 1
                ? EvolutionSeverity.OrangeMutation
                : EvolutionSeverity.RedApexCatastrophe;

            for (int i = 0; i < Catalog.Length; i++)
            {
                var item = Catalog[i];
                if (_activeSet.Contains(item.Id)) continue;
                if (item.Severity <= maxSeverity)
                    candidates.Add(item);
            }

            if (candidates.Count == 0)
            {
                UpcomingEvolution = null;
                return;
            }

            UpcomingEvolution = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
    }
}
