using System;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Tactical destructible bridge crossing the central river.
    /// Can be blown with C4 to sever zombie routes (rebuilding Flow-Fields immediately)
    /// and later reconstructed as an armored pontoon bridge for the counter-offensive.
    /// </summary>
    public class BridgeStructure : MonoBehaviour
    {
        public int BridgeId { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsIntact { get; private set; } = true;
        public Bounds Footprint { get; private set; }
        public Vector3 StartPoint { get; private set; }
        public Vector3 EndPoint { get; private set; }
        public float BridgeLength { get; private set; }
        public float BridgeWidth { get; private set; }

        private GameObject _intactDeckRoot;
        private GameObject _ruinRoot;
        private Renderer _beaconLeft;
        private Renderer _beaconRight;
        private Transform _strategicIcon;

        public event Action<BridgeStructure> BridgeStateChanged;

        public void Initialize(int id, string displayName, Vector3 start, Vector3 end, float deckWidth)
        {
            BridgeId = id;
            DisplayName = displayName;
            StartPoint = start;
            EndPoint = end;

            Vector3 planarDir = new Vector3(end.x - start.x, 0f, end.z - start.z);
            BridgeLength = Mathf.Max(12f, planarDir.magnitude);
            BridgeWidth = deckWidth;

            Vector3 center = (start + end) * 0.5f;
            transform.position = center;
            float yaw = Mathf.Atan2(-planarDir.z, planarDir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Footprint = new Bounds(center, new Vector3(
                Mathf.Abs(planarDir.x) + deckWidth,
                4f,
                Mathf.Abs(planarDir.z) + deckWidth));

            BuildVisuals(BridgeLength, deckWidth);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.2f, 0f);
            col.size = new Vector3(BridgeLength, 2.6f, deckWidth);

            ApplyVisualState();
        }

        private void BuildVisuals(float widthX, float lengthZ)
        {
            var deckMat = MaterialLibrary.GetLit("BridgeDeck", Palette.BridgeDeck, 0.25f, 0.35f);
            var railMat = MaterialLibrary.GetLit("BridgeRail", Palette.PlayerDark, 0.3f, 0.5f);
            var ruinMat = MaterialLibrary.GetLit("BridgeRuin", Palette.BridgeRuin, 0.12f, 0.2f);
            var beaconMat = MaterialLibrary.GetLit("BridgeBeaconIntact", Palette.PlayerPrimary, 0.5f, 0.1f, Palette.PlayerPrimary, 2.0f);

            _intactDeckRoot = new GameObject("IntactDeck");
            _intactDeckRoot.transform.SetParent(transform, false);

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(deck.GetComponent<Collider>());
            deck.transform.SetParent(_intactDeckRoot.transform, false);
            deck.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            deck.transform.localScale = new Vector3(widthX, 0.7f, lengthZ);
            deck.GetComponent<Renderer>().sharedMaterial = deckMat;

            // Steel truss side rails & arches
            for (int side = -1; side <= 1; side += 2)
            {
                float zOff = side * (lengthZ * 0.46f);
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(rail.GetComponent<Collider>());
                rail.transform.SetParent(_intactDeckRoot.transform, false);
                rail.transform.localPosition = new Vector3(0f, 1.55f, zOff);
                rail.transform.localScale = new Vector3(widthX, 0.45f, 0.55f);
                rail.GetComponent<Renderer>().sharedMaterial = railMat;

                for (int p = -1; p <= 1; p++)
                {
                    var pylon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(pylon.GetComponent<Collider>());
                    pylon.transform.SetParent(_intactDeckRoot.transform, false);
                    pylon.transform.localPosition = new Vector3(p * (widthX * 0.35f), 1.6f, zOff);
                    pylon.transform.localScale = new Vector3(0.9f, 3.2f, 0.9f);
                    pylon.GetComponent<Renderer>().sharedMaterial = railMat;
                }
            }

            // Road lane stripe
            var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(stripe.GetComponent<Collider>());
            stripe.transform.SetParent(_intactDeckRoot.transform, false);
            stripe.transform.localPosition = new Vector3(0f, 0.82f, 0f);
            stripe.transform.localScale = new Vector3(widthX - 1f, 0.06f, 0.4f);
            stripe.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("BridgeStripe", Palette.EnergyAccent, 0.3f, 0f, Palette.EnergyAccent, 0.8f);

            // Ruined bridge stubs when blown
            _ruinRoot = new GameObject("BridgeRuins");
            _ruinRoot.transform.SetParent(transform, false);
            for (int end = -1; end <= 1; end += 2)
            {
                var stub = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(stub.GetComponent<Collider>());
                stub.transform.SetParent(_ruinRoot.transform, false);
                stub.transform.localPosition = new Vector3(end * (widthX * 0.42f), 0.1f, 0f);
                stub.transform.localRotation = Quaternion.Euler(0f, 0f, end * 12f);
                stub.transform.localScale = new Vector3(widthX * 0.24f, 0.65f, lengthZ * 0.95f);
                stub.GetComponent<Renderer>().sharedMaterial = ruinMat;
            }

            // Status beacons on both approaches
            var bL = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bL.GetComponent<Collider>());
            bL.transform.SetParent(transform, false);
            bL.transform.localPosition = new Vector3(-widthX * 0.48f, 3.4f, 0f);
            bL.transform.localScale = Vector3.one * 1.1f;
            _beaconLeft = bL.GetComponent<Renderer>();
            _beaconLeft.sharedMaterial = beaconMat;

            var bR = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bR.GetComponent<Collider>());
            bR.transform.SetParent(transform, false);
            bR.transform.localPosition = new Vector3(widthX * 0.48f, 3.4f, 0f);
            bR.transform.localScale = Vector3.one * 1.1f;
            _beaconRight = bR.GetComponent<Renderer>();
            _beaconRight.sharedMaterial = beaconMat;

            // Strategic zoom overhead icon
            var icon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(icon.GetComponent<Collider>());
            icon.transform.SetParent(transform, false);
            icon.transform.localPosition = new Vector3(0f, 8f, 0f);
            icon.transform.localScale = new Vector3(8.5f, 0.4f, 3.4f);
            icon.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("BridgeIconIntact", Palette.PlayerPrimary);
            _strategicIcon = icon.transform;
        }

        public void Detonate()
        {
            if (!IsIntact) return;
            IsIntact = false;
            ApplyVisualState();

            CombatVfxManager.Instance?.SpawnBridgeExplosion(transform.position);
            SynthAudioManager.Instance?.PlayExplosion(1f);
            StrategicCameraController.Instance?.TriggerShake(2.2f);
            BridgeStateChanged?.Invoke(this);
        }

        public void Rebuild()
        {
            if (IsIntact) return;
            IsIntact = true;
            ApplyVisualState();

            CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Palette.PlayerPrimary);
            SynthAudioManager.Instance?.PlayBuildComplete();
            BridgeStateChanged?.Invoke(this);
        }

        public void ApplyNetworkState(bool intact)
        {
            if (IsIntact == intact) return;
            IsIntact = intact;
            ApplyVisualState();
            BridgeStateChanged?.Invoke(this);
        }

        private void ApplyVisualState()
        {
            if (_intactDeckRoot != null) _intactDeckRoot.SetActive(IsIntact);
            if (_ruinRoot != null) _ruinRoot.SetActive(!IsIntact);

            var beaconMat = IsIntact
                ? MaterialLibrary.GetLit("BridgeBeaconIntact", Palette.PlayerPrimary, 0.5f, 0.1f, Palette.PlayerPrimary, 2.0f)
                : MaterialLibrary.GetLit("BridgeBeaconBlown", Palette.UiDanger, 0.5f, 0.1f, Palette.UiDanger, 2.2f);

            if (_beaconLeft != null) _beaconLeft.sharedMaterial = beaconMat;
            if (_beaconRight != null) _beaconRight.sharedMaterial = beaconMat;

            if (_strategicIcon != null)
            {
                _strategicIcon.GetComponent<Renderer>().sharedMaterial = IsIntact
                    ? MaterialLibrary.GetUnlit("BridgeIconIntact", Palette.PlayerPrimary)
                    : MaterialLibrary.GetUnlit("BridgeIconBlown", Palette.UiDanger);
            }
        }

        private void Update()
        {
            if (_strategicIcon != null && StrategicCameraController.Instance != null)
            {
                bool showIcon = StrategicCameraController.Instance.IsStrategicIconMode;
                _strategicIcon.gameObject.SetActive(showIcon);
            }
        }
    }
}
