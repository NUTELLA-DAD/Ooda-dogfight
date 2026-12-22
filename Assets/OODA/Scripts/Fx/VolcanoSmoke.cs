using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Fx
{
    /// <summary>
    /// The smoke rising from the volcano: a soft volume like the sky's clouds, only black (Resources/VolcanoSmoke.shader).
    /// This makes the plume's shape, a small volume holding how thick the smoke is at each point, out of balls strung along
    /// a line that climbs from the crater and leans over with the wind. The shader carves billows into it with the noise
    /// the clouds are made from (Resources/CloudNoise.compute). -novolcanosmoke on the command line leaves it out, for
    /// comparing the frame rate.
    /// </summary>
    public class VolcanoSmoke : MonoBehaviour
    {
        /// <summary>How far the plume climbs over the crater, and how far it is carried east and north by its end (m).</summary>
        const float ClimbM = 1750f, EastM = 4300f, NorthM = 1700f;
        /// <summary>The plume's radius (m) at the crater, and where it is widest.</summary>
        const float CraterRadius = 210f, FullRadius = 640f;
        /// <summary>The balls along the line, and the smaller ones round each.</summary>
        const int Steps = 26, Lobes = 4;
        /// <summary>The shape volume's size in cells: about 60 m each.</summary>
        const int W = 96, H = 56, D = 64;
        /// <summary>How fast the billows climb along the plume (m/s).</summary>
        static readonly Vector3 Rise = new Vector3(20f, 13f, 8f);
        /// <summary>Drawn just after the sky's clouds, which it covers when it is nearer.</summary>
        const int Queue = CloudVolume.CloudQueue + 1;

        Texture3D field;
        RenderTexture shape, detail;
        Material mat;
        Mesh box;

        struct Ball { public Vector3 C; public float R, Along, Thick; }

        /// <summary>Makes the smoke over a crater. Null when it is switched off or the graphics card can't draw it.</summary>
        public static VolcanoSmoke Make(Transform parent, Vector3 crater)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-novolcanosmoke") >= 0) return null;
            var shader = Resources.Load<Shader>("VolcanoSmoke");
            var noise = Resources.Load<ComputeShader>("CloudNoise");
            if (shader == null || noise == null || !SystemInfo.supportsComputeShaders || !SystemInfo.supports3DRenderTextures)
            {
                Debug.LogWarning("OODA: no volcano smoke (Resources/VolcanoSmoke.shader or CloudNoise.compute is missing, or there are no compute shaders).");
                return null;
            }
            var go = new GameObject("Volcano Smoke");
            go.transform.SetParent(parent, false);
            var smoke = go.AddComponent<VolcanoSmoke>();
            smoke.Build(shader, noise, crater);
            return smoke;
        }

        void Build(Shader shader, ComputeShader noise, Vector3 crater)
        {
            var balls = Balls(crater);
            var bounds = new Bounds(balls[0].C, Vector3.zero);
            foreach (var b in balls) bounds.Encapsulate(new Bounds(b.C, Vector3.one * (b.R * 2f)));
            bounds.Expand(120f);
            field = Shape(balls, bounds);
            shape = Noise(noise, "GenShape", "_ShapeOut", CloudVolume.ShapeRes);
            detail = Noise(noise, "GenDetail", "_DetailOut", CloudVolume.DetailRes);

            mat = new Material(shader) { name = "Volcano smoke (run time)", renderQueue = Queue, hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_SmokeFieldTex", field);
            mat.SetTexture("_CloudShapeTex", shape);
            mat.SetTexture("_CloudDetailTex", detail);
            mat.SetVector("_SmokeMin", bounds.min);
            mat.SetVector("_SmokeSize", bounds.size);
            mat.SetVector("_SmokeRise", Rise);

            box = Box(bounds);
            gameObject.AddComponent<MeshFilter>().sharedMesh = box;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>The balls the plume is made of: it climbs steeply, leans over with the wind, swells, and thins out at its end.</summary>
        static Ball[] Balls(Vector3 crater)
        {
            var balls = new Ball[Steps * (Lobes + 1)];
            int n = 0;
            for (int k = 0; k < Steps; k++)
            {
                float u = k / (float)(Steps - 1), lean = Mathf.Pow(u, 1.6f);
                Vector3 c = crater + new Vector3(lean * EastM + Mathf.Sin(u * 9f) * 110f * u, Mathf.Pow(u, 0.62f) * ClimbM, lean * NorthM + Mathf.Cos(u * 7f) * 110f * u);
                float r = Mathf.Lerp(CraterRadius, FullRadius, Mathf.Pow(Mathf.Min(1f, u * 1.5f), 0.9f)) * Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(0.7f, 1f, u));
                float thick = Mathf.Lerp(1f, 0.40f, Mathf.InverseLerp(0.45f, 1f, u));
                balls[n++] = new Ball { C = c, R = r, Along = u, Thick = thick };
                for (int j = 0; j < Lobes; j++)
                {
                    float a = (j + (float)Eastland.Hash(k * 29 + j * 7, 97) * 0.8f) * Mathf.PI * 2f / Lobes;
                    float up = (float)Eastland.Hash(k * 17 + j, 131) * 1.1f - 0.35f, size = 0.42f + 0.28f * (float)Eastland.Hash(k * 11 + j, 59);
                    balls[n++] = new Ball { C = c + new Vector3(Mathf.Cos(a) * 0.7f, up, Mathf.Sin(a) * 0.7f) * r, R = r * size, Along = u, Thick = thick * 0.92f };
                }
            }
            return balls;
        }

        /// <summary>The shape volume: red is how thick the smoke is, green how far along the plume, alpha how high in its own billow.</summary>
        static Texture3D Shape(Ball[] balls, Bounds bounds)
        {
            var thick = new float[W * H * D];
            var along = new float[W * H * D];
            var high = new float[W * H * D];
            var near = new float[W * H * D];
            for (int i = 0; i < near.Length; i++) near[i] = float.MaxValue;
            var cell = new Vector3(bounds.size.x / W, bounds.size.y / H, bounds.size.z / D);
            foreach (var b in balls)
            {
                // (each ball only fills the cells round it; past its edge it still says how far along the plume they are)
                float reach = b.R * 1.35f;
                Vector3 lo = b.C - Vector3.one * reach - bounds.min, hi = b.C + Vector3.one * reach - bounds.min;
                int x0 = Mathf.Max(0, (int)(lo.x / cell.x)), x1 = Mathf.Min(W - 1, (int)(hi.x / cell.x));
                int y0 = Mathf.Max(0, (int)(lo.y / cell.y)), y1 = Mathf.Min(H - 1, (int)(hi.y / cell.y));
                int z0 = Mathf.Max(0, (int)(lo.z / cell.z)), z1 = Mathf.Min(D - 1, (int)(hi.z / cell.z));
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var p = bounds.min + new Vector3((x + 0.5f) * cell.x, (y + 0.5f) * cell.y, (z + 0.5f) * cell.z) - b.C;
                            float d = p.magnitude / b.R;
                            int i = x + W * (y + H * z);
                            thick[i] = Mathf.Max(thick[i], Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.30f, d)) * b.Thick);
                            if (d < near[i])
                            {
                                near[i] = d;
                                along[i] = b.Along;
                                high[i] = Mathf.Clamp01(0.5f + 0.5f * p.y / b.R);
                            }
                        }
            }
            var px = new Color32[thick.Length];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32((byte)(thick[i] * 255f), (byte)(along[i] * 255f), 0, (byte)(high[i] * 255f));
            var tex = new Texture3D(W, H, D, TextureFormat.RGBA32, false)
            {
                name = "Volcano smoke shape",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>One of the clouds' tiling noise volumes, made on the graphics card.</summary>
        static RenderTexture Noise(ComputeShader cs, string kernel, string output, int size)
        {
            var rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Volcano smoke " + kernel,
                dimension = TextureDimension.Tex3D,
                volumeDepth = size,
                enableRandomWrite = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            int k = cs.FindKernel(kernel);
            cs.SetTexture(k, output, rt);
            cs.Dispatch(k, size / 8, size / 8, size / 8);
            return rt;
        }

        /// <summary>A box from 0 to 1, which the shader stretches round the plume; its bounds are the plume's own, so it isn't drawn when off screen.</summary>
        static Mesh Box(Bounds bounds)
        {
            var m = new Mesh { name = "Volcano smoke box", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0),
                new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1),
            };
            m.triangles = new[]
            {
                0, 2, 1, 0, 3, 2,   4, 5, 6, 4, 6, 7,   0, 1, 5, 0, 5, 4,
                2, 3, 7, 2, 7, 6,   0, 4, 7, 0, 7, 3,   1, 2, 6, 1, 6, 5,
            };
            m.bounds = bounds;
            return m;
        }

        void OnDestroy()
        {
            Drop(field); Drop(mat); Drop(box);
            if (shape != null) { shape.Release(); Drop(shape); }
            if (detail != null) { detail.Release(); Drop(detail); }
        }

        static void Drop(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
