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
    /// <summary>Bildschirm-Overlays über der 3D-Welt: strategische Icons, Fortschrittsbalken und Auswahlrahmen.</summary>
    public partial class GameHudController
    {
        // Pooled 2D Screen-Space SupCom Strategic Icons
        private readonly List<UnityEngine.UI.Image> _strategicIconPool = new List<UnityEngine.UI.Image>();
        private RectTransform _strategicIconLayer;
        // Floating World-Space Progress Bars (Blueprints, Upgrades, Factories!)
        private struct WorldProgressBar
        {
            public GameObject Root;
            public RectTransform Rect;
            public UnityEngine.UI.Image Fill;
            public TextMeshProUGUI Label;
        }

        private readonly List<WorldProgressBar> _worldBars = new List<WorldProgressBar>();
        // Selection Drag Box
        private RectTransform _selectionBoxRect;
        private void UpdateWorldProgressBars()
        {
            var sim = MatchSimulation.Instance;
            var cam = Camera.main;
            if (sim == null || cam == null || _worldBars.Count == 0) return;

            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            float eff = sim.LocalEconomy.Efficiency;
            bool stalled = sim.LocalEconomy.IsEnergyStalled;
            int used = 0;

            for (int i = 0; i < sim.Units.Count && used < _worldBars.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.PlayerId != MatchSimulation.LocalPlayerId || u.IsPlanned) continue;
                if (!u.TryGetActiveProgress(eff, out float ratio, out string lbl, out float secs)) continue;

                Vector3 worldPos = u.transform.position + Vector3.up * (u.Stats.IsBuilding ? 6.5f : 5.2f);
                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                if (sp.z <= 0f || sp.x < 40f || sp.x > Screen.width - 40f || sp.y < 230f * scale || sp.y > Screen.height - 100f * scale)
                    continue;

                var bar = _worldBars[used++];
                bar.Root.SetActive(true);
                bar.Rect.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
                bar.Rect.sizeDelta = new Vector2(Mathf.Clamp(u.Stats.Radius * 16f, 44f, 84f), 6f);
                bar.Fill.fillAmount = ratio;
                bar.Fill.color = stalled ? Palette.UiDanger : (u.IsUpgrading ? Palette.EnergyAccent : Palette.CivilianAccent);
                if (u.IsSelected)
                {
                    bar.Label.gameObject.SetActive(true);
                    int sm = Mathf.FloorToInt(secs / 60f);
                    int ss = Mathf.FloorToInt(secs % 60f);
                    bar.Label.text = $"{Mathf.RoundToInt(ratio * 100f)}% · {sm:00}:{ss:00}";
                }
                else
                {
                    bar.Label.gameObject.SetActive(false);
                }
            }

            for (int i = used; i < _worldBars.Count; i++)
                if (_worldBars[i].Root.activeSelf) _worldBars[i].Root.SetActive(false);
        }

        private void UpdateStrategicIcons()
        {
            var camCtrl = StrategicCameraController.Instance;
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null || _strategicIconPool.Count == 0) return;

            bool iconMode = camCtrl != null && camCtrl.IsStrategicIconMode;
            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            int used = 0;

            void PlaceIcon(Vector3 worldPos, Sprite sp, Color tint, float pxSize)
            {
                if (used >= _strategicIconPool.Count || sp == null) return;
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (screenPos.z <= 0f || screenPos.x < 10f || screenPos.x > Screen.width - 10f || screenPos.y < 10f || screenPos.y > Screen.height - 10f)
                    return;

                var img = _strategicIconPool[used++];
                img.gameObject.SetActive(true);
                img.sprite = sp;
                img.color = tint;
                var rt = img.rectTransform;
                rt.anchoredPosition = new Vector2(screenPos.x / scale, screenPos.y / scale);
                rt.sizeDelta = new Vector2(pxSize, pxSize);
            }

            // Always show blinking Screen-Space Nuke Icon for in-flight strategic missiles!
            var smm = StrategicMissileManager.Instance;
            if (smm != null)
            {
                var missiles = smm.ActiveMissiles;
                for (int i = 0; i < missiles.Count; i++)
                {
                    var m = missiles[i];
                    if (m.IsInterceptor) continue;
                    Color nc = m.IsBreedNuke ? Palette.UiDanger : Palette.EnergyAccent;
                    if (Mathf.FloorToInt(Time.unscaledTime * 6f) % 2 == 0) nc = Palette.UiTextLight;
                    PlaceIcon(m.CurrentPos, StrategicIconAtlas.GetNukeMissileIcon(), nc, 28f);
                }
            }

            if (iconMode || AlwaysShowStrategicIcons)
            {
                float iconMult = iconMode ? 1.0f : 0.72f;
                float heightLift = iconMode ? 2.2f : 4.2f;

                // 1. Player Units & Buildings
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == null || !u.IsAlive || !u.IsVisibleToLocalPlayer) continue;
                    // Tech-Stufe: Grundstufe der Einheit, bei aufgerüsteten Gebäuden die Upgrade-Stufe
                    int tier = u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : Mathf.Max(u.Stats.TechTier, u.UpgradeTier);
                    // Nebensachen (Speicher, Mauern) aus der Draufsicht klein bzw. gar nicht
                    bool minor = u.Archetype == UnitArchetype.MassStorage || u.Archetype == UnitArchetype.EnergyStorage;
                    if (u.Archetype == UnitArchetype.WallSegment && iconMode) continue;
                    // Größe nach Tech-Stufe, damit T1 … T4 sofort zu unterscheiden sind
                    float tierScale = tier >= 4 ? 1.45f : (tier == 3 ? 1.2f : (tier == 2 ? 1.0f : 0.82f));
                    float baseSize = u.Archetype == UnitArchetype.Commander ? 34f : 24f * tierScale;
                    if (minor) baseSize = 11f;
                    // Wirtschaft (Extraktoren, Generatoren, Masse-Konverter) kleiner und blasser als Armee und Abwehr
                    bool economy = !minor && u.Archetype != UnitArchetype.SolarSunCore && (u.Archetype == UnitArchetype.AlloyExtractor || u.IsMassFabricator || u.IsPowerGenerator);
                    if (economy) baseSize *= 0.72f;
                    // Im Koop hat jeder Spieler überall seine Teamfarbe, auch bei Masse und Energie
                    Color tint = u.IsSelected ? Palette.SelectionRing
                        : UnitActor.ShowTeamColors && !u.IsNukeSilo ? Palette.TeamColor(u.PlayerId)
                        : (u.Archetype == UnitArchetype.AlloyExtractor || u.Archetype == UnitArchetype.MassStorage || u.IsMassFabricator ? Palette.CivilianAccent
                        : (u.IsPowerGenerator || u.Archetype == UnitArchetype.EnergyStorage ? Palette.EnergyAccent
                        : (u.IsNukeSilo ? Palette.UiDanger
                        : (UnitActor.ShowTeamColors ? Palette.TeamColor(u.PlayerId) : sim.GetPlayerFaction(u.PlayerId).PrimaryColor))));
                    if (minor && !u.IsSelected) tint.a *= 0.55f;
                    else if (economy && !u.IsSelected) tint.a *= 0.8f;
                    PlaceIcon(u.transform.position + Vector3.up * (heightLift + (u.Stats.IsAir ? 6f : 0f)), StrategicIconAtlas.GetUnitIcon(u.Archetype, tier), tint, baseSize * iconMult);
                }

                // 2. Origin Hives
                for (int i = 0; i < sim.Hives.Count; i++)
                {
                    var h = sim.Hives[i];
                    if (h != null && h.IsAlive && FogOfWar.IsKnown(h))
                        PlaceIcon(h.transform.position + Vector3.up * 4.5f, StrategicIconAtlas.GetHiveIcon(), Palette.HiveCore, (h.IsPrimary ? 34f : 26f) * iconMult);
                }

                // 2b. Breed-Gebäude
                for (int i = 0; i < sim.BreedStructures.Count; i++)
                {
                    var bs = sim.BreedStructures[i];
                    if (bs != null && bs.IsAlive && FogOfWar.IsKnown(bs))
                        PlaceIcon(bs.transform.position + Vector3.up * 4f, StrategicIconAtlas.GetHiveIcon(), bs.IsActive ? Palette.ZombieMutant : Palette.UiWarning, 20f * iconMult);
                }

                // 3. Active Zombies
                var zombies = sim.HordeManager?.ActiveZombies;
                if (zombies != null)
                {
                    for (int i = 0; i < zombies.Count; i++)
                    {
                        var z = zombies[i];
                        if (z.Hp <= 0f) continue;
                        if (!FogOfWar.IsVisible(z.Position))
                        {
                            // Nur auf dem Radar: blasser Punkt ohne Art (Größe/Typ unbekannt)
                            if (FogOfWar.IsRadarOnly(z.Position))
                                PlaceIcon(z.Position + Vector3.up * heightLift, StrategicIconAtlas.GetZombieIcon(ZombieKind.Walker), Palette.WithAlpha(Palette.UiDanger, 0.55f), 11f * iconMult);
                            continue;
                        }
                        float size = z.Kind == ZombieKind.Behemoth ? 28f : (z.Kind == ZombieKind.Brute || z.Kind == ZombieKind.Flyer || z.Kind == ZombieKind.Kraken ? 21f : 16f);
                        Color zc = z.Kind == ZombieKind.Flyer ? Palette.ZombieMutant : Palette.HiveCore;
                        PlaceIcon(z.Position + Vector3.up * heightLift, StrategicIconAtlas.GetZombieIcon(z.Kind), zc, size * iconMult);
                    }
                }
            }

            for (int i = used; i < _strategicIconPool.Count; i++)
                if (_strategicIconPool[i].gameObject.activeSelf) _strategicIconPool[i].gameObject.SetActive(false);
        }

        private void UpdateSelectionBoxVisual()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || !ctrl.IsBoxSelecting) { _selectionBoxRect.gameObject.SetActive(false); return; }
            _selectionBoxRect.gameObject.SetActive(true);
            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            Vector2 min = Vector2.Min(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            Vector2 max = Vector2.Max(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            _selectionBoxRect.anchoredPosition = min;
            _selectionBoxRect.sizeDelta = max - min;
        }

        /// <summary>Ebene für die strategischen Icons (liegt hinter den Leisten).</summary>
        private void BuildStrategicIconLayer(RectTransform hudRect)
        {
            var iconLayerGo = new GameObject("StrategicIconLayer");
            _strategicIconLayer = iconLayerGo.AddComponent<RectTransform>();
            _strategicIconLayer.SetParent(hudRect, false);
            Stretch(_strategicIconLayer);
            for (int i = 0; i < 260; i++)
            {
                var ig = new GameObject($"StratIcon_{i}");
                var ir = ig.AddComponent<RectTransform>();
                ir.SetParent(_strategicIconLayer, false);
                ir.anchorMin = Vector2.zero;
                ir.anchorMax = Vector2.zero;
                ir.pivot = new Vector2(0.5f, 0.5f);
                ir.sizeDelta = new Vector2(22f, 22f);
                var img = ig.AddComponent<UnityEngine.UI.Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                ig.SetActive(false);
                _strategicIconPool.Add(img);
            }
        }

        /// <summary>Rahmen beim Aufziehen einer Auswahl mit der Maus.</summary>
        private void BuildSelectionBox(RectTransform hudRect)
        {
            var selGo = new GameObject("SelectionBox");
            _selectionBoxRect = selGo.AddComponent<RectTransform>();
            _selectionBoxRect.SetParent(hudRect, false);
            _selectionBoxRect.anchorMin = Vector2.zero;
            _selectionBoxRect.anchorMax = Vector2.zero;
            _selectionBoxRect.pivot = Vector2.zero;
            var selImg = selGo.AddComponent<UnityEngine.UI.Image>();
            selImg.sprite = _whiteSprite;
            selImg.color = Palette.WithAlpha(Palette.SelectionRing, 0.22f);
            selImg.raycastTarget = false;
            selGo.SetActive(false);
        }

        /// <summary>Pool schmaler Fortschrittsbalken über Bauplänen, Fabriken und Upgrades.</summary>
        private void BuildWorldProgressBarPool(RectTransform hudRect)
        {
            var worldBarsHost = new GameObject("WorldProgressBars");
            var wbHostRect = worldBarsHost.AddComponent<RectTransform>();
            wbHostRect.SetParent(hudRect, false);
            Stretch(wbHostRect);
            for (int i = 0; i < 20; i++)
            {
                var barPanel = CreatePanel($"WorldBar_{i}", wbHostRect, Palette.WithAlpha(Palette.ShadowDeep, 0.85f), Palette.WithAlpha(Palette.UiBorder, 0.7f));
                barPanel.anchorMin = Vector2.zero;
                barPanel.anchorMax = Vector2.zero;
                barPanel.pivot = new Vector2(0.5f, 0f);
                barPanel.sizeDelta = new Vector2(64f, 6f);

                var fillGo = new GameObject("Fill");
                var fRect = fillGo.AddComponent<RectTransform>();
                fRect.SetParent(barPanel, false);
                fRect.anchorMin = Vector2.zero;
                fRect.anchorMax = Vector2.one;
                fRect.offsetMin = new Vector2(1f, 1f);
                fRect.offsetMax = new Vector2(-1f, -1f);
                var fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
                fillImg.sprite = _whiteSprite;
                fillImg.type = UnityEngine.UI.Image.Type.Filled;
                fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImg.color = Palette.CivilianAccent;
                fillImg.raycastTarget = false;

                var lbl = CreateLabel(barPanel, "Lbl", new Vector2(0f, 14f), new Vector2(110f, 15f), "", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
                lbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                lbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                lbl.gameObject.SetActive(false);

                barPanel.gameObject.SetActive(false);
                _worldBars.Add(new WorldProgressBar { Root = barPanel.gameObject, Rect = barPanel, Fill = fillImg, Label = lbl });
            }
        }
    }
}
