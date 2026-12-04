using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Units;

namespace OutbreakCommander.Gameplay
{
    /// <summary>Bodeneinheiten schieben sich sanft auseinander, statt ineinander zu stehen.</summary>
    public partial class MatchSimulation
    {
        private const float SeparationCell = 8f;
        private readonly Dictionary<long, List<UnitActor>> _sepBuckets = new Dictionary<long, List<UnitActor>>(256);
        private readonly Stack<List<UnitActor>> _sepPool = new Stack<List<UnitActor>>();

        private void SeparateGroundUnits(float dt)
        {
            foreach (var kv in _sepBuckets) { kv.Value.Clear(); _sepPool.Push(kv.Value); }
            _sepBuckets.Clear();

            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || u.Stats.IsBuilding || u.Stats.IsAir || u.IsBomberAircraft) continue;
                long key = SepKey(u.transform.position);
                if (!_sepBuckets.TryGetValue(key, out var list))
                {
                    list = _sepPool.Count > 0 ? _sepPool.Pop() : new List<UnitActor>(8);
                    _sepBuckets[key] = list;
                }
                list.Add(u);
            }

            float maxPush = 6f * dt;
            foreach (var kv in _sepBuckets)
            {
                var list = kv.Value;
                int cx = (int)(kv.Key >> 32), cz = (int)(uint)kv.Key;
                for (int a = 0; a < list.Count; a++)
                {
                    var ua = list[a];
                    Vector3 pa = ua.transform.position;
                    float ra = ua.BodyRadius;
                    Vector3 push = Vector3.zero;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (!_sepBuckets.TryGetValue(((long)(cx + dx) << 32) ^ (uint)(cz + dz), out var other)) continue;
                            for (int b = 0; b < other.Count; b++)
                            {
                                var ub = other[b];
                                if (ub == ua || ub.Stats.IsNaval != ua.Stats.IsNaval) continue;
                                Vector3 d = pa - ub.transform.position;
                                d.y = 0f;
                                float min = ra + ub.BodyRadius;
                                float sq = d.sqrMagnitude;
                                if (sq >= min * min) continue;
                                float dist = Mathf.Sqrt(sq);
                                // Exakt übereinander: nach Einheiten-ID auseinanderziehen
                                Vector3 n = dist > 0.01f ? d / dist : (ua.UnitId < ub.UnitId ? Vector3.left : Vector3.right);
                                push += n * ((min - dist) * 0.5f);
                            }
                        }
                    if (push.sqrMagnitude < 0.0004f) continue;
                    // Wer gerade fährt, wird weniger geschoben als wer steht (damit Kolonnen nicht stocken)
                    float weight = ua.CurrentMoveTarget.HasValue ? 0.5f : 1f;
                    ua.Nudge(MapGrid, Vector3.ClampMagnitude(push * weight, maxPush));
                }
            }
        }

        /// <summary>
        /// Steht beim Schritt nach <paramref name="to"/> eine eigene Bodeneinheit im Weg (Zombies laufen nicht hindurch)?
        /// Nutzt das Raster aus <see cref="SeparateGroundUnits"/> vom selben Frame.
        /// </summary>
        public bool IsBlockedByGroundUnit(Vector3 from, Vector3 to, float r)
        {
            long key = SepKey(to);
            int cx = (int)(key >> 32), cz = (int)(uint)key;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!_sepBuckets.TryGetValue(((long)(cx + dx) << 32) ^ (uint)(cz + dz), out var list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var u = list[i];
                        if (u == null || !u.IsAlive || u.Stats.IsNaval) continue;
                        Vector3 up = u.transform.position;
                        float min = r + u.BodyRadius;
                        float dTo = (new Vector2(to.x - up.x, to.z - up.z)).sqrMagnitude;
                        if (dTo >= min * min) continue;
                        // schon überlappend: wegbewegen erlaubt, näher heran nicht
                        float dFrom = (new Vector2(from.x - up.x, from.z - up.z)).sqrMagnitude;
                        if (dTo < dFrom) return true;
                    }
                }
            return false;
        }

        private static long SepKey(Vector3 p) =>
            ((long)Mathf.FloorToInt(p.x / SeparationCell) << 32) ^ (uint)Mathf.FloorToInt(p.z / SeparationCell);
    }
}
