using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using OutbreakCommander.Core;

namespace OutbreakCommander.CameraSystem
{
    /// <summary>
    /// Supreme-Commander-style Strategic Zoom RTS Camera driven via Cinemachine 3.x.
    /// Smoothly zooms from close 3D tactical combat (16m) to full-map icon overview (175m),
    /// pans with WASD / Arrows / Middle-drag, orbits gently on the Title screen, and handles Cinemachine Impulse screenshake.
    /// </summary>
    public class StrategicCameraController : MonoBehaviour
    {
        public static StrategicCameraController Instance { get; private set; }

        [Header("Zoom & Pan Bounds")]
        public float minHeight = 16f;
        public float maxHeight = 175f;
        public float strategicIconThreshold = 58f;
        public Vector2 mapMin = new Vector2(-88f, -88f);
        public Vector2 mapMax = new Vector2(88f, 88f);

        private Transform _rigTransform;
        private CinemachineCamera _vcam;
        private CinemachineImpulseSource _impulseSource;

        private Vector3 _focusPoint = new Vector3(-36f, 0f, -6f);
        private Vector3 _targetFocusPoint = new Vector3(-36f, 0f, -6f);
        private float _currentHeight = 46f;
        private float _targetHeight = 46f;
        private float _yawDegrees = 0f;
        private float _targetYawDegrees = 0f;
        private float _titleOrbitAngle = -20f;
        private bool _wasInTitle;

        private bool _isMiddleDragging;
        private bool _isSpaceRotating;
        private Vector2 _lastMousePos;
        private Transform _trackedTransform;

        public float CurrentHeight => _currentHeight;
        public float NormalizedZoom => Mathf.InverseLerp(minHeight, maxHeight, _currentHeight);
        public bool IsStrategicIconMode => _currentHeight >= strategicIconThreshold;
        public bool IsTrackingUnit => _trackedTransform != null;
        public Vector3 FocusPoint => _focusPoint;

        private void Awake()
        {
            Instance = this;
        }

        public void InitializeRig(Camera mainCamera)
        {
            if (mainCamera == null) return;

            var brain = mainCamera.GetComponent<CinemachineBrain>();
            if (brain == null)
                brain = mainCamera.gameObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.35f);

            var rigGo = new GameObject("StrategicCinemachineRig");
            rigGo.transform.SetParent(transform, false);
            _rigTransform = rigGo.transform;

            _vcam = rigGo.AddComponent<CinemachineCamera>();
            _vcam.Priority = 20;
            _vcam.Lens.FieldOfView = 52f;
            _vcam.Lens.NearClipPlane = 0.8f;
            _vcam.Lens.FarClipPlane = 2400f;

            var listener = rigGo.AddComponent<CinemachineImpulseListener>();
            listener.Gain = 1.2f;

            _impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
            _impulseSource.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            _impulseSource.ImpulseDefinition.ImpulseDuration = 0.25f;
            _impulseSource.DefaultVelocity = new Vector3(0.4f, -0.8f, 0.4f);

            ApplyRigPose(immediate: true);
        }

        private Vector3? _titlePreviewPoint;

        /// <summary>Im Titelbildschirm statt des Nests diesen Punkt (z. B. gewählten Startplatz) umkreisen.</summary>
        public void SetTitlePreview(Vector3? worldPos)
        {
            _titlePreviewPoint = worldPos;
        }

        public void FocusOn(Vector3 worldPos, float? desiredHeight = null)
        {
            _trackedTransform = null;
            _targetFocusPoint = new Vector3(
                Mathf.Clamp(worldPos.x, mapMin.x, mapMax.x),
                0f,
                Mathf.Clamp(worldPos.z, mapMin.y, mapMax.y)
            );
            if (desiredHeight.HasValue)
            {
                _targetHeight = Mathf.Clamp(desiredHeight.Value, minHeight, maxHeight);
            }
        }

        public void ToggleTrackTransform(Transform target)
        {
            if (target == null || _trackedTransform == target)
                _trackedTransform = null;
            else
                _trackedTransform = target;
        }

        public void StopTracking()
        {
            _trackedTransform = null;
        }

        public void SetZoomImmediate(float height)
        {
            _targetHeight = Mathf.Clamp(height, minHeight, maxHeight);
            _currentHeight = _targetHeight;
            ApplyRigPose(immediate: true);
        }

        public void TriggerShake(float amplitude)
        {
            if (_impulseSource == null) return;
            _impulseSource.GenerateImpulseWithForce(Mathf.Clamp(amplitude, 0.1f, 3.5f));
        }

        private void Update()
        {
            if (_rigTransform == null) return;

            var loop = GameLoop.Instance;
            if (loop != null && loop.State == GameState.Title)
            {
                _wasInTitle = true;
                _titleOrbitAngle += 5.5f * Time.unscaledDeltaTime;
                var hive = OutbreakCommander.World.OriginHive.Primary;
                if (_titlePreviewPoint.HasValue)
                {
                    // Gewählter Startplatz: etwas höher kreisen, damit man die Umgebung sieht.
                    _targetFocusPoint = _titlePreviewPoint.Value;
                    _targetHeight = 95f;
                }
                else
                {
                    _targetFocusPoint = hive != null ? hive.transform.position : new Vector3(42f, 0f, 38f);
                    _targetHeight = 52f;
                }
                _targetYawDegrees = _titleOrbitAngle;
                ApplyRigPose(immediate: false);
                return;
            }

            // Beim Verlassen des Titelbildschirms: nach Norden ausrichten, passend zur Minimap
            // (sonst bleibt der zufällige Winkel der Titel-Kamerafahrt stehen und die Karte wirkt verdreht)
            if (_wasInTitle)
            {
                _wasInTitle = false;
                _targetYawDegrees = 0f;
                _yawDegrees = 0f;
            }

            if (loop != null && loop.State == GameState.Paused)
                return;

            HandleInput();
            ApplyRigPose(immediate: false);
        }

        private void HandleInput()
        {
            // Kein Fenster-Fokus (z. B. Discord im Vordergrund): keine Tasten/Maus auswerten,
            // sonst zoomt/scrollt die Kamera durch Eingaben in anderen Programmen.
            if (!Application.isFocused) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Time.unscaledDeltaTime;

            // Zoom-scaled pan speed (faster when zoomed out across 1000m world like Supreme Commander)
            float panSpeed = Mathf.Lerp(40f, 340f, NormalizedZoom);
            Vector3 move = Vector3.zero;
            bool ctrlOrCmd = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed);
            bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

            if (kb != null)
            {
                // SupCom Camera Pan: Arrow keys (leaves A, S, E, Q, W free for authentic SupCom unit & zoom hotkeys!)
                if (kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.leftArrowKey.isPressed) move.x -= 1f;

                // SupCom Camera Zoom In/Out: Q / W (+ Shift for fast zoom)
                if (!ctrlOrCmd)
                {
                    float zoomRate = shiftHeld ? 1.85f : 0.85f;
                    if (kb.qKey.isPressed)
                        _targetHeight = Mathf.Clamp(_targetHeight * (1f - zoomRate * dt), minHeight, maxHeight);
                    if (kb.wKey.isPressed)
                        _targetHeight = Mathf.Clamp(_targetHeight * (1f + zoomRate * dt), minHeight, maxHeight);

                    // Reset camera rotation to North (SupCom V)
                    if (kb.vKey.wasPressedThisFrame)
                        _targetYawDegrees = 0f;
                }
            }

            if (move.sqrMagnitude > 0.001f)
            {
                StopTracking();
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, _yawDegrees, 0f);
                Vector3 worldDelta = yawRot * move * (panSpeed * dt);
                _targetFocusPoint += worldDelta;
            }

            if (mouse != null)
            {
                // Scroll wheel Strategic Zoom toward cursor ground point
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    float zoomFactor = Mathf.Sign(scrollY) * Mathf.Clamp(Mathf.Abs(scrollY) * 0.08f, 0.12f, 0.30f);
                    float nextHeight = Mathf.Clamp(_targetHeight * (1f - zoomFactor), minHeight, maxHeight);

                    // Gently pull focus toward mouse world hit when zooming in
                    if (nextHeight < _targetHeight && TryGetGroundPoint(mouse.position.ReadValue(), out var cursorWorld))
                    {
                        _targetFocusPoint = Vector3.Lerp(_targetFocusPoint, cursorWorld, 0.18f);
                    }
                    _targetHeight = nextHeight;
                }

                // SupCom Free Camera Rotation: hold Space + move Mouse!
                if (kb != null && kb.spaceKey.isPressed)
                {
                    Vector2 cur = mouse.position.ReadValue();
                    if (!_isSpaceRotating || kb.spaceKey.wasPressedThisFrame)
                    {
                        _isSpaceRotating = true;
                        _lastMousePos = cur;
                    }
                    else
                    {
                        Vector2 delta = cur - _lastMousePos;
                        _lastMousePos = cur;
                        _targetYawDegrees += delta.x * 0.35f;
                    }
                }
                else
                {
                    _isSpaceRotating = false;
                }

                // Middle-mouse drag pan
                if (mouse.middleButton.wasPressedThisFrame)
                {
                    _isMiddleDragging = true;
                    _lastMousePos = mouse.position.ReadValue();
                }
                else if (mouse.middleButton.wasReleasedThisFrame)
                {
                    _isMiddleDragging = false;
                }

                if (_isMiddleDragging)
                {
                    StopTracking();
                    Vector2 cur = mouse.position.ReadValue();
                    Vector2 delta = cur - _lastMousePos;
                    _lastMousePos = cur;

                    float dragScale = Mathf.Lerp(0.06f, 0.28f, NormalizedZoom);
                    Quaternion yawRot = Quaternion.Euler(0f, _yawDegrees, 0f);
                    Vector3 dragWorld = yawRot * new Vector3(-delta.x * dragScale, 0f, -delta.y * dragScale);
                    _targetFocusPoint += dragWorld;
                }
            }

            if (_trackedTransform != null)
                _targetFocusPoint = _trackedTransform.position;

            _targetFocusPoint.x = Mathf.Clamp(_targetFocusPoint.x, mapMin.x, mapMax.x);
            _targetFocusPoint.z = Mathf.Clamp(_targetFocusPoint.z, mapMin.y, mapMax.y);
            _targetFocusPoint.y = 0f;
        }

        private void ApplyRigPose(bool immediate)
        {
            float dt = Time.unscaledDeltaTime;
            float lerp = immediate ? 1f : 1f - Mathf.Exp(-10f * dt);

            _focusPoint = Vector3.Lerp(_focusPoint, _targetFocusPoint, lerp);
            _currentHeight = Mathf.Lerp(_currentHeight, _targetHeight, lerp);
            _yawDegrees = Mathf.LerpAngle(_yawDegrees, _targetYawDegrees, lerp);

            // Pitch goes from cinematic 42 deg close-up to steep 78 deg SupCom tactical map view
            float pitch = Mathf.Lerp(42f, 78f, NormalizedZoom);
            float radPitch = pitch * Mathf.Deg2Rad;
            float backDistance = _currentHeight / Mathf.Tan(radPitch);

            Quaternion yawRot = Quaternion.Euler(0f, _yawDegrees, 0f);
            Vector3 offset = yawRot * new Vector3(0f, _currentHeight, -backDistance);

            _rigTransform.position = _focusPoint + offset;
            _rigTransform.rotation = Quaternion.LookRotation((_focusPoint - _rigTransform.position).normalized, Vector3.up);
        }

        public static bool TryGetGroundPoint(Vector2 screenPos, out Vector3 worldPoint)
        {
            worldPoint = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 2400f))
            {
                worldPoint = hit.point;
                return true;
            }
            var plane = new Plane(Vector3.up, new Vector3(0f, OutbreakCommander.World.TerrainBuilder2120.WaterLevel, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Terrain-only raycast ignoring Unit/Prop/Hive colliders so tall Factories never hijack adjacent building placement!
        /// </summary>
        public static bool TryGetTerrainPoint(Vector2 screenPos, out Vector3 worldPoint)
        {
            worldPoint = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            var hits = Physics.RaycastAll(ray, 2400f);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.GetComponentInParent<OutbreakCommander.Units.UnitActor>() != null
                    || col.GetComponentInParent<OutbreakCommander.World.ReclaimableProp>() != null
                    || col.GetComponentInParent<OutbreakCommander.World.OriginHive>() != null)
                    continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    worldPoint = hits[i].point;
                    found = true;
                }
            }
            if (found) return true;

            var plane = new Plane(Vector3.up, new Vector3(0f, OutbreakCommander.World.TerrainBuilder2120.WaterLevel, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }
            return false;
        }
    }
}
