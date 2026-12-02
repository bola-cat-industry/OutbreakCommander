using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Wem gehört was: Teamfarben-Ring im Koop und geplante Bauaufträge.
    /// Ein geplanter Auftrag (Bauplan, an dem noch kein Techniker arbeitet) ist nur für den Besitzer sichtbar,
    /// blockiert keine Mitspieler und wird erst zum echten Gebäude, wenn ein eigener Techniker anfängt.
    /// </summary>
    public partial class UnitActor
    {
        /// <summary>Im Koop an: farbiger Ring unter jeder Einheit (Spieler 1 Blau, 2 Orange, 3 Grün, 4 Violett).</summary>
        public static bool ShowTeamColors { get; set; }

        /// <summary>Spieler, aus dessen Sicht Sichtbarkeit entschieden wird (lokaler Spieler).</summary>
        public static int LocalViewerId { get; set; }

        /// <summary>Bauplan, an dem noch niemand baut. Nur für den Besitzer sichtbar, blockiert keine Mitspieler.</summary>
        public bool IsPlanned { get; private set; }

        public bool IsVisibleToLocalPlayer => !IsPlanned || PlayerId == LocalViewerId;

        private LineRenderer _teamRing;
        private Renderer[] _ownershipRenderers;
        private bool _hiddenForLocal;

        // Geister-Darstellung geplanter Gebäude: Originalmaterialien merken und durch ein durchsichtiges ersetzen
        private MeshRenderer[] _ghostRenderers;
        private Material[][] _ghostOriginals;
        private bool _ghostApplied;

        public void SetPlanned(bool planned)
        {
            if (IsPlanned == planned && _ownershipRenderers != null) return;
            IsPlanned = planned;
            RefreshOwnerVisibility();
            ApplyGhostLook(planned);
            UpdateBuildScale();
        }

        /// <summary>Fremde Baupläne ausblenden (Renderer bleiben aktiv, werden nur nicht gezeichnet).</summary>
        public void RefreshOwnerVisibility()
        {
            bool hide = !IsVisibleToLocalPlayer;
            if (_ownershipRenderers != null && hide == _hiddenForLocal) return;
            _hiddenForLocal = hide;
            _ownershipRenderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _ownershipRenderers.Length; i++)
                if (_ownershipRenderers[i] != null) _ownershipRenderers[i].forceRenderingOff = hide;
        }

        /// <summary>
        /// Geplant = durchsichtiger Umriss in voller Größe, ohne Baugerüst und Lebensbalken.
        /// Sobald ein Techniker anfängt, kommen die echten Materialien zurück und das Gerüst wächst.
        /// </summary>
        private void ApplyGhostLook(bool ghost)
        {
            var hpBg = _hpBarFill != null ? _hpBarFill.parent : null;
            if (hpBg != null) hpBg.gameObject.SetActive(!ghost);
            if (ghost == _ghostApplied) return;

            if (ghost)
            {
                Color baseCol = ShowTeamColors ? Palette.TeamColor(PlayerId) : Palette.CivilianAccent;
                var mat = MaterialLibrary.GetUnlit($"PlannedGhost{(ShowTeamColors ? PlayerId : -1)}", Palette.WithAlpha(baseCol, 0.3f), transparent: true);
                Transform hpRoot = hpBg;
                Transform sel = _selectionRing;
                var all = GetComponentsInChildren<MeshRenderer>(true);
                var list = new System.Collections.Generic.List<MeshRenderer>(all.Length);
                for (int i = 0; i < all.Length; i++)
                {
                    var r = all[i];
                    if (r == null) continue;
                    if (hpRoot != null && r.transform.IsChildOf(hpRoot)) continue;
                    if (sel != null && r.transform.IsChildOf(sel)) continue;
                    list.Add(r);
                }
                _ghostRenderers = list.ToArray();
                _ghostOriginals = new Material[_ghostRenderers.Length][];
                for (int i = 0; i < _ghostRenderers.Length; i++)
                {
                    var r = _ghostRenderers[i];
                    _ghostOriginals[i] = r.sharedMaterials;
                    var mats = new Material[_ghostOriginals[i].Length];
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else if (_ghostRenderers != null)
            {
                for (int i = 0; i < _ghostRenderers.Length; i++)
                {
                    var r = _ghostRenderers[i];
                    if (r == null) continue;
                    r.sharedMaterials = _ghostOriginals[i];
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                _ghostRenderers = null;
                _ghostOriginals = null;
            }
            _ghostApplied = ghost;
        }

        /// <summary>Einheit an einen anderen Spieler übergeben (Teilen im Koop). Befehle werden gelöscht.</summary>
        public void TransferOwnership(int newPlayerId, bool clearOrders = true)
        {
            if (newPlayerId == PlayerId) return;
            if (ShowTeamColors) UnitMeshFactory.RecolorTeam(_modelRoot, PlayerId, newPlayerId);
            PlayerId = newPlayerId;
            if (clearOrders && !Stats.IsBuilding) StopAllOrders();
            if (IsSelected) SetSelected(false);
            if (_teamRing != null) { Destroy(_teamRing.gameObject); _teamRing = null; }
            CreateTeamRing();
            _ownershipRenderers = null;
            RefreshOwnerVisibility();
        }

        private void CreateTeamRing()
        {
            if (!ShowTeamColors) return;

            var go = new GameObject("TeamRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            _teamRing = go.AddComponent<LineRenderer>();
            _teamRing.useWorldSpace = false;
            _teamRing.loop = true;
            const int segments = 28;
            _teamRing.positionCount = segments;
            float radius = Stats.Radius * 1.35f + 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                _teamRing.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            float width = Stats.IsBuilding ? 0.45f : 0.28f;
            _teamRing.startWidth = width;
            _teamRing.endWidth = width;
            Color c = Palette.TeamColor(PlayerId);
            _teamRing.sharedMaterial = MaterialLibrary.GetParticleMaterial($"TeamRing{PlayerId}", c);
            _teamRing.startColor = c;
            _teamRing.endColor = c;
        }
    }
}
