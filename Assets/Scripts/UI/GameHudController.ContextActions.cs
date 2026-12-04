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
    /// <summary>Kontextabhängige Bau- und Aktionsknöpfe der Befehlsleiste, je nach Auswahl.</summary>
    public partial class GameHudController
    {
        // Position im 8×2-Raster der Kontextknöpfe, während es neu aufgebaut wird
        private int _ctxCol;
        private int _ctxRow;

        /// <summary>Fügt einen Knopf ins 8×2-Raster ein (Zeile für Zeile, max. 16).</summary>
        private void AddSlot(string title, string sub, Color bg, Color accent, UnityEngine.Events.UnityAction act, Sprite icon = null)
        {
            if (_ctxRow >= 2) return;
            const int cols = 8;
            var btn = CreateButton(_dynamicActionGrid, $"CtxBtn_{_ctxCol}_{_ctxRow}", "", bg, accent, act);
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(_ctxCol / (float)cols, _ctxRow == 0 ? 0.515f : 0f);
            r.anchorMax = new Vector2((_ctxCol + 1) / (float)cols, _ctxRow == 0 ? 1f : 0.485f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(3f, 2f);
            r.offsetMax = new Vector2(-3f, -2f);

            // Top category accent bar (clean SupCom card header)
            var stripe = new GameObject("AccentStripe");
            var sRect = stripe.AddComponent<RectTransform>();
            sRect.SetParent(r, false);
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(0.5f, 1f);
            sRect.anchoredPosition = Vector2.zero;
            sRect.sizeDelta = new Vector2(0f, 3f);
            var sImg = stripe.AddComponent<UnityEngine.UI.Image>();
            sImg.sprite = _whiteSprite;
            sImg.color = accent;
            sImg.raycastTarget = false;

            float textLeft = 8f;
            if (icon != null)
            {
                var icGo = new GameObject("CardIcon");
                var icRect = icGo.AddComponent<RectTransform>();
                icRect.SetParent(r, false);
                icRect.anchorMin = new Vector2(0f, 0.5f);
                icRect.anchorMax = new Vector2(0f, 0.5f);
                icRect.pivot = new Vector2(0f, 0.5f);
                icRect.anchoredPosition = new Vector2(6f, -1f);
                icRect.sizeDelta = new Vector2(36f, 36f);
                var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                icImg.sprite = icon;
                icImg.color = accent;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                textLeft = 46f;
            }

            var titleColor = (bg == Palette.PlayerPrimary || bg == Palette.CivilianAccent || bg == Palette.AlloyAccent || bg == Palette.SelectionRing || bg == Palette.UiWarning)
                ? Palette.ShadowDeep : Palette.UiTextLight;
            var subColor = (bg == Palette.PlayerPrimary || bg == Palette.CivilianAccent || bg == Palette.AlloyAccent || bg == Palette.SelectionRing || bg == Palette.UiWarning)
                ? Palette.ShadowDeep : accent;

            var tLbl = CreateLabel(r, "Title", Vector2.zero, Vector2.zero, title, 11, titleColor, TextAlignmentOptions.Left);
            tLbl.fontStyle = FontStyles.Bold;
            tLbl.enableAutoSizing = true;
            tLbl.fontSizeMin = 8.5f;
            tLbl.fontSizeMax = 12f;
            tLbl.overflowMode = TextOverflowModes.Ellipsis;
            tLbl.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            tLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            tLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tLbl.rectTransform.offsetMin = new Vector2(textLeft, 1f);
            tLbl.rectTransform.offsetMax = new Vector2(-4f, -5f);

            var sLbl = CreateLabel(r, "Sub", Vector2.zero, Vector2.zero, sub, 10, subColor, TextAlignmentOptions.TopLeft);
            sLbl.enableAutoSizing = true;
            sLbl.fontSizeMin = 7.5f;
            sLbl.fontSizeMax = 10f;
            sLbl.overflowMode = TextOverflowModes.Ellipsis;
            sLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            sLbl.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            sLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            sLbl.rectTransform.offsetMin = new Vector2(textLeft, 3f);
            sLbl.rectTransform.offsetMax = new Vector2(-4f, -1f);

            _dynamicButtons.Add(btn.gameObject);

            _ctxCol++;
            if (_ctxCol >= cols) { _ctxCol = 0; _ctxRow++; }
        }

        /// <summary>Tech-Reiter ein-/ausblenden und Überschrift passend verschieben.</summary>
        private void SetHeaderPos(bool tabsVisible)
        {
            if (_techTabBarRoot != null) _techTabBarRoot.SetActive(tabsVisible);
            _contextHeaderText.rectTransform.anchoredPosition = tabsVisible ? new Vector2(408f, -6f) : new Vector2(12f, -6f);
        }

        /// <summary>Brücke ausgewählt: sprengen oder neu bauen.</summary>
        private void BuildBridgeActions(RtsPlayerController ctrl)
        {
            SetHeaderPos(false);
            var b = ctrl.SelectedBridge;
            _contextHeaderText.text = $"BRÜCKEN-KONTROLLE: {b.DisplayName.ToUpper()}";
            AddSlot(b.IsIntact ? "C4 SPRENGEN [B]" : "PONTON BAUEN [B]", b.IsIntact ? "600E · 120M" : "1200E · 350M",
                b.IsIntact ? Palette.UiDanger : Palette.PlayerPrimary, Palette.UiTextLight, () => ctrl.ToggleSelectedBridge());
        }

        /// <summary>Stadtviertel ausgewählt: Evakuierung.</summary>
        private void BuildDistrictActions(RtsPlayerController ctrl)
        {
            SetHeaderPos(false);
            var d = ctrl.SelectedDistrict;
            _contextHeaderText.text = $"STADT-SEKTOR: {d.DistrictName.ToUpper()}";
            if (!d.IsEvacuated && !d.IsFallen)
                AddSlot("LUFT-EVAKUIERUNG", "1200E · 220M", Palette.CivilianAccent, Palette.ShadowDeep, () => ctrl.EvacuateSelectedDistrict());
        }

        /// <summary>ACU oder Techniker ausgewählt: Baumenü mit Tech-Reitern (T1–T4, Upgrades).</summary>
        private void BuildBuilderMenu(RtsPlayerController ctrl, MatchSimulation sim, int bTier)
        {
            bool hasAcu = ctrl.SelectedUnits.Exists(u => u.Archetype == UnitArchetype.Commander);
            bool anyUpgrading = ctrl.SelectedUnits.Exists(u => u.IsUpgrading);
            SetHeaderPos(true);
            RefreshTechTabVisuals(maxTier: bTier, showT4: true, showUpgrades: hasAcu);

            _contextHeaderText.text = hasAcu
                ? $"ACU TECH {bTier}  ·  SHIFT/STRG/CMD = BAUKETTE"
                : $"TECHNIKER TECH {bTier}  ·  SHIFT/STRG/CMD = BAUKETTE";

            if (anyUpgrading)
                AddSlot("ABBRECHEN", "Upgrade stoppen", Palette.UiDanger, Palette.UiTextLight, () => ctrl.CancelSelectedUpgrades(), BuildCardIconAtlas.GetActionIcon("cancel"));

            void AddBuildCard(string title, string sub, UnitArchetype arch, Color bg, Color accent, int iconTier = 1)
            {
                AddSlot(title, sub, bg, accent, () => ctrl.BeginBuildPlacement(arch), BuildCardIconAtlas.GetArchetypeIcon(arch));
            }

            if (_activeTechTab == 1)
            {
                AddBuildCard("1 MASSE-EXTR.", "3×3m · 36M · 360E", UnitArchetype.AlloyExtractor, Palette.UiPanel, Palette.CivilianAccent, 1);
                AddBuildCard("2 ENERGIE-GEN", "3×3m · 75M · 750E", UnitArchetype.PowerGenerator, Palette.UiPanel, Palette.EnergyAccent, 1);
                AddBuildCard("T1 MASSE-KONV.", "+1.2M/-18E · 45M", UnitArchetype.MassFabricatorT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                AddBuildCard("3 MASSESPEICHER", "+12.5% Adj · 180M", UnitArchetype.MassStorage, Palette.UiPanel, Palette.AlloyAccent, 1);
                AddBuildCard("4 ENERGIESP.", "+12.5% Adj · 200M", UnitArchetype.EnergyStorage, Palette.UiPanel, Palette.EnergyAccent, 1);
                AddBuildCard("5 LAND-FABRIK", "9×9m · 220M · 1.8kE", UnitArchetype.LandFactory, Palette.UiPanel, Palette.PlayerPrimary, 1);
                AddBuildCard("6 LUFT-FABRIK", "9×9m · 240M · 2.1kE", UnitArchetype.AirFactory, Palette.UiPanel, Palette.SelectionRing, 1);
                AddBuildCard("7 MARINE-WERFT", "Küste · 280M", UnitArchetype.NavalShipyard, Palette.UiPanel, Palette.BuildingGlass, 1);
                AddBuildCard("8 PUNKT-ABWEHR", "Boden 34m · 190M", UnitArchetype.DefenseTurret, Palette.UiPanel, Palette.PlayerSecondary, 1);
                AddBuildCard("MAUER T1", "1800 HP · 20M", UnitArchetype.WallSegment, Palette.UiPanel, Palette.AlloyAccent, 1);
                AddBuildCard("FLAK (AA)", "Land/See · 165M", UnitArchetype.AntiAirTurret, Palette.UiPanel, Palette.EnergyAccent, 1);
                AddBuildCard("TORPEDO", "Wasser · 210M", UnitArchetype.TorpedoLauncher, Palette.UiPanel, Palette.BuildingGlass, 1);
                AddBuildCard("RADAR T1", "Radar 220m · 110M", UnitArchetype.BioScanner, Palette.UiPanel, Palette.CivilianAccent, 1);
                if (hasAcu)
                    AddSlot("OVERCH. [O]", "Plasma · 2kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BeginOverchargeTargeting(), BuildCardIconAtlas.GetActionIcon("overcharge"));
            }
            else if (_activeTechTab == 2)
            {
                if (bTier < 2)
                {
                    AddSlot("T2 GESPERRT", "ACU T2 oder T2 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                }
                else
                {
                    // Masse-Extraktor direkt als T2: wird gebaut und rüstet sich gleich selbst auf (36M + 450M)
                    AddSlot("T2 MASSE-EXTR.", "Direkt T2 · 486M", Palette.PlayerDark, Palette.CivilianAccent, () => ctrl.BeginBuildPlacement(UnitArchetype.AlloyExtractor, 2), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.AlloyExtractor));
                    AddBuildCard("T2 KRAFTWERK", "6×6m · +260E · 620M", UnitArchetype.PowerGeneratorT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                    AddBuildCard("T2 MASSE-FAB", "+3.0M / -150E · 260M", UnitArchetype.MassFabricatorT2, Palette.PlayerDark, Palette.CivilianAccent, 2);
                    AddBuildCard("T2 SCHILD", "26m Kuppel · 480M", UnitArchetype.ShieldGenerator, Palette.PlayerDark, Palette.SelectionRing, 2);
                    AddBuildCard("T2 PLASMA-TURM", "48m Flächen · 460M", UnitArchetype.HeavyDefenseT2, Palette.PlayerDark, Palette.PlayerSecondary, 2);
                    AddBuildCard("T2 FLAK-BATT.", "Luft 68m · 240M", UnitArchetype.FlakTurretT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                    AddBuildCard("T2 TORPEDO-PL.", "Wasser 58m · 280M", UnitArchetype.TorpedoDefenseT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                    AddBuildCard("T2 HAUBITZE", "140m Arty · 1.25kM", UnitArchetype.ArtilleryT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                    AddBuildCard("T2 TAKT. ABWEHR", "Fängt Sporenraketen · 220M", UnitArchetype.TacticalMissileDefense, Palette.PlayerDark, Palette.SelectionRing, 2);
                    AddBuildCard("T2 TML-WERFER", "175m Rakete · 1.1kM", UnitArchetype.TacticalMissileLauncher, Palette.PlayerDark, Palette.UiWarning, 2);
                    if (sim.LocalFaction.Id == FactionId.Directorate)
                        AddBuildCard("♦ THERMOBAR", "Bunker +800S · 720M", UnitArchetype.RavagerBunker, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                    else if (sim.LocalFaction.Id == FactionId.Helix)
                        AddBuildCard("♦ NANO-STATION", "25 BP Auto 36m · 380M", UnitArchetype.NanoHiveStation, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                    else if (sim.LocalFaction.Id == FactionId.Solaris)
                        AddBuildCard("♦ AEGIS-TURM", "Turm +1.8kS · 340M", UnitArchetype.SolarAegisTower, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                }
            }
            else if (_activeTechTab == 3)
            {
                if (bTier < 3)
                {
                    AddSlot("T3 GESPERRT", "ACU T3 oder T3 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                }
                else
                {
                    AddSlot("T3 MASSE-EXTR.", "Direkt T3 · 2.7kM", Palette.PlayerDark, Palette.CivilianAccent, () => ctrl.BeginBuildPlacement(UnitArchetype.AlloyExtractor, 3), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.AlloyExtractor));
                    AddBuildCard("T3 FUSION", "12×12m · +1.2kE", UnitArchetype.PowerGeneratorT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                    AddBuildCard("T3 MASSE-REPL.", "+18M / -950E · 1.6kM", UnitArchetype.MassFabricatorT3, Palette.PlayerDark, Palette.CivilianAccent, 3);
                    AddBuildCard("T3 SCHILD", "42m Kuppel · 1.65kM", UnitArchetype.ShieldGeneratorT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                    AddBuildCard("T3 SAM-FLAK", "95m Luft · 950M", UnitArchetype.SamLauncherT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                    AddBuildCard("T3 SCHW. ARTY", "290m Arty · 2.6kM", UnitArchetype.HeavyArtilleryT3, Palette.PlayerDark, Palette.AlloyAccent, 3);
                    AddBuildCard("T3 OMNI-RADAR", "Radar 600m · 1.1kM", UnitArchetype.OmniRadarT3, Palette.PlayerDark, Palette.CivilianAccent, 3);
                    AddBuildCard("QUANTEN-PORTAL", "Baut SACUs · 1.9kM", UnitArchetype.SupportCommandGate, Palette.PlayerDark, Palette.SelectionRing, 3);
                    AddBuildCard("T3 NUKE-SILO", "12kM · 180kE", UnitArchetype.NukeSilo, Palette.PlayerDark, Palette.UiDanger, 3);
                    AddBuildCard("T3 ANTI-NUKE", "90m Schutz · 2.4kM", UnitArchetype.AntiNukeDefense, Palette.PlayerDark, Palette.CivilianAccent, 3);
                }
            }
            else if (_activeTechTab == 4)
            {
                if (bTier < 3)
                {
                    AddSlot("T4 GESPERRT", "Benötigt T3 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                }
                else
                {
                    var sigExp = sim.LocalFaction.SignatureExperimental;
                    AddBuildCard($"♦ {sim.LocalFaction.ExperimentalName}", "Fraktions-T4", sigExp, Palette.PlayerDark, sim.LocalFaction.AccentColor, 4);
                    AddBuildCard("T4 HÖLLENFEUER", "140m · 7.6kM", UnitArchetype.ExpHellfire, Palette.PlayerDark, Palette.AlloyAccent, 4);
                    AddBuildCard("T4 SONNENBR.", "KARTENWEIT · 14kM", UnitArchetype.ExpArtillery, Palette.PlayerDark, Palette.UiDanger, 4);
                    if (sim.LocalFaction.Id == FactionId.Directorate)
                        AddBuildCard("♦ ORBITAL-LANZE", "Laser kartenweit · 11.5kM", UnitArchetype.ExpOrbitalLance, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                    else if (sim.LocalFaction.Id == FactionId.Helix)
                        AddBuildCard("♦ HAGELSTURM", "Schnellfeuer kartenweit · 11kM", UnitArchetype.ExpHailstormArty, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                    else if (sim.LocalFaction.Id == FactionId.Solaris)
                        AddBuildCard("♦ SONNENKERN", "+2.4kE/+65M · 16kM", UnitArchetype.SolarSunCore, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                }
            }
            else if (_activeTechTab == 5 && hasAcu && sim.LocalCommander != null)
            {
                var acu = sim.LocalCommander;
                if (!acu.IsUpgrading)
                {
                    if (acu.AcuEngineeringTier < 3)
                        AddSlot($"ACU → T{acu.AcuEngineeringTier + 1}", $"Schaltet T{acu.AcuEngineeringTier + 1} frei", Palette.PlayerPrimary, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.EngineeringSuite), BuildCardIconAtlas.GetActionIcon("upgrade"));
                    if (!acu.AcuHasHeavyWeapon)
                        AddSlot("ACU WAFFE+", "+65% DMG & Splash", Palette.AlloyAccent, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.HeavyWeapon), BuildCardIconAtlas.GetActionIcon("overcharge"));
                    if (!acu.AcuHasPersonalShield)
                        AddSlot("ACU SCHILD", "+2200 Schild", Palette.SelectionRing, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.PersonalShield), BuildCardIconAtlas.GetActionIcon("shield"));
                }
                AddSlot("OVERCH. [O]", "Plasma · 2kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BeginOverchargeTargeting(), BuildCardIconAtlas.GetActionIcon("overcharge"));
            }
        }

        /// <summary>Eine Fabrik ausgewählt: Produktion nach Tech-Stufe, Fabrik-Upgrade, Abriss.</summary>
        private void BuildFactoryMenu(RtsPlayerController ctrl, MatchSimulation sim)
        {
            var f = ctrl.SelectedUnits[0];
            SetHeaderPos(true);
            if (_activeTechTab == 4) _activeTechTab = f.UpgradeTier;
            RefreshTechTabVisuals(maxTier: f.UpgradeTier, showT4: false, showUpgrades: true);

            _contextHeaderText.text = $"{f.TieredName.ToUpper()} · BP {f.EffectiveBuildPower:0}";

            // Upgrade immer als erste Karte, in jedem Reiter
            AddUpgradeSlotFirst(ctrl, f);

            void AddProdCard(string title, string sub, UnitArchetype unitArch, Color bg, Color accent, int tier)
            {
                AddSlot(title, sub, bg, accent, () => ctrl.QueueUnitFromSelectedFactory(unitArch), BuildCardIconAtlas.GetArchetypeIcon(unitArch));
            }

            if (_activeTechTab == 5)
            {
                AddSlot(f.RepeatProduction ? "REPEAT: AN [R]" : "REPEAT: AUS [R]", "Endlosschleife", f.RepeatProduction ? Palette.CivilianAccent : Palette.UiPanel, f.RepeatProduction ? Palette.ShadowDeep : Palette.UiTextLight, () => ctrl.ToggleFactoryRepeat(), BuildCardIconAtlas.GetActionIcon("repeat"));
                AddSlot(f.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Produktion pausieren", f.IsPaused ? Palette.UiWarning : Palette.UiPanel, f.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
                AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
            }
            else if (_activeTechTab > f.UpgradeTier)
            {
                AddSlot($"TECH {_activeTechTab} GESPERRT", $"Fabrik erst auf Tech {_activeTechTab} aufrüsten", Palette.ShadowDeep, Palette.UiWarning, () => { _activeTechTab = 5; _lastContextSignature = string.Empty; });
            }
            else
            {
                if (f.Archetype == UnitArchetype.LandFactory)
                {
                    if (_activeTechTab == 1)
                    {
                        AddProdCard("T1 TECHNIKER", "Baut T1 · 52M", UnitArchetype.Pioneer, Palette.UiPanel, Palette.AlloyAccent, 1);
                        AddProdCard("T1 AUFKLÄRER", "Sicht 110m · 32M", UnitArchetype.LandScoutT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                        AddProdCard("T1 PULS-BOTS", "48M · 240E", UnitArchetype.RifleSquad, Palette.UiPanel, Palette.PlayerSecondary, 1);
                        AddProdCard("T1 KAMPFPANZER", "84M · 420E", UnitArchetype.LightTank, Palette.UiPanel, Palette.PlayerPrimary, 1);
                        AddProdCard("T1 MÖRSER-BOT", "Arty 52m · 78M", UnitArchetype.MobileArtilleryT1, Palette.UiPanel, Palette.EnergyAccent, 1);
                        AddProdCard("T1 MOBIL-FLAK", "Luft 38m · 68M", UnitArchetype.MobileAntiAirT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                    }
                    else if (_activeTechTab == 2)
                    {
                        AddProdCard("T2 TECHNIKER", "Baut T2 · 130M", UnitArchetype.EngineerT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                        AddProdCard("T2 KAMPFPANZER", "Schwer · 195M", UnitArchetype.HeavyTankT2, Palette.PlayerDark, Palette.PlayerPrimary, 2);
                        AddProdCard("T2 GATLING-BOT", "Rapid · 155M", UnitArchetype.GatlingBotT2, Palette.PlayerDark, Palette.PlayerSecondary, 2);
                        AddProdCard("T2 AMPHIBIEN-PZ.", "Land/See · 220M", UnitArchetype.AmphibiousTankT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                        AddProdCard("T2 HORDEN-BRECH.", "260M · 1.4kE", UnitArchetype.FlameTank, Palette.PlayerDark, Palette.AlloyAccent, 2);
                        AddProdCard("T2 MOBIL-SCHILD", "18m Kuppel · 240M", UnitArchetype.MobileShieldT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                        AddProdCard("T2 RAKETEN-WERF.", "82m Reichw. · 280M", UnitArchetype.MobileMissileT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                        AddProdCard("T2 MOBILES FLAK", "Luft 56m · 165M", UnitArchetype.MobileFlakT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                        if (sim.LocalFaction.Id == FactionId.Helix)
                            AddProdCard("♦ CYBER-STALKER", "Amphib. · 290M", UnitArchetype.ViperSpiderBot, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                        else if (sim.LocalFaction.Id == FactionId.Solaris)
                            AddProdCard("♦ SOLAR-PRISMA", "Hover 56m · 340M", UnitArchetype.PrismHoverTank, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                    }
                    else if (_activeTechTab == 3)
                    {
                        AddProdCard("T3 TECHNIKER", "Baut T3/T4 · 310M", UnitArchetype.EngineerT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 STURM-MECH", "720M · 4.8kE", UnitArchetype.SiegeMech, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 ARTILLERIE", "820M · 5.4kE", UnitArchetype.MobileArtillery, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 RAIL-SNIPER", "74m Präzis. · 780M", UnitArchetype.SniperBotT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                        AddProdCard("T3 MOBILER SAM", "Luft 84m · 420M", UnitArchetype.MobileSamT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        if (sim.LocalFaction.Id == FactionId.Directorate)
                            AddProdCard("♦ BELAGER.-KOLOSS", "900S · 840M", UnitArchetype.ColossusTankT3, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                        else if (sim.LocalFaction.Id == FactionId.Helix)
                            AddProdCard("♦ STURMBRECHER", "Amphib. 3.4kHP · 740M", UnitArchetype.HeavyAssaultBotT3, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                        else if (sim.LocalFaction.Id == FactionId.Solaris)
                            AddProdCard("♦ HEROLD", "Hover+1.15kS · 720M", UnitArchetype.HeraldHoverBotT3, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                    }
                }
                else if (f.Archetype == UnitArchetype.AirFactory)
                {
                    if (_activeTechTab == 1)
                    {
                        AddProdCard("T1 TECHNIKER", "52M · 260E", UnitArchetype.Pioneer, Palette.UiPanel, Palette.AlloyAccent, 1);
                        AddProdCard("T1 LUFTAUFKL.", "Sicht 150m · 36M", UnitArchetype.AirScoutT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                        AddProdCard("T1 ABFANG-DR.", "70M · 650E", UnitArchetype.ScoutDrone, Palette.UiPanel, Palette.SelectionRing, 1);
                        AddProdCard("T1 TAKT.-BOMBER", "Fläche · 95M", UnitArchetype.T1Bomber, Palette.UiPanel, Palette.AlloyAccent, 1);
                    }
                    else if (_activeTechTab == 2)
                    {
                        AddProdCard("T2 TECHNIKER", "130M · 650E", UnitArchetype.EngineerT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                        AddProdCard("T2 JAGDBOMBER", "Multirole · 240M", UnitArchetype.FighterBomberT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                        AddProdCard("T2 GUNSHIP", "300M · 2.6kE", UnitArchetype.Gunship, Palette.PlayerDark, Palette.SelectionRing, 2);
                        AddProdCard("T2 TORPEDO-B.", "Seeziel · 255M", UnitArchetype.TorpedoBomberT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                    }
                    else if (_activeTechTab == 3)
                    {
                        AddProdCard("T3 TECHNIKER", "310M · 1.55kE", UnitArchetype.EngineerT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 JÄGER (ASF)", "Luft-Ass · 360M", UnitArchetype.AirSuperiorityT3, Palette.PlayerDark, Palette.SelectionRing, 3);
                        AddProdCard("T3 SCHW. GUNSH.", "1.95kHP · 820M", UnitArchetype.HeavyGunshipT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                        AddProdCard("T3 BOMBER", "920M · 8.2kE", UnitArchetype.PlasmaBomber, Palette.PlayerDark, Palette.EnergyAccent, 3);
                    }
                }
                else if (f.Archetype == UnitArchetype.NavalShipyard)
                {
                    if (_activeTechTab == 1)
                    {
                        AddProdCard("T1 TECHNIKER", "Amphib. · 52M", UnitArchetype.Pioneer, Palette.UiPanel, Palette.AlloyAccent, 1);
                        AddProdCard("T1 KANONENBOOT", "145M · 1.1kE", UnitArchetype.PatrolBoat, Palette.UiPanel, Palette.BuildingGlass, 1);
                        AddProdCard("T1 U-BOOT", "Torpedo · 185M", UnitArchetype.AttackSubmarineT1, Palette.UiPanel, Palette.PlayerPrimary, 1);
                    }
                    else if (_activeTechTab == 2)
                    {
                        AddProdCard("T2 TECHNIKER", "Amphib. · 130M", UnitArchetype.EngineerT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                        AddProdCard("T2 ZERSTÖRER", "82m Dual · 580M", UnitArchetype.DestroyerT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                        AddProdCard("T2 AA-KREUZER", "Luft 85m · 620M", UnitArchetype.CruiserT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                        AddProdCard("T2 SCHILD-BOOT", "24m Kuppel · 420M", UnitArchetype.ShieldBoatT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                        AddProdCard("T2 FREGATTE", "480M · 3.6kE", UnitArchetype.MissileFrigate, Palette.PlayerDark, Palette.SelectionRing, 2);
                    }
                    else if (_activeTechTab == 3)
                    {
                        AddProdCard("T3 TECHNIKER", "Amphib. · 310M", UnitArchetype.EngineerT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 SCHLACHTSCH.", "175m 600D · 2.6kM", UnitArchetype.BattleshipT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddProdCard("T3 RAKETEN-UB", "190m 410D · 1.85kM", UnitArchetype.MissileSubT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                        AddProdCard("T3 SCHLACHTKR.", "140m · 1.45kM", UnitArchetype.BattleCruiser, Palette.PlayerDark, Palette.EnergyAccent, 3);
                    }
                }
                else if (f.Archetype == UnitArchetype.SupportCommandGate)
                {
                    AddProdCard("T3 SUB-COMM. (SACU)", "30 BP · 3.2kM", UnitArchetype.SupportCommander, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                }

                AddSlot(f.RepeatProduction ? "REPEAT: AN [R]" : "REPEAT: AUS [R]", "Endlos-Schleife", f.RepeatProduction ? Palette.CivilianAccent : Palette.UiPanel, f.RepeatProduction ? Palette.ShadowDeep : Palette.UiTextLight, () => ctrl.ToggleFactoryRepeat(), BuildCardIconAtlas.GetActionIcon("repeat"));
                AddSlot(f.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Fabrik anhalten", f.IsPaused ? Palette.UiWarning : Palette.UiPanel, f.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
            }
        }

        /// <summary>Raketensilo oder Raketenabwehr ausgewählt.</summary>
        private void BuildMissileActions(RtsPlayerController ctrl, MatchSimulation sim)
        {
            SetHeaderPos(false);
            var m = ctrl.SelectedUnits[0];
            m.GetMissileCosts(out float me, out float mm, out _);
            _contextHeaderText.text = $"{m.Stats.DisplayName.ToUpper()}  ·  RAKETEN: {m.MissileCount} / {m.MaxMissiles}";

            if (m.IsTacticalLauncher)
            {
                AddSlot("RAKETE BAUEN", $"{mm:0}M · {me / 1000f:0.#}kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BuildMissileWithSelected(), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.TacticalMissileLauncher));
                if (m.MissileCount > 0)
                    AddSlot("ZIELEN [N]", $"{m.MissileCount} bereit · 175 m", Palette.UiDanger, Palette.UiTextLight, () => ctrl.BeginTacticalTargeting(), BuildCardIconAtlas.GetActionIcon("nuke_launch"));
                AddSlot(m.AutoBuildInterceptors ? "AUTO: AN" : "AUTO: AUS", "Selbst bauen & feuern", m.AutoBuildInterceptors ? Palette.PlayerPrimary : Palette.UiPanel, m.AutoBuildInterceptors ? Palette.ShadowDeep : Palette.UiTextLight, () => { ctrl.ToggleAutoInterceptors(); _lastContextSignature = string.Empty; }, BuildCardIconAtlas.GetActionIcon("repeat"));
            }
            else if (m.IsNukeSilo)
            {
                AddSlot("NUKE BAUEN", $"{mm:0}M · {me / 1000f:0}kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BuildMissileWithSelected(), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.NukeSilo));
                if (m.MissileCount > 0)
                    AddSlot("NUKE START [N]", $"{m.MissileCount} Raketen bereit", Palette.UiDanger, Palette.UiTextLight, () => ctrl.BeginNukeTargeting(), BuildCardIconAtlas.GetActionIcon("nuke_launch"));
            }
            else
            {
                AddSlot("ABFANGR. BAUEN", $"{mm:0}M · {me / 1000f:0}kE", Palette.PlayerDark, Palette.CivilianAccent, () => ctrl.BuildMissileWithSelected(), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.AntiNukeDefense));
                AddSlot(m.AutoBuildInterceptors ? "AUTO: AN" : "AUTO: AUS", "Interceptors automatisch", m.AutoBuildInterceptors ? Palette.PlayerPrimary : Palette.UiPanel, m.AutoBuildInterceptors ? Palette.ShadowDeep : Palette.UiTextLight, () => { ctrl.ToggleAutoInterceptors(); _lastContextSignature = string.Empty; }, BuildCardIconAtlas.GetActionIcon("repeat"));
            }
            AddSlot(m.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Raketenbau pausieren", m.IsPaused ? Palette.UiWarning : Palette.UiPanel, m.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
            AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
        }

        /// <summary>
        /// Upgrade-Karte: immer an erster Stelle, dunkel mit goldenem Rand (statt der großen blauen Fläche).
        /// Läuft schon ein Upgrade, steht dort „Upgrade stoppen“.
        /// </summary>
        private void AddUpgradeSlotFirst(RtsPlayerController ctrl, UnitActor u)
        {
            if (u.IsUpgrading)
            {
                AddSlot($"STOPP T{u.UpgradeTier + 1}", "Upgrade abbrechen", Palette.UiPanel, Palette.UiDanger, () => ctrl.CancelSelectedUpgrades(), BuildCardIconAtlas.GetActionIcon("cancel"));
                return;
            }
            if (!u.CanUpgradeTier()) return;
            u.GetTierUpgradeCosts(out float e, out float m, out _);
            AddSlot($"UPGRADE T{u.UpgradeTier + 1} [U]", $"{m:0}M · {e:0}E", Palette.UiPanel, Palette.AlloyAccent, () => ctrl.UpgradeSelectedStructures(), BuildCardIconAtlas.GetActionIcon("upgrade"));
        }

        /// <summary>Sonstiges Gebäude ausgewählt: Upgrade, Abbrechen, Abriss.</summary>
        private void BuildStructureActions(RtsPlayerController ctrl, MatchSimulation sim)
        {
            SetHeaderPos(false);
            var u = ctrl.SelectedUnits[0];
            _contextHeaderText.text = $"{u.TieredName.ToUpper()} (TECH {u.UpgradeTier})";
            AddUpgradeSlotFirst(ctrl, u);
            if (u.IsUpgrading || u.IsFactory || u.IsMissileBuilding)
                AddSlot(u.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Upgrade / Bau pausieren", u.IsPaused ? Palette.UiWarning : Palette.UiPanel, u.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
            AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
        }

        /// <summary>Armee oder sonstige Einheiten ausgewählt: allgemeine Befehle.</summary>
        private void BuildDefaultActions(RtsPlayerController ctrl, MatchSimulation sim)
        {
            SetHeaderPos(false);
            _contextHeaderText.text = $"FORMATION: {FormationPlanner.DisplayName(ctrl.Formation)} [F] · RECHTS ZIEHEN = BREITE & RICHTUNG · HILFE [F1]";
            if (ctrl.SelectedUnits.Count == 0) return;

            AddSlot("BEWEGEN [M]", "Ziel klicken", Palette.UiPanel, Palette.CivilianAccent, () => ctrl.BeginMoveMode());
            AddSlot("ANGRIFF [A]", "Bewegen & kämpfen", Palette.UiPanel, Palette.UiDanger, () => ctrl.BeginAttackMoveMode(), BuildCardIconAtlas.GetActionIcon("overcharge"));
            AddSlot("PATROUILLE [P]", "Hin und her", Palette.UiPanel, Palette.PlayerPrimary, () => ctrl.BeginPatrolMode(), BuildCardIconAtlas.GetActionIcon("repeat"));
            AddSlot("STOPP [S]", "Befehle löschen", Palette.UiPanel, Palette.UiTextLight, () => ctrl.StopSelectedUnits(), BuildCardIconAtlas.GetActionIcon("cancel"));
            AddFormationSlot(ctrl, FormationType.Linie, "Breite Front");
            AddFormationSlot(ctrl, FormationType.Block, "Kompakt");
            AddFormationSlot(ctrl, FormationType.Keil, "Spitze vorn");
        }

        private void AddFormationSlot(RtsPlayerController ctrl, FormationType type, string sub)
        {
            bool active = ctrl.Formation == type;
            AddSlot(FormationPlanner.DisplayName(type), active ? $"{sub} · AKTIV" : sub,
                active ? Palette.SelectionRing : Palette.UiPanel, active ? Palette.ShadowDeep : Palette.SelectionRing,
                () => { ctrl.SetFormation(type); _lastContextSignature = string.Empty; });
        }
    }
}
