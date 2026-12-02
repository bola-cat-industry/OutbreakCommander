using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Spielbeender der Breed (nur Host):
    /// - Sporen-Silo: lädt eine eigene Sporen-Nuke (Leicht 330 s … Apokalypse 210 s), warnt 60 s vorher,
    ///   startet dann vom Silo. Mehrere Silos = mehrere Nukes. Gegenmittel: Strategische Raketenabwehr.
    /// - Sporen-Kanone: schwere Säure-Artillerie, erreicht die ganze Karte, beschießt bevorzugt Gebäude.
    /// Beide brauchen 100/120 s zum Wachsen und werden laut angekündigt – genug Zeit für einen Gegenschlag.
    /// Freischaltung und Anzahl hängen von Spielzeit, Schwierigkeit und Bedrohungsstufe ab.
    /// </summary>
    public partial class MatchSimulation
    {
        private float _kanoneAnnounceCooldown;

        /// <summary>Fluggeschwindigkeit der Spielbeender-Granaten (m/s): quer über die Karte etwa 10 s.</summary>
        private const float GameEnderShellSpeed = 140f;

        private static float SiloChargeSeconds => 330f - 30f * (int)DifficultySettings.Selected;
        private static float SiloUnlockSeconds => 1080f - 120f * (int)DifficultySettings.Selected;   // Leicht 18 min … Apokalypse 10 min
        private static float KanoneUnlockSeconds => 1200f - 120f * (int)DifficultySettings.Selected; // Leicht 20 min … Apokalypse 12 min

        private static int MaxSilos(float elapsed)
        {
            if (elapsed < SiloUnlockSeconds) return 0;
            return Mathf.Min(5, 1 + (int)DifficultySettings.Selected / 2 + ZombieHordeManager.ThreatLevel / 8);
        }

        private static int MaxKanonen(float elapsed)
        {
            if (elapsed < KanoneUnlockSeconds) return 0;
            return Mathf.Min(3, 1 + (int)DifficultySettings.Selected / 2 + ZombieHordeManager.ThreatLevel / 12);
        }

        /// <summary>Soll als Nächstes ein Spielbeender wachsen? Sonst null.</summary>
        private BreedStructureType? ChooseGameEnder()
        {
            float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
            bool wantSilo = CountBreed(BreedStructureType.SporenSilo) < MaxSilos(elapsed);
            bool wantKanone = CountBreed(BreedStructureType.SporenKanone) < MaxKanonen(elapsed);
            if (wantSilo && wantKanone) return Random.value < 0.5f ? BreedStructureType.SporenSilo : BreedStructureType.SporenKanone;
            if (wantSilo && Random.value < 0.55f) return BreedStructureType.SporenSilo;
            if (wantKanone && Random.value < 0.55f) return BreedStructureType.SporenKanone;
            return null;
        }

        private void TickGameEnder(BreedStructure s, float dt)
        {
            switch (s.Type)
            {
                case BreedStructureType.SporenSilo: TickSporenSilo(s, dt); break;
                case BreedStructureType.SporenKanone: TickSporenKanone(s, dt); break;
            }
        }

        private void TickSporenSilo(BreedStructure s, float dt)
        {
            float charge = SiloChargeSeconds;
            float before = s.NukeRecharge;
            s.NukeRecharge += dt;
            if (before < charge - 60f && s.NukeRecharge >= charge - 60f)
            {
                BannerToAll("SPOREN-SILO LÄDT — NUKE-START IN 60 s! Silo zerstören oder Anti-Nuke bauen!", Palette.UiDanger);
                PlayVoiceToAll("breed_nuke_warning");
            }
            if (s.NukeRecharge < charge) return;
            s.NukeRecharge = 0f;
            var smm = StrategicMissileManager.Instance;
            if (smm == null) return;
            smm.LaunchBreedSporeNukeFrom(s.MuzzlePosition, StrategicMissileManager.PickBreedNukeTarget(this));
        }

        private void TickSporenKanone(BreedStructure s, float dt)
        {
            if (_kanoneAnnounceCooldown > 0f) _kanoneAnnounceCooldown -= dt;
            if (s.Cooldown > 0f) { s.Cooldown -= dt; return; }

            UnitActor target = FindKanoneTarget(s.transform.position);
            if (target == null) { s.Cooldown = 2f; return; }

            var diff = DifficultySettings.Current;
            s.Cooldown = Mathf.Lerp(9f, 5f, (int)DifficultySettings.Selected / 4f);
            s.AimAt(target.transform.position);

            // Streuung wie echte Fernartillerie: ~2 % der Entfernung, höchstens 14 m (sonst trifft sie kartenweit kaum)
            Vector3 muzzle = s.MuzzlePosition;
            float dist = Vector3.Distance(muzzle, target.transform.position);
            Vector2 scatter = Random.insideUnitCircle * Mathf.Min(dist * 0.02f, 14f);
            Vector3 aim = target.transform.position + new Vector3(scatter.x, 0f, scatter.y);
            aim.y = MapGrid.SampleSurfaceY(aim, MapGrid.IsNavigableWater(aim)) + 0.5f;
            float flight = Mathf.Max(2.5f, dist / GameEnderShellSpeed);

            _pendingBreedHits.Add(new PendingHit
            {
                Target = null,
                Damage = 900f * diff.ZombieDamage,
                Splash = 11f,
                Impact = aim,
                Remaining = flight
            });
            ProjectileVfx.Instance?.Spawn(WeaponKind.Artillery, muzzle, aim, flight, true, Palette.ZombieMutant);
            RecordShot(-s.Id, aim, WeaponKind.Artillery, flight, true);

            if (_kanoneAnnounceCooldown <= 0f)
            {
                _kanoneAnnounceCooldown = 90f;
                AnnounceToAll($"Die SPOREN-KANONE beschießt die Basis von Commander {target.PlayerId + 1}! Sie erreicht die ganze Karte – zerstört sie!", Palette.UiDanger);
            }
        }

        /// <summary>Gebäude zuerst (Wirtschaft treffen), sonst jede Einheit in Reichweite. Zufällig unter den Kandidaten.</summary>
        private UnitActor FindKanoneTarget(Vector3 from)
        {
            float r2 = BreedStructure.KanoneRange * BreedStructure.KanoneRange;
            UnitActor pickBuilding = null, pickUnit = null;
            int nb = 0, nu = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || u.IsPlanned || u.Stats.IsAir) continue;
                if ((u.transform.position - from).sqrMagnitude > r2) continue;
                if (u.Stats.IsBuilding && u.Archetype != UnitArchetype.WallSegment)
                {
                    nb++;
                    if (Random.Range(0, nb) == 0) pickBuilding = u; // Reservoir-Auswahl
                }
                else
                {
                    nu++;
                    if (Random.Range(0, nu) == 0) pickUnit = u;
                }
            }
            return pickBuilding ?? pickUnit;
        }
    }
}
