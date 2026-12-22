using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// Generates and binds seamless mipmapped 512x512 GPU micro-detail and normal textures (Resources/TerrainNoise.compute)
    /// shared globally by ToonTerrain.shader (Alpine terrain) and ToonLandModel.shader (mountain models, Red Canyon,
    /// desert dunes, foothills, and Volcano Isle). Zero scene or prefab rebuild needed.
    /// </summary>
    public static class TerrainLook
    {
        const int TexSize = 512;

        static RenderTexture detailTex;
        static RenderTexture normalTex;
        static ComputeShader terrainCs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (detailTex != null) { detailTex.Release(); Object.DestroyImmediate(detailTex); detailTex = null; }
            if (normalTex != null) { normalTex.Release(); Object.DestroyImmediate(normalTex); normalTex = null; }
            terrainCs = null;
        }

        /// <summary>Ensures GPU terrain micro-detail and rock/dune normal maps exist and are bound globally.</summary>
        public static void Apply()
        {
            if (terrainCs == null) terrainCs = Resources.Load<ComputeShader>("TerrainNoise");
            if (terrainCs == null)
            {
                Debug.LogWarning("OODA: missing Resources/TerrainNoise.compute.");
                Shader.SetGlobalFloat("_TerrainDetailReady", 0f);
                return;
            }

            if (detailTex == null || !detailTex.IsCreated() || normalTex == null || !normalTex.IsCreated())
            {
                if (detailTex != null) { detailTex.Release(); Object.DestroyImmediate(detailTex); }
                if (normalTex != null) { normalTex.Release(); Object.DestroyImmediate(normalTex); }
                detailTex = CreateMipRT("TerrainDetail512");
                normalTex = CreateMipRT("TerrainNormals512");
                int kernel = terrainCs.FindKernel("BuildTerrainDetail");
                terrainCs.SetInt("_Res", TexSize);
                terrainCs.SetTexture(kernel, "_TerrainDetailOut", detailTex);
                terrainCs.SetTexture(kernel, "_TerrainNormOut", normalTex);
                terrainCs.Dispatch(kernel, TexSize / 8, TexSize / 8, 1);
                detailTex.GenerateMips();
                normalTex.GenerateMips();
            }

            Shader.SetGlobalTexture("_TerrainDetailTex", detailTex);
            Shader.SetGlobalTexture("_TerrainNormTex", normalTex);
            Shader.SetGlobalFloat("_TerrainDetailReady", 1f);
        }

        static RenderTexture CreateMipRT(string name)
        {
            var rt = new RenderTexture(TexSize, TexSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name,
                enableRandomWrite = true,
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            return rt;
        }
    }
}
