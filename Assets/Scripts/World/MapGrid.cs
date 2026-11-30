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
    /// 220m x 220m Island Archipelago Grid & BFS Flow-Field pathfinding.
    /// Supports Land units, Naval warships (Ocean navigation + Coastal Shipyard placement),
    /// Hover/Amphibious units, and dynamic Bridge demolition rerouting.
    /// </summary>
    public sealed class MapGrid
    {
        public readonly int Width;
        public readonly int Height;
        public readonly float CellSize;
        public readonly Vector2 Origin;

        private readonly CellTerrain[] _terrain;
        private readonly Vector2[] _groundFlow;
        private readonly Vector2[] _amphibiousFlow;
        private readonly int[] _distBuffer;
        private readonly Queue<int> _bfsQueue = new Queue<int>();

        public MapGrid(int width, int height, float cellSize)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;
            Origin = new Vector2(-width * cellSize * 0.5f, -height * cellSize * 0.5f);

            int total = width * height;
            _terrain = new CellTerrain[total]; // defaults to Ocean!
            _groundFlow = new Vector2[total];
            _amphibiousFlow = new Vector2[total];
            _distBuffer = new int[total];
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
            return new Vector3(
                Origin.x + (x + 0.5f) * CellSize,
                0f,
                Origin.y + (z + 0.5f) * CellSize
            );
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

        public bool IsCoastalWater(Vector3 worldPos, float maxDistFromShore = 10f)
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

                    int stepCost = (t == CellTerrain.Ocean || t == CellTerrain.BridgeDestroyed) ? 3 : 1;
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
