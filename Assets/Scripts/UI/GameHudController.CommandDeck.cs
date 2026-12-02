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
    /// <summary>Untere Befehlsleiste: Auswahl-Info, Mehrfachauswahl, Fabrik-Warteschlange und kontextabhängige Bau-/Aktionsknöpfe.</summary>
    public partial class GameHudController
    {
        // Context-Sensitive Bottom Command Deck
        private TextMeshProUGUI _selectionTitleText;
        private UnityEngine.UI.Image _selectionTierBadgeBg;
        private TextMeshProUGUI _selectionTierBadgeText;
        private GameObject _selHpRoot;
        private UnityEngine.UI.Image _selHpFill;
        private TextMeshProUGUI _selHpText;
        private GameObject _selShieldRoot;
        private UnityEngine.UI.Image _selShieldFill;
        private TextMeshProUGUI _selShieldText;
        private TextMeshProUGUI _selectionInfoText;
        private GameObject _singleProgressRoot;
        private UnityEngine.UI.Image _singleProgressFill;
        private TextMeshProUGUI _singleProgressLabel;
        private RectTransform _multiSelectGrid;
        private readonly List<GameObject> _multiSelectTiles = new List<GameObject>();
        private string _lastMultiSelectSig = string.Empty;
        private RectTransform _queueStripRoot;
        private readonly List<GameObject> _queueChips = new List<GameObject>();
        private string _lastQueueSig = string.Empty;
        private TextMeshProUGUI _contextHeaderText;
        private GameObject _techTabBarRoot;
        private readonly UnityEngine.UI.Image[] _techTabImgs = new UnityEngine.UI.Image[5];
        private readonly TextMeshProUGUI[] _techTabLabels = new TextMeshProUGUI[5];
        private int _activeTechTab = 1; // 1=T1, 2=T2, 3=T3, 4=T4, 5=UPGRADES
        private RectTransform _dynamicActionGrid;
        private readonly List<GameObject> _dynamicButtons = new List<GameObject>();
        private string _lastContextSignature = string.Empty;
        private int _lastSelectionKey;
        private string _lastModeBanner = string.Empty;

        private void RebuildContextButtonsIfNeeded()
        {
            var ctrl = RtsPlayerController.Instance;
            var sim = MatchSimulation.Instance;
            if (ctrl == null || sim == null) return;

            // Neue Auswahl: gleich die höchste verfügbare Tech-Stufe zeigen (T3-Techniker → T3-Menü)
            int selKey = 17;
            for (int i = 0; i < ctrl.SelectedUnits.Count; i++)
                selKey = selKey * 31 + (ctrl.SelectedUnits[i] != null ? ctrl.SelectedUnits[i].UnitId : 0);
            if (selKey != _lastSelectionKey)
            {
                _lastSelectionKey = selKey;
                int builderTier = ctrl.GetHighestSelectedBuilderTier();
                if (builderTier >= 1) _activeTechTab = Mathf.Clamp(builderTier, 1, 3);
                else if (ctrl.SelectedUnits.Count == 1 && ctrl.SelectedUnits[0] != null && ctrl.SelectedUnits[0].IsFactory)
                    _activeTechTab = Mathf.Clamp(ctrl.SelectedUnits[0].UpgradeTier, 1, 3);
            }

            string sig = ComputeContextSignature(ctrl, sim);
            if (sig == _lastContextSignature) return;
            _lastContextSignature = sig;

            for (int i = 0; i < _dynamicButtons.Count; i++) Destroy(_dynamicButtons[i]);
            _dynamicButtons.Clear();

            _ctxCol = 0;
            _ctxRow = 0;

            if (ctrl.SelectedBridge != null)
            {
                BuildBridgeActions(ctrl);
                return;
            }

            if (ctrl.SelectedDistrict != null)
            {
                BuildDistrictActions(ctrl);
                return;
            }

            // 1. Builder (ACU or T1/T2/T3 Engineer) Selected -> Tabbed SupCom Build Menu (T1 | T2 | T3 | T4 | UPGRADES)!
            int bTier = ctrl.GetHighestSelectedBuilderTier();
            if (bTier >= 1)
            {
                BuildBuilderMenu(ctrl, sim, bTier);
                return;
            }

            // 2. Single Factory Selected -> Tabbed T1 | T2 | T3 Production + Factory Self-Upgrade & Demolish!
            if (ctrl.SelectedUnits.Count == 1 && ctrl.SelectedUnits[0].IsFactory)
            {
                BuildFactoryMenu(ctrl, sim);
                return;
            }

            // 2.5 Strategic Missile Buildings (Nuke Silo / Anti-Nuke Defense) Selected!
            if (ctrl.SelectedUnits.Count >= 1 && ctrl.SelectedUnits[0].IsMissileBuilding)
            {
                BuildMissileActions(ctrl, sim);
                return;
            }

            // 3. Upgradeable Structure OR any non-Commander Building Selected -> Upgrade / Cancel / Demolish!
            if (ctrl.SelectedUnits.Count >= 1 && (ctrl.SelectedUnits[0].CanUpgradeTier() || ctrl.SelectedUnits[0].IsUpgrading || (ctrl.SelectedUnits[0].Stats.IsBuilding && ctrl.SelectedUnits[0].Archetype != UnitArchetype.Commander)))
            {
                BuildStructureActions(ctrl, sim);
                return;
            }

            // 4. Default / Combat Force Selected
            BuildDefaultActions(ctrl, sim);
        }

        private void RefreshTechTabVisuals(int maxTier, bool showT4, bool showUpgrades)
        {
            string[] names = { "T1", "T2", "T3", "T4", "UPGRADES" };
            Color[] activeCols = { Palette.CivilianAccent, Palette.EnergyAccent, Palette.PlayerPrimary, Palette.AlloyAccent, Palette.SelectionRing };

            for (int i = 0; i < 5; i++)
            {
                if (_techTabImgs[i] == null) continue;
                int tabId = i + 1;
                bool visible = (tabId != 4 || showT4) && (tabId != 5 || showUpgrades);
                _techTabImgs[i].gameObject.SetActive(visible);
                if (!visible) continue;

                bool unlocked = tabId == 5 || (tabId == 4 ? maxTier >= 3 : maxTier >= tabId);
                bool active = _activeTechTab == tabId;

                _techTabImgs[i].color = active ? activeCols[i] : (unlocked ? Palette.PlayerDark : Palette.ShadowDeep);
                _techTabLabels[i].color = active ? Palette.ShadowDeep : (unlocked ? activeCols[i] : Palette.UiTextMuted);
                _techTabLabels[i].text = unlocked ? names[i] : $"{names[i]} [X]";
            }
        }

        private string ComputeContextSignature(RtsPlayerController ctrl, MatchSimulation sim)
        {
            if (ctrl.SelectedBridge != null) return $"B_{ctrl.SelectedBridge.BridgeId}_{ctrl.SelectedBridge.IsIntact}";
            if (ctrl.SelectedDistrict != null) return $"D_{ctrl.SelectedDistrict.DistrictId}_{ctrl.SelectedDistrict.IsEvacuated}";
            if (ctrl.SelectedUnits.Count == 0) return "NONE";
            var u = ctrl.SelectedUnits[0];
            return $"U_{_activeTechTab}_{(int)ctrl.Formation}_{ctrl.SelectedUnits.Count}_{u.UnitId}_{u.Archetype}_{u.UpgradeTier}_{u.AcuEngineeringTier}_{u.AcuHasHeavyWeapon}_{u.AcuHasPersonalShield}_{u.IsUpgrading}_{u.IsPaused}_{u.RepeatProduction}_{u.MissileCount}_{u.QueuedMissiles}_{u.AutoBuildInterceptors}_{ctrl.GetHighestSelectedBuilderTier()}";
        }

        private void UpdateSelectionInfo()
        {
            var sim = MatchSimulation.Instance;
            var ctrl = RtsPlayerController.Instance;
            if (sim == null || ctrl == null) return;

            bool showSingleBar = false;
            bool showUnitBars = false;
            bool multiMode = ctrl.SelectedUnits.Count > 1;
            if (_multiSelectGrid != null) _multiSelectGrid.gameObject.SetActive(multiMode);

            if (ctrl.SelectedBridge != null)
            {
                var b = ctrl.SelectedBridge;
                _selectionTitleText.text = b.DisplayName.ToUpper();
                _selectionTierBadgeText.text = b.IsIntact ? "INTAKT" : "RUINE";
                _selectionTierBadgeText.color = b.IsIntact ? Palette.CivilianAccent : Palette.UiDanger;
                _selectionInfoText.text = b.IsIntact ? "Brücke begehbar — C4 Sprengung möglich" : "Brücke gesprengt (Boden-Horde gestoppt)";
            }
            else if (ctrl.SelectedDistrict != null)
            {
                var d = ctrl.SelectedDistrict;
                _selectionTitleText.text = d.DistrictName.ToUpper();
                _selectionTierBadgeText.text = d.IsEvacuated ? "EVAK." : "STADT";
                _selectionTierBadgeText.color = d.IsEvacuated ? Palette.PlayerPrimary : Palette.CivilianAccent;
                if (d.IsFallen)
                {
                    _selectionTierBadgeText.text = "GEFALLEN";
                    _selectionTierBadgeText.color = Palette.UiDanger;
                    _selectionInfoText.text = d.RecaptureProgress > 0.01f
                        ? $"RÜCKEROBERUNG {d.RecaptureProgress * 100f:0}% — Gebiet halten, keine Zombies in {CityDistrict.RecaptureRadius:0} m!"
                        : $"Von der Breed besetzt (macht sie stärker). Zurückerobern: Einheiten in {CityDistrict.RecaptureRadius:0} m schicken, Zombies dort töten, 20 s halten.";
                }
                else
                    _selectionInfoText.text = $"Einwohner: {d.CiviliansAlive}/{d.MaxCivilians} · Bonus: +{d.EnergySupportPerSec:0} E/s · +{d.MassSupportPerSec:0.0} M/s";
            }
            else if (ctrl.SelectedUnits.Count == 1)
            {
                var u = ctrl.SelectedUnits[0];
                showUnitBars = true;
                int dispTier = u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : u.UpgradeTier;
                string vet = u.VeteranRank > 0 ? $" Vet.{u.VeteranRank}" : "";
                _selectionTitleText.text = $"{u.Stats.DisplayName}{vet}";
                _selectionTierBadgeText.text = $"T{dispTier}";
                _selectionTierBadgeText.color = dispTier >= 4 ? Palette.AlloyAccent : (dispTier == 3 ? Palette.PlayerPrimary : (dispTier == 2 ? Palette.EnergyAccent : Palette.CivilianAccent));

                _selHpFill.fillAmount = Mathf.Clamp01(u.CurrentHp / Mathf.Max(1f, u.MaxHp));
                _selHpText.text = $"HP {u.CurrentHp:0}/{u.MaxHp:0}";

                bool hasShield = u.MaxShield > 0f;
                if (_selShieldRoot != null) _selShieldRoot.SetActive(hasShield);
                if (hasShield)
                {
                    _selShieldFill.fillAmount = Mathf.Clamp01(u.CurrentShield / Mathf.Max(1f, u.MaxShield));
                    _selShieldText.text = $"SCHILD {u.CurrentShield:0}/{u.MaxShield:0}";
                }

                string extra = "Bereit für Befehle · [ENTF] = Abriss (60% Masse)";
                if (u.Archetype == UnitArchetype.AlloyExtractor)
                    extra = $"ERTRAG: +{u.EffectiveMassIncome:0.0} M/s (+{Mathf.Min(4, u.AdjacentMassStorages) * 12.5f:0.0}% Adj · {u.AdjacentMassStorages}/4 Speicher)";
                else if (u.IsMassFabricator)
                    extra = $"UMWANDLUNG: +{u.EffectiveMassIncome:0.0} M/s (-{u.EffectiveEnergyUpkeep:0} E/s · {(u.LastEcoEfficiency >= 0.45f ? "AKTIV" : "ENERGIE-STALL!")})";
                else if (u.IsEngineeringStation)
                    extra = $"AUTO-ASSIST & REPARATUR: {u.EffectiveBuildPower:0} BP im 36m-Radius";
                else if (u.IsAreaShieldGenerator && !u.Stats.IsBuilding)
                    extra = $"MOBILER SCHILD-DOM: {u.AreaShieldRadius:0}m Flächenschutz (-{u.EffectiveEnergyUpkeep:0} E/s)";
                else if (u.IsPowerGenerator)
                    extra = u.Archetype == UnitArchetype.SolarSunCore
                        ? $"PARAGON-KERN: +{u.EffectiveEnergyIncome:0} E/s · +{u.EffectiveMassIncome:0.0} M/s"
                        : $"ERTRAG: +{u.EffectiveEnergyIncome:0} E/s (+{Mathf.Min(4, u.AdjacentEnergyStorages) * 12.5f:0.0}% Adj · {u.AdjacentEnergyStorages}/4 Speicher)";
                else if (u.IsFactory)
                    extra = $"RABATT: -{(1f - u.EnergyDrainDiscount) * 100f:0.0}% E · -{(1f - u.MassDrainDiscount) * 100f:0.0}% M · BP {u.EffectiveBuildPower:0}";
                else if (u.IsMissileBuilding)
                    extra = $"RAKETEN: {u.MissileCount}/{u.MaxMissiles} (IN BAU: {u.QueuedMissiles})";
                else if (u.IsDefenseTurret)
                {
                    string adjFire = u.FireRateAdjacencyBonus > 1.01f ? $" · +{(u.FireRateAdjacencyBonus - 1f) * 100f:0}% Rate" : "";
                    extra = $"ZIEL: {UnitDefinitions.GetTargetMaskLabel(u.Archetype)} · {u.EffectiveAttackRange:0}m{adjFire}";
                }
                else if (u.Stats.CanBuild)
                {
                    if (u.GuardAssistBuilder != null && u.GuardAssistBuilder.IsAlive)
                        extra = $"ASSISTIERT: {u.GuardAssistBuilder.Stats.DisplayName} (BP +{u.EffectiveBuildPower:0})";
                    else if (u.RepairTarget != null && u.RepairTarget.IsAlive)
                        extra = $"REPARIERT: {u.RepairTarget.Stats.DisplayName}";
                    else
                        extra = $"BUILD POWER: {u.EffectiveBuildPower:0} · TECH T{u.EffectiveBuilderTier}";
                }
                else if (u.Stats.AttackDamage > 0f)
                    extra = $"ZIEL: {UnitDefinitions.GetTargetMaskLabel(u.Archetype)} · DMG {u.EffectiveAttackDamage:0}";

                if (u.IsPaused) extra += " · [PAUSIERT — Z]";
                _selectionInfoText.text = extra;

                // Show live Build / Upgrade / Production Progress Bar with remaining time!
                if (u.TryGetActiveProgress(sim.LocalEconomy.Efficiency, out float ratio, out string lbl, out float secs))
                {
                    showSingleBar = true;
                    _singleProgressFill.fillAmount = ratio;
                    _singleProgressFill.color = u.IsPaused ? Palette.UiWarning : (sim.LocalEconomy.IsEnergyStalled ? Palette.UiDanger : Palette.CivilianAccent);
                    int sm = Mathf.FloorToInt(secs / 60f);
                    int ss = Mathf.FloorToInt(secs % 60f);
                    _singleProgressLabel.text = u.IsPaused ? $"{lbl}  ·  PAUSIERT [Z]" : $"{lbl}  ·  RESTZEIT {sm:00}:{ss:00}";
                }
            }
            else if (multiMode)
            {
                _selectionTitleText.text = $"GRUPPE ({ctrl.SelectedUnits.Count}) <size=10><color=#8A97A8>Klick = nur diese · Shift = entfernen</color></size>";
                _selectionTierBadgeText.text = "GRUPPE";
                _selectionTierBadgeText.color = Palette.SelectionRing;
                _selectionInfoText.text = string.Empty; // Platz für die Kacheln
            }
            else
            {
                _selectionTitleText.text = sim.LocalFaction.Name.ToUpper();
                _selectionTierBadgeText.text = "1000m";
                _selectionTierBadgeText.color = Palette.UiTextMuted;
                _selectionInfoText.text = $"Ausbruch: {sim.OutbreakIslandName} · Zombies: {sim.HordeManager?.ActiveCount ?? 0}";
            }

            if (_selHpRoot != null) _selHpRoot.SetActive(showUnitBars);
            if (_selShieldRoot != null && !showUnitBars) _selShieldRoot.SetActive(false);
            if (_selectionInfoText != null)
                _selectionInfoText.rectTransform.anchoredPosition = new Vector2(10f, showUnitBars ? -50f : -30f);
            if (_multiSelectGrid != null)
                _multiSelectGrid.offsetMax = new Vector2(-8f, -50f);
            if (_singleProgressRoot != null) _singleProgressRoot.SetActive(showSingleBar && !multiMode);

            string modeBanner = ctrl.GetActiveModeBannerText();
            if (!string.IsNullOrEmpty(modeBanner) && _contextHeaderText != null)
                _contextHeaderText.text = modeBanner;
            else if (!string.IsNullOrEmpty(_lastModeBanner))
                _lastContextSignature = string.Empty;
            _lastModeBanner = modeBanner;
        }

        private readonly Dictionary<UnitArchetype, List<UnitActor>> _msGrouped = new Dictionary<UnitArchetype, List<UnitActor>>();
        private readonly Stack<List<UnitActor>> _msListPool = new Stack<List<UnitActor>>();
        private readonly StringBuilder _msSigBuilder = new StringBuilder();

        private void UpdateMultiSelectGrid()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || _multiSelectGrid == null || ctrl.SelectedUnits.Count <= 1)
            {
                _lastMultiSelectSig = string.Empty;
                return;
            }

            // Läuft jedes Bild: Listen und StringBuilder wiederverwenden statt neu anzulegen.
            var grouped = _msGrouped;
            foreach (var l in grouped.Values) { l.Clear(); _msListPool.Push(l); }
            grouped.Clear();
            for (int i = 0; i < ctrl.SelectedUnits.Count; i++)
            {
                var u = ctrl.SelectedUnits[i];
                if (u == null || !u.IsAlive) continue;
                if (!grouped.TryGetValue(u.Archetype, out var list))
                {
                    list = _msListPool.Count > 0 ? _msListPool.Pop() : new List<UnitActor>();
                    grouped[u.Archetype] = list;
                }
                list.Add(u);
            }

            var sb = _msSigBuilder.Clear();
            foreach (var kv in grouped) sb.Append((int)kv.Key).Append(':').Append(kv.Value.Count).Append('|');
            string sig = sb.ToString();
            if (sig == _lastMultiSelectSig) return;
            _lastMultiSelectSig = sig;

            for (int i = 0; i < _multiSelectTiles.Count; i++) Destroy(_multiSelectTiles[i]);
            _multiSelectTiles.Clear();

            // Kacheln passend zur Feldbreite: 4 Spalten × 2 Reihen, Symbol + Anzahl + Name
            float areaW = Mathf.Max(200f, _multiSelectGrid.rect.width);
            float areaH = Mathf.Max(60f, _multiSelectGrid.rect.height);
            const int cols = 4, rows = 2;
            const float gap = 4f;
            float tileW = (areaW - gap * (cols - 1)) / cols;
            float tileH = Mathf.Min(44f, (areaH - gap * (rows - 1)) / rows);
            int maxTiles = cols * rows;
            int groupCount = grouped.Count;
            int index = 0;
            foreach (var kv in grouped)
            {
                if (index >= maxTiles) break;
                bool overflowTile = index == maxTiles - 1 && groupCount > maxTiles;
                var arch = kv.Key;
                var list = kv.Value;
                var stats = UnitDefinitions.Get(arch);
                float avgHp = 0f;
                for (int k = 0; k < list.Count; k++) avgHp += list[k].CurrentHp / Mathf.Max(1f, list[k].MaxHp);
                avgHp /= Mathf.Max(1, list.Count);

                var capturedArch = arch;
                var btn = CreateButton(_multiSelectGrid, $"MsTile_{arch}", "", Palette.PlayerDark, Palette.UiTextLight, () =>
                {
                    bool remove = RtsPlayerController.IsQueueModifierHeld(UnityEngine.InputSystem.Keyboard.current);
                    RtsPlayerController.Instance?.FilterSelectionToArchetype(capturedArch, remove);
                });
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                int col = index % cols, row = index / cols;
                r.anchoredPosition = new Vector2(col * (tileW + gap), -row * (tileH + gap));
                r.sizeDelta = new Vector2(tileW, tileH);

                if (overflowTile)
                {
                    var more = CreateLabel(r, "More", Vector2.zero, Vector2.zero, $"+{groupCount - maxTiles + 1}\n<size=9>weitere Typen</size>", 13, Palette.UiTextLight, TextAlignmentOptions.Center);
                    Stretch(more.rectTransform);
                    _multiSelectTiles.Add(btn.gameObject);
                    break;
                }

                var icGo = new GameObject("Icon");
                var icRect = icGo.AddComponent<RectTransform>();
                icRect.SetParent(r, false);
                icRect.anchorMin = new Vector2(0f, 0.5f);
                icRect.anchorMax = new Vector2(0f, 0.5f);
                icRect.pivot = new Vector2(0f, 0.5f);
                icRect.anchoredPosition = new Vector2(3f, 2f);
                float icon = Mathf.Min(tileH - 10f, 30f);
                icRect.sizeDelta = new Vector2(icon, icon);
                var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                icImg.sprite = BuildCardIconAtlas.GetArchetypeIcon(arch);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                var count = CreateLabel(r, "Count", Vector2.zero, Vector2.zero, $"×{list.Count}", 15, Palette.UiTextLight, TextAlignmentOptions.TopRight);
                count.fontStyle = FontStyles.Bold;
                count.rectTransform.anchorMin = new Vector2(0f, 0f);
                count.rectTransform.anchorMax = new Vector2(1f, 1f);
                count.rectTransform.offsetMin = new Vector2(icon + 4f, 0f);
                count.rectTransform.offsetMax = new Vector2(-4f, -2f);

                var name = CreateLabel(r, "Name", Vector2.zero, Vector2.zero, $"T{stats.TechTier} {stats.DisplayName}", 9, Palette.UiTextMuted, TextAlignmentOptions.BottomRight);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.rectTransform.anchorMin = new Vector2(0f, 0f);
                name.rectTransform.anchorMax = new Vector2(1f, 1f);
                name.rectTransform.offsetMin = new Vector2(icon + 4f, 6f);
                name.rectTransform.offsetMax = new Vector2(-4f, 0f);

                var hpGo = new GameObject("MiniHp");
                var hpRect = hpGo.AddComponent<RectTransform>();
                hpRect.SetParent(r, false);
                hpRect.anchorMin = new Vector2(0f, 0f);
                hpRect.anchorMax = new Vector2(1f, 0f);
                hpRect.pivot = new Vector2(0f, 0f);
                hpRect.anchoredPosition = new Vector2(2f, 2f);
                hpRect.sizeDelta = new Vector2(-4f, 3f);
                var hpImg = hpGo.AddComponent<UnityEngine.UI.Image>();
                hpImg.sprite = _whiteSprite;
                hpImg.type = UnityEngine.UI.Image.Type.Filled;
                hpImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                hpImg.fillAmount = Mathf.Clamp01(avgHp);
                hpImg.color = avgHp > 0.55f ? Palette.CivilianAccent : (avgHp > 0.25f ? Palette.EnergyAccent : Palette.UiDanger);
                hpImg.raycastTarget = false;

                _multiSelectTiles.Add(btn.gameObject);
                index++;
            }
        }

        private void UpdateFactoryQueueStrip()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || _queueStripRoot == null) return;

            UnitActor sel = ctrl.SelectedUnits.Count >= 1 ? ctrl.SelectedUnits[0] : null;
            UnitActor fac = (ctrl.SelectedUnits.Count == 1 && sel != null && sel.IsFactory && sel.ProductionQueue.Count > 0) ? sel : null;
            UnitActor builder = (fac == null && sel != null && sel.IsBuilderUnit && sel.ActiveBuildOrderCount > 0) ? sel : null;

            string sig = "NONE";
            if (fac != null)
            {
                sig = $"F_{fac.UnitId}:{fac.ProductionQueue.Count}:{(int)fac.ProductionQueue.Peek()}";
            }
            else if (builder != null)
            {
                int firstId = builder.BuildAssistTarget != null ? builder.BuildAssistTarget.UnitId : 0;
                sig = $"B_{builder.UnitId}:{builder.ActiveBuildOrderCount}:{firstId}";
            }

            if (sig == _lastQueueSig) return;
            _lastQueueSig = sig;

            for (int i = 0; i < _queueChips.Count; i++) Destroy(_queueChips[i]);
            _queueChips.Clear();
            if (fac == null && builder == null) return;

            if (builder != null)
            {
                var items = new List<UnitActor>(8);
                if (builder.BuildAssistTarget != null && builder.BuildAssistTarget.IsAlive)
                    items.Add(builder.BuildAssistTarget);
                foreach (var q in builder.BuildQueue)
                    if (q != null && q.IsAlive) items.Add(q);

                int shownCount = Mathf.Min(8, items.Count);
                for (int k = 0; k < shownCount; k++)
                {
                    int capturedIdx = k;
                    var capturedBuilder = builder;
                    var item = items[k];
                    bool active = k == 0;
                    var chip = CreateButton(_queueStripRoot, $"BQChip_{k}", "",
                        active ? Palette.CivilianAccent : Palette.PlayerDark,
                        active ? Palette.ShadowDeep : Palette.UiTextLight,
                        () => { RtsPlayerController.Instance?.CancelBuildOrder(capturedBuilder, capturedIdx); _lastQueueSig = string.Empty; });

                    var r = chip.GetComponent<RectTransform>();
                    r.anchorMin = new Vector2(1f, 0.5f);
                    r.anchorMax = new Vector2(1f, 0.5f);
                    r.pivot = new Vector2(1f, 0.5f);
                    r.anchoredPosition = new Vector2(-(shownCount - 1 - k) * 32f, 0f);
                    r.sizeDelta = new Vector2(28f, 26f);

                    var icGo = new GameObject("QIcon");
                    var icRect = icGo.AddComponent<RectTransform>();
                    icRect.SetParent(r, false);
                    icRect.anchorMin = Vector2.zero;
                    icRect.anchorMax = Vector2.one;
                    icRect.offsetMin = new Vector2(2f, 2f);
                    icRect.offsetMax = new Vector2(-2f, -2f);
                    var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                    icImg.sprite = BuildCardIconAtlas.GetArchetypeIcon(item.Archetype);
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;

                    _queueChips.Add(chip.gameObject);
                }

                if (shownCount > 0)
                {
                    // Alles auf einmal verwerfen (geplante Gebäude verschwinden, angefangene bleiben als Gerüst)
                    var all = CreateButton(_queueStripRoot, "BQCancelAll", "ALLE ABBRECHEN", Palette.UiDanger, Palette.UiTextLight,
                        () => { RtsPlayerController.Instance?.CancelAllBuildOrdersOfSelection(); _lastQueueSig = string.Empty; });
                    var ar = all.GetComponent<RectTransform>();
                    ar.anchorMin = new Vector2(1f, 0.5f);
                    ar.anchorMax = new Vector2(1f, 0.5f);
                    ar.pivot = new Vector2(1f, 0.5f);
                    ar.anchoredPosition = new Vector2(-shownCount * 32f - 4f, 0f);
                    ar.sizeDelta = new Vector2(118f, 26f);
                    var lbl = all.GetComponentInChildren<UnityEngine.UI.Text>();
                    if (lbl != null) lbl.fontSize = Mathf.Min(lbl.fontSize, 11);
                    var tlbl = all.GetComponentInChildren<TMPro.TMP_Text>();
                    if (tlbl != null) tlbl.fontSize = Mathf.Min(tlbl.fontSize, 11f);
                    _queueChips.Add(all.gameObject);
                }
                return;
            }

            var prodList = new List<UnitArchetype>(fac.ProductionQueue);
            int pShown = Mathf.Min(8, prodList.Count);
            for (int k = 0; k < pShown; k++)
            {
                int capturedIdx = k;
                var capturedFac = fac;
                bool active = k == 0;
                var chip = CreateButton(_queueStripRoot, $"QChip_{k}", "",
                    active ? Palette.PlayerPrimary : Palette.PlayerDark,
                    active ? Palette.ShadowDeep : Palette.UiTextLight,
                    () => { RtsPlayerController.Instance?.CancelProduction(capturedFac, capturedIdx); _lastQueueSig = string.Empty; SynthAudioManager.Instance?.PlayUiClick(); });

                var r = chip.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(1f, 0.5f);
                r.anchorMax = new Vector2(1f, 0.5f);
                r.pivot = new Vector2(1f, 0.5f);
                r.anchoredPosition = new Vector2(-(pShown - 1 - k) * 32f, 0f);
                r.sizeDelta = new Vector2(28f, 26f);

                var icGo = new GameObject("PIcon");
                var icRect = icGo.AddComponent<RectTransform>();
                icRect.SetParent(r, false);
                icRect.anchorMin = Vector2.zero;
                icRect.anchorMax = Vector2.one;
                icRect.offsetMin = new Vector2(2f, 2f);
                icRect.offsetMax = new Vector2(-2f, -2f);
                var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                icImg.sprite = BuildCardIconAtlas.GetArchetypeIcon(prodList[k]);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                _queueChips.Add(chip.gameObject);
            }
        }

        /// <summary>Untere Befehlsleiste: Auswahl-Info, Befehle und Bau-/Aktionsraster.</summary>
        /// <summary>Untere Leiste: intern 182 px hoch gebaut, auf dem Bildschirm verkleinert dargestellt.</summary>
        private const float DeckHeight = 182f;
        private const float DeckScale = 0.78f;
        private const float DeckBottom = 8f;
        /// <summary>Oberkante der Leiste auf dem Bildschirm; Minimap und Meldungen sitzen darüber.</summary>
        private const float DeckTop = DeckBottom + DeckHeight * DeckScale;
        private RectTransform _bottomDeck;

        /// <summary>Breite der verkleinerten Leiste nachführen, damit sie trotz Skalierung die volle Breite füllt.</summary>
        private void FitBottomDeck()
        {
            if (_bottomDeck == null || !(_bottomDeck.parent is RectTransform parent)) return;
            float w = parent.rect.width;
            float dx = (w - 24f) / DeckScale - w;
            if (Mathf.Abs(_bottomDeck.sizeDelta.x - dx) > 0.5f) _bottomDeck.sizeDelta = new Vector2(dx, DeckHeight);
        }

        private void BuildCommandDeck(RectTransform hudRect)
        {
            var deck = CreatePanel("BottomCommandDeck", hudRect, Palette.UiPanel, Palette.PlayerPrimary);
            deck.anchorMin = new Vector2(0f, 0f);
            deck.anchorMax = new Vector2(1f, 0f);
            deck.pivot = new Vector2(0.5f, 0f);
            deck.anchoredPosition = new Vector2(0f, DeckBottom);
            deck.sizeDelta = new Vector2(-24f, DeckHeight);
            deck.localScale = new Vector3(DeckScale, DeckScale, 1f);
            _bottomDeck = deck;
            FitBottomDeck();

            // ZONE 1 (Left, 364px): Compact Selection Header + Tier Badge + HP/Shield Bars + Info + 6 Tactical Orders
            var infoPanel = CreatePanel("SelectionPanel", deck, Palette.UiPanelAlt, Palette.UiBorder);
            infoPanel.anchorMin = new Vector2(0f, 0f);
            infoPanel.anchorMax = new Vector2(0f, 1f);
            infoPanel.pivot = new Vector2(0f, 0.5f);
            infoPanel.anchoredPosition = new Vector2(8f, 0f);
            infoPanel.sizeDelta = new Vector2(364f, -14f);

            _selectionTitleText = CreateLabel(infoPanel, "SelectionTitle", new Vector2(10f, -6f), new Vector2(282f, 22f),
                "BEREIT", 14, Palette.UiTextLight, TextAlignmentOptions.Left);
            _selectionTitleText.fontStyle = FontStyles.Bold;

            var badgeRect = CreatePanel("TierBadge", infoPanel, Palette.PlayerDark, Palette.PlayerPrimary);
            badgeRect.anchorMin = new Vector2(1f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(1f, 1f);
            badgeRect.anchoredPosition = new Vector2(-8f, -6f);
            badgeRect.sizeDelta = new Vector2(54f, 20f);
            _selectionTierBadgeBg = badgeRect.GetComponent<UnityEngine.UI.Image>();
            _selectionTierBadgeText = CreateLabel(badgeRect, "BadgeTxt", Vector2.zero, Vector2.zero, "T1", 11, Palette.CivilianAccent, TextAlignmentOptions.Center);
            _selectionTierBadgeText.fontStyle = FontStyles.Bold;
            Stretch(_selectionTierBadgeText.rectTransform);

            // Compact Visual HP Bar
            var hpBarRect = CreatePanel("SelHpBar", infoPanel, Palette.ShadowDeep, Palette.UiBorder);
            hpBarRect.anchorMin = new Vector2(0f, 1f);
            hpBarRect.anchorMax = new Vector2(0f, 1f);
            hpBarRect.pivot = new Vector2(0f, 1f);
            hpBarRect.anchoredPosition = new Vector2(10f, -30f);
            hpBarRect.sizeDelta = new Vector2(168f, 16f);
            _selHpRoot = hpBarRect.gameObject;
            var hpFillGo = new GameObject("Fill");
            var hpFillRect = hpFillGo.AddComponent<RectTransform>();
            hpFillRect.SetParent(hpBarRect, false);
            Stretch(hpFillRect);
            hpFillRect.offsetMin = new Vector2(2f, 2f);
            hpFillRect.offsetMax = new Vector2(-2f, -2f);
            _selHpFill = hpFillGo.AddComponent<UnityEngine.UI.Image>();
            _selHpFill.sprite = _whiteSprite;
            _selHpFill.type = UnityEngine.UI.Image.Type.Filled;
            _selHpFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _selHpFill.color = Palette.CivilianAccent;
            _selHpFill.raycastTarget = false;
            _selHpText = CreateLabel(hpBarRect, "HpTxt", Vector2.zero, Vector2.zero, "HP", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_selHpText.rectTransform);

            // Compact Visual Shield Bar (right of HP bar)
            var shBarRect = CreatePanel("SelShieldBar", infoPanel, Palette.ShadowDeep, Palette.PlayerPrimary);
            shBarRect.anchorMin = new Vector2(0f, 1f);
            shBarRect.anchorMax = new Vector2(0f, 1f);
            shBarRect.pivot = new Vector2(0f, 1f);
            shBarRect.anchoredPosition = new Vector2(184f, -30f);
            shBarRect.sizeDelta = new Vector2(170f, 16f);
            _selShieldRoot = shBarRect.gameObject;
            var shFillGo = new GameObject("Fill");
            var shFillRect = shFillGo.AddComponent<RectTransform>();
            shFillRect.SetParent(shBarRect, false);
            Stretch(shFillRect);
            shFillRect.offsetMin = new Vector2(2f, 2f);
            shFillRect.offsetMax = new Vector2(-2f, -2f);
            _selShieldFill = shFillGo.AddComponent<UnityEngine.UI.Image>();
            _selShieldFill.sprite = _whiteSprite;
            _selShieldFill.type = UnityEngine.UI.Image.Type.Filled;
            _selShieldFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _selShieldFill.color = Palette.PlayerPrimary;
            _selShieldFill.raycastTarget = false;
            _selShieldText = CreateLabel(shBarRect, "ShTxt", Vector2.zero, Vector2.zero, "SCHILD", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_selShieldText.rectTransform);

            _selectionInfoText = CreateLabel(infoPanel, "SelectionInfo", new Vector2(10f, -52f), new Vector2(344f, 58f),
                "Wähle ACU [,] oder Techniker [.]", 12, Palette.UiTextMuted, TextAlignmentOptions.TopLeft);
            _selectionInfoText.textWrappingMode = TextWrappingModes.Normal;
            _selectionInfoText.overflowMode = TextOverflowModes.Ellipsis;

            // Single-Unit Build / Upgrade / Production Progress Bar inside SelectionPanel
            var spBar = CreatePanel("SingleProgressBar", infoPanel, Palette.ShadowDeep, Palette.CivilianAccent);
            spBar.anchorMin = new Vector2(0f, 0f);
            spBar.anchorMax = new Vector2(1f, 0f);
            spBar.pivot = new Vector2(0.5f, 0f);
            spBar.anchoredPosition = new Vector2(0f, 42f);
            spBar.sizeDelta = new Vector2(-18f, 26f);
            _singleProgressRoot = spBar.gameObject;

            var spFillGo = new GameObject("Fill");
            var spFillRect = spFillGo.AddComponent<RectTransform>();
            spFillRect.SetParent(spBar, false);
            spFillRect.anchorMin = new Vector2(0f, 0f);
            spFillRect.anchorMax = new Vector2(1f, 0f);
            spFillRect.pivot = new Vector2(0f, 0f);
            spFillRect.anchoredPosition = new Vector2(2f, 2f);
            spFillRect.sizeDelta = new Vector2(-4f, 6f);
            _singleProgressFill = spFillGo.AddComponent<UnityEngine.UI.Image>();
            _singleProgressFill.sprite = _whiteSprite;
            _singleProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _singleProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _singleProgressFill.color = Palette.CivilianAccent;
            _singleProgressFill.raycastTarget = false;

            _singleProgressLabel = CreateLabel(spBar, "ProgressLbl", new Vector2(6f, -1f), new Vector2(332f, 16f), "BAU 0% · 00:00", 10, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _singleProgressRoot.SetActive(false);

            // Multi-Select Grouped Unit Tile Grid (visible when >1 unit selected!)
            var msGo = new GameObject("MultiSelectGrid");
            _multiSelectGrid = msGo.AddComponent<RectTransform>();
            _multiSelectGrid.SetParent(infoPanel, false);
            _multiSelectGrid.anchorMin = new Vector2(0f, 0f);
            _multiSelectGrid.anchorMax = new Vector2(1f, 1f);
            _multiSelectGrid.offsetMin = new Vector2(8f, 42f);
            _multiSelectGrid.offsetMax = new Vector2(-8f, -30f);
            msGo.SetActive(false);

            // Bottom 6 Proportional Tactical Order Buttons (authentic SupCom hotkeys inside 364px!)
            void AddOrderBtn(int idx, string name, string label, Color textCol, UnityEngine.Events.UnityAction onClick, Color? bgCol = null)
            {
                var btn = CreateButton(infoPanel, name, label, bgCol ?? Palette.PlayerDark, textCol, onClick);
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(idx / 6f, 0f);
                r.anchorMax = new Vector2((idx + 1) / 6f, 0f);
                r.pivot = new Vector2(0.5f, 0f);
                r.offsetMin = new Vector2(idx == 0 ? 6f : 2f, 6f);
                r.offsetMax = new Vector2(idx == 5 ? -6f : -2f, 36f);
                var t = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null) { t.enableAutoSizing = true; t.fontSizeMin = 7.5f; t.fontSizeMax = 10f; t.textWrappingMode = TextWrappingModes.NoWrap; }
            }

            AddOrderBtn(0, "AtkMoveBtn", "ANGR [A]", Palette.UiTextLight, () => RtsPlayerController.Instance?.BeginAttackMoveMode());
            AddOrderBtn(1, "PatrolBtn", "PATR [P]", Palette.PlayerPrimary, () => RtsPlayerController.Instance?.BeginPatrolMode());
            AddOrderBtn(2, "AssistBtn", "HELF [I]", Palette.PlayerPrimary, () => RtsPlayerController.Instance?.BeginAssistMode());
            AddOrderBtn(3, "ReclaimBtn", "RECL [E]", Palette.CivilianAccent, () => RtsPlayerController.Instance?.BeginReclaimMode());
            AddOrderBtn(4, "StopBtn", "STOP [S]", Palette.UiWarning, () => RtsPlayerController.Instance?.StopSelectedUnits());
            AddOrderBtn(5, "ScuttleBtn", "ABR [K]", Palette.UiTextLight, () => RtsPlayerController.Instance?.ScuttleSelectedUnits(), Palette.UiDanger);

            // ZONE 2 (Right): Compact Left Tech-Tab Header + 8x2 Icon-Tile Grid + Right Clickable Order Queue Strip
            var ctxPanel = CreatePanel("ContextCommandArea", deck, Palette.UiPanelAlt, Palette.UiBorder);
            ctxPanel.anchorMin = new Vector2(0f, 0f);
            ctxPanel.anchorMax = new Vector2(1f, 1f);
            ctxPanel.pivot = new Vector2(0f, 0.5f);
            ctxPanel.anchoredPosition = new Vector2(380f, 0f);
            ctxPanel.sizeDelta = new Vector2(-388f, -14f);

            // Tech Tabs anchored cleanly on the LEFT of the Context header!
            var tabGo = new GameObject("TechTabBar");
            var tabRect = tabGo.AddComponent<RectTransform>();
            tabRect.SetParent(ctxPanel, false);
            tabRect.anchorMin = new Vector2(0f, 1f);
            tabRect.anchorMax = new Vector2(0f, 1f);
            tabRect.pivot = new Vector2(0f, 1f);
            tabRect.anchoredPosition = new Vector2(10f, -5f);
            tabRect.sizeDelta = new Vector2(390f, 24f);
            _techTabBarRoot = tabGo;

            string[] tabTitles = { "T1", "T2", "T3", "T4", "UPGRADES" };
            float[] tabWidths = { 62f, 62f, 62f, 62f, 114f };
            float tx = 0f;
            for (int t = 0; t < 5; t++)
            {
                int tabId = t + 1;
                var tb = CreateButton(tabRect, $"TechTab_{tabId}", tabTitles[t], Palette.PlayerDark, Palette.UiTextLight, () =>
                {
                    _activeTechTab = tabId;
                    _lastContextSignature = string.Empty;
                    SynthAudioManager.Instance?.PlayUiClick();
                });
                var tr = tb.GetComponent<RectTransform>();
                tr.anchorMin = new Vector2(0f, 0.5f);
                tr.anchorMax = new Vector2(0f, 0.5f);
                tr.pivot = new Vector2(0f, 0.5f);
                tr.anchoredPosition = new Vector2(tx, 0f);
                tr.sizeDelta = new Vector2(tabWidths[t], 22f);
                _techTabImgs[t] = tb.GetComponent<UnityEngine.UI.Image>();
                _techTabLabels[t] = tb.GetComponentInChildren<TextMeshProUGUI>();
                if (_techTabLabels[t] != null) _techTabLabels[t].fontSize = 11;
                tx += tabWidths[t] + 5f;
            }

            _contextHeaderText = CreateLabel(ctxPanel, "ContextHeader", new Vector2(408f, -6f), new Vector2(560f, 22f),
                "BAUMENÜ", 12, Palette.EnergyAccent, TextAlignmentOptions.Left);

            // Live Clickable Builder/Factory Order Queue Strip on top-right of ContextCommandArea
            var qGo = new GameObject("QueueStrip");
            _queueStripRoot = qGo.AddComponent<RectTransform>();
            _queueStripRoot.SetParent(ctxPanel, false);
            _queueStripRoot.anchorMin = new Vector2(1f, 1f);
            _queueStripRoot.anchorMax = new Vector2(1f, 1f);
            _queueStripRoot.pivot = new Vector2(1f, 1f);
            _queueStripRoot.anchoredPosition = new Vector2(-10f, -4f);
            _queueStripRoot.sizeDelta = new Vector2(520f, 28f);

            var gridGo = new GameObject("DynamicActionGrid");
            _dynamicActionGrid = gridGo.AddComponent<RectTransform>();
            _dynamicActionGrid.SetParent(ctxPanel, false);
            _dynamicActionGrid.anchorMin = new Vector2(0f, 0f);
            _dynamicActionGrid.anchorMax = new Vector2(1f, 1f);
            _dynamicActionGrid.offsetMin = new Vector2(8f, 6f);
            _dynamicActionGrid.offsetMax = new Vector2(-8f, -34f);
        }
    }
}
