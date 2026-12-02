using System;
using System.Collections;
using System.IO;
using UnityEngine;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Entwickler-Startoption zum Prüfen ohne Klicken:
    ///   OutbreakCommander -autostart [-fog] [-shots ORDNER]
    /// startet ein Solo-Spiel (mit -fog im Nebel des Krieges), speichert nach einigen Sekunden je ein Bild
    /// nah und aus der strategischen Draufsicht in ORDNER und beendet das Spiel.
    /// Ohne -autostart passiert nichts.
    /// </summary>
    public class DevAutostart : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-autostart") < 0) return;
            new GameObject("DevAutostart").AddComponent<DevAutostart>();
        }

        private IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            bool fog = Array.IndexOf(args, "-fog") >= 0;
            int si = Array.IndexOf(args, "-shots");
            string dir = si >= 0 && si + 1 < args.Length ? args[si + 1] : null;

            yield return new WaitForSecondsRealtime(4f);
            MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
            FogOfWar.EnabledThisMatch = fog; // nur für dieses Match, gespeicherte Einstellung bleibt unberührt
            if (Array.IndexOf(args, "-iconsample") >= 0) SpawnIconSample();
            if (Array.IndexOf(args, "-collisiontest") >= 0) { yield return CollisionTest(dir); Application.Quit(); yield break; }
            Debug.Log($"[DevAutostart] Solo-Start, Nebel: {fog}");

            yield return new WaitForSecondsRealtime(6f);
            if (dir != null) yield return Shot(Path.Combine(dir, "close.png"));

            StrategicCameraController.Instance?.SetZoomImmediate(175f);
            yield return new WaitForSecondsRealtime(3f);
            if (dir != null) yield return Shot(Path.Combine(dir, "strategic.png"));

            Debug.Log($"[DevAutostart] Fertig. Nebel aktiv: {FogOfWar.Active}");
            Application.Quit();
        }

        /// <summary>Reihe aus T1–T4-Einheiten und Nebengebäuden neben dem Startpunkt, um die Icons zu vergleichen.</summary>
        private static void SpawnIconSample()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            Units.UnitArchetype[] row =
            {
                Units.UnitArchetype.RifleSquad, Units.UnitArchetype.LightTank, Units.UnitArchetype.MobileArtilleryT1,
                Units.UnitArchetype.GatlingBotT2, Units.UnitArchetype.HeavyTankT2, Units.UnitArchetype.FlameTank,
                Units.UnitArchetype.SiegeMech, Units.UnitArchetype.SniperBotT3, Units.UnitArchetype.MobileArtillery,
                Units.UnitArchetype.ExpTitanAegis, Units.UnitArchetype.Gunship, Units.UnitArchetype.AirScoutT1,
                Units.UnitArchetype.MassStorage, Units.UnitArchetype.EnergyStorage, Units.UnitArchetype.PowerGenerator, Units.UnitArchetype.DefenseTurret
            };
            Vector3 c = sim.PlayerSpawnPoint;
            for (int i = 0; i < row.Length; i++)
            {
                Vector3 p = c + new Vector3(-56f + i * 8f, 0f, 22f);
                p.y = sim.MapGrid.SampleHeight(p.x, p.z);
                sim.SpawnUnit(0, row[i], p, constructed: true);
            }
        }

        /// <summary>
        /// 8 Panzer übereinander, eine Fabrik im Weg, Fahrbefehl hindurch: prüft Ausweichen und Auseinanderschieben.
        /// Ergebnis steht im Log ([DevAutostart] Kollision …).
        /// </summary>
        private static IEnumerator CollisionTest(string dir)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) yield break;
            Vector3 c = sim.PlayerSpawnPoint + new Vector3(60f, 0f, 0f);
            Vector3 fabPos = c + new Vector3(0f, 0f, 22f);
            fabPos.y = sim.MapGrid.SampleHeight(fabPos.x, fabPos.z);
            var fab = sim.SpawnUnit(0, Units.UnitArchetype.LandFactory, fabPos, constructed: true);
            var tanks = new System.Collections.Generic.List<Units.UnitActor>();
            Vector3 start = c; start.y = sim.MapGrid.SampleHeight(start.x, start.z);
            for (int i = 0; i < 8; i++) tanks.Add(sim.SpawnUnit(0, Units.UnitArchetype.LightTank, start, constructed: true));
            yield return new WaitForSecondsRealtime(1f);
            Vector3 goal = c + new Vector3(0f, 0f, 50f);
            foreach (var t in tanks) t.IssueMove(goal, false);
            StrategicCameraController.Instance?.FocusOn(fabPos, 70f);
            for (int sec = 0; sec < 18; sec++)
            {
                yield return new WaitForSecondsRealtime(1f);
                var sb = new System.Text.StringBuilder($"[DevAutostart] t={sec + 1}s");
                foreach (var t in tanks)
                {
                    Vector3 rel = t.transform.position - c;
                    sb.Append($" ({rel.x:0.0},{rel.z:0.0}{(t.CurrentMoveTarget.HasValue ? "" : " fertig")})");
                }
                Debug.Log(sb.ToString());
            }
            if (dir != null) yield return Shot(Path.Combine(dir, "collision.png"));

            float minPair = float.MaxValue; int insideFab = 0; float maxFromGoal = 0f;
            for (int i = 0; i < tanks.Count; i++)
            {
                Vector3 p = tanks[i].transform.position;
                if (Mathf.Abs(p.x - fabPos.x) < fab.Stats.Radius && Mathf.Abs(p.z - fabPos.z) < fab.Stats.Radius) insideFab++;
                maxFromGoal = Mathf.Max(maxFromGoal, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(goal.x, goal.z)));
                for (int j = i + 1; j < tanks.Count; j++)
                    minPair = Mathf.Min(minPair, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(tanks[j].transform.position.x, tanks[j].transform.position.z)));
            }
            Debug.Log($"[DevAutostart] Kollision: in Fabrik={insideFab}, kleinster Abstand={minPair:0.0} m, weitester vom Ziel={maxFromGoal:0.0} m, Körperradius={tanks[0].BodyRadius:0.0} m");
        }

        private static IEnumerator Shot(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log($"[DevAutostart] Bild: {path}");
        }
    }
}
