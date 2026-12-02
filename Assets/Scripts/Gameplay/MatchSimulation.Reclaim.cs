using System.Collections.Generic;
using System.IO;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Bergbare Objekte (Bäume, Steine, Wracks) und Explosionen:
    /// - IDs für den Netzwerk-Abgleich: Gelände-Objekte 1…n, Wracks ab 100000.
    /// - Wracks altern (siehe ReclaimableProp.WreckLifetime) und werden danach entfernt.
    /// - Bereichs-Bergen: nächstes Objekt in einem Kreis suchen.
    /// - Clients bekommen Wracks und abgebaute Objekte über den Welt-Snapshot.
    /// - Explodierende Energie-Gebäude verteilen Flächenschaden an Einheiten und Zombies.
    /// </summary>
    public partial class MatchSimulation
    {
        private int _nextWreckId = 100000;
        private float _wreckPruneTimer = 5f;
        private readonly Dictionary<int, ReclaimableProp> _propsById = new Dictionary<int, ReclaimableProp>();

        /// <summary>Nach dem Geländeaufbau: feste IDs für Bäume/Steine (gleiche Reihenfolge auf allen Rechnern).</summary>
        public void AssignTerrainPropIds()
        {
            _propsById.Clear();
            for (int i = 0; i < Reclaimables.Count; i++)
            {
                var p = Reclaimables[i];
                if (p == null) continue;
                p.Id = i + 1;
                _propsById[p.Id] = p;
            }
        }

        public void RegisterWreck(ReclaimableProp prop)
        {
            prop.Id = _nextWreckId++;
            Reclaimables.Add(prop);
            _propsById[prop.Id] = prop;
        }

        /// <summary>Nächstes nicht abgebautes Objekt innerhalb des Kreises, vom Techniker aus gesehen.</summary>
        public ReclaimableProp FindNearestReclaimableInArea(Vector3 from, Vector3 center, float radius)
        {
            ReclaimableProp best = null;
            float bestSqr = float.MaxValue;
            float r2 = radius * radius;
            for (int i = 0; i < Reclaimables.Count; i++)
            {
                var p = Reclaimables[i];
                if (p == null || p.IsDepleted || !p.gameObject.activeInHierarchy) continue;
                Vector3 pp = p.transform.position;
                float dc = (pp.x - center.x) * (pp.x - center.x) + (pp.z - center.z) * (pp.z - center.z);
                if (dc > r2) continue;
                float df = (pp.x - from.x) * (pp.x - from.x) + (pp.z - from.z) * (pp.z - from.z);
                if (df < bestSqr) { bestSqr = df; best = p; }
            }
            return best;
        }

        /// <summary>Host: abgelaufene/aufgebrauchte Wracks alle 5 s aus der Welt entfernen.</summary>
        private void PruneDepletedWrecks(float dt)
        {
            _wreckPruneTimer -= dt;
            if (_wreckPruneTimer > 0f) return;
            _wreckPruneTimer = 5f;
            for (int i = Reclaimables.Count - 1; i >= 0; i--)
            {
                var p = Reclaimables[i];
                if (p == null) { Reclaimables.RemoveAt(i); continue; }
                if (p.Kind != ReclaimKind.Wreckage || !p.IsDepleted) continue;
                _propsById.Remove(p.Id);
                Reclaimables.RemoveAt(i);
                Destroy(p.gameObject);
            }
        }

        // ---------------- Netzwerk: Wracks und abgebaute Gelände-Objekte ----------------

        /// <summary>Host: aktive Wracks (ID, Position, Restmasse, Größe) und IDs abgebauter Gelände-Objekte.</summary>
        public byte[] WriteReclaimSnapshot()
        {
            using var ms = new MemoryStream(512);
            using var bw = new BinaryWriter(ms);
            var wrecks = new List<ReclaimableProp>();
            var depleted = new List<int>();
            for (int i = 0; i < Reclaimables.Count; i++)
            {
                var p = Reclaimables[i];
                if (p == null) continue;
                if (p.Kind == ReclaimKind.Wreckage) { if (!p.IsDepleted) wrecks.Add(p); }
                else if (p.IsDepleted) depleted.Add(p.Id);
            }
            bw.Write((ushort)Mathf.Min(wrecks.Count, 65535));
            for (int i = 0; i < wrecks.Count && i < 65535; i++)
            {
                var w = wrecks[i];
                bw.Write(w.Id);
                bw.Write(w.transform.position.x);
                bw.Write(w.transform.position.z);
                bw.Write(w.MassRemaining);
                bw.Write(w.InitialRadius);
            }
            bw.Write((ushort)Mathf.Min(depleted.Count, 65535));
            for (int i = 0; i < depleted.Count && i < 65535; i++) bw.Write(depleted[i]);
            return ms.ToArray();
        }

        private readonly HashSet<int> _seenWreckIds = new HashSet<int>();

        /// <summary>Client: Wracks anlegen/aktualisieren/entfernen und abgebaute Bäume/Steine ausblenden.</summary>
        public void ApplyReclaimSnapshot(byte[] payload)
        {
            if (payload == null || payload.Length < 4) return;
            using var ms = new MemoryStream(payload);
            using var br = new BinaryReader(ms);
            _seenWreckIds.Clear();
            int wrecks = br.ReadUInt16();
            for (int i = 0; i < wrecks; i++)
            {
                int id = br.ReadInt32();
                float x = br.ReadSingle(), z = br.ReadSingle(), mass = br.ReadSingle(), radius = br.ReadSingle();
                _seenWreckIds.Add(id);
                if (_propsById.TryGetValue(id, out var existing) && existing != null)
                {
                    existing.ApplyNetworkMass(mass);
                    continue;
                }
                var prop = UnitActor.CreateWreck(new Vector3(x, 0f, z), radius, mass, MapGrid);
                prop.Id = id;
                prop.IsNetworkMirror = true;
                Reclaimables.Add(prop);
                _propsById[id] = prop;
            }
            for (int i = Reclaimables.Count - 1; i >= 0; i--)
            {
                var p = Reclaimables[i];
                if (p == null || p.Kind != ReclaimKind.Wreckage || _seenWreckIds.Contains(p.Id)) continue;
                _propsById.Remove(p.Id);
                Reclaimables.RemoveAt(i);
                Destroy(p.gameObject);
            }
            int depleted = br.ReadUInt16();
            for (int i = 0; i < depleted; i++)
            {
                int id = br.ReadInt32();
                if (_propsById.TryGetValue(id, out var p) && p != null && !p.IsDepleted) p.ForceDeplete();
            }
        }

        // ---------------- Explosionen (nur Host) ----------------

        private void HandleDeathExplosion(UnitActor source, float radius, float damage)
        {
            if (IsNetworkClientOnly || source == null) return;
            Vector3 c = source.transform.position;

            CombatVfxManager.Instance?.SpawnBridgeExplosion(c);
            CombatVfxManager.Instance?.SpawnBurst(c + Vector3.up * 2f, Palette.EnergyAccent, Mathf.RoundToInt(10 + radius), radius * 1.4f, 1.2f + radius * 0.04f);
            SynthAudioManager.Instance?.PlayExplosion(Mathf.Clamp01(0.5f + radius / 30f), c);
            if (radius >= 10f) StrategicCameraController.Instance?.TriggerShake(Mathf.Clamp(radius / 8f, 1f, 3f));
            RecordShot(source.UnitId, c, WeaponKind.Explosion, radius / 10f, true);

            // Schaden nimmt nach außen ab (voll in der Mitte, 30 % am Rand); trifft alle Spieler (wie in SupCom)
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || u == source || !u.IsAlive || u.IsPlanned) continue;
                float d = Vector3.Distance(u.transform.position, c) - u.Stats.Radius;
                if (d > radius) continue;
                float falloff = Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(d / radius));
                u.TakeDamage(damage * falloff);
            }
            HordeManager?.ApplySplashDamage(c, radius, damage, EvolutionManager, Units, null);
        }
    }
}
