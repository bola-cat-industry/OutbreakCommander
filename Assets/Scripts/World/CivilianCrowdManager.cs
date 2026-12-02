using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Manages visible free-roaming 3D 2120 Citizens living around every City District's residential towers.
    /// - Citizens stroll between residential arcologies & bio-domes while safe (generating bonus Energy & Mass).
    /// - When Zombies approach (< 45m), Citizens panic and actively flee toward your nearest soldiers/turrets!
    /// - If caught by a Zombie, the Citizen visibly turns into a new Zombie Runner + feeds Breed Biomass!
    /// - When a City is Evacuated, Citizens sprint to the Evac Pad and beam out safely!
    /// </summary>
    public class CivilianCrowdManager : MonoBehaviour
    {
        private sealed class CitizenAgent
        {
            public CityDistrict HomeDistrict;
            public Transform Root;
            public Renderer CoatRenderer;
            public Vector3 Position;
            public Vector3 WanderTarget;
            public float WanderTimer;
            public float WalkPhase;
            public bool IsPanicked;
        }

        private readonly List<CitizenAgent> _citizens = new List<CitizenAgent>();
        private Material _safeCoatMat;
        private Material _panicCoatMat;
        private Material _headMat;

        public int VisibleCitizenCount => _citizens.Count;

        private void EnsureMaterials()
        {
            if (_safeCoatMat == null)
                _safeCoatMat = MaterialLibrary.GetLit("CitizenSafeCoat", Palette.CivilianAccent, 0.35f, 0.05f, Palette.CivilianAccent, 0.45f);
            if (_panicCoatMat == null)
                _panicCoatMat = MaterialLibrary.GetLit("CitizenPanicCoat", Palette.UiWarning, 0.45f, 0.05f, Palette.UiWarning, 1.2f);
            if (_headMat == null)
                _headMat = MaterialLibrary.GetLit("CitizenHead", Palette.UiTextLight, 0.25f, 0f);
        }

        /// <summary>Alle Bürger entfernen (Kartenwechsel).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < _citizens.Count; i++)
                if (_citizens[i].Root != null) Destroy(_citizens[i].Root.gameObject);
            _citizens.Clear();
        }

        public void SpawnCitizensForDistrict(CityDistrict district, MapGrid grid, int count = 14)
        {
            if (district == null || grid == null) return;
            EnsureMaterials();

            Vector3 center = district.transform.position;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float dist = Random.Range(9f, 24f);
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (!grid.IsWalkableGround(pos, false)) pos = center + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f));
                pos.y = grid.SampleSurfaceY(pos, false);

                var go = new GameObject($"Citizen_{district.DistrictId}_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = pos;

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.55f, 0.65f, 0.55f);
                var coatR = body.GetComponent<Renderer>();
                coatR.sharedMaterial = _safeCoatMat;

                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(head.GetComponent<Collider>());
                head.transform.SetParent(go.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                head.transform.localScale = Vector3.one * 0.46f;
                head.GetComponent<Renderer>().sharedMaterial = _headMat;

                _citizens.Add(new CitizenAgent
                {
                    HomeDistrict = district,
                    Root = go.transform,
                    CoatRenderer = coatR,
                    Position = pos,
                    WanderTarget = PickWanderPoint(center, grid),
                    WanderTimer = Random.Range(1.5f, 5.5f),
                    WalkPhase = Random.Range(0f, Mathf.PI * 2f)
                });
            }
        }

        public void TickCitizens(
            float dt,
            MapGrid grid,
            IReadOnlyList<ZombieEntity> zombies,
            IReadOnlyList<UnitActor> playerUnits,
            ZombieHordeManager horde,
            ZombieEvolutionManager evo)
        {
            if (grid == null) return;

            for (int i = _citizens.Count - 1; i >= 0; i--)
            {
                var c = _citizens[i];
                if (c.HomeDistrict == null || c.Root == null)
                {
                    _citizens.RemoveAt(i);
                    continue;
                }

                // 1. Evacuated city: citizens sprint to central evac pad & beam out safely!
                if (c.HomeDistrict.IsEvacuated)
                {
                    Vector3 evacPad = c.HomeDistrict.transform.position;
                    Vector3 toPad = evacPad - c.Position;
                    toPad.y = 0f;
                    if (toPad.magnitude <= 3.2f)
                    {
                        CombatVfxManager.Instance?.SpawnBurst(c.Position + Vector3.up * 1.5f, Palette.CivilianAccent, 5, 4f, 0.45f);
                        Destroy(c.Root.gameObject);
                        _citizens.RemoveAt(i);
                        continue;
                    }
                    MoveCitizen(c, toPad.normalized, 7.2f, dt, grid);
                    continue;
                }

                // If district already fell, clear remaining visual citizens
                if (c.HomeDistrict.IsFallen)
                {
                    Destroy(c.Root.gameObject);
                    _citizens.RemoveAt(i);
                    continue;
                }

                // 2. Check nearest zombie threat
                ZombieEntity nearestZombie = null;
                float nearestZombieDist = 45f;
                if (zombies != null)
                {
                    for (int z = 0; z < zombies.Count; z++)
                    {
                        var zm = zombies[z];
                        if (zm.Hp <= 0f) continue;
                        float d = Vector2.Distance(new Vector2(c.Position.x, c.Position.z), new Vector2(zm.Position.x, zm.Position.z));
                        if (d < nearestZombieDist)
                        {
                            nearestZombieDist = d;
                            nearestZombie = zm;
                        }
                    }
                }

                // 3. Live Infection! If a zombie catches this citizen, convert them right into a Zombie Runner!
                if (nearestZombie != null && nearestZombieDist <= 2.8f)
                {
                    CombatVfxManager.Instance?.SpawnBurst(c.Position + Vector3.up * 1.2f, Palette.ZombieMutant, 10, 6f, 0.7f);
                    c.HomeDistrict.ApplyZombieInfectionDamage(1.0f);
                    horde?.SpawnZombie(ZombieKind.Runner, c.Position, evo);
                    Destroy(c.Root.gameObject);
                    _citizens.RemoveAt(i);
                    continue;
                }

                bool panicNow = nearestZombie != null;
                if (panicNow != c.IsPanicked)
                {
                    c.IsPanicked = panicNow;
                    if (c.CoatRenderer != null)
                        c.CoatRenderer.sharedMaterial = panicNow ? _panicCoatMat : _safeCoatMat;
                }

                if (panicNow)
                {
                    // Flee toward nearest friendly armed soldier/turret for protection; else away from zombie!
                    UnitActor protector = FindNearestProtector(c.Position, playerUnits, 85f);
                    Vector3 fleeDir;
                    if (protector != null)
                    {
                        fleeDir = protector.transform.position - c.Position;
                    }
                    else
                    {
                        fleeDir = c.Position - nearestZombie.Position;
                    }
                    fleeDir.y = 0f;
                    if (fleeDir.sqrMagnitude > 0.01f)
                        MoveCitizen(c, fleeDir.normalized, 6.2f, dt, grid);
                }
                else
                {
                    // Peaceful stroll around residential towers & plaza
                    c.WanderTimer -= dt;
                    Vector3 toW = c.WanderTarget - c.Position;
                    toW.y = 0f;
                    if (c.WanderTimer <= 0f || toW.magnitude < 1.8f)
                    {
                        c.WanderTarget = PickWanderPoint(c.HomeDistrict.transform.position, grid);
                        c.WanderTimer = Random.Range(3.5f, 8.0f);
                    }
                    else
                    {
                        MoveCitizen(c, toW.normalized, 3.0f, dt, grid);
                    }
                }
            }
        }

        private static void MoveCitizen(CitizenAgent c, Vector3 dir, float speed, float dt, MapGrid grid)
        {
            Vector3 next = c.Position + dir * (speed * dt);
            if (grid.IsWalkableGround(next, false))
            {
                c.Position = next;
                c.WalkPhase += dt * (c.IsPanicked ? 14f : 7f);
                float gy = grid.SampleSurfaceY(c.Position, false);
                c.Root.position = new Vector3(c.Position.x, gy + Mathf.Abs(Mathf.Sin(c.WalkPhase)) * 0.16f, c.Position.z);
                c.Root.rotation = Quaternion.Slerp(c.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 9f));
            }
        }

        private static Vector3 PickWanderPoint(Vector3 cityCenter, MapGrid grid)
        {
            for (int tries = 0; tries < 4; tries++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(6f, 26f);
                Vector3 p = cityCenter + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (grid.IsWalkableGround(p, false)) return p;
            }
            return cityCenter;
        }

        private static UnitActor FindNearestProtector(Vector3 pos, IReadOnlyList<UnitActor> units, float maxRange)
        {
            if (units == null) return null;
            UnitActor best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || u.Stats.AttackDamage <= 0f) continue;
                float sqr = (new Vector2(u.transform.position.x - pos.x, u.transform.position.z - pos.z)).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = u; }
            }
            return best;
        }
    }
}
