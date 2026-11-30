using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Generates a true 600m x 600m Unity 3D Terrain Archipelago with organic rolling hills,
    /// sandy coastlines, rocky cliffs, deep ocean water, 3D pine/canopy forests, and reclaimable rocks
    /// inspired by classic Supreme Commander maps (e.g. Seton's Clutch / Finn's Revenge).
    /// </summary>
    public static class TerrainBuilder2120
    {
        public const float MapSize = 600f;
        public const float MaxTerrainHeight = 28f;
        public const float WaterLevel = 6.0f;

        public readonly struct IslandRegion
        {
            public readonly string Name;
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly bool CanSpawnOutbreak;
            public readonly int Civilians;

            public IslandRegion(string name, Vector2 center, float radius, bool canSpawnOutbreak, int civilians)
            {
                Name = name;
                Center = center;
                Radius = radius;
                CanSpawnOutbreak = canSpawnOutbreak;
                Civilians = civilians;
            }
        }

        public static readonly IslandRegion[] Regions =
        {
            // Fixed Safe Player Start Island (Southwest)
            new IslandRegion("Kommando-Halbinsel", new Vector2(-185f, -165f), 95f, false, 0),
            // Central 2120 Metropolis Island
            new IslandRegion("Neo-Zentrum 2120", new Vector2(-18f, -12f), 84f, false, 140),
            // North Harbor Island
            new IslandRegion("Nord-Hafen Arkologie", new Vector2(-160f, 155f), 82f, true, 100),
            // South Bio-Dome Island
            new IslandRegion("Süd-Hygiene-Park", new Vector2(145f, -160f), 82f, true, 95),
            // Northeast Quarantine Continent
            new IslandRegion("Ost-Quarantäne-Ring", new Vector2(170f, 145f), 88f, true, 110),
            // Far-East Isolated Atoll (Naval / Air / Hover!)
            new IslandRegion("Solaris-Außenatoll", new Vector2(225f, -10f), 58f, true, 65)
        };

        public static Terrain BuildArchipelagoTerrain(Transform parent, MapGrid grid, List<ReclaimableProp> reclaimOut)
        {
            int res = 257;
            var td = new TerrainData
            {
                heightmapResolution = res,
                size = new Vector3(MapSize, MaxTerrainHeight, MapSize),
                alphamapResolution = 256
            };

            float[,] heights = new float[res, res];

            for (int z = 0; z < res; z++)
            {
                float wz = ((float)z / (res - 1) - 0.5f) * MapSize;
                for (int x = 0; x < res; x++)
                {
                    float wx = ((float)x / (res - 1) - 0.5f) * MapSize;
                    float hMeters = EvaluateHeight(wx, wz);
                    heights[z, x] = Mathf.Clamp01(hMeters / MaxTerrainHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // 4 Procedural Terrain Layers (Sand, Lush Forest Grass, Rocky Cliff, Urban Slate)
            td.terrainLayers = new[]
            {
                MakeLayer("SandLayer", Palette.BeachSand, 0.05f, 18f),
                MakeLayer("GrassLayer", Palette.GroundPark, 0.08f, 24f),
                MakeLayer("CliffLayer", Palette.BuildingRoof, 0.10f, 16f),
                MakeLayer("UrbanLayer", Palette.GroundUrban, 0.04f, 20f)
            };

            int aRes = td.alphamapResolution;
            float[,,] alpha = new float[aRes, aRes, 4];
            for (int z = 0; z < aRes; z++)
            {
                float wz = ((float)z / (aRes - 1) - 0.5f) * MapSize;
                for (int x = 0; x < aRes; x++)
                {
                    float wx = ((float)x / (aRes - 1) - 0.5f) * MapSize;
                    float h = EvaluateHeight(wx, wz);

                    float wSand = 0f, wGrass = 0f, wCliff = 0f, wUrban = 0f;
                    if (h < WaterLevel + 1.8f)
                    {
                        wSand = 1f;
                    }
                    else if (h > 16.5f)
                    {
                        wCliff = 1f;
                    }
                    else if (IsNearCityCenter(wx, wz))
                    {
                        wUrban = 0.85f;
                        wGrass = 0.15f;
                    }
                    else
                    {
                        float blend = Mathf.InverseLerp(WaterLevel + 1.8f, WaterLevel + 4.2f, h);
                        wSand = 1f - blend;
                        wGrass = blend;
                    }

                    float sum = wSand + wGrass + wCliff + wUrban;
                    alpha[z, x, 0] = wSand / sum;
                    alpha[z, x, 1] = wGrass / sum;
                    alpha[z, x, 2] = wCliff / sum;
                    alpha[z, x, 3] = wUrban / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);

            var terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "Archipelago3DTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-MapSize * 0.5f, 0f, -MapSize * 0.5f);

            var terrain = terrainGo.GetComponent<Terrain>();
            var baseTerrainMat = Resources.Load<Material>("Materials/BaseTerrain");
            if (baseTerrainMat != null) terrain.materialTemplate = baseTerrainMat;

            // Expansive Ocean Water Plane at WaterLevel
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(ocean.GetComponent<Collider>());
            ocean.name = "OceanSurface";
            ocean.transform.SetParent(parent, false);
            ocean.transform.position = new Vector3(0f, WaterLevel, 0f);
            ocean.transform.localScale = new Vector3(72f, 1f, 72f); // 720m x 720m
            ocean.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("OceanSurfaceMat", Palette.OceanDeep, 0.84f, 0.22f);

            grid.AttachTerrain(terrain);
            grid.BakeFromTerrainHeight();

            PopulateForestsAndRocks(parent, terrain, reclaimOut);
            return terrain;
        }

        private static float EvaluateHeight(float wx, float wz)
        {
            float maxIsland = 1.2f; // deep seafloor
            float n1 = Mathf.PerlinNoise((wx + 1000f) * 0.012f, (wz + 1000f) * 0.012f);
            float n2 = Mathf.PerlinNoise((wx + 2500f) * 0.032f, (wz + 2500f) * 0.032f);

            for (int i = 0; i < Regions.Length; i++)
            {
                var r = Regions[i];
                float d = Vector2.Distance(new Vector2(wx, wz), r.Center);
                // Organic coastline warp
                float warpedRadius = r.Radius * (0.86f + n1 * 0.28f);
                if (d < warpedRadius * 1.25f)
                {
                    float t = Mathf.Clamp01(1f - (d / warpedRadius));
                    // Smooth coastal rise into flat buildable island plateau + gentle scenic hills
                    float plateau = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.4f));
                    float baseElev = WaterLevel + 2.6f * plateau;
                    // Keep city & spawn centers fairly flat, add scenic rolling hills near rims/forests
                    float hillFactor = Mathf.SmoothStep(0.15f, 0.65f, d / r.Radius) * plateau;
                    float hills = (n2 * 6.5f + n1 * 3.5f) * hillFactor;
                    float h = Mathf.Lerp(1.5f, baseElev + hills, Mathf.SmoothStep(0f, 1f, t * 3.0f));
                    if (h > maxIsland) maxIsland = h;
                }
            }

            return maxIsland;
        }

        private static bool IsNearCityCenter(float wx, float wz)
        {
            for (int i = 0; i < Regions.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(wx, wz), Regions[i].Center);
                if (d < (i == 0 ? 36f : 30f)) return true;
            }
            return false;
        }

        private static void PopulateForestsAndRocks(Transform parent, Terrain terrain, List<ReclaimableProp> reclaimOut)
        {
            var natureRoot = new GameObject("ForestsAndRocks").transform;
            natureRoot.SetParent(parent, false);

            var trunkMat = MaterialLibrary.GetLit("TreeTrunk", Palette.Hex("#544032"), 0.15f, 0f);
            var leafDarkMat = MaterialLibrary.GetLit("TreeLeafDark", Palette.Hex("#26593F"), 0.22f, 0f);
            var leafLightMat = MaterialLibrary.GetLit("TreeLeafLight", Palette.Hex("#387852"), 0.25f, 0f);
            var rockMat = MaterialLibrary.GetLit("MassRock", Palette.Hex("#5E6775"), 0.2f, 0.25f);

            var rng = new System.Random(2120);

            for (int i = 0; i < Regions.Length; i++)
            {
                var r = Regions[i];

                // 3-4 lush forest groves per island (around 45 trees per island = ~260 trees!)
                int groves = i == 5 ? 2 : 4;
                for (int g = 0; g < groves; g++)
                {
                    float gAng = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float gDist = r.Radius * (0.42f + (float)rng.NextDouble() * 0.34f);
                    Vector2 groveCenter = r.Center + new Vector2(Mathf.Cos(gAng) * gDist, Mathf.Sin(gAng) * gDist);

                    int treesInGrove = 10 + rng.Next(6);
                    for (int t = 0; t < treesInGrove; t++)
                    {
                        float tx = groveCenter.x + (float)(rng.NextDouble() * 30.0 - 15.0);
                        float tz = groveCenter.y + (float)(rng.NextDouble() * 30.0 - 15.0);
                        if (IsNearCityCenter(tx, tz)) continue;

                        float ty = terrain.SampleHeight(new Vector3(tx, 0f, tz));
                        if (ty < WaterLevel + 1.5f) continue;

                        float s = 0.85f + (float)rng.NextDouble() * 0.75f;
                        var tree = new GameObject($"Tree_{i}_{g}_{t}");
                        tree.transform.SetParent(natureRoot, false);
                        tree.transform.position = new Vector3(tx, ty, tz);
                        tree.transform.localScale = Vector3.one * s;

                        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Object.Destroy(trunk.GetComponent<Collider>());
                        trunk.transform.SetParent(tree.transform, false);
                        trunk.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                        trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
                        trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                        var crown1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(crown1.GetComponent<Collider>());
                        crown1.transform.SetParent(tree.transform, false);
                        crown1.transform.localPosition = new Vector3(0f, 3.3f, 0f);
                        crown1.transform.localScale = new Vector3(2.4f, 2.2f, 2.4f);
                        crown1.GetComponent<Renderer>().sharedMaterial = (t % 2 == 0) ? leafDarkMat : leafLightMat;

                        var crown2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(crown2.GetComponent<Collider>());
                        crown2.transform.SetParent(tree.transform, false);
                        crown2.transform.localPosition = new Vector3(0f, 4.7f, 0f);
                        crown2.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
                        crown2.GetComponent<Renderer>().sharedMaterial = leafLightMat;

                        var col = tree.AddComponent<SphereCollider>();
                        col.center = new Vector3(0f, 2.4f, 0f);
                        col.radius = 1.6f;

                        var prop = tree.AddComponent<ReclaimableProp>();
                        prop.Initialize(ReclaimKind.Tree, massValue: 6f, energyValue: 35f);
                        reclaimOut.Add(prop);
                    }
                }

                // 14 Reclaimable Mass Boulders per island (~84 rocks!)
                for (int k = 0; k < 14; k++)
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float dist = r.Radius * (0.34f + (float)rng.NextDouble() * 0.48f);
                    float rx = r.Center.x + Mathf.Cos(ang) * dist;
                    float rz = r.Center.y + Mathf.Sin(ang) * dist;
                    float ry = terrain.SampleHeight(new Vector3(rx, 0f, rz));
                    if (ry < WaterLevel + 0.9f) continue;

                    var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rock.name = $"MassRock_{i}_{k}";
                    rock.transform.SetParent(natureRoot, false);
                    rock.transform.position = new Vector3(rx, ry + 0.55f, rz);
                    rock.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 25f);
                    float rs = 1.2f + (float)rng.NextDouble() * 1.4f;
                    rock.transform.localScale = new Vector3(rs * 1.2f, rs * 0.85f, rs);
                    rock.GetComponent<Renderer>().sharedMaterial = rockMat;

                    var prop = rock.AddComponent<ReclaimableProp>();
                    prop.Initialize(ReclaimKind.Rock, massValue: 45f, energyValue: 0f);
                    reclaimOut.Add(prop);
                }
            }
        }

        private static TerrainLayer MakeLayer(string name, Color baseColor, float noiseStrength, float tileSize)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
            var rng = new System.Random(name.GetHashCode());
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float v = (float)(rng.NextDouble() * 2.0 - 1.0) * noiseStrength;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseColor.r + v),
                        Mathf.Clamp01(baseColor.g + v),
                        Mathf.Clamp01(baseColor.b + v),
                        1f));
                }
            }
            tex.Apply();
            return new TerrainLayer
            {
                name = name,
                diffuseTexture = tex,
                tileSize = new Vector2(tileSize, tileSize)
            };
        }
    }
}
