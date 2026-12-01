using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Living City Sector with civilians to protect.
    /// Safe civilians grant continuous Energy & Research support.
    /// Infected civilians immediately convert into extra zombies and accelerate the Hive's random evolution timer!
    /// </summary>
    public class CityDistrict : MonoBehaviour
    {
        public int DistrictId { get; private set; }
        public string DistrictName { get; private set; }
        public int MaxCivilians { get; private set; }
        public int CiviliansAlive { get; private set; }
        public bool IsEvacuated { get; private set; }
        public bool IsFallen => CiviliansAlive <= 0 && !IsEvacuated;

        public float EnergySupportPerSec => (IsFallen ? 0f : (IsEvacuated ? MaxCivilians * 0.08f : CiviliansAlive * 0.14f));
        public float MassSupportPerSec => (IsFallen ? 0f : (IsEvacuated ? MaxCivilians * 0.005f : CiviliansAlive * 0.008f));
        public float ProductionSpeedBonus => (IsFallen ? 0f : 0.05f);

        private readonly List<Renderer> _beaconRenderers = new List<Renderer>();
        private readonly List<Renderer> _wallRenderers = new List<Renderer>();
        private Transform _strategicIcon;
        private float _infectionTickAccum;

        public event Action<CityDistrict, int> CiviliansInfected;
        public event Action<CityDistrict> DistrictEvacuated;
        public event Action<CityDistrict> DistrictRecaptured;

        /// <summary>Rückeroberung einer gefallenen Stadt (0–1). Steigt, solange eigene Einheiten dort und keine Zombies in der Nähe sind.</summary>
        public float RecaptureProgress { get; private set; }

        public const float RecaptureRadius = 32f;
        private const float RecaptureSeconds = 20f;

        /// <summary>Host: Fortschritt der Rückeroberung fortschreiben. Gibt true zurück, wenn die Stadt gerade befreit wurde.</summary>
        public bool TickRecapture(float dt, bool playerPresent, bool zombiesPresent)
        {
            if (!IsFallen)
            {
                RecaptureProgress = 0f;
                return false;
            }

            if (playerPresent && !zombiesPresent)
                RecaptureProgress += dt / RecaptureSeconds;
            else
                RecaptureProgress = Mathf.Max(0f, RecaptureProgress - dt / (RecaptureSeconds * 2f));

            if (RecaptureProgress < 1f) return false;

            // Befreit: ein Teil der Bewohner kehrt zurück, die Stadt liefert wieder Ressourcen
            RecaptureProgress = 0f;
            CiviliansAlive = Mathf.Max(1, Mathf.CeilToInt(MaxCivilians * 0.3f));
            _infectionTickAccum = 0f;
            CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Palette.CivilianAccent);
            RefreshVisuals();
            DistrictRecaptured?.Invoke(this);
            return true;
        }

        public void Initialize(int id, string name, Vector3 center, int civilianCount, int seed)
        {
            DistrictId = id;
            DistrictName = name;
            MaxCivilians = civilianCount;
            CiviliansAlive = civilianCount;
            transform.position = center;

            BuildCityBlockVisuals(seed);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 3f, 0f);
            col.size = new Vector3(14f, 6f, 14f);
        }

        private void BuildCityBlockVisuals(int seed)
        {
            var rng = new System.Random(seed);
            var plazaMat = MaterialLibrary.GetLit("DistrictPlaza", Palette.GroundRoad, 0.2f, 0.05f);
            var wallMat = MaterialLibrary.GetLit("CityWall", Palette.BuildingWall, 0.25f, 0.1f);
            var roofMat = MaterialLibrary.GetLit("CityRoof", Palette.BuildingRoof, 0.22f, 0.15f);
            var beaconSafeMat = MaterialLibrary.GetLit("CityBeaconSafe", Palette.CivilianAccent, 0.5f, 0.1f, Palette.CivilianAccent, 1.8f);

            var plaza = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plaza.GetComponent<Collider>());
            plaza.transform.SetParent(transform, false);
            plaza.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            plaza.transform.localScale = new Vector3(15f, 0.18f, 15f);
            plaza.GetComponent<Renderer>().sharedMaterial = plazaMat;

            // 5 varied low-poly architectural towers per city block
            Vector2[] offsets =
            {
                new Vector2(-4.2f, -3.8f),
                new Vector2(3.8f, -4.0f),
                new Vector2(-3.9f, 3.9f),
                new Vector2(4.0f, 3.6f),
                new Vector2(0f, 0f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                float h = (i == 4) ? (float)(6.5 + rng.NextDouble() * 3.5) : (float)(3.2 + rng.NextDouble() * 4.0);
                float w = (i == 4) ? 4.2f : (float)(2.8 + rng.NextDouble() * 1.4);
                float d = (i == 4) ? 4.2f : (float)(2.8 + rng.NextDouble() * 1.4);

                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bldg.GetComponent<Collider>());
                bldg.transform.SetParent(transform, false);
                bldg.transform.localPosition = new Vector3(offsets[i].x, h * 0.5f, offsets[i].y);
                bldg.transform.localScale = new Vector3(w, h, d);
                var r = bldg.GetComponent<Renderer>();
                r.sharedMaterial = wallMat;
                _wallRenderers.Add(r);

                // Roof trim cap
                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(roof.GetComponent<Collider>());
                roof.transform.SetParent(transform, false);
                roof.transform.localPosition = new Vector3(offsets[i].x, h + 0.18f, offsets[i].y);
                roof.transform.localScale = new Vector3(w * 0.9f, 0.35f, d * 0.9f);
                roof.GetComponent<Renderer>().sharedMaterial = roofMat;

                // Lit window / safety beacon strip
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(strip.GetComponent<Collider>());
                strip.transform.SetParent(transform, false);
                strip.transform.localPosition = new Vector3(offsets[i].x, h - 0.55f, offsets[i].y);
                strip.transform.localScale = new Vector3(w + 0.14f, 0.38f, d + 0.14f);
                var sr = strip.GetComponent<Renderer>();
                sr.sharedMaterial = beaconSafeMat;
                _beaconRenderers.Add(sr);
            }

            // Strategic Zoom District Icon
            var icon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(icon.GetComponent<Collider>());
            icon.transform.SetParent(transform, false);
            icon.transform.localPosition = new Vector3(0f, 11.5f, 0f);
            icon.transform.localScale = new Vector3(6.5f, 0.35f, 6.5f);
            icon.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("CityIconSafe", Palette.CivilianAccent);
            _strategicIcon = icon.transform;
        }

        public void ApplyZombieInfectionDamage(float amount)
        {
            if (IsEvacuated || CiviliansAlive <= 0) return;

            _infectionTickAccum += amount;
            if (_infectionTickAccum >= 1f)
            {
                int infected = Mathf.Min(CiviliansAlive, Mathf.FloorToInt(_infectionTickAccum));
                _infectionTickAccum -= infected;
                CiviliansAlive -= infected;

                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 3f, Palette.ZombiePrimary, 8, 6f, 0.8f);
                RefreshVisuals();
                CiviliansInfected?.Invoke(this, infected);
            }
        }

        public bool TryEvacuate()
        {
            if (IsEvacuated || CiviliansAlive <= 0) return false;
            IsEvacuated = true;
            CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Palette.CivilianAccent);
            RefreshVisuals();
            DistrictEvacuated?.Invoke(this);
            return true;
        }

        public void ApplyNetworkState(int civiliansAlive, bool isEvacuated, float recaptureProgress = 0f)
        {
            RecaptureProgress = recaptureProgress;
            if (CiviliansAlive == civiliansAlive && IsEvacuated == isEvacuated) return;
            CiviliansAlive = Mathf.Clamp(civiliansAlive, 0, MaxCivilians);
            IsEvacuated = isEvacuated;
            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            Material beaconMat;
            Material wallMat;
            Material iconMat;

            if (IsEvacuated)
            {
                beaconMat = MaterialLibrary.GetLit("CityBeaconEvac", Palette.PlayerPrimary, 0.4f, 0.1f, Palette.PlayerPrimary, 1.4f);
                wallMat = MaterialLibrary.GetLit("CityWall", Palette.BuildingWall, 0.25f, 0.1f);
                iconMat = MaterialLibrary.GetUnlit("CityIconEvac", Palette.PlayerPrimary);
            }
            else if (CiviliansAlive <= 0)
            {
                beaconMat = MaterialLibrary.GetLit("CityBeaconFallen", Palette.HiveCore, 0.3f, 0.1f, Palette.HiveCore, 2.2f);
                wallMat = MaterialLibrary.GetLit("CityWallInfected", Palette.BuildingInfected, 0.18f, 0.05f);
                iconMat = MaterialLibrary.GetUnlit("CityIconFallen", Palette.HiveCore);
            }
            else if (CiviliansAlive < MaxCivilians * 0.65f)
            {
                beaconMat = MaterialLibrary.GetLit("CityBeaconWarn", Palette.UiWarning, 0.45f, 0.1f, Palette.UiWarning, 1.9f);
                wallMat = MaterialLibrary.GetLit("CityWall", Palette.BuildingWall, 0.25f, 0.1f);
                iconMat = MaterialLibrary.GetUnlit("CityIconWarn", Palette.UiWarning);
            }
            else
            {
                beaconMat = MaterialLibrary.GetLit("CityBeaconSafe", Palette.CivilianAccent, 0.5f, 0.1f, Palette.CivilianAccent, 1.8f);
                wallMat = MaterialLibrary.GetLit("CityWall", Palette.BuildingWall, 0.25f, 0.1f);
                iconMat = MaterialLibrary.GetUnlit("CityIconSafe", Palette.CivilianAccent);
            }

            foreach (var r in _beaconRenderers) if (r != null) r.sharedMaterial = beaconMat;
            foreach (var r in _wallRenderers) if (r != null) r.sharedMaterial = wallMat;
            if (_strategicIcon != null) _strategicIcon.GetComponent<Renderer>().sharedMaterial = iconMat;
        }

        private void Update()
        {
            if (_strategicIcon != null && StrategicCameraController.Instance != null)
            {
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode);
            }
        }
    }
}
