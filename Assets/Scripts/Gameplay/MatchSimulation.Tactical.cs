using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Taktische Raketen wie in Supreme Commander (nur Host):
    /// - TML-Werfer bauen Raketen auf Vorrat (max. 4). Mit Auto feuern sie selbst auf Breed-Gebäude oder dichte
    ///   Zombie-Gruppen; per Befehl (Taste N) auf einen beliebigen Punkt in 175 m.
    /// - Die Breed hat Sporen-Werfer, die taktische Sporenraketen auf eure Gebäude schießen.
    ///   Eine Taktische Raketenabwehr (TMD) in 32 m fängt sie ab (danach 5 s Nachladen).
    /// Ob abgefangen wird, steht schon beim Start fest; Clients sehen Rakete und Abwehrschuss am selben Punkt.
    /// </summary>
    public partial class MatchSimulation
    {
        public const float TacticalRange = 175f;
        public const float TacticalSplash = 12f;
        public const float TacticalDamage = 1500f;
        private const float TmdRadius = 32f;

        private float _tacticalVoiceCooldown;

        private void TickTactical(float dt)
        {
            float now = Time.time;
            if (_tacticalVoiceCooldown > 0f) _tacticalVoiceCooldown -= dt;

            // Spieler-TML mit Auto: Ziel suchen und feuern
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || !u.IsTacticalLauncher || u.IsPaused) continue;
                if (!u.AutoBuildInterceptors || u.MissileCount <= 0 || u.TacticalReadyAt > now) continue;
                if (TryPickTacticalTarget(u.transform.position, out var target))
                    LaunchTacticalFrom(u, target);
                else
                    u.TacticalReadyAt = now + 1.5f; // nicht jedes Bild suchen
            }

            // Breed-Sporen-Werfer
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s == null || !s.IsActive || s.Type != BreedStructureType.SporenWerfer) continue;
                if (s.Cooldown > 0f) { s.Cooldown -= dt; continue; }
                var target = FindBreedTacticalTarget(s.transform.position);
                if (target == null) { s.Cooldown = 3f; continue; }
                s.Cooldown = 35f;
                LaunchBreedTactical(s, target);
            }
        }

        /// <summary>Ziel für Auto-TML: zuerst Breed-Gebäude in Reichweite, sonst die dichteste Zombie-Gruppe (ab 4).</summary>
        private bool TryPickTacticalTarget(Vector3 from, out Vector3 target)
        {
            target = default;
            var structure = FindNearestBreedStructure(from, TacticalRange, FogOfWar.Active);
            if (structure != null) { target = structure.transform.position; return true; }

            var zs = HordeManager?.ActiveZombies;
            if (zs == null) return false;
            int bestCount = 3;
            float r2 = TacticalRange * TacticalRange;
            for (int i = 0; i < zs.Count; i += 2) // jede 2. reicht als Stichprobe
            {
                var z = zs[i];
                if (z.Hp <= 0f || z.IsAir) continue;
                if ((z.Position - from).sqrMagnitude > r2) continue;
                if (!FogOfWar.IsDetected(z.Position)) continue; // Nebel: nur auf gesichtete oder per Radar erfasste Gruppen
                int n = HordeManager.CountZombiesNear(z.Position, 10f);
                if (z.IsKevin || z.Kind == ZombieKind.Behemoth) n += 6;
                if (n > bestCount) { bestCount = n; target = z.Position; }
            }
            return bestCount > 3;
        }

        private void LaunchTacticalFrom(UnitActor launcher, Vector3 target)
        {
            if (!launcher.ConsumeMissile()) return;
            launcher.TacticalReadyAt = Time.time + 2.5f;
            Vector3 muzzle = launcher.transform.position + Vector3.up * 4f;
            target.y = MapGrid.SampleSurfaceY(target, MapGrid.IsNavigableWater(target)) + 0.5f;
            var profile = WeaponProfiles.Get(WeaponKind.TacticalMissile);
            float flight = Mathf.Max(profile.MinFlight, Vector3.Distance(muzzle, target) / profile.Speed);

            _projectiles.Add(new Projectile
            {
                Attacker = launcher,
                Impact = target,
                Remaining = flight,
                Damage = TacticalDamage * launcher.Faction.TurretDamageMultiplier,
                Splash = TacticalSplash,
                Hit = false, // Flächenschaden am Einschlagpunkt
                Mask = WeaponTargetMask.GroundAndWater,
                HitsStructures = true
            });
            ProjectileVfx.Instance?.Spawn(WeaponKind.TacticalMissile, muzzle, target, flight, true);
            RecordShot(launcher.UnitId, target, WeaponKind.TacticalMissile, flight, true);
            SynthAudioManager.Instance?.PlayShot(true, launcher.transform.position);
        }

        /// <summary>Befehl: alle ausgewählten TML in Reichweite feuern je eine Rakete auf den Punkt.</summary>
        private void ExecuteLaunchTacticalCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null) return;
            bool fired = false;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || u.PlayerId != pid || !u.IsTacticalLauncher || !u.IsConstructed || u.MissileCount <= 0) continue;
                if ((u.transform.position - cmd.WorldPosition).sqrMagnitude > TacticalRange * TacticalRange) continue;
                LaunchTacticalFrom(u, cmd.WorldPosition);
                fired = true;
            }
            if (fired) PlayVoiceForPlayer(pid, "tactical_launch");
            else NotifyPlayer(pid, $"Kein TML mit Rakete in Reichweite ({TacticalRange:0} m).", Palette.UiWarning);
        }

        private void PlayVoiceForPlayer(int pid, string voice)
        {
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayVoice(voice);
        }

        // ---------------- Breed: Sporen-Werfer ----------------

        private UnitActor FindBreedTacticalTarget(Vector3 from)
        {
            UnitActor best = null;
            float bestSqr = 180f * 180f;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || !u.Stats.IsBuilding || u.IsPlanned || u.Archetype == UnitArchetype.WallSegment) continue;
                float d = (u.transform.position - from).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = u; }
            }
            return best;
        }

        private void LaunchBreedTactical(BreedStructure s, UnitActor target)
        {
            Vector3 muzzle = s.MuzzlePosition;
            Vector3 aim = target.transform.position + Vector3.up;
            var profile = WeaponProfiles.Get(WeaponKind.TacticalMissile);

            // Abfangen? Erste bereite Raketenabwehr in 32 m um das Ziel
            UnitActor tmd = null;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || !u.IsTacticalDefense || u.IsPaused || u.TacticalReadyAt > Time.time) continue;
                if ((u.transform.position - aim).sqrMagnitude <= TmdRadius * TmdRadius) { tmd = u; break; }
            }

            if (tmd != null)
            {
                // Abfangpunkt in der Luft vor dem Ziel; Rakete und Abwehrschuss treffen sich dort
                Vector3 toLauncher = (muzzle - aim);
                toLauncher.y = 0f;
                Vector3 intercept = aim + toLauncher.normalized * 20f + Vector3.up * 14f;
                float flight = Mathf.Max(profile.MinFlight, Vector3.Distance(muzzle, intercept) / profile.Speed);
                tmd.TacticalReadyAt = Time.time + 5f;
                ProjectileVfx.Instance?.Spawn(WeaponKind.TacticalMissile, muzzle, intercept, flight, false, Palette.ZombieMutant);
                RecordShot(-s.Id, intercept, WeaponKind.TacticalMissile, flight, false);
                Vector3 tmdMuzzle = tmd.transform.position + Vector3.up * 3f;
                ProjectileVfx.Instance?.Spawn(WeaponKind.Flak, tmdMuzzle, intercept, flight, true);
                RecordShot(tmd.UnitId, intercept, WeaponKind.Flak, flight, true);
                NotifyPlayer(tmd.PlayerId, "Taktische Raketenabwehr hat eine Sporenrakete abgefangen.", Palette.CivilianAccent);
                return;
            }

            float t = Mathf.Max(profile.MinFlight, Vector3.Distance(muzzle, aim) / profile.Speed);
            _pendingBreedHits.Add(new PendingHit
            {
                Target = target,
                Damage = 650f * DifficultySettings.Current.ZombieDamage,
                Splash = 6f,
                Impact = aim,
                Remaining = t
            });
            ProjectileVfx.Instance?.Spawn(WeaponKind.TacticalMissile, muzzle, aim, t, true, Palette.ZombieMutant);
            RecordShot(-s.Id, aim, WeaponKind.TacticalMissile, t, true);
            if (_tacticalVoiceCooldown <= 0f)
            {
                _tacticalVoiceCooldown = 45f;
                PlayVoiceToAll("tactical_incoming");
                AnnounceToAll($"Sporenrakete im Anflug auf Commander {target.PlayerId + 1}! Taktische Raketenabwehr (T2) schützt.", Palette.UiDanger);
            }
        }
    }
}
