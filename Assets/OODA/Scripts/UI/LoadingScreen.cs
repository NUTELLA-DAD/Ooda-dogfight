using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Ooda.UI
{
    /// <summary>
    /// The first thing the game shows, in four cards, while the title loads behind them.
    /// <list type="number">
    /// <item>The studio card: the Lost Wingman Rejoin Co. film (<c>Resources/Logos/RejoinCo.mp4</c>), the four-ship
    /// flying in and rejoining into the logo, as on the Lost Wingman site.</item>
    /// <item>The game card (<c>Resources/Logos/OodaFurball.mp4</c>), the screen in two halves: on the left the red and
    /// blue planes loop into the OODA logo, with "Flight model and AI engine" under it, then on the right the red and
    /// blue planes turn round the cloud into the FURBALL! logo.</item>
    /// <item>The gameplay montage (<c>Resources/Logos/Montage.mp4</c>): thirty seconds of the after-action replay's best
    /// moments from AI fights, with the game's own sound over a music bed, made with film mode (TurnBattle.Film,
    /// <c>-film</c>). Any key, click or pad button ends it at once, and <c>-nomontage</c> leaves it out.</item>
    /// <item>The legal card: the copyright and trademark lines (<see cref="LegalLines"/>, placeholders for now). It
    /// holds for at least <see cref="legalSeconds"/> and until the title has loaded, then fades out over the title.</item>
    /// </list>
    /// All four are on the site's night navy. Any key, click or pad button jumps to the end of the logo film playing (and ends the montage). The logo films are made from the site by
    /// <c>Tools~/ArtPipeline/logos/film_logos.js</c>. The screen lives in <c>Scenes/Boot.unity</c> (made by
    /// OODA > Build Boot Screen, and by every Build Windows Game, which puts it first in the build). Start the game
    /// with <c>-nologos</c> to go straight to the legal card.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [Tooltip("The scene to load behind the logos.")]
        public string nextScene = "Title";
        [Tooltip("Seconds to cross-fade from one card to the next.")]
        public float crossSeconds = 0.4f;
        [Tooltip("The shortest time the legal card shows, seconds, so it can be read.")]
        public float legalSeconds = 3f;
        [Tooltip("Seconds to fade out over the title.")]
        public float fadeSeconds = 0.5f;

        /// <summary>The legal card's lines, top to bottom. Placeholders until the real wording is settled.</summary>
        public static readonly string[] LegalLines =
        {
            "© 2026 Lost Wingman Rejoin Co. All rights reserved.",
            "FURBALL! and OODA are trademarks of Lost Wingman Rejoin Co.",
            "Made with Unity. Unity is a trademark or registered trademark of Unity Technologies",
            "or its affiliates in the U.S. and elsewhere.",
            "All other trademarks are the property of their respective owners.",
            "This is a work of fiction. Any resemblance to real animals, pilots or squadrons is coincidental.",
        };

        static readonly Color Night = new Color32(5, 22, 42, 255);         // the site's night navy, #05162a: every card's ground
        static readonly Color LegalInk = new Color(0.96f, 0.97f, 1f);       // the legal card's words, on night
        const float LegalTextHeight = 0.024f;    // one legal line's letter size, of the screen's height

        VideoPlayer player;
        RenderTexture film;
        Texture2D fill;
        GUIStyle legalStyle;
        Color ground = Night;    // what shows behind and around the film
        float filmShown;         // the film's strength, 0 to 1
        float legal;             // the legal card's strength over the film, 0 to 1
        float alpha = 1f;        // the whole screen's strength, falling to 0 as it fades out over the title
        bool skip;               // a key or click asked to cut the film short

        void Awake()
        {
            DontDestroyOnLoad(gameObject);   // stays drawn over the title while it fades in
            fill = new Texture2D(1, 1);
            fill.SetPixel(0, 0, Color.white);
            fill.Apply();
            film = new RenderTexture(1920, 1080, 0) { name = "Logo film" };
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = film;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
        }

        IEnumerator Start()
        {
            yield return null;   // draw the first frame before the load starts taking the frames
            var op = SceneManager.LoadSceneAsync(nextScene);
            if (op == null) { Debug.LogWarning($"OODA: the loading screen can't find the scene {nextScene}."); Destroy(gameObject); yield break; }
            op.allowSceneActivation = false;

            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nologos") < 0)
            {
                yield return Play("Logos/RejoinCo", Night);
                yield return Play("Logos/OodaFurball", Night);
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nomontage") < 0)
                    yield return Play("Logos/Montage", Night, true);
            }

            // the legal card, over the last film (or the ground), until the title is ready and it has been readable
            float shown = Time.realtimeSinceStartup;
            for (float t = 0; t < crossSeconds; t += Time.unscaledDeltaTime) { legal = t / crossSeconds; yield return null; }
            legal = 1f;
            player.Stop();
            filmShown = 0f;
            skip = false;
            while (op.progress < 0.9f || Time.realtimeSinceStartup - shown < legalSeconds) yield return null;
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

        /// <summary>Plays one film from Resources to its end, or jumps to its last frame if a key cuts it short. A film
        /// already up fades out to the ground first, and this one fades in over it. A montage plays its sound (at the
        /// game's volume) and a key ends it at once rather than jumping to its last frame.</summary>
        IEnumerator Play(string clipPath, Color around, bool montage = false)
        {
            var clip = Resources.Load<VideoClip>(clipPath);
            if (clip == null) { Debug.LogWarning($"OODA: the loading screen can't find the film {clipPath}."); yield break; }
            for (float t = 0, from = filmShown; from > 0f && t < crossSeconds; t += Time.unscaledDeltaTime) { filmShown = from * (1f - t / crossSeconds); yield return null; }
            filmShown = 0f;
            player.clip = clip;
            player.audioOutputMode = montage && clip.audioTrackCount > 0 ? VideoAudioOutputMode.Direct : VideoAudioOutputMode.None;
            if (montage && clip.audioTrackCount > 0)
            {
                player.EnableAudioTrack(0, true);
                player.SetDirectAudioVolume(0, Ooda.Audio.GameAudio.Volume);
            }
            player.Prepare();
            for (float wait = 0; !player.isPrepared && wait < 5f; wait += Time.unscaledDeltaTime) yield return null;
            if (!player.isPrepared) { Debug.LogWarning($"OODA: the film {clipPath} would not start."); yield break; }
            player.Play();
            for (float wait = 0; player.frame < 1 && wait < 2f; wait += Time.unscaledDeltaTime) yield return null;   // the first picture is in the texture
            skip = false;
            ground = around;
            for (float t = 0; t < crossSeconds; t += Time.unscaledDeltaTime) { filmShown = t / crossSeconds; yield return null; }
            filmShown = 1f;
            long last = (long)clip.frameCount - 1;
            while (player.isPlaying && player.frame < last)
            {
                if (skip)
                {
                    skip = false;
                    if (montage) { player.Stop(); break; }   // straight on to the legal card
                    if (!player.canSetTime) break;
                    player.frame = last;   // straight to the finished logo
                    for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) yield return null;
                    break;
                }
                yield return null;
            }
            if (player.isPlaying) player.Pause();   // keep the last picture up while the next card comes
        }

        void Update()
        {
            if ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame)))
                skip = true;
        }

        void OnDestroy()
        {
            if (fill != null) Destroy(fill);
            if (film != null) { film.Release(); Destroy(film); }
        }

        void OnGUI()
        {
            GUI.depth = -1000;   // over the title's own GUI while fading
            float sw = Screen.width, sh = Screen.height;
            var screen = new Rect(0, 0, sw, sh);

            GUI.color = new Color(ground.r, ground.g, ground.b, alpha);
            GUI.DrawTexture(screen, fill);
            if (filmShown > 0f)
            {
                GUI.color = new Color(1, 1, 1, alpha * filmShown);
                GUI.DrawTexture(screen, film, ScaleMode.ScaleAndCrop, false);   // fills any screen shape, trimming the edges
            }
            if (legal > 0f) DrawLegal(sw, sh, alpha * legal);
            GUI.color = Color.white;
        }

        /// <summary>The legal card: the lines centred on night navy, at <paramref name="a"/> strength.</summary>
        void DrawLegal(float sw, float sh, float a)
        {
            GUI.color = new Color(Night.r, Night.g, Night.b, a);
            GUI.DrawTexture(new Rect(0, 0, sw, sh), fill);
            if (legalStyle == null)
            {
                legalStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                legalStyle.normal.textColor = Color.white;
            }
            legalStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(sh * LegalTextHeight));
            float line = legalStyle.fontSize * 1.7f, top = (sh - line * LegalLines.Length) / 2;
            GUI.color = new Color(LegalInk.r, LegalInk.g, LegalInk.b, a);
            for (int i = 0; i < LegalLines.Length; i++)
                GUI.Label(new Rect(sw * 0.08f, top + i * line, sw * 0.84f, line), LegalLines[i], legalStyle);
        }
    }
}
