using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ooda.EditorTools
{
    /// <summary>
    /// The world in the toon look (step 1 of the makeover): the ground on Fx/ToonTerrain.shader, the mountain and grass hill
    /// models on Fx/ToonLandModel.shader, both lit like the aircraft (Fx/ToonLand.hlsl), and the ink on ridges and cliff
    /// edges, a full-screen pass (Fx/Ink.shader) in the renderer. The palette is here, so the ground's layers and the
    /// models' colours stay one set: greens toward emerald, wheat toward honey, rock lavender in shade and warm in sun.
    /// The colours are what the ground is painted, before the light: the sun (1.3) brightens the lit side about 1.5 times.
    /// </summary>
    static class ToonWorld
    {
        public static readonly Color MeadowA = Hex("#528a49"), MeadowB = Hex("#629952");
        public static readonly Color ForestA = Hex("#27503b"), ForestB = Hex("#315c44");
        public static readonly Color AshA = Hex("#3a3540"), AshB = Hex("#4d4650");   // the volcano's basalt and ash
        public static readonly Color RockA = Hex("#6e7488"), RockB = Hex("#8a888e");
        public static readonly Color SnowA = Hex("#ced8e8"), SnowB = Hex("#dce3ef");
        public static readonly Color PastureA = Hex("#64984d"), PastureB = Hex("#74a657");

        public static Shader Terrain => Shader.Find("Ooda/ToonTerrain");
        public static Shader LandModel => Shader.Find("Ooda/ToonLandModel");
        const string InkMatPath = "Assets/OODA/Settings/Ink.mat";

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>The terrain's material on the toon ground: the splat maps and the eight layers bound to it directly, so
        /// it draws in one pass; past the base map distance it would switch to a baked base map, so that is pushed out.</summary>
        public static void BindTerrain(Terrain t, Material m)
        {
            var shader = Terrain;
            if (shader == null) { Debug.LogWarning("OODA: no Ooda/ToonTerrain shader; the ground keeps Terrain Lit."); return; }
            var data = t.terrainData;
            m.shader = shader;
            var ctrl = data.alphamapTextures;
            m.SetTexture("_Ctrl0", ctrl.Length > 0 ? ctrl[0] : null);
            m.SetTexture("_Ctrl1", ctrl.Length > 1 ? ctrl[1] : Texture2D.blackTexture);
            var layers = data.terrainLayers;
            var tiles = new float[8];
            for (int i = 0; i < 8; i++)
            {
                var l = i < layers.Length ? layers[i] : null;
                m.SetTexture($"_Lay{i}", l != null ? l.diffuseTexture : Texture2D.grayTexture);
                tiles[i] = l != null ? l.tileSize.x : 100f;
            }
            m.SetVector("_Tile0123", new Vector4(tiles[0], tiles[1], tiles[2], tiles[3]));
            m.SetVector("_Tile4567", new Vector4(tiles[4], tiles[5], tiles[6], tiles[7]));
            EditorUtility.SetDirty(m);
            t.materialTemplate = m;
            t.basemapDistance = 40000;
            // the layers want the same filtering as the crops: anisotropic, so the ground holds at a low angle
            foreach (var l in layers)
            {
                if (l == null || l.diffuseTexture == null) continue;
                var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(l.diffuseTexture)) as TextureImporter;
                if (ti == null || (ti.anisoLevel >= 8 && ti.wrapMode == TextureWrapMode.Repeat)) continue;
                ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport();
            }
        }

        /// <summary>A curated skyline spire's material on the toon land shader: colour from world elevation and slope,
        /// matching ToonTerrain's exact snowline and rock palette so hero peaks blend seamlessly into the sculpted ridges.</summary>
        public static void LandModelMaterial(Material m, bool mountain)
        {
            var shader = LandModel;
            if (shader == null) { Debug.LogWarning("OODA: no Ooda/ToonLandModel shader; the land models keep Lit."); return; }
            m.shader = shader;
            m.SetColor("_GrassA", MeadowA); m.SetColor("_GrassB", MeadowB);
            m.SetColor("_RockA", RockA); m.SetColor("_RockB", RockB);
            m.SetColor("_Snow", SnowA);
            m.SetFloat("_SnowLow", mountain ? 1780f : 99999f);
            m.SetFloat("_SnowHigh", mountain ? 2650f : 100000f);
            m.SetFloat("_TexSnow", mountain ? 0.85f : 0f);
            m.SetColor("_LitTint", new Color(1f, 0.98f, 0.93f));
            m.SetFloat("_GrassSlope", mountain ? 0.80f : 0.65f);
            m.SetFloat("_GrassHigh", mountain ? 1680f : 2400f);
            EditorUtility.SetDirty(m);
        }

        /// <summary>A water material on the toon water shader (Fx/ToonWater.shader): banded by depth, foam along the shore,
        /// streaks running with the river's flow. The sea is darker and bluer than the lakes and the river.</summary>
        public static Material Water(Material m, bool sea)
        {
            var shader = Shader.Find("Ooda/ToonWater");
            if (shader == null) { Debug.LogWarning("OODA: no Ooda/ToonWater shader; the water keeps Lit."); return m; }
            m.shader = shader;
            m.renderQueue = (int)RenderQueue.Transparent;
            if (sea)
            {
                m.SetColor("_Shallow", Hex("#5fd6d0")); m.SetColor("_Mid", Hex("#2a9fc2")); m.SetColor("_Deep", Hex("#1d5f9e"));
                m.SetFloat("_DeepDepth", 40f); m.SetFloat("_FoamWidth", 3.5f); m.SetFloat("_Ripple", 30f);
                m.SetFloat("_FlowOn", 0f); m.SetFloat("_ShallowAlpha", 0.35f);
            }
            else
            {
                m.SetColor("_Shallow", Hex("#7fe6d6")); m.SetColor("_Mid", Hex("#33bfc8")); m.SetColor("_Deep", Hex("#1f8aa8"));
                // the river is only 3 m deep: it reaches the middle tone, and the lakes (25 m) the deep one
                m.SetFloat("_DeepDepth", 6f); m.SetFloat("_FoamWidth", 1.5f); m.SetFloat("_Ripple", 14f);
                m.SetFloat("_FlowOn", 1f); m.SetFloat("_ShallowAlpha", 0.55f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The buildings (chalets, church, viaduct stone) on the aircraft's toon shader, which inks their outline:
        /// the full-screen ink skips them (a house in a field is too small a depth jump), so they ink themselves.</summary>
        public static void Building(Material m)
        {
            var toon = TestWorldBuilder.Toon;
            if (toon == null || m == null) return;
            m.shader = toon;
            m.SetFloat("_OutlineWidth", 1.8f);
            m.SetFloat("_OutlineNear", 120f);    // full width out to 120 m, then thinning to a third
            m.SetFloat("_GlintStrength", 0.3f);
            m.SetFloat("_RimStrength", 0.25f);
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// The ink on the land: URP's Full Screen Pass feature on the renderer, before the transparent things (so smoke and
        /// glass cover it), reading the depth and testing the stencil (what inks itself is marked there). The depth is
        /// copied after the opaque things for it. Turn the "Ink" feature off on OODA_Renderer to see the land without it.
        /// </summary>
        public static void EnsureInk(UniversalRenderPipelineAsset urp)
        {
            var shader = Shader.Find("Ooda/Ink");
            if (shader == null) { Debug.LogWarning("OODA: no Ooda/Ink shader; no ink on the land."); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(InkMatPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, InkMatPath); }
            mat.shader = shader;

            var uso = new SerializedObject(urp);
            var list = uso.FindProperty("m_RendererDataList");
            var data = list != null && list.arraySize > 0 ? list.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData : null;
            if (data == null) { Debug.LogWarning("OODA: the URP asset has no Universal renderer; no ink on the land."); return; }

            // the renderer was made in code, without URP's post-processing resources: with none, no camera can grade,
            // bloom or tone-map whatever its settings say (Scripts/Fx/ToonLook.cs needs them)
            if (data.postProcessData == null)
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");

            var feat = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f != null && f.name == "Ink");
            var so = new SerializedObject(data);
            if (feat == null)
            {
                feat = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feat.name = "Ink";
                AssetDatabase.AddObjectToAsset(feat, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out string _, out long id);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feat;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            }
            var copy = so.FindProperty("m_CopyDepthMode");
            if (copy != null) copy.intValue = 0;   // after the opaque things, where the ink reads it
            so.ApplyModifiedPropertiesWithoutUndo();

            feat.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            feat.fetchColorBuffer = false;          // it blends over the picture, it needn't read it
            feat.bindDepthStencilAttachment = true; // for the stencil test
            feat.requirements = ScriptableRenderPassInput.Depth;
            feat.passMaterial = mat;
            feat.passIndex = 0;
            feat.SetActive(true);
            EditorUtility.SetDirty(feat);
            EditorUtility.SetDirty(data);
            Debug.Log("OODA: ink on the land: the Ink full-screen pass is on the renderer (depth copied after opaques).");
        }
    }
}
