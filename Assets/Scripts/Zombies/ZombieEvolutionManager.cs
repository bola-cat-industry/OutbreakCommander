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
        RedApexCatastrophe = 3,
        /// <summary>Kurios/überraschend (teils sogar gut für die Spieler).</summary>
        PurpleOddity = 4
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
        SporeMeteors,
        ShieldLeeches,
        ApexBehemoths,
        // v8.7: überraschende und witzige Mutationen (Werte < 31, da als Bitmaske übertragen)
        DiscoFieber,
        KamikazeKriecher,
        Riesenwuchs,
        Zellteilung,
        Regeneration,
        Panzerschnecken,
        MasseFresser,
        EnergieVampire,
        GeisterHorde,
        FauleZombies,
        ZombieTanz,
        Gummihaut,
        KonfettiTod,
        KevinDerRiese,
        SprinterSaison,
        Abrissbirne,
        Brutpflege,
        SporenSturm,
        RueckkehrDerToten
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
    /// Extreme Random Evolution Engine for "The Breed" (single Zombie faction with wild random mutations).
    /// Infected civilians accelerate mutation intervals; Bio-Radar reveals upcoming mutations early.
    /// </summary>
    public class ZombieEvolutionManager : MonoBehaviour
    {
        public static readonly EvolutionInfo[] Catalog =
        {
            new EvolutionInfo(EvolutionId.ChitinArmor, EvolutionSeverity.YellowAdaptation, "Chitin-Panzerung", "+40% Zombie-HP & gehärtete Haut"),
            new EvolutionInfo(EvolutionId.FrenzyAdrenaline, EvolutionSeverity.YellowAdaptation, "Hyper-Sprint", "+25% Tempo für den gesamten Schwarm"),
            new EvolutionInfo(EvolutionId.SwarmSurge, EvolutionSeverity.YellowAdaptation, "Biomasse-Brutschub", "+45% schnellere Schwarm-Geburten"),

            new EvolutionInfo(EvolutionId.AcidSpitters, EvolutionSeverity.OrangeMutation, "Säure-Artillerie", "Zombies beschießen Türme & Schiffe aus der Distanz"),
            new EvolutionInfo(EvolutionId.AmphibiousStrain, EvolutionSeverity.OrangeMutation, "Tiefsee-Kraken", "Zombies durchqueren Ozeane trotz gesprengter Brücken!"),
            new EvolutionInfo(EvolutionId.SporeShroud, EvolutionSeverity.OrangeMutation, "Sporen-Nebel", "Toxischer Nebel senkt Energie-Ertrag um 15%"),

            new EvolutionInfo(EvolutionId.WingedFlyers, EvolutionSeverity.RedApexCatastrophe, "Himmels-Kreischer", "Flug-Mutanten überqueren Meere & Mauern!"),
            new EvolutionInfo(EvolutionId.EmpShriekers, EvolutionSeverity.RedApexCatastrophe, "EMP-Entladung", "Schwere Mutanten legen Schilde & Türme bei Tod lahm"),
            new EvolutionInfo(EvolutionId.SporeMeteors, EvolutionSeverity.RedApexCatastrophe, "Sporen-Meteoriten", "Das Nest feuert Bio-Kapseln direkt auf deine Inseln!"),
            new EvolutionInfo(EvolutionId.ShieldLeeches, EvolutionSeverity.RedApexCatastrophe, "Schild-Fresser", "Mutanten verursachen doppelten Schaden an Energieschilden"),
            new EvolutionInfo(EvolutionId.ApexBehemoths, EvolutionSeverity.RedApexCatastrophe, "Patient-Omega-Leviathan", "Haushohe Kaiju-Mutanten steigen aus dem Nest!"),

            new EvolutionInfo(EvolutionId.DiscoFieber, EvolutionSeverity.PurpleOddity, "Disco-Fieber", "Die Horde leuchtet bunt und tanzt +15 % schneller an"),
            new EvolutionInfo(EvolutionId.KamikazeKriecher, EvolutionSeverity.OrangeMutation, "Kamikaze-Kriecher", "Kleine Zombies explodieren beim Tod"),
            new EvolutionInfo(EvolutionId.Riesenwuchs, EvolutionSeverity.OrangeMutation, "Riesenwuchs", "Jeder 5. Zombie ist ein Riese (2,5× HP)"),
            new EvolutionInfo(EvolutionId.Zellteilung, EvolutionSeverity.OrangeMutation, "Zellteilung", "Brutes zerfallen beim Tod in 3 Läufer"),
            new EvolutionInfo(EvolutionId.Regeneration, EvolutionSeverity.YellowAdaptation, "Regeneration", "Zombies heilen sich langsam selbst"),
            new EvolutionInfo(EvolutionId.Panzerschnecken, EvolutionSeverity.YellowAdaptation, "Panzerschnecken", "+70 % HP, aber 25 % langsamer"),
            new EvolutionInfo(EvolutionId.MasseFresser, EvolutionSeverity.OrangeMutation, "Masse-Fresser", "Treffer fressen Masse aus euren Speichern"),
            new EvolutionInfo(EvolutionId.EnergieVampire, EvolutionSeverity.OrangeMutation, "Energie-Vampire", "Treffer saugen Energie ab"),
            new EvolutionInfo(EvolutionId.GeisterHorde, EvolutionSeverity.RedApexCatastrophe, "Geister-Horde", "Zombies verschwinden von Minimap und Icons"),
            new EvolutionInfo(EvolutionId.FauleZombies, EvolutionSeverity.PurpleOddity, "Faule Zombies", "Glück gehabt: die Horde schlurft 20 % langsamer"),
            new EvolutionInfo(EvolutionId.ZombieTanz, EvolutionSeverity.PurpleOddity, "Zombie-Tanz", "Regelmäßig bleibt ein Teil der Horde stehen und tanzt"),
            new EvolutionInfo(EvolutionId.Gummihaut, EvolutionSeverity.YellowAdaptation, "Gummihaut", "15 % eurer Schüsse prallen ab"),
            new EvolutionInfo(EvolutionId.KonfettiTod, EvolutionSeverity.PurpleOddity, "Konfetti-Tod", "Zombies platzen in buntem Konfetti (völlig harmlos)"),
            new EvolutionInfo(EvolutionId.KevinDerRiese, EvolutionSeverity.RedApexCatastrophe, "Kevin, der Riesenzombie", "Ein einzelner, gewaltiger Zombie namens Kevin erscheint"),
            new EvolutionInfo(EvolutionId.SprinterSaison, EvolutionSeverity.YellowAdaptation, "Sprinter-Saison", "Läufer rennen 60 % schneller"),
            new EvolutionInfo(EvolutionId.Abrissbirne, EvolutionSeverity.OrangeMutation, "Abrissbirne", "Doppelter Schaden gegen Gebäude"),
            new EvolutionInfo(EvolutionId.Brutpflege, EvolutionSeverity.OrangeMutation, "Brutpflege", "Brutstätten werfen doppelt so schnell aus"),
            new EvolutionInfo(EvolutionId.SporenSturm, EvolutionSeverity.YellowAdaptation, "Sporen-Sturm", "Eure Waffenreichweite sinkt um 15 %"),
            new EvolutionInfo(EvolutionId.RueckkehrDerToten, EvolutionSeverity.RedApexCatastrophe, "Rückkehr der Toten", "Jeder 4. getötete Zombie steht wieder auf")
        };

        // Takt kommt aus der Schwierigkeitsstufe (vorher alle 95 s, durch Infektionen oft noch schneller)
        public float TimeUntilNextEvolution { get; private set; }
        public float BiomassCollected { get; private set; }
        public EvolutionInfo? UpcomingEvolution { get; private set; }

        private readonly List<EvolutionInfo> _active = new List<EvolutionInfo>();
        private readonly HashSet<EvolutionId> _activeSet = new HashSet<EvolutionId>();

        public IReadOnlyList<EvolutionInfo> ActiveEvolutions => _active;

        public event Action<EvolutionInfo> EvolutionTriggered;
        /// <summary>60 s vor der nächsten Mutation (nur Host).</summary>
        public event Action<EvolutionInfo> EvolutionWarning;
        public const float WarningSeconds = 60f;
        private bool _warned;

        public void Initialize()
        {
            _active.Clear();
            _activeSet.Clear();
            BiomassCollected = 0f;
            _warned = false;
            TimeUntilNextEvolution = OutbreakCommander.Core.DifficultySettings.Current.FirstEvolution;
            RollNextUpcoming();
        }

        public bool Has(EvolutionId id) => _activeSet.Contains(id);

        public float HpMultiplier => (Has(EvolutionId.ChitinArmor) ? 1.40f : 1f) * (Has(EvolutionId.Panzerschnecken) ? 1.70f : 1f);
        public float SpeedMultiplier => (Has(EvolutionId.FrenzyAdrenaline) ? 1.25f : 1f)
            * (Has(EvolutionId.DiscoFieber) ? 1.15f : 1f)
            * (Has(EvolutionId.Panzerschnecken) ? 0.75f : 1f)
            * (Has(EvolutionId.FauleZombies) ? 0.80f : 1f);
        public float SpawnRateMultiplier => Has(EvolutionId.SwarmSurge) ? 1.45f : 1f;
        public float EnergyDampenMultiplier => Has(EvolutionId.SporeShroud) ? 0.85f : 1f;

        public void AddInfectionBiomass(int infectedCivilians)
        {
            BiomassCollected += infectedCivilians;
            // Infektionen beschleunigen die nächste Evolution nur leicht, höchstens bis 60 s vorher
            TimeUntilNextEvolution = Mathf.Max(Mathf.Min(TimeUntilNextEvolution, 60f), TimeUntilNextEvolution - infectedCivilians * 0.2f);
        }

        public void TickEvolution(float dt)
        {
            if (!UpcomingEvolution.HasValue) return;

            float before = TimeUntilNextEvolution;
            TimeUntilNextEvolution -= dt;
            if (!_warned && before > 0f && TimeUntilNextEvolution <= WarningSeconds)
            {
                _warned = true;
                EvolutionWarning?.Invoke(UpcomingEvolution.Value);
            }
            if (TimeUntilNextEvolution <= 0f)
            {
                _warned = false;
                TriggerEvolution(UpcomingEvolution.Value);
                var diff = OutbreakCommander.Core.DifficultySettings.Current;
                TimeUntilNextEvolution = Mathf.Max(diff.EvolutionMinInterval, diff.EvolutionInterval - _active.Count * 10f);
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

            EvolutionSeverity maxSeverity = count < 1
                ? EvolutionSeverity.OrangeMutation
                : EvolutionSeverity.RedApexCatastrophe;

            for (int i = 0; i < Catalog.Length; i++)
            {
                var item = Catalog[i];
                if (_activeSet.Contains(item.Id)) continue;
                if (item.Severity <= maxSeverity || item.Severity == EvolutionSeverity.PurpleOddity)
                    candidates.Add(item);
            }

            if (candidates.Count == 0)
            {
                UpcomingEvolution = null;
                return;
            }

            UpcomingEvolution = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        public int GetActiveMask()
        {
            int mask = 0;
            for (int i = 0; i < _active.Count; i++)
                mask |= (1 << (int)_active[i].Id);
            return mask;
        }

        public int GetUpcomingCatalogIndex()
        {
            if (!UpcomingEvolution.HasValue) return -1;
            var id = UpcomingEvolution.Value.Id;
            for (int i = 0; i < Catalog.Length; i++)
                if (Catalog[i].Id == id) return i;
            return -1;
        }

        public void ApplyNetworkSnapshot(int activeMask, float timeUntilNext, int upcomingIdx)
        {
            TimeUntilNextEvolution = timeUntilNext;
            UpcomingEvolution = (upcomingIdx >= 0 && upcomingIdx < Catalog.Length) ? Catalog[upcomingIdx] : (EvolutionInfo?)null;
            for (int i = 0; i < Catalog.Length; i++)
            {
                var info = Catalog[i];
                if ((activeMask & (1 << (int)info.Id)) != 0 && _activeSet.Add(info.Id))
                {
                    _active.Add(info);
                    SynthAudioManager.Instance?.PlayEvolutionAlert();
                    EvolutionTriggered?.Invoke(info);
                }
            }
        }
    }
}
