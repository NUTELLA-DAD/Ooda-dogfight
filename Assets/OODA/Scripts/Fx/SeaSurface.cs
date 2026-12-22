using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ooda.Fx
{
    /// <summary>
    /// Runtime Sea of Thieves-inspired ocean &amp; water manager (zero scene or prefab rebuilds required).
    /// On scene load:
    /// - Generates seamless mipmapped 512x512 GPU cellular foam lace, Voronoi seabed caustics, and dual-band spectral
    ///   wave normal textures once via Resources/WaterNoise.compute.
    /// - Builds a shared concentric radial Ocean LOD mesh (160 rings x 180 sectors) whose vertex shader anchors to
    ///   the active camera in world space and adapts spacing to camera altitude (sub-2m waves near carrier/coast,
    ///   smooth seamless expanse out to 220 km horizon) so real 3D Gerstner swells work identically for every camera.
    /// - Bakes a fast 512x256 world bathymetry / wave-shoaling texture from the Alpine Terrain + Eastland heightfield
    ///   so open ocean swells roll high while coastal approaches, Harbour Bay, Skyline City's river, and Oasis Lake
    ///   naturally shoal down without burying piers, sailboats, or riverbanks.
    /// - Upgrades the scene's Sea object onto a HideAndDontSave runtime material clone (leaving Sea.mat untouched).
    /// </summary>
    public static class SeaSurface
    {
        // ---- Centralized ocean mesh & bathymetry tuning ----
        const int TexSize = 512;
        const int RadialRings = 160;
        const int RadialSectors = 180;
        const int ShoreW = 512;
        const int ShoreH = 256;

        // World bathymetry coverage matching Alpine Terrain + Eastland + surrounding islands (metres).
        const float ShoreMinX = -17000f;
        const float ShoreMaxX =  33000f;
        const float ShoreMinZ = -15000f;
        const float ShoreMaxZ =  15000f;

        static RenderTexture foamCausticTex;
        static RenderTexture normalTex;
        static Texture2D shoreTex;
        static Mesh radialOceanMesh;
        static ComputeShader waterCs;
        static int bakedSceneHandle = int.MinValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ReleaseShared();
        }

        static void ReleaseShared()
        {
            if (foamCausticTex != null) { foamCausticTex.Release(); Object.DestroyImmediate(foamCausticTex); foamCausticTex = null; }
            if (normalTex != null) { normalTex.Release(); Object.DestroyImmediate(normalTex); normalTex = null; }
            if (shoreTex != null) { Object.DestroyImmediate(shoreTex); shoreTex = null; }
            if (radialOceanMesh != null) { Object.DestroyImmediate(radialOceanMesh); radialOceanMesh = null; }
            waterCs = null;
            bakedSceneHandle = int.MinValue;
        }

        /// <summary>Ensures GPU water textures, world bathymetry, and the concentric 3D ocean mesh are active in the scene.</summary>
        public static void Apply(Scene scene)
        {
            EnsureTextures();
            EnsureShoreMap(scene);
            PushGlobals();
            UpgradeSeaObject();
        }

        static void EnsureTextures()
        {
            if (waterCs == null) waterCs = Resources.Load<ComputeShader>("WaterNoise");
            if (waterCs == null)
            {
                Debug.LogWarning("OODA: missing Resources/WaterNoise.compute.");
                return;
            }

            if (foamCausticTex == null || !foamCausticTex.IsCreated())
            {
                foamCausticTex = CreateMipRT("WaterFoamCaustic512", TexSize, TexSize);
                int kFoam = waterCs.FindKernel("GenFoamCaustic");
                waterCs.SetTexture(kFoam, "_FoamCausticOut", foamCausticTex);
                waterCs.Dispatch(kFoam, TexSize / 8, TexSize / 8, 1);
                foamCausticTex.GenerateMips();
            }

            if (normalTex == null || !normalTex.IsCreated())
            {
                normalTex = CreateMipRT("WaterNormals512", TexSize, TexSize);
                int kNorm = waterCs.FindKernel("GenNormals");
                waterCs.SetTexture(kNorm, "_FoamCausticIn", foamCausticTex);
                waterCs.SetTexture(kNorm, "_NormalOut", normalTex);
                waterCs.Dispatch(kNorm, TexSize / 8, TexSize / 8, 1);
                normalTex.GenerateMips();
            }

            if (radialOceanMesh == null)
            {
                radialOceanMesh = BuildOceanRadialMesh();
            }
        }

        static RenderTexture CreateMipRT(string name, int w, int h)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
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

        /// <summary>
        /// Builds a concentric radial grid centered at the origin with dense near rings (~1.5..4 m) expanding smoothly
        /// out to 220 km. The vertex shader snaps the mesh horizontally to the active camera and scales gently with altitude.
        /// </summary>
        static Mesh BuildOceanRadialMesh()
        {
            int ringVerts = RadialSectors;
            int vertCount = 1 + RadialRings * ringVerts;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[RadialSectors * 3 + (RadialRings - 1) * RadialSectors * 6];

            verts[0] = Vector3.zero;
            uvs[0] = Vector2.zero;

            // Smooth polynomial radial distribution: fine 1.6 m spacing near camera, rolling swells to 3 km, horizon at 220 km.
            for (int r = 1; r <= RadialRings; r++)
            {
                float t = r / (float)RadialRings; // 0..1
                float radius = 1.65f * r + 1850f * Mathf.Pow(t, 3.0f) + 218000f * Mathf.Pow(t, 7.2f);
                for (int s = 0; s < RadialSectors; s++)
                {
                    float ang = (s / (float)RadialSectors) * Mathf.PI * 2f;
                    int idx = 1 + (r - 1) * ringVerts + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                    uvs[idx] = new Vector2(t, ang);
                }
            }

            int ti = 0;
            // Centre fan (clockwise from above so front faces +Y).
            for (int s = 0; s < RadialSectors; s++)
            {
                int sNext = (s + 1) % RadialSectors;
                tris[ti++] = 0;
                tris[ti++] = 1 + sNext;
                tris[ti++] = 1 + s;
            }

            // Concentric quads between adjacent rings.
            for (int r = 1; r < RadialRings; r++)
            {
                int rowA = 1 + (r - 1) * ringVerts;
                int rowB = 1 + r * ringVerts;
                for (int s = 0; s < RadialSectors; s++)
                {
                    int sNext = (s + 1) % RadialSectors;
                    int a0 = rowA + s, a1 = rowA + sNext;
                    int b0 = rowB + s, b1 = rowB + sNext;
                    tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b1;
                    tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = b0;
                }
            }

            var mesh = new Mesh
            {
                name = "OceanRadialLOD",
                indexFormat = IndexFormat.UInt32,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            // Oversized bounds guarantee Unity never frustum-culls the camera-following sea from any height or heading.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 600000f);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>
        /// Bakes a lightweight 512x256 bathymetry / wave-shoaling texture once per scene from the Alpine Terrain and
        /// Eastland heightfield. R = normalized open-water depth (0 at land/beaches, 1 at >= 26 m deep),
        /// G = smoothed offshore swell mask (shoals waves gently approaching harbours, beaches, and inland sea-level rivers).
        /// </summary>
        static void EnsureShoreMap(Scene scene)
        {
            int handle = scene.IsValid() ? scene.handle : 0;
            if (shoreTex != null && bakedSceneHandle == handle) return;
            bakedSceneHandle = handle;

            if (shoreTex != null) Object.DestroyImmediate(shoreTex);
            shoreTex = new Texture2D(ShoreW, ShoreH, TextureFormat.RG16, false, true)
            {
                name = "WaterShoreBathymetry",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            Terrain alpine = Terrain.activeTerrain;
            Vector3 tPos = Vector3.zero;
            Vector3 tSize = Vector3.zero;
            bool hasAlpine = alpine != null && alpine.terrainData != null;
            if (hasAlpine)
            {
                tPos = alpine.transform.position;
                tSize = alpine.terrainData.size;
            }
            Eastland east = hasAlpine ? Eastland.Land : null;

            float[] rawDepth = new float[ShoreW * ShoreH];
            for (int y = 0; y < ShoreH; y++)
            {
                float vz = (y + 0.5f) / ShoreH;
                float wz = Mathf.Lerp(ShoreMinZ, ShoreMaxZ, vz);
                for (int x = 0; x < ShoreW; x++)
                {
                    float vx = (x + 0.5f) / ShoreW;
                    float wx = Mathf.Lerp(ShoreMinX, ShoreMaxX, vx);

                    float groundY = -40f;
                    if (hasAlpine && wx >= tPos.x && wx <= tPos.x + tSize.x && wz >= tPos.z && wz <= tPos.z + tSize.z)
                    {
                        groundY = alpine.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
                    }
                    else if (east != null && wx >= Eastland.GridX0 && wx <= Eastland.X1 && wz >= Eastland.Z0 && wz <= Eastland.Z1)
                    {
                        groundY = (float)east.GroundM(wx, wz);
                    }

                    // 0 = dry land or beach (>= -1.5 m), 1 = deep open sea (<= -26 m).
                    float waterDepth = -groundY;
                    rawDepth[y * ShoreW + x] = Mathf.Clamp01((waterDepth - 1.5f) / 24.5f);
                }
            }

            // Two quick separable box-blur passes (~350 m radius) produce a silky offshore swell shoaling mask
            // so big 2.5 m deep-ocean swells calm smoothly before entering Harbour Bay, beaches, or Skyline City's river.
            float[] tmp = new float[ShoreW * ShoreH];
            float[] smooth = new float[ShoreW * ShoreH];
            BlurPass(rawDepth, tmp, ShoreW, ShoreH, 3);
            BlurPass(tmp, smooth, ShoreW, ShoreH, 3);

            var cols = new Color[ShoreW * ShoreH];
            for (int i = 0; i < cols.Length; i++)
            {
                float d01 = rawDepth[i];
                float open = Mathf.Min(d01, smooth[i]);
                cols[i] = new Color(d01, open, 0f, 1f);
            }
            shoreTex.SetPixels(cols);
            shoreTex.Apply(false, true);
        }

        static void BlurPass(float[] src, float[] dst, int w, int h, int rad)
        {
            float[] mid = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int cnt = 0;
                    int x0 = Mathf.Max(0, x - rad), x1 = Mathf.Min(w - 1, x + rad);
                    for (int k = x0; k <= x1; k++) { sum += src[row + k]; cnt++; }
                    mid[row + x] = sum / cnt;
                }
            }
            for (int y = 0; y < h; y++)
            {
                int y0 = Mathf.Max(0, y - rad), y1 = Mathf.Min(h - 1, y + rad);
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int cnt = 0;
                    for (int k = y0; k <= y1; k++) { sum += mid[k * w + x]; cnt++; }
                    dst[y * w + x] = sum / cnt;
                }
            }
        }

        static void PushGlobals()
        {
            if (foamCausticTex != null) Shader.SetGlobalTexture("_WaterFoamTex", foamCausticTex);
            if (normalTex != null) Shader.SetGlobalTexture("_WaterNormalTex", normalTex);
            if (shoreTex != null) Shader.SetGlobalTexture("_WaterShoreTex", shoreTex);
            Shader.SetGlobalVector("_WaterShoreBounds", new Vector4(ShoreMinX, ShoreMinZ, 1f / (ShoreMaxX - ShoreMinX), 1f / (ShoreMaxZ - ShoreMinZ)));
            Shader.SetGlobalFloat("_WaterTexturesReady", (foamCausticTex != null && normalTex != null) ? 1f : 0f);
        }

        static void UpgradeSeaObject()
        {
            var sea = GameObject.Find("Sea");
            if (sea == null) return;

            var mf = sea.GetComponent<MeshFilter>();
            if (mf != null && radialOceanMesh != null && mf.sharedMesh != radialOceanMesh)
            {
                // Replace only the visual MeshFilter mesh; leave Transform and MeshCollider intact.
                mf.sharedMesh = radialOceanMesh;
            }

            var r = sea.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;
            var mat = r.sharedMaterial;
            if (!mat.hideFlags.HasFlag(HideFlags.DontSave))
            {
                mat = new Material(mat)
                {
                    name = mat.name + " (SeaOfThieves runtime)",
                    renderQueue = CloudVolume.SeaQueueCap,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                r.sharedMaterial = mat;
            }
            else if (mat.renderQueue > CloudVolume.SeaQueueCap)
            {
                mat.renderQueue = CloudVolume.SeaQueueCap;
            }

            mat.SetFloat("_SeaRadial", 1f);
        }
    }
}
