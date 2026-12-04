using System.Collections.Generic;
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
    /// Geschosse (nur Host): Beim Abfeuern wird ausgewürfelt, ob getroffen wird. Der Schaden fällt erst beim
    /// Einschlag nach der Flugzeit. Fehlschüsse landen daneben; Flächenwaffen treffen dort trotzdem, was steht.
    /// Jeder Schuss wird als Ereignis gesammelt und an die Clients geschickt (nur fürs Aussehen).
    /// </summary>
    public partial class MatchSimulation
    {
        private struct Projectile
        {
            public UnitActor Attacker;
            public ZombieEntity Target;
            public OriginHive Hive;
            public BreedStructure Structure;
            public Vector3 Impact;
            public float Remaining;
            public float Damage;
            public float Splash;
            public bool Hit;
            public WeaponTargetMask Mask;
            /// <summary>Flächenschaden trifft auch Breed-Gebäude und Nester (taktische Raketen).</summary>
            public bool HitsStructures;
        }

        /// <summary>Schuss-Ereignis für die Clients (Schütze, Einschlag, Waffe, Flugzeit, Treffer).</summary>
        public struct ShotEvent
        {
            public int ShooterId;
            public Vector3 Impact;
            public WeaponKind Kind;
            public float Flight;
            public bool Hit;
        }

        private readonly List<Projectile> _projectiles = new List<Projectile>(256);
        private readonly List<ShotEvent> _pendingShotEvents = new List<ShotEvent>(256);

        /// <summary>Gesammelte Schüsse seit dem letzten Netzwerk-Snapshot; der Bridge leert die Liste.</summary>
        public List<ShotEvent> PendingShotEvents => _pendingShotEvents;

        private void FireProjectile(UnitActor u, ZombieEntity zombie, OriginHive hive, Vector3 aimPos, WeaponTargetMask mask, BreedStructure structure = null)
        {
            var kind = WeaponProfiles.KindOf(u.Archetype, u.Stats);
            var profile = WeaponProfiles.Get(kind);
            Vector3 muzzle = u.GetMuzzlePosition();
            float dist = Vector3.Distance(muzzle, aimPos);

            bool hit = hive != null || structure != null || Random.value < WeaponProfiles.HitChance(kind, zombie.Kind);
            Vector3 impact = aimPos;
            if (!hit)
            {
                float spread = profile.Spread + dist * profile.SpreadPerMeter;
                Vector2 off = Random.insideUnitCircle.normalized * Random.Range(1.2f, Mathf.Max(1.3f, spread));
                impact = new Vector3(aimPos.x + off.x, 0f, aimPos.z + off.y);
                impact.y = MapGrid.SampleSurfaceY(impact, true) + 0.3f;
            }

            float speed = UnitDefinitions.IsGameEnder(u.Archetype) && profile.Speed > 0f ? Mathf.Max(profile.Speed, GameEnderShellSpeed) : profile.Speed;
            float flight = speed <= 0f ? 0f : Mathf.Max(profile.MinFlight, dist / speed);
            float splash = u.EffectiveSplashRadius;
            var p = new Projectile
            {
                Attacker = u,
                Target = zombie,
                Hive = hive,
                Structure = structure,
                Impact = impact,
                Remaining = flight,
                Damage = u.EffectiveAttackDamage * WeaponProfiles.DamageScale(kind, splash),
                Splash = splash,
                Hit = hit,
                Mask = mask
            };

            if (flight <= 0f) ResolveProjectile(p);
            else _projectiles.Add(p);

            Color? tint = u.Stats.IsExperimental ? u.Faction.AccentColor : (Color?)null;
            ProjectileVfx.Instance?.Spawn(kind, muzzle, impact, flight, hit, tint);
            RecordShot(u.UnitId, impact, kind, flight, hit);
            SynthAudioManager.Instance?.PlayShot(u.Stats.TechTier >= 3 || kind == WeaponKind.Artillery, u.transform.position);
        }

        public void RecordShot(int shooterId, Vector3 impact, WeaponKind kind, float flight, bool hit)
        {
            if (ActivePlayerCount <= 1 || _pendingShotEvents.Count >= 400) return; // solo: kein Netzwerk
            _pendingShotEvents.Add(new ShotEvent { ShooterId = shooterId, Impact = impact, Kind = kind, Flight = flight, Hit = hit });
        }

        private void TickProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Remaining -= dt;
                if (p.Remaining > 0f)
                {
                    _projectiles[i] = p;
                    continue;
                }
                _projectiles.RemoveAt(i);
                ResolveProjectile(p);
            }
        }

        private void ResolveProjectile(Projectile p)
        {
            var horde = HordeManager;
            UnitActor attacker = p.Attacker != null && p.Attacker.IsAlive ? p.Attacker : null;

            if (p.Structure != null)
            {
                if (!p.Structure.IsAlive) return;
                p.Structure.TakeDamage(p.Damage);
                if (!p.Structure.IsAlive) OnBreedStructureDestroyed(p.Structure);
                return;
            }

            if (p.Hive != null)
            {
                if (!p.Hive.IsAlive) return;
                p.Hive.TakeDamage(p.Damage);
                if (p.Splash > 0.5f) horde?.ApplySplashDamage(p.Hive.transform.position, p.Splash, p.Damage * 0.6f, EvolutionManager, Units, attacker);
                return;
            }
            if (horde == null) return;

            if (p.Hit && p.Target != null && p.Target.Hp > 0f)
            {
                if (p.Splash > 0.5f) horde.ApplySplashDamage(p.Target.Position, p.Splash, p.Damage, EvolutionManager, Units, attacker);
                else horde.DamageZombie(p.Target, p.Damage, EvolutionManager, Units, attacker);
                return;
            }

            if (p.HitsStructures)
            {
                float r2 = p.Splash * p.Splash;
                for (int i = 0; i < BreedStructures.Count; i++)
                {
                    var s = BreedStructures[i];
                    if (s == null || !s.IsAlive) continue;
                    if ((s.transform.position - p.Impact).sqrMagnitude <= r2 + s.Radius * s.Radius)
                    {
                        s.TakeDamage(p.Damage);
                        if (!s.IsAlive) OnBreedStructureDestroyed(s);
                    }
                }
                for (int i = 0; i < Hives.Count; i++)
                    if (Hives[i] != null && Hives[i].IsAlive && (Hives[i].transform.position - p.Impact).sqrMagnitude <= r2 * 1.5f)
                        Hives[i].TakeDamage(p.Damage * 0.5f);
            }

            // Fehlschuss oder Ziel schon tot: am Einschlagort zählt, was dort steht
            if (p.Splash > 0.5f)
            {
                horde.ApplySplashDamage(p.Impact, p.Splash, p.Damage, EvolutionManager, Units, attacker);
            }
            else
            {
                var lucky = horde.FindNearestZombie(p.Impact, 1.1f, p.Mask, MapGrid);
                if (lucky != null) horde.DamageZombie(lucky, p.Damage, EvolutionManager, Units, attacker);
            }
        }
    }
}
