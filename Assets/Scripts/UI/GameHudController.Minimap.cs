using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Networking;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.UI
{
    /// <summary>Taktische Minimap und Schnellwahl-Leiste (ACU, Armee, untätige Techniker/Fabriken).</summary>
    public partial class GameHudController
    {
        // Interactive 1000m Minimap + Quick-Finder Bar
        private UnityEngine.UI.RawImage _minimapImage;
        private Texture2D _minimapTex;
        private Color32[] _minimapPixels;
        private float _minimapRefreshTimer;
        private TextMeshProUGUI _idleTechBtnText;
        private UnityEngine.UI.Image _idleTechBtnImg;
        private TextMeshProUGUI _idleFacBtnText;
        private UnityEngine.UI.Image _idleFacBtnImg;
        private TextMeshProUGUI _acuBtnText;
        private UnityEngine.UI.Image _acuBtnImg;
        private TextMeshProUGUI _iconsToggleText;
        private UnityEngine.UI.Image _iconsToggleImg;
        public bool AlwaysShowStrategicIcons { get; set; } = true;
        private void BuildTacticalMinimap(RectTransform hudRect)
        {
            // QUICK-FINDER BAR right above the 1000m Minimap!
            var finderPanel = CreatePanel("QuickFinderBar", hudRect, Palette.UiPanel, Palette.UiBorder);
            finderPanel.anchorMin = new Vector2(1f, 0f);
            finderPanel.anchorMax = new Vector2(1f, 0f);
            finderPanel.pivot = new Vector2(1f, 0f);
            finderPanel.anchoredPosition = new Vector2(-14f, DeckTop + 256f);
            finderPanel.sizeDelta = new Vector2(236f, 38f);

            var acuBtn = CreateButton(finderPanel, "FindAcuBtn", "ACU [,]", Palette.PlayerDark, Palette.PlayerPrimary, () => RtsPlayerController.Instance?.SelectCommander());
            PlaceButton(acuBtn, new Vector2(6f, 6f), new Vector2(108f, 26f));
            _acuBtnImg = acuBtn.GetComponent<UnityEngine.UI.Image>();
            _acuBtnText = acuBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_acuBtnText != null) { _acuBtnText.enableAutoSizing = true; _acuBtnText.fontSizeMin = 8.5f; _acuBtnText.fontSizeMax = 11.5f; }

            var armyBtn = CreateButton(finderPanel, "FindArmyBtn", "ARMEE [TAB]", Palette.PlayerDark, Palette.UiTextLight, () => RtsPlayerController.Instance?.SelectAllCombatUnits());
            PlaceButton(armyBtn, new Vector2(122f, 6f), new Vector2(108f, 26f));

            // Untätige Techniker / freie Fabriken: gut sichtbar oben rechts unter der Kopfleiste
            var idlePanel = CreatePanel("IdleWatchPanel", hudRect, Palette.UiPanel, Palette.UiBorder);
            idlePanel.anchorMin = new Vector2(1f, 1f);
            idlePanel.anchorMax = new Vector2(1f, 1f);
            idlePanel.pivot = new Vector2(1f, 1f);
            idlePanel.anchoredPosition = new Vector2(-14f, -98f);
            idlePanel.sizeDelta = new Vector2(236f, 66f);

            var idleTechBtn = CreateButton(idlePanel, "FindIdleTechBtn", "TECHNIKER FREI\n0", Palette.PlayerDark, Palette.AlloyAccent, () => RtsPlayerController.Instance?.SelectAllIdleEngineers());
            PlaceButton(idleTechBtn, new Vector2(6f, 6f), new Vector2(108f, 54f));
            _idleTechBtnImg = idleTechBtn.GetComponent<UnityEngine.UI.Image>();
            _idleTechBtnText = idleTechBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_idleTechBtnText != null) { _idleTechBtnText.enableAutoSizing = true; _idleTechBtnText.fontSizeMin = 9f; _idleTechBtnText.fontSizeMax = 14f; }

            var idleFacBtn = CreateButton(idlePanel, "FindIdleFacBtn", "FABRIKEN FREI\n0", Palette.PlayerDark, Palette.EnergyAccent, () => RtsPlayerController.Instance?.SelectIdleFactory());
            PlaceButton(idleFacBtn, new Vector2(122f, 6f), new Vector2(108f, 54f));
            _idleFacBtnImg = idleFacBtn.GetComponent<UnityEngine.UI.Image>();
            _idleFacBtnText = idleFacBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_idleFacBtnText != null) { _idleFacBtnText.enableAutoSizing = true; _idleFacBtnText.fontSizeMin = 9f; _idleFacBtnText.fontSizeMax = 14f; }

            var mapPanel = CreatePanel("TacticalMinimap", hudRect, Palette.ShadowDeep, Palette.PlayerPrimary);
            mapPanel.anchorMin = new Vector2(1f, 0f);
            mapPanel.anchorMax = new Vector2(1f, 0f);
            mapPanel.pivot = new Vector2(1f, 0f);
            mapPanel.anchoredPosition = new Vector2(-14f, DeckTop + 6f);
            mapPanel.sizeDelta = new Vector2(236f, 244f);

            CreateLabel(mapPanel, "MapTitle", new Vector2(8f, -4f), new Vector2(220f, 20f), "1000m KONTINENT-RADAR (KLICK)", 11, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var rawGo = new GameObject("MinimapImage");
            var rRect = rawGo.AddComponent<RectTransform>();
            rRect.SetParent(mapPanel, false);
            rRect.anchorMin = new Vector2(0.5f, 0f);
            rRect.anchorMax = new Vector2(0.5f, 0f);
            rRect.pivot = new Vector2(0.5f, 0f);
            rRect.anchoredPosition = new Vector2(0f, 8f);
            rRect.sizeDelta = new Vector2(216f, 216f);

            _minimapImage = rawGo.AddComponent<UnityEngine.UI.RawImage>();
            _minimapTex = new Texture2D(250, 250, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            _minimapPixels = new Color32[250 * 250];
            _minimapImage.texture = _minimapTex;

            var trigger = rawGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(ev =>
            {
                var pe = ev as PointerEventData;
                if (pe != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rRect, pe.position, pe.pressEventCamera, out var local))
                {
                    float nx = Mathf.Clamp01((local.x / rRect.rect.width) + 0.5f);
                    float nz = Mathf.Clamp01((local.y / rRect.rect.height) + 0.5f);
                    float half = TerrainBuilder2120.MapSize * 0.5f;
                    Vector3 world = new Vector3(Mathf.Lerp(-half, half, nx), 0f, Mathf.Lerp(-half, half, nz));
                    StrategicCameraController.Instance?.FocusOn(world);
                }
            });
            trigger.triggers.Add(entry);
        }

        private void RefreshMinimapTexture()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || _minimapTex == null) return;
            var grid = sim.MapGrid;
            int w = grid.Width;
            int h = grid.Height;

            Color32 cOcean = Palette.OceanDeep;
            Color32 cLand = Palette.GroundPark;
            Color32 cBridge = Palette.BridgeDeck;
            Color32 cBlown = Palette.UiDanger;

            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    var t = grid.GetCell(x, z);
                    _minimapPixels[z * w + x] = t switch
                    {
                        CellTerrain.Land => cLand,
                        CellTerrain.Road => cLand,
                        CellTerrain.BridgeIntact => cBridge,
                        CellTerrain.BridgeDestroyed => cBlown,
                        _ => cOcean
                    };
                }
            }

            // Nebel des Krieges: unerforscht dunkel, ohne aktuelle Sicht abgedunkelt
            if (FogOfWar.Active)
            {
                for (int z = 0; z < h; z++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Vector3 wp = grid.CellToWorld(x, z);
                        int k = z * w + x;
                        if (!FogOfWar.IsExplored(wp)) _minimapPixels[k] = new Color32(10, 14, 22, 255);
                        else if (!FogOfWar.IsVisible(wp))
                        {
                            var c0 = _minimapPixels[k];
                            _minimapPixels[k] = new Color32((byte)(c0.r / 2), (byte)(c0.g / 2), (byte)(c0.b / 2), 255);
                        }
                    }
                }
            }

            void Dot(Vector3 pos, Color32 col, int r)
            {
                var c = grid.WorldToCell(pos);
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                        if (grid.InBounds(c.x + dx, c.y + dz))
                            _minimapPixels[(c.y + dz) * w + (c.x + dx)] = col;
            }

            Color32 cMass = Palette.AlloyAccent;
            for (int i = 0; i < sim.AlloyDeposits.Count; i++)
                if (!sim.AlloyDeposits[i].IsClaimed) Dot(sim.AlloyDeposits[i].transform.position, cMass, 2);

            for (int i = 0; i < sim.Districts.Count; i++)
                Dot(sim.Districts[i].transform.position, sim.Districts[i].IsFallen ? (Color32)Palette.UiDanger : (Color32)Palette.CivilianAccent, 3);

            Color32 cPlayer = sim.LocalFaction.PrimaryColor;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || !u.IsVisibleToLocalPlayer) continue;
                // Im Koop auch der ACU in Teamfarbe (sonst sehen beide Kommandanten gleich aus), dafür größer
                Color32 c = UnitActor.ShowTeamColors ? (Color32)Palette.TeamColor(u.PlayerId)
                    : (u.Archetype == UnitArchetype.Commander ? (Color32)Palette.EnergyAccent : cPlayer);
                Dot(u.transform.position, c, u.Stats.IsExperimental || u.Archetype == UnitArchetype.Commander ? 3 : 2);
            }

            Color32 cZombie = Palette.ZombieRunner;
            Color32 cRadar = new Color32(255, 170, 170, 150);
            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
                for (int i = 0; i < zs.Count; i++)
                {
                    if (FogOfWar.IsVisible(zs[i].Position)) Dot(zs[i].Position, cZombie, 1);
                    else if (FogOfWar.IsRadarOnly(zs[i].Position)) Dot(zs[i].Position, cRadar, 1); // Radar-Kontakt
                }

            for (int i = 0; i < sim.BreedStructures.Count; i++)
                if (sim.BreedStructures[i] != null && sim.BreedStructures[i].IsAlive && FogOfWar.IsKnown(sim.BreedStructures[i]))
                    Dot(sim.BreedStructures[i].transform.position, Palette.ZombieMutant, 2);

            Color32 cHive = Palette.HiveCore;
            for (int i = 0; i < sim.Hives.Count; i++)
                if (sim.Hives[i] != null && sim.Hives[i].IsAlive && FogOfWar.IsKnown(sim.Hives[i]))
                    Dot(sim.Hives[i].transform.position, cHive, sim.Hives[i].IsPrimary ? 4 : 3);

            // Blinking Red Cross on Minimap when a Breed Spore-Nuke is inbound!
            var smm = StrategicMissileManager.Instance;
            if (smm != null && smm.HasIncomingBreedNuke && (Mathf.FloorToInt(Time.unscaledTime * 4f) % 2 == 0))
                Dot(smm.IncomingImpactPos, Palette.UiDanger, 5);

            _minimapTex.SetPixels32(_minimapPixels);
            _minimapTex.Apply(false);
        }

        private void UpdateQuickFinderBadges()
        {
            var ctrl = RtsPlayerController.Instance;
            var sim = MatchSimulation.Instance;
            if (ctrl == null) return;
            int idleEng = ctrl.CountIdleEngineers();
            int idleFac = ctrl.CountIdleFactories();

            if (_acuBtnText != null && sim != null && sim.LocalCommander != null && sim.LocalCommander.IsAlive)
            {
                int bq = sim.LocalCommander.ActiveBuildOrderCount;
                _acuBtnText.text = bq > 0 ? $"ACU [,] BAU ({bq})" : (sim.LocalCommander.IsUpgrading ? "ACU [,] UPGR." : "ACU [,]");
                _acuBtnImg.color = bq > 0 ? Palette.CivilianAccent : Palette.PlayerDark;
                _acuBtnText.color = bq > 0 ? Palette.ShadowDeep : Palette.PlayerPrimary;
            }

            if (_idleTechBtnText != null)
            {
                _idleTechBtnText.text = $"TECHNIKER FREI [.]\n<size=150%>{idleEng}</size>";
                _idleTechBtnImg.color = idleEng > 0 ? Palette.AlloyAccent : Palette.PlayerDark;
                _idleTechBtnText.color = idleEng > 0 ? Palette.ShadowDeep : Palette.AlloyAccent;
            }
            if (_idleFacBtnText != null)
            {
                _idleFacBtnText.text = $"FABRIKEN FREI [/]\n<size=150%>{idleFac}</size>";
                _idleFacBtnImg.color = idleFac > 0 ? Palette.EnergyAccent : Palette.PlayerDark;
                _idleFacBtnText.color = idleFac > 0 ? Palette.ShadowDeep : Palette.EnergyAccent;
            }
        }
    }
}
