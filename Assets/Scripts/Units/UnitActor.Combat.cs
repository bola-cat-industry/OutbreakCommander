using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Economy;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Units
{
    /// <summary>Kampf: Schaden, Zerstörung, Wrack, EMP, Zielen und Abriss.</summary>
    public partial class UnitActor
    {
        public void RegisterKill()
        {
            KillCount++;
            int nextRank = Mathf.Min(5, KillCount / 5);
            if (nextRank > VeteranRank)
            {
                VeteranRank = nextRank;
                float hpBoost = MaxHp * 0.12f;
                MaxHp += hpBoost;
                CurrentHp = Mathf.Min(MaxHp, CurrentHp + hpBoost * 2f);
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 2.5f, Palette.EnergyAccent, 10, 6f, 0.6f);
                UpdateHealthBar();
            }
        }

        public void Scuttle()
        {
            if (!IsAlive || Archetype == UnitArchetype.Commander) return;
            _scuttled = true;
            CurrentHp = 0f;
            UpdateHealthBar();
            HandleDestruction();
        }

        public void TakeDamage(float dmg)
        {
            if (!IsAlive || dmg <= 0f) return;

            // True SupCom Area Shield Dome Absorption: nearby Shield Generators absorb hits first!
            if (!IsAreaShieldGenerator && OutbreakCommander.Gameplay.MatchSimulation.Instance != null)
            {
                var allUnits = OutbreakCommander.Gameplay.MatchSimulation.Instance.Units;
                for (int i = 0; i < allUnits.Count && dmg > 0f; i++)
                {
                    var s = allUnits[i];
                    if (s == null || !s.IsAlive || !s.IsConstructed || s.PlayerId != PlayerId || !s.IsAreaShieldGenerator) continue;
                    if (s.CurrentShield <= 1f || s.EmpDisabledTimer > 0f) continue;
                    float rad = s.AreaShieldRadius;
                    Vector2 d2 = new Vector2(transform.position.x - s.transform.position.x, transform.position.z - s.transform.position.z);
                    if (d2.sqrMagnitude <= rad * rad)
                    {
                        float absorbed = Mathf.Min(s.CurrentShield, dmg);
                        s.CurrentShield -= absorbed;
                        dmg -= absorbed;
                        CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 2.2f, Palette.PlayerPrimary, 4, 4f, 0.3f);
                    }
                }
            }

            if (dmg > 0f && CurrentShield > 0f && EmpDisabledTimer <= 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
            }
            if (dmg > 0f) CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            UpdateHealthBar();

            if (CurrentHp <= 0f)
                HandleDestruction();
        }

        private bool _scuttled;

        /// <summary>Host: Gebäude explodiert beim Zerstören (Radius, Schaden). Die Simulation verteilt den Schaden.</summary>
        public static event System.Action<UnitActor, float, float> DeathExplosion;

        /// <summary>Explosionswerte nach Supreme-Commander-Vorbild: je größer das Kraftwerk, desto heftiger.</summary>
        public bool TryGetDeathExplosion(out float radius, out float damage)
        {
            switch (Archetype)
            {
                case UnitArchetype.PowerGenerator: radius = 7f; damage = 300f; return true;
                case UnitArchetype.PowerGeneratorT2: radius = 11f; damage = 1500f; return true;
                case UnitArchetype.PowerGeneratorT3: radius = 16f; damage = 6000f; return true;
                case UnitArchetype.SolarSunCore: radius = 30f; damage = 20000f; return true;
                case UnitArchetype.EnergyStorage: radius = 8f; damage = 800f; return true;
                case UnitArchetype.MassFabricatorT2: radius = 7f; damage = 450f; return true;
                case UnitArchetype.MassFabricatorT3: radius = 12f; damage = 3000f; return true;
            }
            radius = 0f;
            damage = 0f;
            return false;
        }

        private void HandleDestruction()
        {
            if (_destructionHandled) return;
            _destructionHandled = true;

            if (ClaimedDeposit != null) ClaimedDeposit.IsClaimed = false;

            float invested = InvestedMassEstimate;
            if (Archetype != UnitArchetype.Commander && invested >= 10f && OutbreakCommander.Gameplay.MatchSimulation.Instance != null)
            {
                float reclaimMass = Mathf.Round(invested * 0.60f);
                SpawnUnitWreckage(transform.position, Stats.Radius, reclaimMass);
            }

            CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Palette.AlloyAccent, 18, 11f, 1.1f);
            if (Archetype == UnitArchetype.Commander || Stats.IsExperimental) SynthAudioManager.Instance?.PlayExplosion(1f); // wichtig: überall hörbar
            else SynthAudioManager.Instance?.PlayExplosion(0.45f, transform.position);

            // Energie-Gebäude explodieren wie in Supreme Commander (nicht beim Abriss)
            if (!_scuttled && IsConstructed && TryGetDeathExplosion(out float radius, out float damage))
                DeathExplosion?.Invoke(this, radius, damage);
            if (Archetype == UnitArchetype.Commander || Stats.IsExperimental)
                StrategicCameraController.Instance?.TriggerShake(1.8f);
        }

        private static void SpawnUnitWreckage(Vector3 pos, float unitRadius, float reclaimMass)
        {
            var sim = OutbreakCommander.Gameplay.MatchSimulation.Instance;
            if (sim == null || reclaimMass < 1f) return;
            var prop = CreateWreck(pos, unitRadius, reclaimMass, sim.MapGrid);
            sim.RegisterWreck(prop);
        }

        /// <summary>Wrack-Objekt bauen (Host beim Zerstören, Client beim Spiegeln aus dem Snapshot).</summary>
        public static ReclaimableProp CreateWreck(Vector3 pos, float unitRadius, float reclaimMass, MapGrid grid)
        {
            var root = new GameObject($"Wreckage_{reclaimMass:0}M");
            float s = Mathf.Clamp(unitRadius * 0.85f, 1.1f, 3.6f);
            float groundY = grid.SampleSurfaceY(pos, grid.IsNavigableWater(pos));
            root.transform.position = new Vector3(pos.x, groundY + 0.45f, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, (pos.x * 13.7f + pos.z * 7.3f) % 360f, 0f);

            var wreckMat = MaterialLibrary.GetLit("BuildingWreckMat", Palette.Hex("#4B5361"), 0.35f, 0.5f, Palette.AlloyAccent, 0.35f);

            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(baseSlab.GetComponent<Collider>());
            baseSlab.transform.SetParent(root.transform, false);
            baseSlab.transform.localScale = new Vector3(s * 1.35f, s * 0.42f, s * 1.15f);
            baseSlab.GetComponent<Renderer>().sharedMaterial = wreckMat;

            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shard.GetComponent<Collider>());
            shard.transform.SetParent(root.transform, false);
            shard.transform.localPosition = new Vector3(s * 0.18f, s * 0.28f, -s * 0.1f);
            shard.transform.localRotation = Quaternion.Euler(18f, 28f, -14f);
            shard.transform.localScale = new Vector3(s * 0.72f, s * 0.52f, s * 0.88f);
            shard.GetComponent<Renderer>().sharedMaterial = wreckMat;

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(s * 1.4f, s * 0.8f, s * 1.2f);

            var prop = root.AddComponent<ReclaimableProp>();
            prop.Initialize(ReclaimKind.Wreckage, reclaimMass, 0f);
            prop.InitialRadius = unitRadius;
            return prop;
        }

        public void ApplyEmpDisruption(float seconds)
        {
            EmpDisabledTimer = Mathf.Max(EmpDisabledTimer, seconds);
            CurrentShield *= 0.4f;
        }

        public void AimAndRecordFire(Vector3 targetPos)
        {
            LastAimPos = targetPos;
            LastAimTime = Time.time;
            _attackTimer = Stats.AttackCooldown / Mathf.Max(1f, FireRateAdjacencyBonus);
            Vector3 flat = targetPos - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && _turretRoot != null)
                _turretRoot.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        public Vector3 GetMuzzlePosition()
        {
            float y = Stats.IsAir ? (Archetype == UnitArchetype.ExpValkyrie ? 10.5f : 7.2f)
                : (Stats.IsExperimental ? 5.2f : (Stats.IsNaval ? 1.8f : 2.3f));
            return transform.position + Vector3.up * y + transform.forward * (Stats.Radius * 0.7f);
        }
    }
}
