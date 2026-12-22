using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ooda.Fx
{
    /// <summary>
    /// Sunlight spilling round the peaks when you look toward the sun: draws Resources/SunShafts.shader over the picture of
    /// every camera that has the look on (ToonLook), and only while the sun is in front of it, so it costs nothing the rest
    /// of the time. Not drawn at Low quality. -noshafts on the command line leaves it out, for comparing.
    /// </summary>
    public static class SunShafts
    {
        // ---- the numbers
        /// <summary>How strong the light is with the sun in the middle of the picture (0 to 1).</summary>
        const float Strength = 0.42f;
        /// <summary>The cosine of the angle between the view and the sun where it starts, and where it is full.</summary>
        const float StartsAt = 0.35f, FullAt = 0.85f;
        /// <summary>After the clouds and their veil, before the tracers and the lines.</summary>
        const int Queue = CloudVolume.CloudQueue + 1;

        static Material mat;
        static Mesh triangle;
        static bool off;

        public static void Ensure()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noshafts") >= 0;
            if (off) return;
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("SunShafts");
                if (sh == null || !sh.isSupported) return;
                mat = new Material(sh) { name = "Sun shafts (run time)", renderQueue = Queue, hideFlags = HideFlags.HideAndDontSave };
            }
            if (triangle == null)
            {
                triangle = new Mesh { name = "Sun shafts", hideFlags = HideFlags.HideAndDontSave };
                triangle.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(3, -1, 0), new Vector3(-1, 3, 0) };
                triangle.triangles = new[] { 0, 1, 2 };
                triangle.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            }
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        static void Draw(ScriptableRenderContext ctx, Camera cam)
        {
            if (mat == null || triangle == null || !ToonLook.Enabled || ToonLook.Level == ToonLook.Quality.Low) return;
            if (cam.cameraType != CameraType.Game || cam.orthographic) return;
            Vector3 toSun = Shader.GetGlobalVector("_ToonSunDir");
            float facing = Vector3.Dot(cam.transform.forward, toSun.normalized);
            if (facing <= StartsAt) return;
            if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) || !data.renderPostProcessing) return;
            var pal = SkyTime.Active;
            Color c = pal.AtmoSunColor;
            c.a = Strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StartsAt, FullAt, facing)) * (1f - 0.8f * WeatherSystem.Active.Overcast);
            mat.SetColor("_SunShaftColor", c);
            var rp = new RenderParams(mat)
            {
                camera = cam, worldBounds = new Bounds(cam.transform.position, Vector3.one * 1e6f),
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = 0,
            };
            Graphics.RenderMesh(rp, triangle, 0, Matrix4x4.identity);
        }
    }
}
