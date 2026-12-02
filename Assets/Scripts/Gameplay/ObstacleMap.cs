using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Units;
using OutbreakCommander.World;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Hindernisse für Bodeneinheiten und Zombies: Gebäude (quadratische Grundfläche), Nester, Breed-Bauten
    /// und Stadtkerne. Wird auf dem Host einmal pro Frame neu aufgebaut und über ein grobes Raster abgefragt.
    /// Wer schon in einem Hindernis steht (z. B. frisch aus der Fabrik), darf hinaus, aber nicht hinein.
    /// </summary>
    public static class ObstacleMap
    {
        private struct Obstacle
        {
            public Vector2 Center;
            public float Half;      // halbe Kantenlänge (Quadrat) bzw. Radius (Kreis)
            public bool Circle;
            public Component Owner;
        }

        private const float BucketSize = 16f;
        private static readonly List<Obstacle> Obstacles = new List<Obstacle>(512);
        private static readonly Dictionary<long, List<int>> Buckets = new Dictionary<long, List<int>>(1024);
        private static readonly Stack<List<int>> ListPool = new Stack<List<int>>();
        private static int _builtFrame = -1;

        /// <summary>Hindernisse neu einsammeln (höchstens einmal pro Frame).</summary>
        public static void Rebuild(MatchSimulation sim)
        {
            if (_builtFrame == Time.frameCount) return;
            _builtFrame = Time.frameCount;
            Obstacles.Clear();
            foreach (var kv in Buckets) { kv.Value.Clear(); ListPool.Push(kv.Value); }
            Buckets.Clear();
            if (sim == null) return;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.IsPlanned || !u.Stats.IsBuilding) continue;
                Add(u.transform.position, u.Stats.Radius, false, u);
            }
            for (int i = 0; i < sim.Hives.Count; i++)
            {
                var h = sim.Hives[i];
                if (h != null && h.IsAlive) Add(h.transform.position, 6f, true, h);
            }
            for (int i = 0; i < sim.BreedStructures.Count; i++)
            {
                var s = sim.BreedStructures[i];
                if (s != null && s.IsAlive) Add(s.transform.position, s.Radius, true, s);
            }
            for (int i = 0; i < sim.Districts.Count; i++)
            {
                var d = sim.Districts[i];
                if (d != null) Add(d.transform.position, 6.5f, true, d);
            }
        }

        private static void Add(Vector3 pos, float half, bool circle, Component owner)
        {
            int idx = Obstacles.Count;
            Obstacles.Add(new Obstacle { Center = new Vector2(pos.x, pos.z), Half = half, Circle = circle, Owner = owner });
            int x0 = Mathf.FloorToInt((pos.x - half) / BucketSize), x1 = Mathf.FloorToInt((pos.x + half) / BucketSize);
            int z0 = Mathf.FloorToInt((pos.z - half) / BucketSize), z1 = Mathf.FloorToInt((pos.z + half) / BucketSize);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    long key = Key(x, z);
                    if (!Buckets.TryGetValue(key, out var list))
                    {
                        list = ListPool.Count > 0 ? ListPool.Pop() : new List<int>(8);
                        Buckets[key] = list;
                    }
                    list.Add(idx);
                }
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static bool Overlaps(in Obstacle o, Vector2 p, float r)
        {
            if (o.Circle)
            {
                float rr = o.Half + r;
                return (p - o.Center).sqrMagnitude < rr * rr;
            }
            float dx = Mathf.Max(Mathf.Abs(p.x - o.Center.x) - o.Half, 0f);
            float dz = Mathf.Max(Mathf.Abs(p.y - o.Center.y) - o.Half, 0f);
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>Hindernis an dieser Stelle (Kreis mit Radius r), sonst null.</summary>
        public static Component FindBlocker(Vector3 pos, float r, Component ignore = null)
        {
            Vector2 p = new Vector2(pos.x, pos.z);
            int x0 = Mathf.FloorToInt((p.x - r) / BucketSize), x1 = Mathf.FloorToInt((p.x + r) / BucketSize);
            int z0 = Mathf.FloorToInt((p.y - r) / BucketSize), z1 = Mathf.FloorToInt((p.y + r) / BucketSize);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!Buckets.TryGetValue(Key(x, z), out var list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var o = Obstacles[list[i]];
                        if (o.Owner == ignore || o.Owner == null) continue;
                        if (Overlaps(o, p, r)) return o.Owner;
                    }
                }
            return null;
        }

        /// <summary>
        /// Versperrt ein Hindernis den Schritt von <paramref name="from"/> nach <paramref name="to"/>?
        /// Ein Hindernis, in dem man schon steht, zählt nicht (man darf hinaus).
        /// </summary>
        public static bool Blocks(Vector3 from, Vector3 to, float r, out Component blocker, Component ignore = null)
        {
            blocker = null;
            Vector2 p = new Vector2(to.x, to.z);
            Vector2 f = new Vector2(from.x, from.z);
            int x0 = Mathf.FloorToInt((p.x - r) / BucketSize), x1 = Mathf.FloorToInt((p.x + r) / BucketSize);
            int z0 = Mathf.FloorToInt((p.y - r) / BucketSize), z1 = Mathf.FloorToInt((p.y + r) / BucketSize);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!Buckets.TryGetValue(Key(x, z), out var list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var o = Obstacles[list[i]];
                        if (o.Owner == ignore || o.Owner == null) continue;
                        if (!Overlaps(o, p, r)) continue;
                        if (Overlaps(o, f, r)) continue; // schon drin: hinaus ist erlaubt
                        blocker = o.Owner;
                        return true;
                    }
                }
            return false;
        }

        /// <summary>Alle Hindernisse, die ein Feld des Rasters berühren (für die Zombie-Wegfindung).</summary>
        public static void MarkCells(MapGrid grid, byte[] cost, byte wallCost, byte buildingCost)
        {
            System.Array.Clear(cost, 0, cost.Length);
            for (int i = 0; i < Obstacles.Count; i++)
            {
                var o = Obstacles[i];
                if (!(o.Owner is UnitActor u)) continue; // nur Spielergebäude lenken die Horde um
                byte c = u.Archetype == UnitArchetype.WallSegment ? wallCost : buildingCost;
                var a = grid.WorldToCell(new Vector3(o.Center.x - o.Half, 0f, o.Center.y - o.Half));
                var b = grid.WorldToCell(new Vector3(o.Center.x + o.Half, 0f, o.Center.y + o.Half));
                for (int z = a.y; z <= b.y; z++)
                    for (int x = a.x; x <= b.x; x++)
                    {
                        if (!grid.InBounds(x, z)) continue;
                        int k = grid.Idx(x, z);
                        if (cost[k] < c) cost[k] = c;
                    }
            }
        }
    }
}
