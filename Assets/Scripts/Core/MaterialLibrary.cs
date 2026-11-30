using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OutbreakCommander.Core
{
    /// <summary>
    /// Creates and caches URP Lit & Unlit materials derived exclusively from Palette.
    /// Guarantees zero Default-Material or pink Standard shaders across the scene.
    /// </summary>
    public static class MaterialLibrary
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Shader _urpLit;
        private static Shader _urpUnlit;

        public static void ClearCache()
        {
            Cache.Clear();
            _urpLit = null;
            _urpUnlit = null;
        }

        private static Shader GetLitShader()
        {
            if (_urpLit == null)
            {
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rp != null && rp.defaultMaterial != null)
                {
                    _urpLit = rp.defaultMaterial.shader;
                }
                else
                {
                    _urpLit = Shader.Find("Universal Render Pipeline/Lit");
                }
            }
            return _urpLit;
        }

        private static Shader GetUnlitShader()
        {
            if (_urpUnlit == null)
            {
                _urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (_urpUnlit == null)
                {
                    _urpUnlit = GetLitShader();
                }
            }
            return _urpUnlit;
        }

        public static Material GetLit(string key, Color color, float smoothness = 0.28f, float metallic = 0.1f, Color? emission = null, float emissionIntensity = 1.6f)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var mat = new Material(GetLitShader()) { name = $"Mat_{key}" };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * emissionIntensity);
            }

            Cache[key] = mat;
            return mat;
        }

        public static Material GetUnlit(string key, Color color, bool transparent = false)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var mat = new Material(GetUnlitShader()) { name = $"MatUnlit_{key}" };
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

            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = GetUnlitShader();
            var mat = new Material(shader) { name = $"MatParticle_{key}" };
            mat.color = tint;
            Cache[key] = mat;
            return mat;
        }
    }
}
