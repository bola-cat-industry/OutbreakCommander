using System.Collections.Generic;
using UnityEngine;

namespace OutbreakCommander.World
{
    public enum CellTerrain : byte
    {
        Ocean = 0,
        Land = 1,
        Road = 2,
        BridgeIntact = 3,
        BridgeDestroyed = 4
    }

    /// <summary>
    /// 1000m x 1000m 3D Archipelago Grid & BFS Flow-Field pathfinding with live Unity Terrain height sampling.
    /// Supports Land units, Naval warships, Amphibious/Hover units, and dynamic Bridge demolitions.
    /// </summary>
    public sealed class MapGrid
    {
        public readonly int Width;
        public readonly int Height;
        public readonly float CellSize;
        public readonly Vector2 Origin;
        public readonly float WaterLevel;

        private readonly CellTerrain[] _terrain;
        private readonly Vector2[] _groundFlow;
        private readonly Vector2[] _amphibiousFlow;
        private readonly int[] _distBuffer;
        private readonly Queue<int> _bfsQueue = new Queue<int>();

        private Terrain _unityTerrain;

        public MapGrid(int width, int height, float cellSize, float waterLevel = 6.0f)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;
            WaterLevel = waterLevel;
            Origin = new Vector2(-width * cellSize * 0.5f, -height * cellSize * 0.5f);

            int total = width * height;
            _terrain = new CellTerrain[total];
            _groundFlow = new Vector2[total];
            _amphibiousFlow = new Vector2[total];
            _distBuffer = new int[total];
            ObstacleCost = new byte[total];
        }

        /// <summary>Zusatzkosten je Feld für die Zombie-Wegfindung (Gebäude, Mauern). 0 = frei.</summary>
        public readonly byte[] ObstacleCost;

        public void AttachTerrain(Terrain terrain)
        {
            _unityTerrain = terrain;
        }

        public float SampleHeight(float worldX, float worldZ)
        {
            if (_unityTerrain == null) return WaterLevel;
            float h = _unityTerrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + _unityTerrain.transform.position.y;
            return h;
        }

        public float SampleSurfaceY(Vector3 pos, bool isNaval)
        {
            if (isNaval) return WaterLevel;
            var t = GetTerrainAt(pos);
            if (t == CellTerrain.BridgeIntact) return WaterLevel + 2.8f;
            float h = SampleHeight(pos.x, pos.z);
            return Mathf.Max(WaterLevel, h);
        }

        public bool InBounds(int x, int z) => x >= 0 && x < Width && z >= 0 && z < Height;
        public int Idx(int x, int z) => z * Width + x;

        public Vector2Int WorldToCell(Vector3 worldPos)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - Origin.x) / CellSize), 0, Width - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - Origin.y) / CellSize), 0, Height - 1);
            return new Vector2Int(x, z);
        }

        public Vector3 CellToWorld(int x, int z)
        {
            float wx = Origin.x + (x + 0.5f) * CellSize;
            float wz = Origin.y + (z + 0.5f) * CellSize;
            return new Vector3(wx, SampleHeight(wx, wz), wz);
        }

        public void BakeFromTerrainHeight()
        {
            for (int z = 0; z < Height; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float wx = Origin.x + (x + 0.5f) * CellSize;
                    float wz = Origin.y + (z + 0.5f) * CellSize;
                    float h = SampleHeight(wx, wz);
                    _terrain[Idx(x, z)] = h >= WaterLevel + 0.45f ? CellTerrain.Land : CellTerrain.Ocean;
                }
            }
        }

        public void SetRectTerrain(float minX, float maxX, float minZ, float maxZ, CellTerrain terrain)
        {
            var cMin = WorldToCell(new Vector3(minX, 0f, minZ));
            var cMax = WorldToCell(new Vector3(maxX, 0f, maxZ));
            for (int z = cMin.y; z <= cMax.y; z++)
            {
                for (int x = cMin.x; x <= cMax.x; x++)
                {
                    _terrain[Idx(x, z)] = terrain;
                }
            }
        }

        public void SetOrientedSegmentTerrain(Vector3 start, Vector3 end, float width, CellTerrain terrain)
        {
            Vector2 a = new Vector2(start.x, start.z);
            Vector2 b = new Vector2(end.x, end.z);
            Vector2 ab = b - a;
            float len = ab.magnitude;
            if (len < 0.1f) return;
            Vector2 dir = ab / len;
            float halfW = width * 0.5f + CellSize * 0.5f;

            float minX = Mathf.Min(a.x, b.x) - halfW;
            float maxX = Mathf.Max(a.x, b.x) + halfW;
            float minZ = Mathf.Min(a.y, b.y) - halfW;
            float maxZ = Mathf.Max(a.y, b.y) + halfW;

            var cMin = WorldToCell(new Vector3(minX, 0f, minZ));
            var cMax = WorldToCell(new Vector3(maxX, 0f, maxZ));

            for (int z = cMin.y; z <= cMax.y; z++)
            {
                for (int x = cMin.x; x <= cMax.x; x++)
                {
                    float wx = Origin.x + (x + 0.5f) * CellSize;
                    float wz = Origin.y + (z + 0.5f) * CellSize;
                    Vector2 ap = new Vector2(wx, wz) - a;
                    float proj = Vector2.Dot(ap, dir);
                    if (proj < -CellSize * 0.5f || proj > len + CellSize * 0.5f) continue;
                    float perp = Mathf.Abs(ap.x * (-dir.y) + ap.y * dir.x);
                    if (perp > halfW) continue;

                    if (terrain == CellTerrain.BridgeDestroyed && SampleHeight(wx, wz) >= WaterLevel + 0.45f)
                        _terrain[Idx(x, z)] = CellTerrain.Land;
                    else
                        _terrain[Idx(x, z)] = terrain;
                }
            }
        }

        public CellTerrain GetTerrainAt(Vector3 worldPos)
        {
            var c = WorldToCell(worldPos);
            return _terrain[Idx(c.x, c.y)];
        }

        public CellTerrain GetCell(int x, int z) => _terrain[Idx(x, z)];

        public bool IsWalkableGround(Vector3 worldPos, bool amphibious = false)
        {
            var t = GetTerrainAt(worldPos);
            if (t == CellTerrain.Land || t == CellTerrain.Road || t == CellTerrain.BridgeIntact)
                return true;
            return amphibious;
        }

        public bool IsNavigableWater(Vector3 worldPos)
        {
            var t = GetTerrainAt(worldPos);
            return t == CellTerrain.Ocean || t == CellTerrain.BridgeDestroyed;
        }

        public bool IsCoastalWater(Vector3 worldPos, float maxDistFromShore = 22f)
        {
            if (!IsNavigableWater(worldPos)) return false;
            int radiusCells = Mathf.CeilToInt(maxDistFromShore / CellSize);
            var c = WorldToCell(worldPos);
            for (int dz = -radiusCells; dz <= radiusCells; dz++)
            {
                for (int dx = -radiusCells; dx <= radiusCells; dx++)
                {
                    int nx = c.x + dx;
                    int nz = c.y + dz;
                    if (!InBounds(nx, nz)) continue;
                    var t = _terrain[Idx(nx, nz)];
                    if (t == CellTerrain.Land || t == CellTerrain.Road)
                        return true;
                }
            }
            return false;
        }

        public void RebuildFlowFields(IReadOnlyList<Vector3> targetWorldPositions)
        {
            BuildField(targetWorldPositions, amphibious: false, _groundFlow);
            BuildField(targetWorldPositions, amphibious: true, _amphibiousFlow);
        }

        public Vector3 SampleFlowDirection(Vector3 worldPos, bool amphibious)
        {
            var c = WorldToCell(worldPos);
            Vector2 d = amphibious ? _amphibiousFlow[Idx(c.x, c.y)] : _groundFlow[Idx(c.x, c.y)];
            return new Vector3(d.x, 0f, d.y);
        }

        private void BuildField(IReadOnlyList<Vector3> goals, bool amphibious, Vector2[] output)
        {
            int total = Width * Height;
            for (int i = 0; i < total; i++) _distBuffer[i] = int.MaxValue;
            _bfsQueue.Clear();

            for (int i = 0; i < goals.Count; i++)
            {
                var c = WorldToCell(goals[i]);
                int idx = Idx(c.x, c.y);
                _distBuffer[idx] = 0;
                _bfsQueue.Enqueue(idx);
            }

            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };

            while (_bfsQueue.Count > 0)
            {
                int cur = _bfsQueue.Dequeue();
                int cx = cur % Width;
                int cz = cur / Width;
                int curDist = _distBuffer[cur];

                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + dx[k];
                    int nz = cz + dz[k];
                    if (!InBounds(nx, nz)) continue;
                    int nIdx = Idx(nx, nz);

                    var t = _terrain[nIdx];
                    if (!amphibious && (t == CellTerrain.Ocean || t == CellTerrain.BridgeDestroyed))
                        continue;

                    // Gebäude und Mauern sind teuer, aber nicht unpassierbar: gibt es einen Weg drumherum,
                    // nimmt die Horde ihn; sonst läuft sie hindurch und muss sich durchbeißen.
                    int stepCost = ((t == CellTerrain.Ocean || t == CellTerrain.BridgeDestroyed) ? 3 : 1) + ObstacleCost[nIdx];
                    int nextDist = curDist + stepCost;
                    if (nextDist < _distBuffer[nIdx])
                    {
                        _distBuffer[nIdx] = nextDist;
                        _bfsQueue.Enqueue(nIdx);
                    }
                }
            }

            for (int z = 0; z < Height; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int idx = Idx(x, z);
                    int bestDist = _distBuffer[idx];
                    Vector2 bestDir = Vector2.zero;

                    for (int oz = -1; oz <= 1; oz++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oz == 0) continue;
                            int nx = x + ox;
                            int nz = z + oz;
                            if (!InBounds(nx, nz)) continue;
                            int nd = _distBuffer[Idx(nx, nz)];
                            if (nd < bestDist)
                            {
                                bestDist = nd;
                                bestDir = new Vector2(ox, oz).normalized;
                            }
                        }
                    }

                    output[idx] = bestDir;
                }
            }
        }
    }
}
