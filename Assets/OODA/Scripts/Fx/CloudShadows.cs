using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// The clouds' shadows on the land, the trees and the water (Fx/ToonCloudShadow.hlsl): hands the shaders the island
    /// sky's own cloud volume, so each patch of shade lies under a cloud you can see and moves with it. ToonSky calls it
    /// when it makes, hides or drops the island's clouds. -nocloudshadow on the command line leaves the land evenly lit,
    /// for comparing.
    /// </summary>
    public static class CloudShadows
    {
        /// <summary>How much of the sunlight a cloud takes (0 to 1): enough to read from the air, never as dark as a mountain's own shade.</summary>
        public const float Strength = 0.62f;
        /// <summary>The heights (m) the volume is read at: just over the fair-weather clouds' flat bases, and in the body of the taller ones.</summary>
        public const float LowHeight = 2550f, HighHeight = 3250f;
        /// <summary>The cloud cover (0 to 1) that casts a shadow; less is the thin fringe, which lets the sun through.</summary>
        public const float Cover = 0.42f;

        static bool bound;

        static bool Off => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nocloudshadow") >= 0;

        /// <summary>The clouds to cast from: their volume and the box it fills, in world metres.</summary>
        public static void Bind(Texture field, Vector3 boxMin, Vector3 boxSize)
        {
            bound = field != null && !Off;
            if (bound)
            {
                Shader.SetGlobalTexture("_CloudShadowField", field);
                Shader.SetGlobalVector("_CloudShadowMin", boxMin);
                Shader.SetGlobalVector("_CloudShadowSize", boxSize);
            }
            Show(true);
        }

        /// <summary>Shadows on or off with the clouds that cast them.</summary>
        public static void Show(bool on) =>
            Shader.SetGlobalVector("_CloudShadowParams", new Vector4(on && bound ? Strength : 0f, LowHeight, HighHeight, Cover));

        /// <summary>Call before the volume is released: the shaders must not read it again.</summary>
        public static void Drop() { bound = false; Show(false); }
    }
}
