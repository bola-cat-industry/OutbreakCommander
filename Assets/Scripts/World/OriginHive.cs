using System;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;

namespace OutbreakCommander.World
{
    /// <summary>
    /// The Primary Origin Hive on the eastern shore of the city.
    /// Destroying this structure purges the outbreak and wins the match.
    /// </summary>
    public class OriginHive : MonoBehaviour
    {
        public static OriginHive Primary { get; private set; }

        public bool IsPrimary { get; private set; }
        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public bool IsAlive => CurrentHp > 0f;

        private Transform _coreOrb;
        private Transform _strategicIcon;
        private float _pulsePhase;

        public event Action<OriginHive> HiveDestroyed;

        public void Initialize(Vector3 position, float maxHp, bool isPrimary)
        {
            IsPrimary = isPrimary;
            MaxHp = maxHp;
            CurrentHp = maxHp;
            transform.position = position;
            if (isPrimary) Primary = this;

            BuildVisuals(isPrimary ? 1.55f : 0.95f);

            var col = gameObject.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 3.5f, 0f);
            col.radius = isPrimary ? 7.5f : 4.5f;
        }

        private void BuildVisuals(float scale)
        {
            var chitinMat = MaterialLibrary.GetLit("HiveChitin", Palette.ZombieBrute, 0.25f, 0.2f);
            var coreMat = MaterialLibrary.GetLit("HiveCoreGlow", Palette.HiveCore, 0.6f, 0.1f, Palette.HiveCore, 2.8f);
            var acidMat = MaterialLibrary.GetLit("HiveTendril", Palette.ZombieMutant, 0.5f, 0.1f, Palette.ZombieMutant, 1.5f);

            // Base crater mound
            var mound = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(mound.GetComponent<Collider>());
            mound.transform.SetParent(transform, false);
            mound.transform.localPosition = new Vector3(0f, 0.6f * scale, 0f);
            mound.transform.localScale = new Vector3(8.5f * scale, 0.8f * scale, 8.5f * scale);
            mound.GetComponent<Renderer>().sharedMaterial = chitinMat;

            // Angled bio-spires around the core
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f;
                var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(spire.GetComponent<Collider>());
                spire.transform.SetParent(transform, false);
                spire.transform.localPosition = new Vector3(
                    Mathf.Cos(angle * Mathf.Deg2Rad) * 2.8f * scale,
                    3.2f * scale,
                    Mathf.Sin(angle * Mathf.Deg2Rad) * 2.8f * scale
                );
                spire.transform.localRotation = Quaternion.Euler(18f, -angle, 14f);
                spire.transform.localScale = new Vector3(1.4f * scale, 6.4f * scale, 1.4f * scale);
                spire.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? chitinMat : acidMat;
            }

            // Pulsing scarlet bio-core
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(orb.GetComponent<Collider>());
            orb.transform.SetParent(transform, false);
            orb.transform.localPosition = new Vector3(0f, 4.8f * scale, 0f);
            orb.transform.localScale = Vector3.one * (3.4f * scale);
            orb.GetComponent<Renderer>().sharedMaterial = coreMat;
            _coreOrb = orb.transform;

            // Strategic zoom diamond
            var icon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(icon.GetComponent<Collider>());
            icon.transform.SetParent(transform, false);
            icon.transform.localPosition = new Vector3(0f, 14f, 0f);
            icon.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            icon.transform.localScale = new Vector3(9.5f * (IsPrimary ? 1f : 0.65f), 0.5f, 9.5f * (IsPrimary ? 1f : 0.65f));
            icon.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("HiveIcon", Palette.HiveCore);
            _strategicIcon = icon.transform;
        }

        public void TakeDamage(float dmg)
        {
            if (!IsAlive) return;
            CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 4f, Palette.HiveCore, 6, 8f, 0.9f);

            if (CurrentHp <= 0f)
            {
                CombatVfxManager.Instance?.SpawnBridgeExplosion(transform.position + Vector3.up * 3f);
                CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position + Vector3.up * 5f, Palette.EnergyAccent);
                SynthAudioManager.Instance?.PlayExplosion(1f);
                StrategicCameraController.Instance?.TriggerShake(3.0f);
                HiveDestroyed?.Invoke(this);
                gameObject.SetActive(false);
            }
        }

        public void ApplyNetworkState(float currentHp)
        {
            CurrentHp = Mathf.Clamp(currentHp, 0f, MaxHp);
            bool alive = CurrentHp > 0f;
            if (gameObject.activeSelf != alive)
                gameObject.SetActive(alive);
        }

        private void Update()
        {
            if (!IsAlive) return;
            _pulsePhase += Time.deltaTime * 2.6f;
            if (_coreOrb != null)
            {
                float s = (IsPrimary ? 5.2f : 3.2f) * (1f + Mathf.Sin(_pulsePhase) * 0.08f);
                _coreOrb.localScale = Vector3.one * s;
            }
            if (_strategicIcon != null && StrategicCameraController.Instance != null)
            {
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode);
            }
        }
    }
}
