using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Überraschungen der Breed (nur Host):
    /// - Horden-Ansturm: etwa alle 5 Minuten eine Großwelle aus Nest, Brutstätten und gefallenen Städten,
    ///   30 s vorher angekündigt. Größe wächst mit der Bedrohungsstufe.
    /// - Zwischenfälle alle 100–160 s: Zombie-Regen, Goldener Zombie, Versorgungsabwurf, Breed-Schluckauf,
    ///   Riesen-Brute-Trio.
    /// - Mutations-Effekte, die einmalig passieren (Kevin, Disco-Farben) und globale Werte (Gummihaut, Sporen-Sturm).
    /// </summary>
    public partial class MatchSimulation
    {
        private float _waveTimer = -1f;
        private bool _waveWarned;
        private float _surpriseTimer = 140f;

        /// <summary>Werte, die von aktiven Mutationen abhängen (Host und Clients, jedes Bild).</summary>
        private void ApplyEvolutionGlobals()
        {
            var evo = EvolutionManager;
            WeaponProfiles.GlobalHitPenalty = evo != null && evo.Has(EvolutionId.Gummihaut) ? 0.15f : 0f;
            UnitActor.GlobalRangeMultiplier = evo != null && evo.Has(EvolutionId.SporenSturm) ? 0.85f : 1f;
        }

        /// <summary>Einmalige Folgen einer neuen Mutation (nur Host spawnt; Clients bekommen die Zombies per Snapshot).</summary>
        private void OnEvolutionSideEffects(EvolutionInfo info)
        {
            if (IsNetworkClientOnly || HordeManager == null) return;
            switch (info.Id)
            {
                case EvolutionId.KevinDerRiese:
                    if (OriginHive.Primary != null)
                    {
                        HordeManager.SpawnSpecial(ZombieKind.Behemoth, OriginHive.Primary.transform.position + new Vector3(10f, 0f, 10f),
                            EvolutionManager, 12f, 3f, Palette.Hex("#7CFF6B"), golden: false, kevin: true);
                        PlayVoiceToAll("kevin");
                    }
                    break;
                case EvolutionId.DiscoFieber:
                    HordeManager.RecolorAll(() => Color.HSVToRGB(Random.value, 0.85f, 1f));
                    break;
            }
        }

        private void TickSurprises(float dt)
        {
            var horde = HordeManager;
            if (horde == null || horde.IsInBuildupPhase || OriginHive.Primary == null || !OriginHive.Primary.IsAlive) return;

            // 1. Horden-Ansturm
            if (_waveTimer < 0f) _waveTimer = 300f;
            _waveTimer -= dt * DifficultySettings.Current.SpawnRate;
            if (!_waveWarned && _waveTimer <= 30f)
            {
                _waveWarned = true;
                BannerToAll($"HORDEN-ANSTURM IN 30 s — Bedrohungsstufe {ZombieHordeManager.ThreatLevel}! Verteidigung bemannen!", Palette.UiDanger);
                PlayVoiceToAll("horde_wave");
            }
            if (_waveTimer <= 0f)
            {
                _waveTimer = Random.Range(260f, 340f);
                _waveWarned = false;
                LaunchHordeWave();
            }

            // 2. Zwischenfälle
            _surpriseTimer -= dt;
            if (_surpriseTimer <= 0f)
            {
                _surpriseTimer = Random.Range(100f, 160f);
                TriggerRandomSurprise();
            }
        }

        private void LaunchHordeWave()
        {
            int threat = ZombieHordeManager.ThreatLevel;
            int count = Mathf.Min(90, 15 + threat * 4);
            var sources = new System.Collections.Generic.List<Vector3> { OriginHive.Primary.transform.position };
            for (int i = 0; i < BreedStructures.Count; i++)
                if (BreedStructures[i] != null && BreedStructures[i].IsActive && BreedStructures[i].Type == BreedStructureType.Brutstaette)
                    sources.Add(BreedStructures[i].transform.position);
            for (int i = 0; i < Districts.Count; i++)
                if (Districts[i] != null && Districts[i].IsFallen) sources.Add(Districts[i].transform.position);

            for (int k = 0; k < count; k++)
            {
                Vector3 src = sources[k % sources.Count] + new Vector3(Random.Range(-12f, 12f), 0f, Random.Range(-12f, 12f));
                float r = Random.value;
                var kind = r < 0.08f && threat >= 6 ? ZombieKind.Behemoth
                    : r < 0.35f ? ZombieKind.Brute
                    : r < 0.65f ? ZombieKind.Runner
                    : ZombieKind.Walker;
                HordeManager.SpawnZombie(kind, src, EvolutionManager);
            }
            BannerToAll($"HORDEN-ANSTURM! {count} Zombies brechen hervor!", Palette.UiDanger);
        }

        private void TriggerRandomSurprise()
        {
            var horde = HordeManager;
            UnitActor victim = RandomLivingCommander();
            switch (Random.Range(0, 5))
            {
                case 0: // Zombie-Regen um einen Commander
                    if (victim == null) return;
                    int n = 8 + ZombieHordeManager.ThreatLevel;
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 off = Random.insideUnitCircle.normalized * Random.Range(45f, 70f);
                        var p = victim.transform.position + new Vector3(off.x, 0f, off.y);
                        if (!MapGrid.IsWalkableGround(p, false)) continue;
                        horde.SpawnZombie(Random.value < 0.4f ? ZombieKind.Runner : ZombieKind.Walker, p, EvolutionManager);
                    }
                    AnnounceToAll($"ZOMBIE-REGEN! Rund um Commander {victim.PlayerId + 1} fallen Zombies vom Himmel!", Palette.UiWarning);
                    break;

                case 1: // Goldener Zombie
                    horde.SpawnSpecial(ZombieKind.Runner, OriginHive.Primary.transform.position + new Vector3(8f, 0f, -8f), EvolutionManager,
                        6f, 1.3f, Palette.Hex("#FFD23F"), golden: true, kevin: false);
                    AnnounceToAll("Ein GOLDENER ZOMBIE ist aufgetaucht! Wer ihn erwischt, bekommt 500 Masse und 2500 Energie.", Palette.EnergyAccent);
                    PlayVoiceToAll("golden_zombie");
                    break;

                case 2: // Versorgungsabwurf
                    if (victim == null) return;
                    Vector2 o = Random.insideUnitCircle.normalized * 35f;
                    var drop = victim.transform.position + new Vector3(o.x, 0f, o.y);
                    if (!MapGrid.IsWalkableGround(drop, false)) drop = victim.transform.position + new Vector3(8f, 0f, 8f);
                    RegisterWreck(UnitActor.CreateWreck(drop, 3f, 400f, MapGrid));
                    VFX.CombatVfxManager.Instance?.SpawnMilestoneBurst(drop, Palette.EnergyAccent);
                    AnnounceToAll($"VERSORGUNGSABWURF bei Commander {victim.PlayerId + 1}: 400 Masse zum Einsammeln!", Palette.CivilianAccent);
                    PlayVoiceToAll("supply_drop");
                    break;

                case 3: // Breed-Schluckauf
                    horde.MakeZombiesDance(1f, 6f);
                    AnnounceToAll("Die Breed hat Schluckauf — alle Zombies zucken 6 Sekunden lang herum!", Palette.Hex("#C77DFF"));
                    break;

                default: // Riesen-Brute-Trio
                    for (int k = 0; k < 3; k++)
                        horde.SpawnSpecial(ZombieKind.Brute, OriginHive.Primary.transform.position + new Vector3(k * 5f, 0f, 6f), EvolutionManager,
                            2.5f, 1.6f, Palette.Hex("#8B1E2D"), golden: false, kevin: false);
                    AnnounceToAll("Drei RIESEN-BRUTES verlassen das Nest!", Palette.UiDanger);
                    break;
            }
        }

        private UnitActor RandomLivingCommander()
        {
            int start = Random.Range(0, ActivePlayerCount);
            for (int k = 0; k < ActivePlayerCount; k++)
            {
                var c = Commanders[(start + k) % ActivePlayerCount];
                if (c != null && c.IsAlive) return c;
            }
            return null;
        }
    }
}
