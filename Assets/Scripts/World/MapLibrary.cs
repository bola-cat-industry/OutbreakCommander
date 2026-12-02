using System.Collections.Generic;
using UnityEngine;
using static OutbreakCommander.World.TerrainBuilder2120;
using StartLocation = OutbreakCommander.World.StartLocations.StartLocation;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Eine Karte (immer 1000 × 1000 m). Das Gelände entsteht aus:
    /// 1. Grundhöhe: offenes Meer oder (BaseLand) überall Land,
    /// 2. Kontinent-Lappen (Lobes) als weitere Landflächen,
    /// 3. Seen und Flüsse, die Wasser in 1. und 2. schneiden,
    /// 4. Regionen (Städte, Startgebiete, Ausbruchsorte) und Landbrücken, die danach wieder Land setzen –
    ///    so entstehen Inseln in Seen und Furten über Flüsse.
    /// Brücken verbinden Regionen (Ufer werden automatisch gesucht) oder liegen als feste Strecken.
    /// </summary>
    public sealed class MapDefinition
    {
        public string Name;
        public string Description;
        public bool BaseLand;
        public IslandRegion[] Regions;
        public ContinentLobe[] Lobes = new ContinentLobe[0];
        public (Vector2 a, Vector2 b, float halfWidth)[] Corridors = new (Vector2, Vector2, float)[0];
        public (Vector2 center, float radius)[] Lakes = new (Vector2, float)[0];
        public (Vector2 a, Vector2 b, float halfWidth)[] Rivers = new (Vector2, Vector2, float)[0];
        public StartLocation[] Starts;
        public (int a, int b, string name)[] BridgeLinks = new (int, int, string)[0];
        public (Vector2 a, Vector2 b, string name)[] BridgeSegments = new (Vector2, Vector2, string)[0];
        /// <summary>Feste Erweiterungs-Masse-Punkte; null = automatisch auf Land verteilen.</summary>
        public Vector2[] Expansions;

        public int MaxPlayers => Mathf.Min(4, Starts.Length);
    }

    /// <summary>Alle Karten. Auswahl im Titelbildschirm bzw. vom Host in der Lobby (wird an Clients gesendet).</summary>
    public static class MapLibrary
    {
        private static int _current;

        public static int CurrentIndex
        {
            get => _current;
            set => _current = Mathf.Clamp(value, 0, All.Length - 1);
        }

        public static MapDefinition Current => All[_current];
        public static int Count => All.Length;

        private static IslandRegion R(string n, float x, float z, float r, bool outbreak, int civ) => new IslandRegion(n, new Vector2(x, z), r, outbreak, civ);
        private static ContinentLobe L(float x, float z, float r, float boost = 0.8f) => new ContinentLobe(new Vector2(x, z), r, boost);
        private static StartLocation S(string n, string sn, float x, float z, int region) => new StartLocation(n, sn, new Vector2(x, z), region);
        private static Vector2 V(float x, float z) => new Vector2(x, z);

        // Regionen, Lappen und Startplätze der bisherigen Karte (v8.9) – Basis für Karte 1 und 2
        private static readonly IslandRegion[] ClassicRegions =
        {
            R("Kommando-Kontinent", -315f, -300f, 175f, false, 0),
            R("Neo-Zentrum 2120", -15f, -10f, 160f, false, 160),
            R("Nord-Hafen Arkologie", -245f, 290f, 150f, true, 110),
            R("Süd-Hygiene-Park", 265f, -285f, 150f, true, 105),
            R("Ost-Quarantäne-Kontinent", 290f, 275f, 170f, true, 120),
            R("Solaris-Außenatoll", 405f, -15f, 82f, true, 75)
        };

        private static readonly ContinentLobe[] ClassicLobes =
        {
            L(-375f, -150f, 115f, 1.0f), L(-160f, -355f, 118f, 0.8f), L(-235f, -210f, 96f, 0.4f),
            L(-110f, 75f, 95f, 1.2f), L(105f, -100f, 98f, 1.0f),
            L(-105f, 330f, 112f, 1.1f), L(340f, -155f, 110f, 1.0f),
            L(150f, 340f, 118f, 1.2f), L(370f, 145f, 115f, 1.1f)
        };

        private static readonly StartLocation[] ClassicStarts =
        {
            S("Kommando-Kontinent", "Südwest", -315f, -300f, 0),
            S("Nord-Hafen", "Nordwest", -280f, 330f, 2),
            S("Süd-Hygiene-Park", "Südost", 320f, -330f, 3),
            S("Ost-Quarantäne", "Nordost", 340f, 320f, 4),
            S("Neo-Zentrum", "Mitte", -70f, 60f, 1)
        };

        private static readonly (int, int, string)[] ClassicBridges =
        {
            (0, 1, "West-See-Brücke"), (1, 2, "Nord-Hafen-Brücke"), (1, 3, "Süd-Arkologie-Brücke"), (1, 4, "Ost-Quarantäne-Brücke")
        };

        private static readonly Vector2[] ClassicExpansions =
        {
            V(-395f, -155f), V(-350f, -135f), V(-175f, -365f), V(-145f, -335f),
            V(-62f, -48f), V(36f, -52f), V(-60f, 38f), V(42f, 40f),
            V(-340f, 60f), V(40f, -340f), V(20f, 340f), V(250f, -15f),
            V(-285f, 320f), V(-205f, 265f), V(-105f, 345f), V(305f, -320f), V(225f, -255f), V(355f, -155f),
            V(335f, 310f), V(245f, 240f), V(150f, 355f), V(385f, 145f), V(425f, 12f), V(385f, -42f)
        };

        public static readonly MapDefinition[] All =
        {
            // 1 ─ Kontinent-Ring (Standard seit v8.9)
            new MapDefinition
            {
                Name = "Kontinent-Ring",
                Description = "Landring um ein Binnenmeer, Neo-Zentrum per Seebrücken erreichbar. Viel Land, Flotten im Inneren.",
                Regions = ClassicRegions,
                Lobes = ClassicLobes,
                Corridors = new[]
                {
                    (V(-390f, -150f), V(-412f, 40f), 44f), (V(-412f, 40f), V(-300f, 250f), 44f),
                    (V(-170f, -378f), V(40f, -405f), 42f), (V(40f, -405f), V(230f, -320f), 42f),
                    (V(-120f, 360f), V(40f, 408f), 42f), (V(40f, 408f), V(170f, 360f), 42f),
                    (V(330f, -175f), V(405f, -60f), 40f), (V(405f, 40f), V(375f, 160f), 40f)
                },
                Starts = ClassicStarts,
                BridgeLinks = ClassicBridges,
                Expansions = Concat(ClassicExpansions, new[]
                {
                    V(-405f, -40f), V(-380f, 120f), V(-60f, -392f), V(120f, -372f),
                    V(-40f, 386f), V(105f, 388f), V(372f, -118f), V(392f, 100f)
                })
            },

            // 2 ─ Archipel 2120 (die ursprüngliche Inselkarte)
            new MapDefinition
            {
                Name = "Archipel 2120",
                Description = "Klassische Inselwelt: alles hängt an vier Seebrücken. Brücken sprengen entscheidet.",
                Regions = ClassicRegions,
                Lobes = ClassicLobes,
                Starts = ClassicStarts,
                BridgeLinks = new[]
                {
                    (0, 1, "West-See-Brücke"), (1, 2, "Nord-Hafen-Brücke"), (1, 3, "Süd-Arkologie-Brücke"),
                    (1, 4, "Ost-Quarantäne-Brücke"), (5, 3, "Atoll-Brücke")
                },
                Expansions = ClassicExpansions
            },

            // 3 ─ Seton-Bucht: zwei Landhälften, Kanal mit Inseln, Landbrücke in der Mitte
            new MapDefinition
            {
                Name = "Seton-Bucht",
                Description = "Ein Kanal teilt Nord und Süd. In der Mitte eine Landbrücke, an den Enden Brut-Inseln mit Brücken.",
                BaseLand = true,
                Rivers = new[] { (V(-560f, 0f), V(560f, 0f), 78f) },
                Corridors = new[] { (V(0f, -120f), V(0f, 120f), 46f) },
                Regions = new[]
                {
                    R("Südwest-Ufer", -300f, -320f, 150f, false, 0),
                    R("Südost-Ufer", 300f, -320f, 150f, false, 60),
                    R("Nordwest-Ufer", -300f, 320f, 150f, false, 60),
                    R("Nordost-Ufer", 300f, 320f, 150f, false, 60),
                    R("Brückenstadt", 0f, -170f, 70f, false, 70),
                    R("West-Brutinsel", -400f, 0f, 62f, true, 50),
                    R("Ost-Brutinsel", 400f, 0f, 62f, true, 50)
                },
                Starts = new[]
                {
                    S("Südwest-Ufer", "Südwest", -300f, -330f, 0), S("Südost-Ufer", "Südost", 300f, -330f, 1),
                    S("Nordwest-Ufer", "Nordwest", -300f, 330f, 2), S("Nordost-Ufer", "Nordost", 300f, 330f, 3)
                },
                BridgeSegments = new[]
                {
                    (V(-400f, -48f), V(-400f, -128f), "West-Süd-Brücke"), (V(-400f, 48f), V(-400f, 128f), "West-Nord-Brücke"),
                    (V(400f, -48f), V(400f, -128f), "Ost-Süd-Brücke"), (V(400f, 48f), V(400f, 128f), "Ost-Nord-Brücke")
                }
            },

            // 4 ─ Zwillingsflüsse
            new MapDefinition
            {
                Name = "Zwillingsflüsse",
                Description = "Weites Land, zwei Flüsse mit Furten im Norden. Die Breed sitzt im Mittelstreifen.",
                BaseLand = true,
                Rivers = new[] { (V(-175f, -560f), V(-135f, 560f), 46f), (V(150f, -560f), V(190f, 560f), 46f) },
                Corridors = new[] { (V(-220f, 420f), V(-90f, 420f), 30f), (V(105f, 420f), V(235f, 420f), 30f) },
                Regions = new[]
                {
                    R("West-Süd", -370f, -260f, 120f, false, 0),
                    R("West-Nord", -370f, 260f, 120f, false, 50),
                    R("Mittelstreifen", 5f, 0f, 110f, true, 120),
                    R("Ost-Süd", 370f, -260f, 120f, false, 50),
                    R("Ost-Nord", 370f, 260f, 120f, false, 50),
                    R("Süd-Mühle", 10f, -380f, 80f, true, 60)
                },
                Starts = new[]
                {
                    S("West-Süd", "Südwest", -370f, -270f, 0), S("West-Nord", "Nordwest", -370f, 270f, 1),
                    S("Ost-Süd", "Südost", 370f, -270f, 3), S("Ost-Nord", "Nordost", 370f, 270f, 4)
                },
                BridgeSegments = new[]
                {
                    (V(-235f, -250f), V(-85f, -250f), "West-Brücke Süd"), (V(-228f, 120f), V(-78f, 120f), "West-Brücke Nord"),
                    (V(85f, -150f), V(235f, -150f), "Ost-Brücke Süd"), (V(95f, 250f), V(245f, 250f), "Ost-Brücke Nord")
                }
            },

            // 5 ─ Kraterland
            new MapDefinition
            {
                Name = "Kraterland",
                Description = "Vier Ecken auf festem Land, in der Mitte ein Kratersee mit der Brut-Insel. Vier lange Brücken.",
                BaseLand = true,
                Lakes = new[] { (V(0f, 0f), 215f), (V(-360f, 40f), 55f), (V(360f, -40f), 55f), (V(40f, 380f), 50f), (V(-40f, -380f), 50f) },
                Regions = new[]
                {
                    R("Südwest-Ebene", -340f, -340f, 130f, false, 0),
                    R("Südost-Ebene", 340f, -340f, 130f, false, 50),
                    R("Nordwest-Ebene", -340f, 340f, 130f, false, 50),
                    R("Nordost-Ebene", 340f, 340f, 130f, false, 50),
                    R("Krater-Insel", 0f, 0f, 78f, true, 110)
                },
                Starts = new[]
                {
                    S("Südwest-Ebene", "Südwest", -340f, -340f, 0), S("Südost-Ebene", "Südost", 340f, -340f, 1),
                    S("Nordwest-Ebene", "Nordwest", -340f, 340f, 2), S("Nordost-Ebene", "Nordost", 340f, 340f, 3)
                },
                BridgeLinks = new[] { (4, 0, "Krater-Brücke SW"), (4, 1, "Krater-Brücke SO"), (4, 2, "Krater-Brücke NW"), (4, 3, "Krater-Brücke NO") }
            },

            // 6 ─ Sieben Inseln
            new MapDefinition
            {
                Name = "Sieben Inseln",
                Description = "Sechs Inseln im Kreis um eine Mittelinsel, alle über Brücken verbunden. Viel Marine.",
                Regions = new[]
                {
                    R("Südwest-Insel", -286f, -165f, 135f, false, 0),
                    R("Südost-Insel", 286f, -165f, 135f, false, 50),
                    R("Nordwest-Insel", -286f, 165f, 135f, false, 50),
                    R("Nordost-Insel", 286f, 165f, 135f, false, 50),
                    R("Nord-Insel", 0f, 330f, 130f, true, 80),
                    R("Süd-Insel", 0f, -330f, 130f, true, 80),
                    R("Mittel-Insel", 0f, 0f, 120f, true, 110)
                },
                Starts = new[]
                {
                    S("Südwest-Insel", "Südwest", -290f, -170f, 0), S("Südost-Insel", "Südost", 290f, -170f, 1),
                    S("Nordwest-Insel", "Nordwest", -290f, 170f, 2), S("Nordost-Insel", "Nordost", 290f, 170f, 3)
                },
                BridgeLinks = new[]
                {
                    (0, 5, "Brücke SW–S"), (5, 1, "Brücke S–SO"), (1, 3, "Brücke SO–NO"), (3, 4, "Brücke NO–N"),
                    (4, 2, "Brücke N–NW"), (2, 0, "Brücke NW–SW"), (6, 0, "Speiche West"), (6, 3, "Speiche Ost")
                }
            },

            // 7 ─ Westfront (Pässe)
            new MapDefinition
            {
                Name = "Westfront",
                Description = "Alle Spieler im Westen, die Breed im Osten. Zwei schmale Pässe und eine Brücke dazwischen.",
                Lobes = new[]
                {
                    L(-330f, -330f, 190f), L(-330f, -110f, 190f), L(-330f, 110f, 190f), L(-330f, 330f, 190f),
                    L(330f, -330f, 190f), L(330f, -110f, 190f), L(330f, 110f, 190f), L(330f, 330f, 190f)
                },
                Corridors = new[] { (V(-170f, -280f), V(170f, -280f), 34f), (V(-170f, 280f), V(170f, 280f), 34f) },
                Regions = new[]
                {
                    R("West-Süd", -360f, -370f, 110f, false, 0),
                    R("West-Mitte-Süd", -360f, -125f, 110f, false, 50),
                    R("West-Mitte-Nord", -360f, 125f, 110f, false, 50),
                    R("West-Nord", -360f, 370f, 110f, false, 50),
                    R("Ost-Bastion Süd", 350f, -250f, 120f, true, 90),
                    R("Ost-Bastion Nord", 350f, 250f, 120f, true, 90),
                    R("Ost-Mitte", 330f, 0f, 100f, false, 70)
                },
                Starts = new[]
                {
                    S("West-Süd", "Südwest", -370f, -370f, 0), S("West-Mitte-Süd", "West-Süd", -370f, -125f, 1),
                    S("West-Mitte-Nord", "West-Nord", -370f, 125f, 2), S("West-Nord", "Nordwest", -370f, 370f, 3)
                },
                BridgeSegments = new[] { (V(-150f, 0f), V(150f, 0f), "Mittel-Brücke") }
            },

            // 8 ─ Halbmond
            new MapDefinition
            {
                Name = "Halbmond",
                Description = "Ein sichelförmiger Kontinent um eine Bucht. Die Breed auf der Nordinsel, lange Brücken zu den Spitzen.",
                Lobes = new[]
                {
                    L(-354f, 37f, 125f), L(-295f, -106f, 125f), L(-180f, -212f, 125f), L(0f, -260f, 125f),
                    L(180f, -212f, 125f), L(295f, -106f, 125f), L(354f, 37f, 125f)
                },
                Regions = new[]
                {
                    R("West-Spitze", -350f, 40f, 100f, false, 0),
                    R("Südwest-Bogen", -200f, -200f, 100f, false, 50),
                    R("Südost-Bogen", 200f, -200f, 100f, false, 50),
                    R("Ost-Spitze", 350f, 40f, 100f, false, 50),
                    R("Nord-Insel", 0f, 300f, 125f, true, 120),
                    R("Süd-Kap", 0f, -300f, 90f, false, 70)
                },
                Starts = new[]
                {
                    S("West-Spitze", "West", -350f, 40f, 0), S("Südwest-Bogen", "Südwest", -200f, -205f, 1),
                    S("Südost-Bogen", "Südost", 200f, -205f, 2), S("Ost-Spitze", "Ost", 350f, 40f, 3)
                },
                BridgeLinks = new[] { (4, 0, "Brücke Nord–West"), (4, 3, "Brücke Nord–Ost") }
            },

            // 9 ─ Festung Nord
            new MapDefinition
            {
                Name = "Festung Nord",
                Description = "Großer Südkontinent für alle Spieler, die Breed auf der Nordinsel – eine Landbrücke, zwei Seebrücken.",
                Lobes = new[]
                {
                    L(-330f, -300f, 200f), L(-110f, -320f, 200f), L(110f, -320f, 200f), L(330f, -300f, 200f),
                    L(-300f, -60f, 150f), L(0f, -90f, 160f), L(300f, -60f, 150f)
                },
                Corridors = new[] { (V(0f, 20f), V(0f, 230f), 40f) },
                Regions = new[]
                {
                    R("Südwest-Lager", -360f, -330f, 110f, false, 0),
                    R("Süd-West", -120f, -370f, 110f, false, 50),
                    R("Süd-Ost", 120f, -370f, 110f, false, 50),
                    R("Südost-Lager", 360f, -330f, 110f, false, 50),
                    R("Nord-Festung", 0f, 330f, 150f, true, 140),
                    R("West-Kap", -310f, -40f, 90f, false, 60),
                    R("Ost-Kap", 310f, -40f, 90f, false, 60)
                },
                Starts = new[]
                {
                    S("Südwest-Lager", "Südwest", -360f, -330f, 0), S("Süd-West", "Süd-West", -120f, -370f, 1),
                    S("Süd-Ost", "Süd-Ost", 120f, -370f, 2), S("Südost-Lager", "Südost", 360f, -330f, 3)
                },
                BridgeLinks = new[] { (5, 4, "West-Seebrücke"), (6, 4, "Ost-Seebrücke") }
            },

            // 10 ─ Großes Grasland
            new MapDefinition
            {
                Name = "Großes Grasland",
                Description = "Offenes Land ohne Brücken, nur ein paar Seen. Die Horde kommt von überall.",
                BaseLand = true,
                Lakes = new[] { (V(-180f, 60f), 60f), (V(190f, -70f), 65f), (V(40f, 250f), 55f), (V(-60f, -250f), 55f), (V(300f, 180f), 45f) },
                Regions = new[]
                {
                    R("Südwest-Gehöft", -350f, -350f, 120f, false, 0),
                    R("Südost-Gehöft", 350f, -350f, 120f, false, 50),
                    R("Nordwest-Gehöft", -350f, 350f, 120f, false, 50),
                    R("Nordost-Gehöft", 350f, 350f, 120f, false, 50),
                    R("Grasland-Mitte", 0f, 0f, 120f, true, 130)
                },
                Starts = new[]
                {
                    S("Südwest-Gehöft", "Südwest", -350f, -350f, 0), S("Südost-Gehöft", "Südost", 350f, -350f, 1),
                    S("Nordwest-Gehöft", "Nordwest", -350f, 350f, 2), S("Nordost-Gehöft", "Nordost", 350f, 350f, 3)
                }
            }
        };

        private static Vector2[] Concat(Vector2[] a, Vector2[] b)
        {
            var r = new Vector2[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }

        /// <summary>
        /// Erweiterungs-Masse-Punkte: fest aus der Karte oder automatisch auf festem Land verteilt
        /// (deterministisch, damit Host und Clients dieselben Punkte haben).
        /// </summary>
        public static List<Vector2> GetExpansionDeposits(MapDefinition map)
        {
            if (map.Expansions != null) return new List<Vector2>(map.Expansions);
            var result = new List<Vector2>();
            var rng = new System.Random(map.Name.Length * 7919 + map.Starts.Length * 31 + (int)map.Regions[0].Center.x);
            for (float z = -440f; z <= 440f; z += 115f)
            {
                for (float x = -440f; x <= 440f; x += 115f)
                {
                    var p = new Vector2(x + (float)(rng.NextDouble() * 60.0 - 30.0), z + (float)(rng.NextDouble() * 60.0 - 30.0));
                    if (!IsSolidGround(map, p, 7f)) continue;
                    bool ok = true;
                    for (int s = 0; s < map.Starts.Length && ok; s++) ok = Vector2.Distance(p, map.Starts[s].Position) > 75f;
                    for (int r = 0; r < map.Regions.Length && ok; r++)
                        if (map.Regions[r].Civilians > 0) ok = Vector2.Distance(p, map.Regions[r].Center) > 45f;
                    for (int k = 0; k < result.Count && ok; k++) ok = Vector2.Distance(p, result[k]) > 60f;
                    if (ok) result.Add(p);
                    if (result.Count >= 28) return result;
                }
            }
            return result;
        }

        /// <summary>Fester, trockener Boden in einem kleinen Umkreis (aus der Höhenformel, ohne gebautes Terrain).</summary>
        public static bool IsSolidGround(MapDefinition map, Vector2 p, float radius)
        {
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (EvaluateHeight(map, p.x + dx * radius, p.y + dz * radius) < WaterLevel + 1.2f) return false;
            return true;
        }

        private static readonly Dictionary<int, Texture2D> PreviewCache = new Dictionary<int, Texture2D>();

        /// <summary>Kleine Draufsicht der Karte für Auswahl und Lobby (Wasser, Strand, Land, Hügel).</summary>
        public static Texture2D GetPreview(int index, int size = 160)
        {
            index = Mathf.Clamp(index, 0, All.Length - 1);
            if (PreviewCache.TryGetValue(index, out var cached) && cached != null) return cached;
            var map = All[index];
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            Color32 deep = new Color32(17, 42, 66, 255), shallow = new Color32(36, 78, 104, 255), sand = new Color32(176, 158, 112, 255);
            Color32 grass = new Color32(64, 116, 76, 255), hill = new Color32(92, 132, 88, 255);
            for (int z = 0; z < size; z++)
            {
                float wz = ((z + 0.5f) / size - 0.5f) * MapSize;
                for (int x = 0; x < size; x++)
                {
                    float wx = ((x + 0.5f) / size - 0.5f) * MapSize;
                    float h = EvaluateHeight(map, wx, wz);
                    px[z * size + x] = h < WaterLevel - 2f ? deep : h < WaterLevel + 0.45f ? shallow : h < WaterLevel + 1.8f ? sand : h > WaterLevel + 7f ? hill : grass;
                }
            }
            // Brücken als helle Linien
            void Line(Vector2 a, Vector2 b)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / (MapSize / size));
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)Mathf.Max(1, steps));
                    int x = Mathf.Clamp(Mathf.FloorToInt((p.x / MapSize + 0.5f) * size), 0, size - 1);
                    int z = Mathf.Clamp(Mathf.FloorToInt((p.y / MapSize + 0.5f) * size), 0, size - 1);
                    var cur = px[z * size + x];
                    bool water = cur.Equals(deep) || cur.Equals(shallow);
                    if (water) px[z * size + x] = new Color32(210, 210, 200, 255); // Brücke nur über Wasser zeichnen
                }
            }
            foreach (var s in map.BridgeSegments) Line(s.a, s.b);
            foreach (var l in map.BridgeLinks) Line(map.Regions[l.a].Center, map.Regions[l.b].Center);
            tex.SetPixels32(px);
            tex.Apply(false);
            PreviewCache[index] = tex;
            return tex;
        }
    }
}
