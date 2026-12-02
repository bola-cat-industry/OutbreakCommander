using System.Collections.Generic;
using System.IO;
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
    /// Die Breed baut eigene Gebäude (nur Host): Brutstätten (Zombie-Fabriken), Sporen-Flak (gegen Flugzeuge),
    /// Säuretürme (Bodenverteidigung) und Anti-Nuke-Knoten. Sie reagiert auf die Spieler: mehr Flak bei Luftwaffe,
    /// Anti-Nuke bei Nuke-Silos. Gebaut wird rund ums Nest und in überrannten Städten.
    /// Clients bekommen Gebäude und Zustand über den Welt-Snapshot.
    /// </summary>
    public partial class MatchSimulation
    {
        public readonly List<BreedStructure> BreedStructures = new List<BreedStructure>();

        private float _breedBuildTimer = 60f;
        private int _nextBreedId = 1;

        private struct PendingHit
        {
            public UnitActor Target;
            public float Damage;
            public float Splash;
            public Vector3 Impact;
            public float Remaining;
        }
        private readonly List<PendingHit> _pendingBreedHits = new List<PendingHit>();

        private void TickBreed(float dt)
        {
            var diff = DifficultySettings.Current;
            var horde = HordeManager;
            bool grace = horde != null && horde.IsInBuildupPhase;

            // 1. Neue Gebäude setzen
            if (!grace && OriginHive.Primary != null && OriginHive.Primary.IsAlive)
            {
                _breedBuildTimer -= dt;
                if (_breedBuildTimer <= 0f)
                {
                    _breedBuildTimer = diff.BreedBuildInterval * Random.Range(0.85f, 1.15f);
                    // Spielbeender (Silo/Kanone) gehen vor und dürfen auch über dem normalen Limit wachsen
                    var ender = ChooseGameEnder();
                    if (ender.HasValue) TryPlaceBreedStructure(ender.Value);
                    else if (CountLiveBreedStructures() < diff.BreedMaxStructures)
                        TryPlaceBreedStructure(ChooseBreedStructureType());
                }
            }

            // 2. Wachstum und Verhalten
            float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
            for (int i = BreedStructures.Count - 1; i >= 0; i--)
            {
                var s = BreedStructures[i];
                if (s == null) { BreedStructures.RemoveAt(i); continue; }
                if (!s.IsAlive) continue;
                if (s.TickGrowth(dt))
                    AnnounceToAll($"Die Breed hat eine {BreedStructure.DisplayName(s.Type)} fertiggestellt!", Palette.UiWarning);
                if (!s.IsActive) continue;

                switch (s.Type)
                {
                    case BreedStructureType.Brutstaette:
                        s.SpawnTimer -= dt * diff.SpawnRate;
                        if (s.SpawnTimer <= 0f && horde != null && !grace)
                        {
                            s.SpawnTimer = EvolutionManager != null && EvolutionManager.Has(EvolutionId.Brutpflege) ? 13f : 26f;
                            int n = elapsed > 900f ? 3 : 2;
                            for (int k = 0; k < n; k++)
                            {
                                var kind = elapsed > 600f && k == 0 ? ZombieKind.Brute : (Random.value < 0.4f ? ZombieKind.Runner : ZombieKind.Walker);
                                Vector3 p = s.transform.position + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                                horde.SpawnZombie(kind, p, EvolutionManager);
                            }
                        }
                        break;
                    case BreedStructureType.SporenFlak:
                        BreedStructureFire(s, dt, air: true, damage: 75f, cooldown: 0.9f, splash: 2.5f, WeaponKind.Flak);
                        break;
                    case BreedStructureType.Saeureturm:
                        BreedStructureFire(s, dt, air: false, damage: 95f, cooldown: 1.7f, splash: 4f, WeaponKind.Artillery);
                        break;
                    case BreedStructureType.SporenSilo:
                    case BreedStructureType.SporenKanone:
                        TickGameEnder(s, dt);
                        break;
                    case BreedStructureType.AntiNukeKnoten:
                        if (s.NukeCharges < 1)
                        {
                            s.NukeRecharge += dt;
                            if (s.NukeRecharge >= 150f) { s.NukeRecharge = 0f; s.NukeCharges = 1; }
                        }
                        break;
                }
            }

            // 3. Treffer der Breed-Geschosse
            for (int i = _pendingBreedHits.Count - 1; i >= 0; i--)
            {
                var h = _pendingBreedHits[i];
                h.Remaining -= dt;
                if (h.Remaining > 0f) { _pendingBreedHits[i] = h; continue; }
                _pendingBreedHits.RemoveAt(i);
                if (h.Splash > 0.5f)
                {
                    for (int u = 0; u < Units.Count; u++)
                    {
                        var unit = Units[u];
                        if (unit == null || !unit.IsAlive || unit.IsPlanned) continue;
                        if ((unit.transform.position - h.Impact).sqrMagnitude <= (h.Splash + unit.Stats.Radius) * (h.Splash + unit.Stats.Radius))
                            unit.TakeDamage(h.Damage);
                    }
                }
                else if (h.Target != null && h.Target.IsAlive) h.Target.TakeDamage(h.Damage);
            }
        }

        private void BreedStructureFire(BreedStructure s, float dt, bool air, float damage, float cooldown, float splash, WeaponKind kind)
        {
            if (s.Cooldown > 0f) { s.Cooldown -= dt; return; }
            UnitActor target = null;
            float best = s.AttackRange * s.AttackRange;
            Vector3 c = s.transform.position;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || u.IsPlanned || u.Stats.IsAir != air) continue;
                float d = (u.transform.position - c).sqrMagnitude;
                if (d < best) { best = d; target = u; }
            }
            if (target == null) return;

            var diff = DifficultySettings.Current;
            s.Cooldown = cooldown;
            Vector3 muzzle = s.MuzzlePosition;
            Vector3 aim = target.transform.position + Vector3.up * (air ? 8f : 1.2f);
            var profile = WeaponProfiles.Get(kind);
            float flight = Mathf.Max(profile.MinFlight, Vector3.Distance(muzzle, aim) / Mathf.Max(1f, profile.Speed));
            _pendingBreedHits.Add(new PendingHit { Target = target, Damage = damage * diff.ZombieDamage, Splash = air ? 0f : splash, Impact = aim, Remaining = flight });
            ProjectileVfx.Instance?.Spawn(kind, muzzle, aim, flight, true, Palette.ZombieMutant);
            RecordShot(-s.Id, aim, kind, flight, true);
        }

        private int CountLiveBreedStructures()
        {
            int n = 0;
            for (int i = 0; i < BreedStructures.Count; i++) if (BreedStructures[i] != null && BreedStructures[i].IsAlive && !BreedStructures[i].IsFortress) n++;
            return n;
        }

        private int CountBreed(BreedStructureType t)
        {
            int n = 0;
            for (int i = 0; i < BreedStructures.Count; i++) if (BreedStructures[i] != null && BreedStructures[i].IsAlive && BreedStructures[i].Type == t) n++;
            return n;
        }

        /// <summary>Die Breed reagiert auf die Spieler: Flak gegen Luftwaffe, Anti-Nuke gegen Silos, sonst meist Brutstätten.</summary>
        private BreedStructureType ChooseBreedStructureType()
        {
            int air = 0, silos = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive) continue;
                if (u.Stats.IsAir) air++;
                if (u.IsNukeSilo) silos++;
            }
            if (silos > 0 && CountBreed(BreedStructureType.AntiNukeKnoten) < Mathf.Min(2, silos)) return BreedStructureType.AntiNukeKnoten;
            if (air >= 3 && CountBreed(BreedStructureType.SporenFlak) < 1 + air / 6) return BreedStructureType.SporenFlak;
            float r = Random.value;
            if (r < 0.38f) return BreedStructureType.Brutstaette;
            if (r < 0.66f) return BreedStructureType.Saeureturm;
            if (r < 0.84f && ZombieHordeManager.ThreatLevel >= 3) return BreedStructureType.SporenWerfer;
            return BreedStructureType.SporenFlak;
        }

        private void TryPlaceBreedStructure(BreedStructureType type)
        {
            // Bauzentren: Nest (immer), überrannte Städte (bevorzugt, wenn vorhanden)
            var centers = new List<Vector3>();
            if (OriginHive.Primary != null && OriginHive.Primary.IsAlive) centers.Add(OriginHive.Primary.transform.position);
            for (int i = 0; i < Districts.Count; i++)
                if (Districts[i] != null && Districts[i].IsFallen) { centers.Add(Districts[i].transform.position); centers.Add(Districts[i].transform.position); }
            if (centers.Count == 0) return;

            bool ender = BreedStructure.IsGameEnder(type);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector3 c = ender && attempt < 12 ? centers[0] : centers[Random.Range(0, centers.Count)];
                Vector2 off = Random.insideUnitCircle.normalized * Random.Range(22f, 55f);
                var pos = new Vector3(c.x + off.x, 0f, c.z + off.y);
                if (!MapGrid.IsWalkableGround(pos, amphibious: false)) continue;
                pos.y = MapGrid.SampleSurfaceY(pos, false);
                if (IsBreedSiteBlocked(pos)) continue;

                SpawnBreedStructure(_nextBreedId++, type, pos, startComplete: false);
                if (BreedStructure.IsGameEnder(type))
                {
                    string what = type == BreedStructureType.SporenSilo ? "ein SPOREN-SILO (eigene Nukes)" : "eine SPOREN-KANONE (erreicht die ganze Karte)";
                    BannerToAll($"SPIELBEENDER! Die Breed baut {what} — zerstört es in {BreedStructure.GrowSecondsFor(type):0} s!", Palette.UiDanger);
                    PlayVoiceToAll("game_ender");
                }
                else
                    AnnounceToAll($"Die Breed wächst: {BreedStructure.DisplayName(type)} entsteht (35 s) — jetzt noch verwundbar!", Palette.UiWarning);
                return;
            }
        }

        private bool IsBreedSiteBlocked(Vector3 pos)
        {
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s != null && s.IsAlive && (s.transform.position - pos).sqrMagnitude < 14f * 14f) return true;
            }
            for (int i = 0; i < Hives.Count; i++)
                if (Hives[i] != null && Hives[i].IsAlive && (Hives[i].transform.position - pos).sqrMagnitude < 16f * 16f) return true;
            for (int i = 0; i < Districts.Count; i++)
                if (Districts[i] != null && (Districts[i].transform.position - pos).sqrMagnitude < 18f * 18f) return true;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.IsAlive && u.Stats.IsBuilding && (u.transform.position - pos).sqrMagnitude < 20f * 20f) return true;
            }
            return false;
        }

        private BreedStructure SpawnBreedStructure(int id, BreedStructureType type, Vector3 pos, bool startComplete)
        {
            var go = new GameObject($"Breed_{type}_{id}");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<BreedStructure>();
            s.Initialize(id, type, pos, DifficultySettings.Current.ZombieHp, startComplete);
            BreedStructures.Add(s);
            return s;
        }

        /// <summary>Für Spieler-Einheiten: nächstes Breed-Gebäude in Reichweite.</summary>
        /// <param name="onlyKnown">Mit Nebel des Krieges: nur Bauten, die man schon gesehen hat.</param>
        public BreedStructure FindNearestBreedStructure(Vector3 pos, float range, bool onlyKnown = false, bool onlyGameEnders = false)
        {
            BreedStructure best = null;
            float bestSqr = range * range;
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s == null || !s.IsAlive) continue;
                if (onlyKnown && !FogOfWar.IsKnown(s)) continue;
                if (onlyGameEnders && !BreedStructure.IsGameEnder(s.Type)) continue;
                float d = (s.transform.position - pos).sqrMagnitude - s.Radius * s.Radius;
                if (d < bestSqr) { bestSqr = d; best = s; }
            }
            return best;
        }

        /// <summary>Für Spieler-Nukes: aktiver Anti-Nuke-Knoten mit Ladung, der das Ziel schützt.</summary>
        public BreedStructure FindReadyBreedAntiNuke(Vector3 target)
        {
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s == null || !s.IsActive || s.Type != BreedStructureType.AntiNukeKnoten || s.NukeCharges <= 0) continue;
                if ((s.transform.position - target).sqrMagnitude <= 90f * 90f) return s;
            }
            return null;
        }

        private void OnBreedStructureDestroyed(BreedStructure s)
        {
            AnnounceToAll($"{BreedStructure.DisplayName(s.Type)} der Breed zerstört!", Palette.CivilianAccent);
            var prop = UnitActor.CreateWreck(s.transform.position, 4f, 320f, MapGrid);
            RegisterWreck(prop);
        }

        // ---------------- Netzwerk ----------------

        public byte[] WriteBreedSnapshot()
        {
            using var ms = new MemoryStream(64);
            using var bw = new BinaryWriter(ms);
            int n = 0;
            for (int i = 0; i < BreedStructures.Count; i++) if (BreedStructures[i] != null && BreedStructures[i].IsAlive) n++;
            bw.Write((ushort)n);
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s == null || !s.IsAlive) continue;
                bw.Write(s.Id);
                bw.Write((byte)s.Type);
                bw.Write(s.transform.position.x);
                bw.Write(s.transform.position.y);
                bw.Write(s.transform.position.z);
                bw.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(s.CurrentHp / Mathf.Max(1f, s.MaxHp)) * 255f));
                bw.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(s.BuildProgress) * 255f));
            }
            return ms.ToArray();
        }

        private readonly HashSet<int> _seenBreedIds = new HashSet<int>();

        public void ApplyBreedSnapshot(byte[] payload)
        {
            if (payload == null || payload.Length < 2) return;
            using var ms = new MemoryStream(payload);
            using var br = new BinaryReader(ms);
            int n = br.ReadUInt16();
            _seenBreedIds.Clear();
            for (int i = 0; i < n; i++)
            {
                int id = br.ReadInt32();
                var type = (BreedStructureType)br.ReadByte();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float hp = br.ReadByte() / 255f;
                float build = br.ReadByte() / 255f;
                _seenBreedIds.Add(id);
                var s = BreedStructures.Find(x => x != null && x.Id == id);
                if (s == null) s = SpawnBreedStructure(id, type, pos, startComplete: build >= 1f);
                s.ApplyNetworkState(hp, build);
            }
            for (int i = BreedStructures.Count - 1; i >= 0; i--)
            {
                var s = BreedStructures[i];
                if (s != null && _seenBreedIds.Contains(s.Id)) continue;
                if (s != null)
                {
                    if (s.gameObject.activeSelf) s.TakeDamage(s.CurrentHp + 1f); // Zerstörungs-Effekt zeigen
                    Destroy(s.gameObject);
                }
                BreedStructures.RemoveAt(i);
            }
        }

        public BreedStructure FindBreedStructureById(int id) => BreedStructures.Find(x => x != null && x.Id == id);
    }
}
