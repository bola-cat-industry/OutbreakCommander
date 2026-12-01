using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Units;

namespace OutbreakCommander.Gameplay
{
    public enum FormationType
    {
        Linie = 0,
        Block = 1,
        Keil = 2
    }

    /// <summary>
    /// Verteilt eine Gruppe auf Zielpunkte in Formation.
    /// - Nahkämpfer vorne, Fernkampf dahinter, Techniker ganz hinten.
    /// - Innerhalb einer Reihe behält jede Einheit ihre Seite (links bleibt links), damit sich Wege nicht kreuzen.
    /// - Blickrichtung: senkrecht zur gezogenen Linie (Rechts-Ziehen) oder sonst die Laufrichtung der Gruppe.
    /// </summary>
    public static class FormationPlanner
    {
        public const float MinSpacing = 3.8f;
        private const int MaxPerRow = 16;

        public static string DisplayName(FormationType type) => type switch
        {
            FormationType.Block => "BLOCK",
            FormationType.Keil => "KEIL",
            _ => "LINIE"
        };

        /// <param name="units">Einheiten der Gruppe (Gebäude werden ignoriert).</param>
        /// <param name="center">Mittelpunkt des Ziels.</param>
        /// <param name="dragVector">Gezogene Linie (Ende − Anfang). Null-Vektor = keine Linie gezogen.</param>
        /// <param name="result">Wird gefüllt mit (Einheit, Zielpunkt).</param>
        public static void Plan(IReadOnlyList<UnitActor> units, Vector3 center, Vector3 dragVector, FormationType type,
            List<(UnitActor unit, Vector3 target)> result)
        {
            result.Clear();
            var group = new List<UnitActor>(units.Count);
            Vector3 groupCenter = Vector3.zero;
            float maxRadius = 0f;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Stats.IsBuilding) continue;
                group.Add(u);
                groupCenter += u.transform.position;
                maxRadius = Mathf.Max(maxRadius, u.Stats.Radius);
            }
            if (group.Count == 0) return;
            groupCenter /= group.Count;

            // Achsen: right = entlang der Front, forward = Blickrichtung
            dragVector.y = 0f;
            float dragLength = dragVector.magnitude;
            Vector3 right;
            if (dragLength > 3f)
            {
                right = dragVector / dragLength;
            }
            else
            {
                Vector3 dir = center - groupCenter;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
                right = Vector3.Cross(Vector3.up, dir.normalized);
            }
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            float spacing = Mathf.Max(MinSpacing, maxRadius * 2.2f);

            // Reihen-Reihenfolge: kurze Reichweite vorne, Techniker hinten
            group.Sort((a, b) =>
            {
                int c = FrontRank(a).CompareTo(FrontRank(b));
                return c != 0 ? c : a.UnitId.CompareTo(b.UnitId);
            });

            int count = group.Count;
            var rowSizes = BuildRowSizes(count, type, dragLength, spacing);
            int rows = rowSizes.Count;
            float depthStep = spacing * (type == FormationType.Keil ? 0.9f : 1f);
            // Formation um den Zielpunkt zentrieren (vorderste Reihe liegt vor dem Ziel)
            float frontOffset = (rows - 1) * depthStep * 0.5f;

            int next = 0;
            var rowUnits = new List<UnitActor>(MaxPerRow);
            for (int r = 0; r < rows; r++)
            {
                int n = rowSizes[r];
                rowUnits.Clear();
                for (int k = 0; k < n && next < count; k++) rowUnits.Add(group[next++]);

                // Seiten beibehalten: Einheiten nach ihrer Lage entlang der Front sortieren
                rowUnits.Sort((a, b) => Vector3.Dot(a.transform.position - groupCenter, right)
                    .CompareTo(Vector3.Dot(b.transform.position - groupCenter, right)));

                float rowDepth = frontOffset - r * depthStep;
                for (int k = 0; k < rowUnits.Count; k++)
                {
                    // Mittig in der Reihe; beim Keil entsteht die Spitze durch 1, 2, 3 … Einheiten pro Reihe
                    float lateral = (k - (rowUnits.Count - 1) * 0.5f) * spacing;
                    result.Add((rowUnits[k], center + right * lateral + forward * rowDepth));
                }
            }
        }

        private static List<int> BuildRowSizes(int count, FormationType type, float dragLength, float spacing)
        {
            var sizes = new List<int>();
            if (type == FormationType.Keil)
            {
                // 1, 2, 3, 4 … Einheiten pro Reihe
                int remaining = count;
                for (int r = 1; remaining > 0; r++)
                {
                    int n = Mathf.Min(r, remaining);
                    sizes.Add(n);
                    remaining -= n;
                }
                return sizes;
            }

            int perRow;
            if (dragLength > 3f)
                perRow = Mathf.Clamp(Mathf.FloorToInt(dragLength / spacing) + 1, 1, MaxPerRow);
            else if (type == FormationType.Block)
                perRow = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(count * 1.6f)), 1, MaxPerRow);
            else
                perRow = Mathf.Min(count, MaxPerRow);

            int left = count;
            while (left > 0)
            {
                int n = Mathf.Min(perRow, left);
                sizes.Add(n);
                left -= n;
            }
            return sizes;
        }

        private static float FrontRank(UnitActor u)
        {
            if (u.IsBuilderUnit) return 10000f;
            return u.EffectiveAttackRange;
        }
    }
}
