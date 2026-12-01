using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Reichweiten-Anzeige: Für ausgewählte Einheiten und Gebäude werden Kreise auf den Boden gezeichnet –
    /// rot = Waffenreichweite, gelb = Bau-/Nano-Reichweite, blau = Schildkuppel. Beim Platzieren eines
    /// Gebäudes zeigt der Bau-Geist dessen Reichweite. Die Kreise folgen dem Gelände.
    /// </summary>
    public partial class RtsPlayerController
    {
        private const int RingSegments = 56;
        private const int MaxRings = 36;

        private readonly List<LineRenderer> _ringPool = new List<LineRenderer>();
        private readonly HashSet<long> _ringDedup = new HashSet<long>();
        private int _ringsUsed;
        private readonly HashSet<UnitArchetype> _ringArchetypes = new HashSet<UnitArchetype>();

        private static readonly Color RingAttack = new Color(1f, 0.32f, 0.28f, 0.85f);
        private static readonly Color RingBuild = new Color(1f, 0.82f, 0.25f, 0.8f);
        private static readonly Color RingShield = new Color(0.35f, 0.75f, 1f, 0.8f);

        private void LateUpdate()
        {
            _ringsUsed = 0;
            _ringDedup.Clear();
            var sim = MatchSimulation.Instance;
            if (sim != null && sim.MapGrid != null)
            {
                // Gruppen: nur ein Satz Kreise je Einheitentyp (sonst liegen 20 fast gleiche Kreise übereinander)
                _ringArchetypes.Clear();
                bool group = SelectedUnits.Count > 1;
                for (int i = 0; i < SelectedUnits.Count && _ringsUsed < MaxRings; i++)
                {
                    var u = SelectedUnits[i];
                    if (u == null || !u.IsAlive) continue;
                    if (group && !u.Stats.IsBuilding && !_ringArchetypes.Add(u.Archetype)) continue;
                    DrawRangesFor(sim, u.transform.position, u.EffectiveAttackRange, u.CanNanoBeam ? (u.IsEngineeringStation ? 36f : UnitActor.NanoBuildRange) : 0f, u.AreaShieldRadius);
                }

                // Bergebereich beim Ziehen
                if (IsReclaimAreaDragging)
                    DrawRing(sim, ReclaimAreaCenter, ReclaimAreaPreviewRadius, new Color(0.95f, 0.75f, 0.35f, 0.9f));

                // Bau-Geist: Reichweite des Gebäudes, das gerade platziert wird
                if (PendingBuildArchetype.HasValue && _placementGhost != null && _placementGhost.activeSelf)
                {
                    var st = UnitDefinitions.Get(PendingBuildArchetype.Value);
                    float range = st.AttackRange * sim.LocalFaction.WeaponRangeMultiplier;
                    DrawRangesFor(sim, _placementGhost.transform.position, range, 0f, 0f);
                }
            }

            for (int i = _ringsUsed; i < _ringPool.Count; i++)
                if (_ringPool[i].enabled) _ringPool[i].enabled = false;
        }

        private void DrawRangesFor(MatchSimulation sim, Vector3 center, float attackRange, float buildRange, float shieldRadius)
        {
            if (attackRange > 1f) DrawRing(sim, center, attackRange, RingAttack);
            if (buildRange > 1f) DrawRing(sim, center, buildRange, RingBuild);
            if (shieldRadius > 1f) DrawRing(sim, center, shieldRadius, RingShield);
        }

        private void DrawRing(MatchSimulation sim, Vector3 center, float radius, Color color)
        {
            if (_ringsUsed >= MaxRings) return;

            // Gleiche Kreise (z. B. 20 Panzer an fast derselben Stelle) nur einmal zeichnen
            long key = ((long)Mathf.RoundToInt(center.x / 3f) << 40) ^ ((long)Mathf.RoundToInt(center.z / 3f) << 20) ^ Mathf.RoundToInt(radius * 4f);
            if (!_ringDedup.Add(key)) return;

            LineRenderer lr;
            if (_ringsUsed < _ringPool.Count) lr = _ringPool[_ringsUsed];
            else
            {
                var go = new GameObject("RangeRing");
                go.transform.SetParent(transform, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = true;
                lr.positionCount = RingSegments;
                lr.startWidth = 0.35f;
                lr.endWidth = 0.35f;
                lr.sharedMaterial = MaterialLibrary.GetParticleMaterial("RangeRing", Color.white);
                _ringPool.Add(lr);
            }
            _ringsUsed++;

            lr.enabled = true;
            lr.startColor = color;
            lr.endColor = color;
            float width = Mathf.Clamp(radius * 0.012f, 0.3f, 1.6f); // bei großen Kreisen etwas dicker, damit sie aus der Ferne sichtbar bleiben
            lr.startWidth = width;
            lr.endWidth = width;
            for (int k = 0; k < RingSegments; k++)
            {
                float a = k * Mathf.PI * 2f / RingSegments;
                var p = new Vector3(center.x + Mathf.Cos(a) * radius, 0f, center.z + Mathf.Sin(a) * radius);
                p.y = Mathf.Max(sim.MapGrid.SampleHeight(p.x, p.z), OutbreakCommander.World.TerrainBuilder2120.WaterLevel) + 0.6f;
                lr.SetPosition(k, p);
            }
        }
    }
}
