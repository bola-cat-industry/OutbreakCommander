using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Networking
{
    /// <summary>Zustands-Snapshots Host → Clients: Einheiten (~12 Hz), Wirtschaft (~8 Hz), Zombies (~7 Hz), Welt (2 Hz).</summary>
    public partial class CoopNetworkBridge
    {
        private readonly HashSet<int> _seenUnitIds = new HashSet<int>();
        private Func<int, UnitActor> _findUnit;
        private Func<Vector3, ReclaimableProp> _findReclaim;
        private float _unitSyncTimer;
        private float _ecoSyncTimer;
        private float _zombieSyncTimer;
        private float _worldSyncTimer;

        private void Update()
        {
            LogNetDebug();
            if (!IsSpawned || !IsServer || MatchSimulation.Instance == null || GameLoop.Instance == null)
                return;

            if (GameLoop.Instance.State != GameState.Playing)
                return;

            if (NetworkManager.Singleton.ConnectedClientsIds.Count <= 1)
                return;

            float dt = Time.unscaledDeltaTime;
            NetMatchElapsed.Value = GameLoop.Instance.MatchElapsedSeconds;
            NetZombiesKilled.Value = GameLoop.Instance.ZombiesKilled;

            _unitSyncTimer -= dt;
            if (_unitSyncTimer <= 0f)
            {
                _unitSyncTimer = 0.085f; // ~12 Hz unit state snapshots
                BroadcastUnitsSnapshot();
            }

            _ecoSyncTimer -= dt;
            if (_ecoSyncTimer <= 0f)
            {
                _ecoSyncTimer = 0.12f; // ~8 Hz player economies
                BroadcastEconomiesSnapshot();
            }

            _zombieSyncTimer -= dt;
            if (_zombieSyncTimer <= 0f)
            {
                _zombieSyncTimer = 0.14f; // ~7 Hz horde snapshots
                BroadcastZombiesSnapshot();
            }

            _worldSyncTimer -= dt;
            if (_worldSyncTimer <= 0f)
            {
                _worldSyncTimer = 0.50f; // 2 Hz world state (bridges, districts, hives, evolution)
                BroadcastWorldSnapshot();
            }
        }

        private void BroadcastUnitsSnapshot()
        {
            var sim = MatchSimulation.Instance;
            var units = sim.Units;
            using var ms = new MemoryStream(Mathf.Max(64, units.Count * 36));
            using var bw = new BinaryWriter(ms);

            int aliveCount = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && units[i].IsAlive) aliveCount++;

            bw.Write((ushort)aliveCount);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive) continue;
                bw.Write(u.UnitId);
                bw.Write((byte)u.PlayerId);
                bw.Write((byte)u.Archetype);
                bw.Write(u.transform.position.x);
                bw.Write(u.transform.position.y);
                bw.Write(u.transform.position.z);
                bw.Write(u.transform.eulerAngles.y);
                bw.Write(u.CurrentHp);
                bw.Write(u.MaxHp);
                bw.Write(u.CurrentShield);
                bw.Write(u.MaxShield);
                bw.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(u.BuildProgress) * 255f));

                byte flags = 0;
                if (u.IsConstructed) flags |= 1 << 0;
                if (u.IsUpgrading) flags |= 1 << 1;
                if (u.IsPaused) flags |= 1 << 2;
                if (u.RepeatProduction) flags |= 1 << 3;
                int pid = Mathf.Clamp(u.PlayerId, 0, MatchSimulation.MaxCoopPlayers - 1);
                if (sim.Economies[pid].ShieldsPowered) flags |= 1 << 4;
                if (u.AutoBuildInterceptors) flags |= 1 << 5;
                if (u.IsPlanned) flags |= 1 << 6;
                bw.Write(flags);

                bw.Write((byte)(u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : u.UpgradeTier));
                bw.Write((byte)u.MissileCount);
                u.WriteNetworkOrders(bw);
            }

            SyncUnitsClientRpc(ms.ToArray());
            BroadcastShots(sim);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncUnitsClientRpc(byte[] payload)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || payload == null || payload.Length < 2) return;

            using var ms = new MemoryStream(payload);
            using var br = new BinaryReader(ms);
            int count = br.ReadUInt16();

            var seenIds = _seenUnitIds;
            seenIds.Clear();
            for (int i = 0; i < count; i++)
            {
                int unitId = br.ReadInt32();
                int playerId = br.ReadByte();
                var arch = (UnitArchetype)br.ReadByte();
                Vector3 pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float yaw = br.ReadSingle();
                float hp = br.ReadSingle();
                float maxHp = br.ReadSingle();
                float shield = br.ReadSingle();
                float maxShield = br.ReadSingle();
                float buildProg = br.ReadByte() / 255f;
                byte flags = br.ReadByte();
                int tier = br.ReadByte();
                int missiles = br.ReadByte();

                bool constructed = (flags & (1 << 0)) != 0;
                bool upgrading = (flags & (1 << 1)) != 0;
                bool paused = (flags & (1 << 2)) != 0;
                bool repeat = (flags & (1 << 3)) != 0;
                bool shieldsPowered = (flags & (1 << 4)) != 0;

                seenIds.Add(unitId);
                var existing = sim.FindUnitById(unitId);
                if (existing == null)
                    existing = sim.SpawnUnitWithId(unitId, playerId, arch, pos, constructed, sim.GetPlayerFaction(playerId));

                if (existing.PlayerId != playerId) existing.TransferOwnership(playerId, clearOrders: false); // geteilt
                existing.ApplyNetworkState(pos, yaw, hp, maxHp, shield, maxShield, buildProg, constructed, upgrading, paused, repeat, tier, missiles, shieldsPowered);
                existing.ReadNetworkOrders(br);
                existing.AutoBuildInterceptors = (flags & (1 << 5)) != 0;
                existing.SetPlanned((flags & (1 << 6)) != 0);
            }

            for (int i = sim.Units.Count - 1; i >= 0; i--)
            {
                var u = sim.Units[i];
                if (u == null || !seenIds.Contains(u.UnitId))
                    sim.RemoveClientUnitAt(i);
            }

            // Verweise (Bauziel, Warteschlange …) erst jetzt auflösen: alle Einheiten des Snapshots existieren
            for (int i = 0; i < sim.Units.Count; i++)
                sim.Units[i]?.ResolveNetworkOrderRefs(_findUnit ??= sim.FindUnitById, _findReclaim ??= p => sim.FindNearestReclaimable(p, 3f));

            sim.SelectClientCommanderIfPending();
        }

        /// <summary>Gesammelte Schüsse an die Clients (nur fürs Aussehen, Schaden rechnet der Host).</summary>
        private void BroadcastShots(MatchSimulation sim)
        {
            var shots = sim.PendingShotEvents;
            if (shots.Count == 0) return;
            using var ms = new MemoryStream(shots.Count * 20 + 2);
            using var bw = new BinaryWriter(ms);
            bw.Write((ushort)shots.Count);
            for (int i = 0; i < shots.Count; i++)
            {
                var s = shots[i];
                bw.Write(s.ShooterId);
                bw.Write(s.Impact.x);
                bw.Write(s.Impact.y);
                bw.Write(s.Impact.z);
                bw.Write((byte)s.Kind);
                bw.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(s.Flight * 1000f), 0, 65535));
                bw.Write(s.Hit);
            }
            shots.Clear();
            SyncShotsClientRpc(ms.ToArray());
        }

        [Rpc(SendTo.NotServer)]
        private void SyncShotsClientRpc(byte[] payload)
        {
            var sim = MatchSimulation.Instance;
            var vfx = ProjectileVfx.Instance;
            if (sim == null || vfx == null || payload == null || payload.Length < 2) return;
            using var ms = new MemoryStream(payload);
            using var br = new BinaryReader(ms);
            int n = br.ReadUInt16();
            int sounds = 0;
            for (int i = 0; i < n; i++)
            {
                int shooterId = br.ReadInt32();
                var impact = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var kind = (WeaponKind)br.ReadByte();
                float flight = br.ReadUInt16() / 1000f;
                bool hit = br.ReadBoolean();

                if (kind == WeaponKind.Explosion)
                {
                    vfx.Spawn(kind, impact, impact, flight, true);
                    continue;
                }
                if (shooterId < 0)
                {
                    // Schuss eines Breed-Gebäudes
                    var bs = sim.FindBreedStructureById(-shooterId);
                    if (bs != null) { bs.AimAt(impact); vfx.Spawn(kind, bs.MuzzlePosition, impact, flight, hit, Palette.ZombieMutant); }
                    continue;
                }
                var shooter = sim.FindUnitById(shooterId);
                if (shooter == null) continue;
                shooter.AimAndRecordFire(impact);
                Color? tint = kind == WeaponKind.Overcharge || shooter.Stats.IsExperimental ? shooter.Faction.AccentColor : (Color?)null;
                vfx.Spawn(kind, shooter.GetMuzzlePosition(), impact, flight, hit, tint);
                if (sounds < 6 && SynthAudioManager.IsAudibleAt(shooter.transform.position)) { sounds++; SynthAudioManager.Instance?.PlayShot(shooter.Stats.TechTier >= 3 || kind == WeaponKind.Artillery); }
            }
        }

        private void BroadcastEconomiesSnapshot()
        {
            var sim = MatchSimulation.Instance;
            int n = Mathf.Clamp(sim.ActivePlayerCount, 1, MatchSimulation.MaxCoopPlayers);
            var vals = new float[n * 9];
            for (int pid = 0; pid < n; pid++)
            {
                var e = sim.Economies[pid];
                int o = pid * 9;
                vals[o + 0] = e.EnergyStored;
                vals[o + 1] = e.EnergyCapacity;
                vals[o + 2] = e.EnergyIncome;
                vals[o + 3] = e.EnergyDrain;
                vals[o + 4] = e.MassStored;
                vals[o + 5] = e.MassCapacity;
                vals[o + 6] = e.MassIncome;
                vals[o + 7] = e.MassDrain;
                vals[o + 8] = e.Efficiency;
            }
            SyncEconomiesClientRpc(n, vals, NetMatchElapsed.Value, NetZombiesKilled.Value);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncEconomiesClientRpc(int count, float[] vals, float elapsed, int kills)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || vals == null) return;
            for (int pid = 0; pid < count && pid < sim.Economies.Length; pid++)
            {
                int o = pid * 9;
                if (o + 8 < vals.Length)
                    sim.Economies[pid].ApplyNetworkSnapshot(vals[o], vals[o + 1], vals[o + 2], vals[o + 3], vals[o + 4], vals[o + 5], vals[o + 6], vals[o + 7], vals[o + 8]);
            }
            GameLoop.Instance?.SyncNetworkMetrics(elapsed, kills);
        }

        private void BroadcastZombiesSnapshot()
        {
            var horde = MatchSimulation.Instance?.HordeManager;
            if (horde == null) return;
            var list = horde.ActiveZombies;
            int n = list.Count;
            var ids = new int[n];
            var kinds = new byte[n];
            var positions = new Vector3[n];
            var hpRatios = new byte[n];
            for (int i = 0; i < n; i++)
            {
                var z = list[i];
                ids[i] = z.ZombieId;
                kinds[i] = (byte)((byte)z.Kind | (z.IsGiant ? 0x10 : 0) | (z.IsGolden ? 0x20 : 0) | (z.IsKevin ? 0x40 : 0));
                positions[i] = z.Position;
                hpRatios[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(z.Hp / Mathf.Max(1f, z.MaxHp)) * 255f);
            }
            SyncZombiesClientRpc(ids, kinds, positions, hpRatios);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncZombiesClientRpc(int[] ids, byte[] kinds, Vector3[] positions, byte[] hpRatios)
        {
            MatchSimulation.Instance?.HordeManager?.ApplyNetworkSnapshot(ids, kinds, positions, hpRatios);
        }

        private void BroadcastWorldSnapshot()
        {
            var sim = MatchSimulation.Instance;
            int bridgeMask = 0;
            for (int i = 0; i < sim.Bridges.Count && i < 31; i++)
                if (sim.Bridges[i] != null && sim.Bridges[i].IsIntact) bridgeMask |= (1 << i);

            int dCount = sim.Districts.Count;
            var dCivs = new int[dCount];
            var dEvac = new byte[dCount];
            var dRecap = new byte[dCount];
            for (int i = 0; i < dCount; i++)
            {
                dCivs[i] = sim.Districts[i].CiviliansAlive;
                dEvac[i] = sim.Districts[i].IsEvacuated ? (byte)1 : (byte)0;
                dRecap[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(sim.Districts[i].RecaptureProgress) * 255f);
            }

            int hCount = sim.Hives.Count;
            var hHps = new float[hCount];
            for (int i = 0; i < hCount; i++)
                hHps[i] = sim.Hives[i].CurrentHp;

            int evoMask = sim.EvolutionManager != null ? sim.EvolutionManager.GetActiveMask() : 0;
            float evoTime = sim.EvolutionManager != null ? sim.EvolutionManager.TimeUntilNextEvolution : 0f;
            int evoUpcoming = sim.EvolutionManager != null ? sim.EvolutionManager.GetUpcomingCatalogIndex() : -1;

            SyncWorldStateClientRpc(bridgeMask, dCivs, dEvac, dRecap, hHps, evoMask, evoTime, evoUpcoming, sim.WriteReclaimSnapshot(), sim.WriteBreedSnapshot());
        }

        [Rpc(SendTo.NotServer)]
        private void SyncWorldStateClientRpc(int bridgeMask, int[] dCivs, byte[] dEvac, byte[] dRecap, float[] hHps, int evoMask, float evoTime, int evoUpcoming, byte[] reclaim, byte[] breed)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;

            for (int i = 0; i < sim.Bridges.Count && i < 31; i++)
                sim.Bridges[i]?.ApplyNetworkState((bridgeMask & (1 << i)) != 0);

            for (int i = 0; i < sim.Districts.Count && i < dCivs.Length && i < dEvac.Length; i++)
                sim.Districts[i]?.ApplyNetworkState(dCivs[i], dEvac[i] != 0, i < dRecap.Length ? dRecap[i] / 255f : 0f);

            for (int i = 0; i < sim.Hives.Count && i < hHps.Length; i++)
                sim.Hives[i]?.ApplyNetworkState(hHps[i]);

            sim.EvolutionManager?.ApplyNetworkSnapshot(evoMask, evoTime, evoUpcoming);
            sim.ApplyReclaimSnapshot(reclaim);
            sim.ApplyBreedSnapshot(breed);
        }
    }
}
