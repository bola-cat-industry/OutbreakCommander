using UnityEngine;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Fixed Alloy/Mass Extraction Point on the map (Supreme Commander Mass Deposit).
    /// Alloy Extractors can ONLY be placed on unclaimed AlloyDeposit nodes.
    /// </summary>
    public class AlloyDeposit : MonoBehaviour
    {
        public int DepositId { get; private set; }
        public bool IsClaimed { get; set; }
        private Transform _crystalGroup;
        private Transform _strategicIcon;

        public void Initialize(int id, Vector3 position)
        {
            DepositId = id;
            transform.position = position;

            // Extraction pad base
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            pad.transform.localScale = new Vector3(4.6f, 0.16f, 4.6f);
            pad.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("DepositPad", Palette.ShadowDeep, 0.35f, 0.6f);

            // Glowing alloy ore ring
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            ring.transform.localScale = new Vector3(3.2f, 0.1f, 3.2f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("DepositGlow", Palette.AlloyAccent, 0.45f, 0.2f, Palette.AlloyAccent, 1.8f);

            _crystalGroup = new GameObject("OreCrystals").transform;
            _crystalGroup.SetParent(transform, false);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f + 22f;
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(_crystalGroup, false);
                c.transform.localPosition = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 0.9f, 0.85f, Mathf.Sin(ang * Mathf.Deg2Rad) * 0.9f);
                c.transform.localRotation = Quaternion.Euler(12f, ang, 16f);
                c.transform.localScale = new Vector3(0.55f, 1.45f, 0.55f);
                c.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("DepositCrystal", Palette.AlloyAccent, 0.6f, 0.4f, Palette.AlloyAccent, 1.4f);
            }

            // Strategic zoom diamond icon
            var icon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(icon.GetComponent<Collider>());
            icon.transform.SetParent(transform, false);
            icon.transform.localPosition = new Vector3(0f, 6.5f, 0f);
            icon.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            icon.transform.localScale = new Vector3(2.4f, 0.3f, 2.4f); // dezent: wichtig, aber nicht das Wichtigste auf der Karte
            icon.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("AlloyNodeIcon", Palette.AlloyAccent);
            _strategicIcon = icon.transform;

            var col = gameObject.AddComponent<SphereCollider>();
            col.radius = 2.8f;
        }

        private void Update()
        {
            if (_crystalGroup != null && !IsClaimed)
            {
                _crystalGroup.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
            }

            if (_strategicIcon != null && StrategicCameraController.Instance != null)
            {
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode && !IsClaimed);
            }
        }
    }
}
