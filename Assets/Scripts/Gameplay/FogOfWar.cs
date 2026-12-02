using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Nebel des Krieges (optional, im Menü wählbar; im Koop legt ihn der Host fest).
    /// - Alle Spieler teilen ihre Sicht (Koop gegen die Breed).
    /// - Zombies sieht und beschießt man nur in aktueller Sicht.
    /// - Nester und Breed-Bauten bleiben bekannt, sobald man sie einmal gesehen hat (sie bewegen sich nicht).
    /// - Unerforschtes Gelände ist dunkel, erforschtes ohne aktuelle Sicht halbdunkel.
    /// Läuft auf jedem Rechner selbst (Host für die Zielwahl, Clients für die Anzeige) aus denselben Einheiten.
    /// </summary>
    public class FogOfWar : MonoBehaviour
    {
        public static FogOfWar Instance { get; private set; }

        /// <summary>Gilt für das laufende Match; wird beim Match-Start gesetzt.</summary>
        public static bool EnabledThisMatch { get; set; }

        /// <summary>Nebel ist gerade aktiv (Match läuft und Nebel gewählt).</summary>
        public static bool Active => Instance != null && Instance._active;

        private const int Res = 125;                                   // 8-m-Zellen auf 1000 m
        private static float CellSize => TerrainBuilder2120.MapSize / Res;
        private const float UpdateInterval = 0.2f;

        private readonly bool[] _visible = new bool[Res * Res];
        private readonly bool[] _explored = new bool[Res * Res];
        private readonly bool[] _radar = new bool[Res * Res];
        private readonly HashSet<Component> _discovered = new HashSet<Component>();
        private readonly Dictionary<Component, Renderer[]> _rendererCache = new Dictionary<Component, Renderer[]>();

        private bool _active;
        private float _timer;
        private Texture2D _tex;
        private Color32[] _px;
        private GameObject _overlay;

        public static void Ensure()
        {
            if (Instance != null) return;
            var go = new GameObject("FogOfWar");
            DontDestroyOnLoad(go);
            go.AddComponent<FogOfWar>();
        }

        private void Awake()
        {
            Instance = this;
            _tex = new Texture2D(Res, Res, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _px = new Color32[Res * Res];
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ Abfragen

        /// <summary>Ist dieser Punkt gerade in Sicht? Ohne Nebel immer true.</summary>
        public static bool IsVisible(Vector3 worldPos) => !Active || Instance._visible[Index(worldPos)];

        /// <summary>
        /// Auf dem Radar oder in Sicht? Radar zeigt nur einen Punkt (keine Einzelheiten), reicht aber zum Beschießen,
        /// z. B. für Artillerie. Ohne Nebel immer true.
        /// </summary>
        public static bool IsDetected(Vector3 worldPos)
        {
            if (!Active) return true;
            int k = Index(worldPos);
            return Instance._visible[k] || Instance._radar[k];
        }

        /// <summary>Nur auf dem Radar, nicht in Sicht (für Radar-Punkte auf Karte und Draufsicht).</summary>
        public static bool IsRadarOnly(Vector3 worldPos)
        {
            if (!Active) return false;
            int k = Index(worldPos);
            return Instance._radar[k] && !Instance._visible[k];
        }

        /// <summary>Ist dieser Punkt erforscht (schon einmal gesehen)? Ohne Nebel immer true.</summary>
        public static bool IsExplored(Vector3 worldPos) => !Active || Instance._explored[Index(worldPos)];

        /// <summary>Kennt man dieses Breed-Gebäude/Nest (einmal gesehen)? Ohne Nebel immer true.</summary>
        public static bool IsKnown(Component c)
        {
            if (!Active || c == null) return true;
            return Instance._discovered.Contains(c) || Instance._visible[Index(c.transform.position)];
        }

        private static int Index(Vector3 p)
        {
            float half = TerrainBuilder2120.MapSize * 0.5f;
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x + half) / CellSize), 0, Res - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((p.z + half) / CellSize), 0, Res - 1);
            return z * Res + x;
        }

        /// <summary>Sichtweite einer Spielereinheit in Metern.</summary>
        public static float VisionRadius(UnitActor u)
        {
            // Baustellen sehen nur ihre direkte Umgebung (sonst deckt ein angefangenes Radar die Karte auf)
            if (u.Stats.IsBuilding && !u.IsConstructed) return ConstructionSiteVision;
            if (IsRadarBuilding(u.Archetype))
            {
                // Sicht eines Radars ist klein, die Radarweite groß (siehe RadarRange)
                return SightRange(u.Archetype, u.UpgradeTier);
            }
            switch (u.Archetype)
            {
                case UnitArchetype.Commander: return 60f;
                case UnitArchetype.SupportCommander: return 50f;
                case UnitArchetype.LandScoutT1: return 110f;
                case UnitArchetype.AirScoutT1: return 150f;
            }
            float r = u.Stats.IsAir ? 70f : (u.Stats.IsBuilding ? BuildingVision : 38f);
            // Wer weit schießt, sieht etwas weiter – aber Artillerie braucht trotzdem Aufklärung.
            return Mathf.Max(r, Mathf.Min(u.Stats.AttackRange + 6f, 90f));
        }

        /// <summary>Radarweite einer Einheit (0 = kein Radar). Ohne Strom oder pausiert: kein Radar.</summary>
        public static float RadarRadius(UnitActor u)
        {
            if (!IsRadarBuilding(u.Archetype) || !u.IsConstructed) return 0f;
            float radar = RadarRange(u.Archetype, u.UpgradeTier);
            // Radare brauchen Strom; nur Strommangel zählt, Massemangel nicht
            // (Speicher, Einnahmen und Verbrauch kommen per Snapshot auch zu Koop-Gästen)
            var eco = MatchSimulation.Instance?.Economies;
            int pid = Mathf.Clamp(u.PlayerId, 0, eco != null ? eco.Length - 1 : 0);
            bool noPower = eco != null && eco[pid] != null && eco[pid].IsEnergyStalled;
            return u.IsPaused || noPower ? 0f : radar;
        }

        private const float BuildingVision = 30f;
        private const float ConstructionSiteVision = 20f;

        public static bool IsRadarBuilding(UnitArchetype a) => a == UnitArchetype.BioScanner || a == UnitArchetype.OmniRadarT3;

        /// <summary>Radarweite nach Stufe: Radar T1 220 m, T2 340 m, T3 480 m, Omni-Sensor 600 m.</summary>
        public static float RadarRange(UnitArchetype a, int tier)
        {
            if (a == UnitArchetype.OmniRadarT3) return 600f;
            if (a != UnitArchetype.BioScanner) return 0f;
            return tier >= 3 ? 480f : (tier == 2 ? 340f : 220f);
        }

        /// <summary>Echte Sicht eines Radars (immer deutlich kleiner als die Radarweite).</summary>
        public static float SightRange(UnitArchetype a, int tier)
        {
            if (a == UnitArchetype.OmniRadarT3) return 100f;
            return tier >= 3 ? 85f : (tier == 2 ? 65f : 45f);
        }

        // ------------------------------------------------------------------ Ablauf

        private void Update()
        {
            var loop = GameLoop.Instance;
            bool inMatch = loop != null && (loop.State == GameState.Playing || loop.State == GameState.Paused);
            bool want = inMatch && EnabledThisMatch && MatchSimulation.Instance != null;
            if (want != _active)
            {
                if (want) Begin(); else End();
            }
            if (!_active) return;

            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = UpdateInterval;
            Recompute();
            ApplyVisuals();
        }

        private void Begin()
        {
            _active = true;
            _timer = 0f;
            System.Array.Clear(_visible, 0, _visible.Length);
            System.Array.Clear(_explored, 0, _explored.Length);
            _discovered.Clear();
            _rendererCache.Clear();
            BuildOverlay();
        }

        private void End()
        {
            _active = false;
            if (_overlay != null) Destroy(_overlay);
            _overlay = null;
            // Alles wieder zeigen
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
                for (int i = 0; i < zs.Count; i++)
                    if (zs[i]?.Root != null && !zs[i].Root.gameObject.activeSelf) zs[i].Root.gameObject.SetActive(true);
            for (int i = 0; i < sim.Hives.Count; i++) SetShown(sim.Hives[i], true);
            for (int i = 0; i < sim.BreedStructures.Count; i++) SetShown(sim.BreedStructures[i], true);
            _rendererCache.Clear();
        }

        private void Recompute()
        {
            var sim = MatchSimulation.Instance;
            System.Array.Clear(_visible, 0, _visible.Length);
            System.Array.Clear(_radar, 0, _radar.Length);
            float half = TerrainBuilder2120.MapSize * 0.5f;
            float cs = CellSize;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.IsPlanned) continue;
                Vector3 p = u.transform.position;
                float r = VisionRadius(u);
                int cx = Mathf.FloorToInt((p.x + half) / cs);
                int cz = Mathf.FloorToInt((p.z + half) / cs);
                int rc = Mathf.CeilToInt(r / cs);
                float r2 = (r / cs) * (r / cs);
                for (int dz = -rc; dz <= rc; dz++)
                {
                    int z = cz + dz;
                    if (z < 0 || z >= Res) continue;
                    for (int dx = -rc; dx <= rc; dx++)
                    {
                        int x = cx + dx;
                        if (x < 0 || x >= Res || dx * dx + dz * dz > r2) continue;
                        int k = z * Res + x;
                        _visible[k] = true;
                        _explored[k] = true;
                    }
                }

                float rr = RadarRadius(u);
                if (rr > 0f) Stamp(_radar, p, rr);
            }

            for (int i = 0; i < sim.Hives.Count; i++)
            {
                var h = sim.Hives[i];
                if (h != null && _visible[Index(h.transform.position)]) _discovered.Add(h);
            }
            for (int i = 0; i < sim.BreedStructures.Count; i++)
            {
                var s = sim.BreedStructures[i];
                if (s != null && _visible[Index(s.transform.position)]) _discovered.Add(s);
            }
        }

        private static void Stamp(bool[] grid, Vector3 p, float radius)
        {
            float half = TerrainBuilder2120.MapSize * 0.5f;
            float cs = CellSize;
            int cx = Mathf.FloorToInt((p.x + half) / cs);
            int cz = Mathf.FloorToInt((p.z + half) / cs);
            int rc = Mathf.CeilToInt(radius / cs);
            float r2 = (radius / cs) * (radius / cs);
            for (int dz = -rc; dz <= rc; dz++)
            {
                int z = cz + dz;
                if (z < 0 || z >= Res) continue;
                for (int dx = -rc; dx <= rc; dx++)
                {
                    int x = cx + dx;
                    if (x < 0 || x >= Res || dx * dx + dz * dz > r2) continue;
                    grid[z * Res + x] = true;
                }
            }
        }

        private void ApplyVisuals()
        {
            var sim = MatchSimulation.Instance;

            // Gelände abdunkeln
            var fogDark = new Color32(6, 10, 18, 205);
            var fogSeen = new Color32(6, 10, 18, 120);
            var clear = new Color32(6, 10, 18, 0);
            for (int k = 0; k < _px.Length; k++)
                _px[k] = _visible[k] ? clear : (_explored[k] ? fogSeen : fogDark);
            _tex.SetPixels32(_px);
            _tex.Apply(false);

            // Zombies nur in Sicht
            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
            {
                for (int i = 0; i < zs.Count; i++)
                {
                    var z = zs[i];
                    if (z?.Root == null) continue;
                    bool vis = _visible[Index(z.Position)];
                    if (z.Root.gameObject.activeSelf != vis) z.Root.gameObject.SetActive(vis);
                }
            }

            // Nester und Breed-Bauten, sobald entdeckt
            for (int i = 0; i < sim.Hives.Count; i++) SetShown(sim.Hives[i], IsKnown(sim.Hives[i]));
            for (int i = 0; i < sim.BreedStructures.Count; i++) SetShown(sim.BreedStructures[i], IsKnown(sim.BreedStructures[i]));
        }

        private void SetShown(Component c, bool shown)
        {
            if (c == null) return;
            if (!_rendererCache.TryGetValue(c, out var rs) || rs == null)
            {
                rs = c.GetComponentsInChildren<Renderer>(true);
                _rendererCache[c] = rs;
            }
            for (int i = 0; i < rs.Length; i++)
                if (rs[i] != null && rs[i].enabled != shown) rs[i].enabled = shown;
        }

        /// <summary>Dunkle Schicht knapp über dem Gelände (folgt den Hügeln), Textur = Sicht-Raster.</summary>
        private void BuildOverlay()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || sim.MapGrid == null) return;
            if (_overlay != null) Destroy(_overlay);

            int n = Res + 1;
            float half = TerrainBuilder2120.MapSize * 0.5f;
            float cs = CellSize;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    float wx = -half + x * cs;
                    float wz = -half + z * cs;
                    float h = Mathf.Max(sim.MapGrid.SampleHeight(wx, wz), TerrainBuilder2120.WaterLevel);
                    verts[z * n + x] = new Vector3(wx, h + 2.5f, wz);
                    uvs[z * n + x] = new Vector2(x / (float)Res, z / (float)Res);
                }
            }
            var tris = new int[Res * Res * 6];
            int t = 0;
            for (int z = 0; z < Res; z++)
            {
                for (int x = 0; x < Res; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }
            var mesh = new Mesh { name = "FogOfWarMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            _overlay = new GameObject("FogOfWarOverlay");
            _overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = _overlay.AddComponent<MeshRenderer>();
            var mat = new Material(MaterialLibrary.GetUnlit("FogOfWarOverlay", Color.white, transparent: true));
            mat.SetTexture("_BaseMap", _tex);
            mat.mainTexture = _tex;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }
}
