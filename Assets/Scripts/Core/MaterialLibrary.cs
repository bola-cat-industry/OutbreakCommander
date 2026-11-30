using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OutbreakCommander.Core
{
    /// <summary>
    /// Creates and caches URP Lit, Emissive, Unlit, Transparent, and Particle materials
    /// cloned from persistent Assets/Resources/Materials/ templates so standalone macOS & Windows builds
    /// NEVER suffer from Unity shader stripping (fixes the ACU startup crash permanently).
    /// </summary>
    public static class MaterialLibrary
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Material _tplLit;
        private static Material _tplLitEmissive;
        private static Material _tplUnlit;
        private static Material _tplUnlitTrans;
        private static Material _tplParticle;

        public static void ClearCache()
        {
            Cache.Clear();
        }

        private static void EnsureTemplates()
        {
            if (_tplLit == null) _tplLit = Resources.Load<Material>("Materials/BaseLit");
            if (_tplLitEmissive == null) _tplLitEmissive = Resources.Load<Material>("Materials/BaseLitEmissive");
            if (_tplUnlit == null) _tplUnlit = Resources.Load<Material>("Materials/BaseUnlit");
            if (_tplUnlitTrans == null) _tplUnlitTrans = Resources.Load<Material>("Materials/BaseUnlitTransparent");
            if (_tplParticle == null) _tplParticle = Resources.Load<Material>("Materials/BaseParticle");
        }

        private static Material CreateSafeClone(Material template, string fallbackShaderName)
        {
            if (template != null)
                return new Material(template);

            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null)
                return new Material(rp.defaultMaterial);

            var sh = Shader.Find(fallbackShaderName);
            if (sh != null)
                return new Material(sh);

            // Ultimate last resort: clone a temporary primitive's built-in material
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var fallback = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
            Object.DestroyImmediate(tmp);
            return fallback;
        }

        public static Material GetLit(string key, Color color, float smoothness = 0.28f, float metallic = 0.1f, Color? emission = null, float emissionIntensity = 1.6f)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            EnsureTemplates();
            var mat = CreateSafeClone(emission.HasValue ? _tplLitEmissive : _tplLit, "Universal Render Pipeline/Lit");
            mat.name = $"Mat_{key}";
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * emissionIntensity);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Palette.ShadowDeep * 0f);
            }

            Cache[key] = mat;
            return mat;
        }

        public static Material GetUnlit(string key, Color color, bool transparent = false)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            EnsureTemplates();
            var mat = CreateSafeClone(transparent ? _tplUnlitTrans : _tplUnlit, "Universal Render Pipeline/Unlit");
            mat.name = $"MatUnlit_{key}";
            mat.SetColor("_BaseColor", color);

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            Cache[key] = mat;
            return mat;
        }

        public static Material GetParticleMaterial(string key, Color tint)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            EnsureTemplates();
            var mat = CreateSafeClone(_tplParticle, "Sprites/Default");
            mat.name = $"MatParticle_{key}";
            mat.color = tint;
            Cache[key] = mat;
            return mat;
        }
    }
}
