using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Fx
{
    /// <summary>
    /// Builds and manages the GPU 3D textures and raymarched volume renderer behind the realistic volumetric clouds
    /// (Resources/CloudNoise.compute + Resources/VolumetricClouds.shader). Shared by both the Island sky (ToonSky)
    /// and the Cloud Sea arena (CloudScape):
    /// - Generates tileable 128^3 Perlin-Worley shape noise and 32^3 Worley detail noise once on the GPU.
    /// - Bakes each scene's analytical meteorological cloud formations (fair-weather cumulus, towering congestus,
    ///   flat-topped wind-sheared cumulonimbus anvil thunderheads, alpine valley mist, and the rolling Cloud Sea deck)
    ///   into a 256x64x256 3D weather volume in a few milliseconds.
    /// - Draws the entire skyscape through one camera-centred inverted proxy cube depth-clipped against terrain,
    ///   mountains, and aircraft via URP's depth texture (zero billboard wobble, zero puff seams, soft vapor edges).
    /// </summary>
    public static class CloudVolume
    {
        public const int ShapeRes = 128;
        public const int DetailRes = 32;
        public const int FieldW = 256, FieldH = 64, FieldD = 256;
        public const int CloudQueue = 2996;   // Over Sea (2990), behind Veil (2998) and Turn planning lines (3000).
        public const int SeaQueueCap = 2990;

        /// <summary>Cloud archetype passed to CloudNoise.compute's BakeField kernel.</summary>
        public const float KindCumulus = 0f, KindCongestus = 1f, KindStormAnvil = 2f, KindValleyMist = 3f;

        /// <summary>GPU struct matching CloudNoise.compute's CloudForm (48 bytes).</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct CloudForm
        {
            public Vector4 posR;   // xyz = base centre (world m), w = horizontal scale radius R (m)
            public Vector4 shape;  // x = height H (m), y = kind (0..3), z = seed (0..1), w = width scale
            public Vector4 wind;   // xyz = unit wind direction, w = density boost
        }

        static RenderTexture shapeTex, detailTex;
        static Mesh proxyCube;
        static ComputeShader noiseCs;
        static Shader volShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ReleaseShared();
        }

        static void ReleaseShared()
        {
            if (shapeTex != null) { shapeTex.Release(); Object.DestroyImmediate(shapeTex); shapeTex = null; }
            if (detailTex != null) { detailTex.Release(); Object.DestroyImmediate(detailTex); detailTex = null; }
            if (proxyCube != null) { Object.DestroyImmediate(proxyCube); proxyCube = null; }
            noiseCs = null;
            volShader = null;
        }

        static bool EnsureShared()
        {
            if (noiseCs == null) noiseCs = Resources.Load<ComputeShader>("CloudNoise");
            if (volShader == null) volShader = Resources.Load<Shader>("VolumetricClouds");
            if (noiseCs == null || volShader == null)
            {
                Debug.LogWarning("OODA: missing Resources/CloudNoise.compute or Resources/VolumetricClouds.shader.");
                return false;
            }
            if (shapeTex == null || !shapeTex.IsCreated())
            {
                shapeTex = CreateVolume3D("CloudShape128", ShapeRes, ShapeRes, ShapeRes, TextureWrapMode.Repeat);
                int k = noiseCs.FindKernel("GenShape");
                noiseCs.SetTexture(k, "_ShapeOut", shapeTex);
                noiseCs.Dispatch(k, ShapeRes / 8, ShapeRes / 8, ShapeRes / 8);
            }
            if (detailTex == null || !detailTex.IsCreated())
            {
                detailTex = CreateVolume3D("CloudDetail32", DetailRes, DetailRes, DetailRes, TextureWrapMode.Repeat);
                int k = noiseCs.FindKernel("GenDetail");
                noiseCs.SetTexture(k, "_DetailOut", detailTex);
                noiseCs.Dispatch(k, DetailRes / 8, DetailRes / 8, DetailRes / 8);
            }
            if (proxyCube == null)
            {
                proxyCube = BuildProxyCube();
            }
            return true;
        }

        static RenderTexture CreateVolume3D(string name, int w, int h, int d, TextureWrapMode wrap)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name,
                dimension = TextureDimension.Tex3D,
                volumeDepth = d,
                enableRandomWrite = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = wrap,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            return rt;
        }

        /// <summary>Unit cube [-1, 1]^3 with oversized bounds so Unity never frustum-culls it; the vertex shader
        /// centres it at 100 m around whichever camera is rendering.</summary>
        static Mesh BuildProxyCube()
        {
            var m = new Mesh { name = "VolumetricCloudProxy", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-1, -1, -1), new Vector3( 1, -1, -1), new Vector3( 1,  1, -1), new Vector3(-1,  1, -1),
                new Vector3(-1, -1,  1), new Vector3( 1, -1,  1), new Vector3( 1,  1,  1), new Vector3(-1,  1,  1),
            };
            m.triangles = new[]
            {
                0, 2, 1, 0, 3, 2,   // -Z
                4, 5, 6, 4, 6, 7,   // +Z
                0, 1, 5, 0, 5, 4,   // -Y
                2, 3, 7, 2, 7, 6,   // +Y
                0, 4, 7, 0, 7, 3,   // -X
                1, 2, 6, 1, 6, 5,   // +X
            };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 250000f);
            m.UploadMeshData(true);
            return m;
        }

        /// <summary>Bakes a list of analytical cloud forms (and optional Cloud Sea rolling deck) into a 256x64x256
        /// 3D macro field RenderTexture on the GPU.</summary>
        public static RenderTexture BakeField(
            string name,
            CloudForm[] forms,
            Vector3 boxMin,
            Vector3 boxSize,
            bool hasDeck,
            float deckBaseM,
            float deckTopM,
            Vector2 seaCentre,
            float seaRadiusM,
            int seed)
        {
            if (!EnsureShared()) return null;
            var field = CreateVolume3D(name, FieldW, FieldH, FieldD, TextureWrapMode.Clamp);
            int count = forms != null ? forms.Length : 0;
            // DX11 requires a non-empty buffer even if count is 0.
            int bufCount = Mathf.Max(1, count);
            var cb = new ComputeBuffer(bufCount, Marshal.SizeOf<CloudForm>());
            try
            {
                if (count > 0) cb.SetData(forms);
                else cb.SetData(new CloudForm[1]);

                int k = noiseCs.FindKernel("BakeField");
                noiseCs.SetTexture(k, "_FieldOut", field);
                noiseCs.SetBuffer(k, "_Forms", cb);
                noiseCs.SetInt("_FormCount", count);
                noiseCs.SetVector("_BoxMin", new Vector4(boxMin.x, boxMin.y, boxMin.z, 0f));
                noiseCs.SetVector("_BoxSize", new Vector4(boxSize.x, boxSize.y, boxSize.z, 0f));
                noiseCs.SetVector("_DeckParams", new Vector4(hasDeck ? 1f : 0f, deckBaseM, deckTopM, seaRadiusM));
                noiseCs.SetVector("_SeaCentre", new Vector4(seaCentre.x, seed, seaCentre.y, 0f));
                noiseCs.Dispatch(k, FieldW / 8, FieldH / 4, FieldD / 8);
            }
            finally
            {
                cb.Release();
            }
            return field;
        }

        /// <summary>Ensures the scene's Sea material draws at 2990 so volumetric clouds (2996) render cleanly over the ocean
        /// while staying behind turn-planning arrows (3000) and tracers (3010). Uses a runtime clone so the saved Sea.mat asset stays untouched.</summary>
        public static void EnsureSeaOrder()
        {
            var sea = GameObject.Find("Sea");
            if (sea == null) return;
            var r = sea.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;
            if (r.sharedMaterial.renderQueue > SeaQueueCap)
            {
                var inst = new Material(r.sharedMaterial)
                {
                    name = r.sharedMaterial.name + " (volumetric queue)",
                    renderQueue = SeaQueueCap,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                r.sharedMaterial = inst;
            }
        }

        /// <summary>Creates the single volumetric cloud renderer GameObject and binds its baked 3D volume and storm rain data.</summary>
        public static GameObject CreateRenderer(
            string name,
            Transform parent,
            RenderTexture fieldTex,
            Vector3 boxMin,
            Vector3 boxSize,
            Vector4[] stormRain,
            bool still,
            bool farField,
            out Material matOut)
        {
            matOut = null;
            if (fieldTex == null || !EnsureShared()) return null;

            EnsureSeaOrder();

            var mat = new Material(volShader)
            {
                name = $"{name} (VolumetricClouds)",
                renderQueue = CloudQueue,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mat.SetTexture("_CloudShapeTex", shapeTex);
            mat.SetTexture("_CloudDetailTex", detailTex);
            mat.SetTexture("_CloudFieldTex", fieldTex);
            mat.SetVector("_BoxMin", new Vector4(boxMin.x, boxMin.y, boxMin.z, 0f));
            mat.SetVector("_BoxSize", new Vector4(boxSize.x, boxSize.y, boxSize.z, 0f));
            mat.SetFloat("_Still", still ? 1f : 0f);
            mat.SetFloat("_FarField", farField ? 1f : 0f);

            var rainArr = new Vector4[16];
            int rCount = stormRain != null ? Mathf.Min(16, stormRain.Length) : 0;
            for (int i = 0; i < rCount; i++) rainArr[i] = stormRain[i];
            mat.SetFloat("_StormCount", rCount);
            mat.SetVectorArray("_StormRain", rainArr);
            mat.SetFloat("_LightningCount", 0f);
            mat.SetVectorArray("_StormLightning", new Vector4[16]);

            // Island valleys (floors 12..850m) get drifting alpine & coastal low fog (0..1180m); Cloud Sea gets subtle sea mist below the deck (0..320m).
            mat.SetVector("_LowFogParams", farField
                ? new Vector4(0.00052f, 1180f, 380f, 360f)
                : new Vector4(0.00018f, 320f, 110f, 480f));

            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = boxMin + boxSize * 0.5f;
            go.AddComponent<MeshFilter>().sharedMesh = proxyCube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            if (rCount > 0) StormWeather.Attach(go, mat, stormRain, still);

            var own = go.AddComponent<VolumeOwner>();
            own.field = fieldTex;
            own.mat = mat;

            matOut = mat;
            return go;
        }

        /// <summary>Releases a volume GameObject's GPU 3D RenderTexture and material when the scene unloads.</summary>
        sealed class VolumeOwner : MonoBehaviour
        {
            public RenderTexture field;
            public Material mat;
            void OnDestroy()
            {
                if (field != null) { field.Release(); DestroyImmediate(field); field = null; }
                if (mat != null) { DestroyImmediate(mat); mat = null; }
            }
        }
    }
}
