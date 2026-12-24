using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ooda.UI
{
    /// <summary>
    /// The first thing the game shows, in two cards, while the title loads behind them.
    /// <list type="number">
    /// <item>The studio card: the Lost Wingman Rejoin Co. logo on its own navy (<c>Resources/Logos/RejoinCo.png</c>).
    /// It fades in, holds, and fades out; any key, click or pad button cuts it short.</item>
    /// <item>The game card, the screen split in two: on the left half the OODA logo, Kenny's blue and red fighters
    /// chasing round their turn circles with the word OODA under them; on the right half the FURBALL logo
    /// (<c>Resources/Logos/FurballLogo.png</c>) with the game's name under it. It holds for at least
    /// <see cref="minSeconds"/> and until the title has loaded, then fades out over the title.</item>
    /// </list>
    /// It lives in <c>Scenes/Boot.unity</c> (made by OODA > Build Boot Screen, and by every Build Windows Game, which
    /// puts it first in the build). The planes are <c>Resources/Loading/PlaneBlue.png</c> and <c>PlaneRed.png</c>, nose
    /// up; the circles' fading trails are drawn here. The logo pictures are rendered from their SVGs by
    /// <c>Tools~/ArtPipeline/logos/render.js</c>. Start the game with <c>-nologos</c> to skip the studio card.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [Tooltip("The scene to load behind the logos.")]
        public string nextScene = "Title";
        [Header("Studio card (Lost Wingman Rejoin Co.)")]
        [Tooltip("Seconds for the studio logo to fade in, and again to fade out.")]
        public float studioFadeSeconds = 0.6f;
        [Tooltip("Seconds the studio logo holds at full strength.")]
        public float studioHoldSeconds = 2f;
        [Header("Game card (OODA and FURBALL)")]
        [Tooltip("Seconds for the game card to fade in from the studio card.")]
        public float gameFadeInSeconds = 0.5f;
        [Tooltip("The shortest time the game card shows, seconds, so a quick load doesn't just flash it.")]
        public float minSeconds = 2.5f;
        [Tooltip("Seconds for one lap of the circle.")]
        public float lapSeconds = 2.4f;
        [Tooltip("Seconds to fade out over the title.")]
        public float fadeSeconds = 0.5f;

        static readonly Color Navy = new Color32(5, 19, 64, 255);          // the game card's ground
        static readonly Color StudioNavy = new Color32(6, 44, 73, 255);    // Rejoin Co.'s navy, #062c49 on its canvas
        static readonly Color Blue = new Color32(0, 196, 240, 255);
        static readonly Color Red = new Color32(242, 104, 84, 255);
        static readonly Color Cream = new Color(1f, 0.97f, 0.9f);           // the words under the two logos

        // Sizes as fractions of the screen, so the cards look the same at any resolution
        const float StudioWidth = 0.5f;          // the studio logo's width, of the screen's width
        const float StudioMaxHeight = 0.45f;     // ...but never taller than this, of the screen's height
        const float CircleRadius = 0.085f;       // one turn circle's radius, of the screen's width (two sit in a half)
        const float CircleRadiusMax = 0.2f;      // ...but never more than this, of the screen's height
        const float LogoRowY = 0.46f;            // the logos' centres, of the screen's height from the top

        Texture2D planeBlue, planeRed, studioLogo, furballLogo, trail, fill;
        GUIStyle nameStyle;
        float spin;
        float studio;        // the studio card's strength, 0 to 1
        float game;          // the game card's strength over the studio card, 0 to 1
        float alpha = 1f;    // the whole screen's strength, falling to 0 as it fades out over the title
        bool skip;           // a key or click asked to cut the studio card short

        void Awake()
        {
            DontDestroyOnLoad(gameObject);   // stays drawn over the title while it fades in
            planeBlue = Resources.Load<Texture2D>("Loading/PlaneBlue");
            planeRed = Resources.Load<Texture2D>("Loading/PlaneRed");
            studioLogo = Resources.Load<Texture2D>("Logos/RejoinCo");
            furballLogo = Resources.Load<Texture2D>("Logos/FurballLogo");
            fill = new Texture2D(1, 1);
            fill.SetPixel(0, 0, Color.white);
            fill.Apply();
            trail = MakeTrail(512);
            if (studioLogo == null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nologos") >= 0)
                studioHoldSeconds = studioFadeSeconds = 0f;   // straight to the game card
        }

        IEnumerator Start()
        {
            yield return null;   // draw the first frame before the load starts taking the frames
            var op = SceneManager.LoadSceneAsync(nextScene);
            if (op == null) { Debug.LogWarning($"OODA: the loading screen can't find the scene {nextScene}."); Destroy(gameObject); yield break; }
            op.allowSceneActivation = false;

            // the studio card: in, hold, out (to the game card's navy); a key or click jumps to the fade out
            if (studioHoldSeconds > 0f)
            {
                for (float t = 0; t < studioFadeSeconds && !skip; t += Time.unscaledDeltaTime) { studio = t / studioFadeSeconds; yield return null; }
                studio = 1f;
                for (float t = 0; t < studioHoldSeconds && !skip; t += Time.unscaledDeltaTime) yield return null;
                float from = studio;
                for (float t = 0; t < studioFadeSeconds; t += Time.unscaledDeltaTime) { studio = from * (1f - t / studioFadeSeconds); yield return null; }
            }
            studio = 0f;

            // the game card: fade in, then hold until the title is ready and the shortest time has passed
            float shown = Time.realtimeSinceStartup;
            for (float t = 0; t < gameFadeInSeconds; t += Time.unscaledDeltaTime) { game = t / gameFadeInSeconds; yield return null; }
            game = 1f;
            while (op.progress < 0.9f || Time.realtimeSinceStartup - shown < minSeconds) yield return null;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            for (int i = 0; i < 3; i++) yield return null;   // let the title build its first frames under cover
            for (float t = 0; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                alpha = 1f - t / fadeSeconds;
                yield return null;
            }
            Destroy(gameObject);
        }

        void Update()
        {
            spin = (spin + Time.unscaledDeltaTime / Mathf.Max(0.1f, lapSeconds) * 360f) % 360f;
            if ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame)))
                skip = true;
        }

        void OnDestroy()
        {
            if (trail != null) Destroy(trail);
            if (fill != null) Destroy(fill);
        }

        void OnGUI()
        {
            GUI.depth = -1000;   // over the title's own GUI while fading
            float sw = Screen.width, sh = Screen.height;

            // the ground: the game card's navy, with the studio card's navy over it while that shows
            GUI.color = new Color(Navy.r, Navy.g, Navy.b, alpha);
            GUI.DrawTexture(new Rect(0, 0, sw, sh), fill);
            if (studio > 0f)
            {
                GUI.color = new Color(StudioNavy.r, StudioNavy.g, StudioNavy.b, alpha * Mathf.Clamp01(studio * 2f));
                GUI.DrawTexture(new Rect(0, 0, sw, sh), fill);
                DrawStudio(sw, sh, alpha * studio);
            }
            if (game > 0f) DrawGame(sw, sh, alpha * game);
            GUI.color = Color.white;
        }

        /// <summary>The Lost Wingman Rejoin Co. logo, centred, at <paramref name="a"/> strength.</summary>
        void DrawStudio(float sw, float sh, float a)
        {
            if (studioLogo == null) return;
            float aspect = (float)studioLogo.width / studioLogo.height;
            float w = Mathf.Min(sw * StudioWidth, sh * StudioMaxHeight * aspect), h = w / aspect;
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect((sw - w) / 2, (sh - h) / 2, w, h), studioLogo);
        }

        /// <summary>The OODA logo on the left half and the FURBALL logo on the right, each with its name under it.</summary>
        void DrawGame(float sw, float sh, float a)
        {
            // left half: two circles side by side, a hair apart, both flown clockwise, the planes half a lap apart
            float r = Mathf.Min(sw * CircleRadius, sh * CircleRadiusMax);
            float gap = r * 0.06f, cy = sh * LogoRowY;
            float leftX = sw * 0.25f, rightX = sw * 0.75f;
            var cBlue = new Vector2(leftX - r - gap / 2, cy);
            var cRed = new Vector2(leftX + r + gap / 2, cy);
            var keep = GUI.matrix;
            Circle(cBlue, r, spin + 135f, Blue, planeBlue, a);
            Circle(cRed, r, spin + 315f, Red, planeRed, a);
            GUI.matrix = keep;

            // right half: the FURBALL logo, as tall as the circles
            float size = r * 2.3f;
            if (furballLogo != null)
            {
                GUI.color = new Color(1, 1, 1, a);
                GUI.DrawTexture(new Rect(rightX - size / 2, cy - size / 2, size, size), furballLogo, ScaleMode.ScaleToFit);
            }

            // a faint line down the middle between the halves
            GUI.color = new Color(Cream.r, Cream.g, Cream.b, a * 0.18f);
            GUI.DrawTexture(new Rect(sw / 2 - 1, cy - size * 0.55f, 2, size * 1.1f), fill);

            // the names under both
            if (nameStyle == null)
            {
                nameStyle = BriefingStyle.Heading(GUI.skin.label, 48);
                nameStyle.alignment = TextAnchor.MiddleCenter;
            }
            nameStyle.fontSize = Mathf.RoundToInt(r * 0.28f);
            nameStyle.normal.textColor = Color.white;
            GUI.color = new Color(Cream.r, Cream.g, Cream.b, a);
            float nameY = cy + r * 1.35f, nameH = r * 0.4f;
            GUI.Label(new Rect(0, nameY, sw / 2, nameH), "OODA", nameStyle);
            GUI.Label(new Rect(sw / 2, nameY, sw / 2, nameH), TitleScreen.GameName.ToUpperInvariant(), nameStyle);
        }

        /// <summary>One circle: the trail fading back from the plane, and the plane on the rim heading clockwise.
        /// <paramref name="angle"/> is the plane's place, degrees clockwise from the top.</summary>
        void Circle(Vector2 centre, float r, float angle, Color tint, Texture2D plane, float a)
        {
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, centre);
            float ring = r * 1.0f + r * 0.05f;   // the trail texture's outer edge sits just outside the path
            GUI.color = new Color(tint.r, tint.g, tint.b, a);
            GUI.DrawTexture(new Rect(centre.x - ring, centre.y - ring, ring * 2, ring * 2), trail);
            if (plane != null)
            {
                var at = new Vector2(centre.x, centre.y - r);   // the top of the circle, in the rotated frame
                float size = r * 0.62f;
                GUIUtility.RotateAroundPivot(90f, at);           // nose along the path, clockwise
                GUI.color = new Color(1, 1, 1, a);
                GUI.DrawTexture(new Rect(at.x - size / 2, at.y - size / 2, size, size), plane);
            }
            GUI.matrix = keep;
        }

        /// <summary>A white ring, bright at the top (where the plane is) and fading away anticlockwise behind it, gone
        /// by about seven eighths of the way round. Tinted per side when drawn.</summary>
        static Texture2D MakeTrail(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float outer = n / 2f, path = outer / 1.05f, half = path * 0.045f;   // the ring's half width
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - outer, dy = y + 0.5f - outer;   // texture rows run bottom up: dy > 0 is the top
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01(half + 1f - Mathf.Abs(d - path));   // anti-aliased band
                    // angle clockwise from the top; the trail is behind (anticlockwise of) the plane
                    float a = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;   // -180..180, + is clockwise on screen
                    float behind = a <= 0 ? -a : 360f - a;           // 0 at the plane, growing back along the path
                    float k = Mathf.Clamp01(1f - behind / 315f);    // nothing ahead of the plane: that is 360 behind
                    byte b = (byte)Mathf.RoundToInt(255 * Mathf.Lerp(0.55f, 1f, k));
                    px[y * n + x] = new Color32(b, b, b, (byte)Mathf.RoundToInt(255 * edge * k * k));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
