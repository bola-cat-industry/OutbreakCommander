using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.UI;
using OutbreakCommander.Units;
using OutbreakCommander.World;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Authentic Supreme Commander RTS Input Controller:
    /// - Left-click / Box select; Tab = ACU; Period (.) = Idle Engineer
    /// - Right-click on Blueprint or Factory with Engineers = Assist (Nano-Beam!)
    /// - Right-click on 3D Tree or Mass Rock with Engineers = Reclaim!
    /// - Right-click-drag on terrain = SupCom Line Formation; Shift = Queue waypoints / Build chains
    /// - Placement ghost conforms to 3D Terrain height & snaps to Mass Deposits / Coastal Water
    /// </summary>
    public partial class RtsPlayerController : MonoBehaviour
    {
        public static RtsPlayerController Instance { get; private set; }

        public readonly List<UnitActor> SelectedUnits = new List<UnitActor>();
        public BridgeStructure SelectedBridge { get; private set; }
        public CityDistrict SelectedDistrict { get; private set; }

        public UnitArchetype? PendingBuildArchetype { get; private set; }
        public bool IsOverchargeTargeting { get; private set; }
        public bool IsNukeTargeting { get; private set; }
        public bool IsAttackMoveTargeting { get; private set; }
        public bool IsPatrolTargeting { get; private set; }
        public bool IsMoveTargeting { get; private set; }

        /// <summary>Formation für Bewegungs-, Angriffs- und Patrouillenbefehle (Taste F wechselt).</summary>
        public FormationType Formation { get; private set; } = FormationType.Block;
        public bool IsAssistTargeting { get; private set; }
        public bool IsReclaimTargeting { get; private set; }
        public bool IsRepairTargeting { get; private set; }
        public bool IsBoxSelecting { get; private set; }
        public Vector2 BoxStartScreen { get; private set; }
        public Vector2 BoxCurrentScreen { get; private set; }

        private bool _isRightDragging;
        private Vector3 _rightDragStartWorld;
        private bool _isBuildLineDragging;
        private bool _buildLineQueueHeld;
        private bool _placedInBuildChain;
        private Vector3 _buildLineStartWorld;
        private GameObject _placementGhost;
        private Renderer _ghostRenderer;
        private LineRenderer _formationPreviewLine;
        private LineRenderer _rangePreviewCircle;
        private readonly List<LineRenderer> _adjacencyPreviewLines = new List<LineRenderer>(6);
        private readonly List<LineRenderer> _adjacencySlotOutlines = new List<LineRenderer>(12);
        private readonly List<Vector3> _tempSnapSlots = new List<Vector3>(16);

        private readonly Dictionary<int, List<UnitActor>> _controlGroups = new Dictionary<int, List<UnitActor>>();
        private int _idleEngCycleIndex;
        private int _idleFacCycleIndex;
        private float _lastClickTime;
        private UnitActor _lastClickedUnit;
        private float _lastRightClickTime;
        private UnitActor _lastRightClickedUnit;
        private UnitActor _hoveredUnit;

        public static bool IsShiftHeld
        {
            get
            {
                var kb = Keyboard.current;
                return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            }
        }

        public static bool IsQueueModifierHeld(Keyboard kb)
        {
            if (kb == null) return false;
            return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed
                || kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed
                || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
        }

        /// <summary>Eigene Einheit unter dem Mauszeiger leuchtet auf, damit man sieht, was ein Klick trifft.</summary>
        private void UpdateHover(Mouse mouse)
        {
            UnitActor now = null;
            if (mouse != null && !IsBoxSelecting && !PendingBuildArchetype.HasValue
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                now = PickUnitAt(mouse.position.ReadValue(), ownOnly: true);
            if (now == _hoveredUnit) return;
            if (_hoveredUnit != null) _hoveredUnit.SetHovered(false);
            _hoveredUnit = now;
            if (_hoveredUnit != null) _hoveredUnit.SetHovered(true);
        }

        private void Awake()
        {
            Instance = this;
            CreatePlacementGhost();
            CreateFormationPreviewLine();
            CreateAdjacencyPreviewLine();
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // Titelbildschirm: Tastatur-Start übernimmt GameHudController (kennt die aktive Seite:
            // Enter startet dort nur auf der Einzelspieler-Seite bzw. als Host in der Lobby).
            if (loop.State == GameState.Title) return;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (GameHudController.Instance != null && GameHudController.Instance.IsControlsHelpOpen)
                    GameHudController.Instance.CloseControlsHelp();
                else if (PendingBuildArchetype.HasValue || IsOverchargeTargeting || IsNukeTargeting || IsAttackMoveTargeting || IsPatrolTargeting
                    || IsMoveTargeting || IsAssistTargeting || IsReclaimTargeting || IsRepairTargeting)
                    CancelModes();
                else if (loop.State == GameState.Playing || loop.State == GameState.Paused)
                    loop.TogglePause();
            }

            if (kb != null && kb.f1Key.wasPressedThisFrame && (loop.State == GameState.Playing || loop.State == GameState.Paused))
                GameHudController.Instance?.ToggleControlsHelp();

            if (loop.State != GameState.Playing)
            {
                if (_placementGhost != null) _placementGhost.SetActive(false);
                if (_formationPreviewLine != null) _formationPreviewLine.enabled = false;
                HideAdjacencyLines();
                IsBoxSelecting = false;
                return;
            }

            PruneDeadSelections();

            // Auto-exit chained Shift/Ctrl/Cmd placement when the modifier key is released (SupCom UX!)
            if (PendingBuildArchetype.HasValue && _placedInBuildChain && !_isBuildLineDragging && !IsQueueModifierHeld(kb))
                CancelModes();

            HandleHotkeys(kb);
            HandleMouse(mouse, kb);
            UpdatePlacementGhost(mouse);
            UpdateHover(mouse);
            UpdateAttackMarkers();
        }
    }
}
