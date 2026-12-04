using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Angriffsbefehl per Rechtsklick auf Zombie, Nest oder Breed-Bau, dazu die Anzeige:
    /// roter Ring um das befohlene Ziel und Ziellinien der ausgewählten Einheiten zu dem, worauf sie gerade feuern.
    /// </summary>
    public partial class RtsPlayerController
    {
        private int _markKind;           // MatchSimulation.AttackKind*
        private int _markId;
        private float _markUntil;
        private LineRenderer _markRing;
        private readonly List<LineRenderer> _aimLines = new List<LineRenderer>();

        /// <summary>Feind unter dem Mauszeiger (nur was man sieht bzw. kennt). Liefert Art und ID für den Befehl.</summary>
        private bool PickEnemyAt(Vector2 screenPos, out int kind, out int id)
        {
            kind = 0; id = 0;
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null) return false;
            float best = float.MaxValue;

            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
            {
                for (int i = 0; i < zs.Count; i++)
                {
                    var z = zs[i];
                    if (z.Hp <= 0f || !FogOfWar.IsDetected(z.Position)) continue;
                    float pick = Mathf.Max(16f, ScreenRadius(cam, z.Position, z.Radius) * 1.3f);
                    float d = ScreenDist(cam, z.Position + Vector3.up * (z.IsAir ? 7.5f : 1f), screenPos);
                    if (d <= pick && d / pick < best) { best = d / pick; kind = MatchSimulation.AttackKindZombie; id = z.ZombieId; }
                }
            }
            for (int i = 0; i < sim.Hives.Count; i++)
            {
                var h = sim.Hives[i];
                if (h == null || !h.IsAlive || !FogOfWar.IsKnown(h)) continue;
                float pick = Mathf.Max(24f, ScreenRadius(cam, h.transform.position, 7f));
                float d = ScreenDist(cam, h.transform.position + Vector3.up * 3f, screenPos);
                if (d <= pick && d / pick + 0.2f < best) { best = d / pick + 0.2f; kind = MatchSimulation.AttackKindHive; id = i; }
            }
            for (int i = 0; i < sim.BreedStructures.Count; i++)
            {
                var s = sim.BreedStructures[i];
                if (s == null || !s.IsAlive || !FogOfWar.IsKnown(s)) continue;
                float pick = Mathf.Max(20f, ScreenRadius(cam, s.transform.position, s.Radius + 1f));
                float d = ScreenDist(cam, s.transform.position + Vector3.up * 2f, screenPos);
                if (d <= pick && d / pick + 0.1f < best) { best = d / pick + 0.1f; kind = MatchSimulation.AttackKindStructure; id = s.Id; }
            }
            return kind != 0;
        }

        /// <summary>Baum, Fels oder Wrack unter dem Mauszeiger (Fangzone nach Bildschirmgröße, mindestens 14 px).</summary>
        private ReclaimableProp PickPropAt(Vector2 screenPos)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null) return null;
            ReclaimableProp best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < sim.Reclaimables.Count; i++)
            {
                var p = sim.Reclaimables[i];
                if (p == null || p.IsDepleted) continue;
                float pick = Mathf.Max(14f, ScreenRadius(cam, p.transform.position, 1.6f) * 1.2f);
                float d = ScreenDist(cam, p.transform.position + Vector3.up, screenPos);
                if (d <= pick && d / pick < bestScore) { bestScore = d / pick; best = p; }
            }
            return best;
        }

        private static float ScreenDist(Camera cam, Vector3 world, Vector2 screenPos)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return float.MaxValue;
            return Vector2.Distance(new Vector2(sp.x, sp.y), screenPos);
        }

        private static float ScreenRadius(Camera cam, Vector3 world, float radius)
        {
            Vector3 a = cam.WorldToScreenPoint(world);
            Vector3 b = cam.WorldToScreenPoint(world + cam.transform.right * Mathf.Max(0.5f, radius));
            return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
        }

        /// <summary>Rechtsklick auf einen Feind: alle bewaffneten ausgewählten Einheiten greifen genau ihn an.</summary>
        private bool TryRightClickAttack(Vector2 screenPos)
        {
            bool anyArmed = SelectedUnits.Exists(u => u != null && u.IsAlive && u.Stats.AttackDamage > 0f);
            if (!anyArmed || !PickEnemyAt(screenPos, out int kind, out int id)) return false;

            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.AttackTarget,
                TargetIds = GetSelectedIds(),
                ParamInt = id,
                FormationRight = new Vector3(kind, 0f, 0f)
            });
            _markKind = kind;
            _markId = id;
            _markUntil = Time.unscaledTime + 30f;
            SynthAudioManager.Instance?.PlayConfirmBlip();
            return true;
        }

        private bool TryGetMarkPos(out Vector3 pos, out float radius)
        {
            pos = default; radius = 1f;
            var sim = MatchSimulation.Instance;
            if (sim == null || _markKind == 0 || Time.unscaledTime > _markUntil) return false;
            if (_markKind == MatchSimulation.AttackKindZombie)
            {
                var z = sim.HordeManager?.FindZombieById(_markId);
                if (z == null || z.Hp <= 0f || !FogOfWar.IsDetected(z.Position)) return false;
                pos = z.Position + (z.IsAir ? Vector3.up * 7.5f : Vector3.zero); radius = Mathf.Max(1.2f, z.Radius * 1.4f);
                return true;
            }
            if (_markKind == MatchSimulation.AttackKindHive)
            {
                if (_markId < 0 || _markId >= sim.Hives.Count) return false;
                var h = sim.Hives[_markId];
                if (h == null || !h.IsAlive) return false;
                pos = h.transform.position; radius = 8f;
                return true;
            }
            var s = sim.FindBreedStructureById(_markId);
            if (s == null || !s.IsAlive) return false;
            pos = s.transform.position; radius = s.Radius + 1.5f;
            return true;
        }

        /// <summary>Zielring und Ziellinien jedes Frame aktualisieren.</summary>
        private void UpdateAttackMarkers()
        {
            if (_markRing == null)
            {
                var go = new GameObject("AttackMarkRing");
                _markRing = go.AddComponent<LineRenderer>();
                _markRing.loop = true;
                _markRing.positionCount = 32;
                _markRing.useWorldSpace = true;
                _markRing.widthMultiplier = 0.35f;
                _markRing.sharedMaterial = MaterialLibrary.GetParticleMaterial("AttackMark", Palette.UiDanger);
                _markRing.startColor = Palette.UiDanger;
                _markRing.endColor = Palette.UiDanger;
            }

            bool hasMark = TryGetMarkPos(out Vector3 mp, out float mr);
            if (!hasMark) _markKind = 0;
            _markRing.enabled = hasMark;
            if (hasMark)
            {
                float pulse = mr * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 8f));
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI * 2f / 32f;
                    _markRing.SetPosition(i, mp + new Vector3(Mathf.Cos(a) * pulse, 0.6f, Mathf.Sin(a) * pulse));
                }
            }

            // Ziellinien: ausgewählte Einheiten, die gerade feuern (bis 1,2 s nach dem letzten Schuss)
            int used = 0;
            for (int i = 0; i < SelectedUnits.Count && used < 40; i++)
            {
                var u = SelectedUnits[i];
                if (u == null || !u.IsAlive || Time.time - u.LastAimTime > 1.2f) continue;
                if (used >= _aimLines.Count)
                {
                    var go = new GameObject("AimLine");
                    var lr = go.AddComponent<LineRenderer>();
                    lr.positionCount = 2;
                    lr.widthMultiplier = 0.12f;
                    lr.sharedMaterial = MaterialLibrary.GetParticleMaterial("AimLine", Palette.UiDanger);
                    Color c = Palette.WithAlpha(Palette.UiDanger, 0.55f);
                    lr.startColor = c;
                    lr.endColor = c;
                    _aimLines.Add(lr);
                }
                var line = _aimLines[used++];
                line.enabled = true;
                line.SetPosition(0, u.transform.position + Vector3.up * 1.5f);
                line.SetPosition(1, u.LastAimPos);
            }
            for (int i = used; i < _aimLines.Count; i++) _aimLines[i].enabled = false;
        }
    }
}
