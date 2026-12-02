using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;

namespace OutbreakCommander.World
{
    public enum BreedStructureType : byte
    {
        /// <summary>Zombie-Fabrik: wirft regelmäßig neue Zombies aus.</summary>
        Brutstaette = 0,
        /// <summary>Flugabwehr gegen Spieler-Flugzeuge.</summary>
        SporenFlak = 1,
        /// <summary>Bodenverteidigung mit Säure-Geschossen (Flächenschaden).</summary>
        Saeureturm = 2,
        /// <summary>Fängt Spieler-Nukes im Umkreis ab (eine Ladung, lädt langsam nach).</summary>
        AntiNukeKnoten = 3,
        /// <summary>Schießt taktische Sporenraketen auf Spieler-Gebäude (Gegenmittel: Taktische Raketenabwehr).</summary>
        SporenWerfer = 4,
        /// <summary>Spielbeender: Sporen-Silo, lädt eigene Sporen-Nukes (Gegenmittel: Strategische Raketenabwehr).</summary>
        SporenSilo = 5,
        /// <summary>Spielbeender: Sporen-Kanone, schwere Säure-Artillerie, erreicht die ganze Karte.</summary>
        SporenKanone = 6
    }

    /// <summary>
    /// Gebäude der Breed. Wächst nach dem Setzen heran (35 s) und ist erst dann aktiv.
    /// Logik (Schießen, Spawnen, Abfangen) läuft im Host über MatchSimulation.Breed; Clients zeigen nur an.
    /// </summary>
    public class BreedStructure : MonoBehaviour
    {
        public const float GrowSeconds = 35f;
        public const float KanoneRange = OutbreakCommander.Units.UnitDefinitions.GameEnderRange;

        /// <summary>Spielbeender wachsen deutlich länger – Zeit für einen Gegenschlag.</summary>
        public static float GrowSecondsFor(BreedStructureType t) => t == BreedStructureType.SporenSilo ? 100f : (t == BreedStructureType.SporenKanone ? 120f : GrowSeconds);
        public static bool IsGameEnder(BreedStructureType t) => t == BreedStructureType.SporenSilo || t == BreedStructureType.SporenKanone;

        public int Id { get; private set; }
        public BreedStructureType Type { get; private set; }
        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float BuildProgress { get; private set; }
        public bool IsAlive => CurrentHp > 0f;
        public bool IsActive => IsAlive && BuildProgress >= 1f;

        // Host-Zustand für die Logik
        public float Cooldown;
        public float SpawnTimer;
        public int NukeCharges;
        public float NukeRecharge;
        /// <summary>Gehört zur Nest-Festung (Host): zählt nicht gegen das Bau-Limit, wird nachgebaut.</summary>
        public bool IsFortress;

        public float Radius => Type == BreedStructureType.Brutstaette || IsGameEnder(Type) ? 5.5f : 3.5f;
        public float AttackRange => Type switch
        {
            BreedStructureType.SporenFlak => 58f,
            BreedStructureType.Saeureturm => 42f,
            BreedStructureType.SporenKanone => KanoneRange,
            _ => 0f
        };
        public Vector3 MuzzlePosition => Type switch
        {
            BreedStructureType.SporenFlak => transform.position + Vector3.up * 11f,
            BreedStructureType.SporenKanone => transform.position + (_visual != null ? _visual.rotation * new Vector3(0f, 16.8f, 8.6f) : Vector3.up * 17f),
            BreedStructureType.SporenSilo => transform.position + Vector3.up * 14f,
            _ => transform.position + Vector3.up * 6f
        };

        private Transform _visual;

        public static string DisplayName(BreedStructureType t) => t switch
        {
            BreedStructureType.Brutstaette => "Brutstätte",
            BreedStructureType.SporenFlak => "Sporen-Flak",
            BreedStructureType.Saeureturm => "Säureturm",
            BreedStructureType.SporenWerfer => "Sporen-Werfer",
            BreedStructureType.SporenSilo => "Sporen-Silo",
            BreedStructureType.SporenKanone => "Sporen-Kanone",
            _ => "Anti-Nuke-Knoten"
        };

        public static float BaseHp(BreedStructureType t) => t switch
        {
            BreedStructureType.Brutstaette => 3200f,
            BreedStructureType.SporenFlak => 1700f,
            BreedStructureType.Saeureturm => 2300f,
            BreedStructureType.SporenWerfer => 2100f,
            BreedStructureType.SporenSilo => 6000f,
            BreedStructureType.SporenKanone => 7000f,
            _ => 4200f
        };

        public void Initialize(int id, BreedStructureType type, Vector3 pos, float hpMultiplier, bool startComplete)
        {
            Id = id;
            Type = type;
            transform.position = pos;
            MaxHp = BaseHp(type) * hpMultiplier;
            BuildProgress = startComplete ? 1f : 0.02f;
            CurrentHp = MaxHp * (startComplete ? 1f : 0.35f);
            SpawnTimer = 12f;
            NukeCharges = type == BreedStructureType.AntiNukeKnoten ? 1 : 0;
            BuildVisual();
            ApplyGrowthScale();
        }

        /// <summary>Host: Wachstum. Gibt true zurück, wenn das Gebäude gerade fertig geworden ist.</summary>
        public bool TickGrowth(float dt)
        {
            if (BuildProgress >= 1f || !IsAlive) return false;
            float grow = GrowSecondsFor(Type);
            BuildProgress = Mathf.Min(1f, BuildProgress + dt / grow);
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * 0.65f * dt / grow);
            ApplyGrowthScale();
            return BuildProgress >= 1f;
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive) return;
            CurrentHp = Mathf.Max(0f, CurrentHp - amount);
            if (!IsAlive)
            {
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 3f, Palette.HiveCore, 22, 12f, 1.3f);
                CombatVfxManager.Instance?.SpawnBridgeExplosion(transform.position);
                gameObject.SetActive(false);
            }
        }

        /// <summary>Rohr (Sporen-Kanone) bzw. Werfer zum Ziel drehen – Host beim Feuern, Clients beim Schuss-Ereignis.</summary>
        public void AimAt(Vector3 target)
        {
            if (_visual == null) return;
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1f) _visual.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        /// <summary>Client: Zustand vom Host übernehmen.</summary>
        public void ApplyNetworkState(float hpRatio, float buildProgress)
        {
            CurrentHp = MaxHp * Mathf.Clamp01(hpRatio);
            BuildProgress = Mathf.Clamp01(buildProgress);
            ApplyGrowthScale();
            if (!IsAlive && gameObject.activeSelf) TakeDamage(0.01f);
        }

        private void ApplyGrowthScale()
        {
            if (_visual != null) _visual.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, BuildProgress);
        }

        private void BuildVisual()
        {
            var root = new GameObject("BreedVisual").transform;
            root.SetParent(transform, false);
            _visual = root;
            var flesh = MaterialLibrary.GetLit("BreedFlesh", Palette.Hex("#5A2E3C"), 0.35f, 0.25f, Palette.HiveCore, 0.6f);
            var glow = MaterialLibrary.GetLit("BreedGlow", Palette.ZombieMutant, 0.4f, 0.2f, Palette.ZombieMutant, 2.2f);
            var spine = MaterialLibrary.GetLit("BreedSpine", Palette.Hex("#C8C070"), 0.3f, 0.2f);

            GameObject Part(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3 rot = default)
            {
                var g = GameObject.CreatePrimitive(t);
                var c = g.GetComponent<Collider>();
                if (c != null) Destroy(c);
                g.transform.SetParent(root, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                g.transform.localRotation = Quaternion.Euler(rot);
                g.GetComponent<Renderer>().sharedMaterial = m;
                return g;
            }

            switch (Type)
            {
                case BreedStructureType.Brutstaette:
                    Part(PrimitiveType.Sphere, new Vector3(0f, 1.8f, 0f), new Vector3(9f, 4.5f, 9f), flesh);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f;
                        Part(PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 3.6f, 3.2f, Mathf.Sin(a) * 3.6f), new Vector3(2.2f, 2.6f, 2.2f), glow);
                    }
                    break;
                case BreedStructureType.SporenFlak:
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 5f, 0f), new Vector3(1.6f, 5f, 1.6f), flesh);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 10.5f, 0f), new Vector3(3.4f, 2.6f, 3.4f), glow);
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Cube, new Vector3(0f, 11.5f, 0f), new Vector3(0.3f, 4f, 0.3f), spine, new Vector3(35f, i * 90f, 0f));
                    break;
                case BreedStructureType.Saeureturm:
                    Part(PrimitiveType.Sphere, new Vector3(0f, 2f, 0f), new Vector3(6f, 4f, 6f), flesh);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 4.6f, 0f), new Vector3(2.6f, 2.6f, 2.6f), glow);
                    for (int i = 0; i < 6; i++)
                        Part(PrimitiveType.Cube, new Vector3(Mathf.Cos(i) * 2.4f, 3f, Mathf.Sin(i) * 2.4f), new Vector3(0.4f, 3.2f, 0.4f), spine, new Vector3(25f, i * 60f, 0f));
                    break;
                case BreedStructureType.SporenSilo:
                    // Fleischiger Sockel, hoher Startschacht mit glühender Spore obenauf
                    Part(PrimitiveType.Sphere, new Vector3(0f, 2f, 0f), new Vector3(10f, 4.5f, 10f), flesh);
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 7f, 0f), new Vector3(3.4f, 6f, 3.4f), flesh);
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 13.2f, 0f), new Vector3(2.6f, 0.4f, 2.6f), spine);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 14.2f, 0f), new Vector3(2.4f, 2.4f, 2.4f), glow);
                    for (int i = 0; i < 6; i++)
                        Part(PrimitiveType.Cube, new Vector3(Mathf.Cos(i) * 4.2f, 4.5f, Mathf.Sin(i) * 4.2f), new Vector3(0.5f, 6f, 0.5f), spine, new Vector3(18f, i * 60f, 0f));
                    break;
                case BreedStructureType.SporenKanone:
                    // Massiger Panzer-Leib mit langem, schräg gestelltem Rohr
                    Part(PrimitiveType.Sphere, new Vector3(0f, 2.6f, 0f), new Vector3(11f, 5.5f, 11f), flesh);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 6.5f, 0f), new Vector3(6f, 4.5f, 6f), flesh);
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 12f, 3.6f), new Vector3(1.9f, 7.5f, 1.9f), spine, new Vector3(50f, 0f, 0f));
                    Part(PrimitiveType.Sphere, new Vector3(0f, 16.8f, 8.6f), new Vector3(2.2f, 2.2f, 2.2f), glow);
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Sphere, new Vector3(Mathf.Cos(i * 1.57f) * 4.6f, 3.4f, Mathf.Sin(i * 1.57f) * 4.6f), new Vector3(2f, 2.4f, 2f), glow);
                    break;
                case BreedStructureType.SporenWerfer:
                    Part(PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0f), new Vector3(5f, 3.2f, 5f), flesh);
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 5f, 0.8f), new Vector3(1.4f, 4f, 1.4f), flesh, new Vector3(-25f, 0f, 0f));
                    Part(PrimitiveType.Sphere, new Vector3(0f, 8.6f, 2.4f), new Vector3(1.9f, 1.9f, 1.9f), glow);
                    break;
                default:
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 4f, 0f), new Vector3(3f, 4f, 3f), flesh);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 9f, 0f), new Vector3(5f, 5f, 5f), glow);
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 9f, 0f), new Vector3(7f, 0.25f, 7f), spine);
                    break;
            }
        }
    }
}
