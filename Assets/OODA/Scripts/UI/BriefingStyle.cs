using UnityEngine;

namespace Ooda.UI
{
    /// <summary>
    /// Unified tactical aviation UI theme for every screen (Title, Online Lobby, Dogfight Setup, Loadouts,
    /// Mission Select, Pause Menu, Help, and In-Battle overlays): warm obsidian-olive glass panels, brushed brass
    /// beveled rims, crisp warm-cream typography, and aviation gold highlights matching the TurnBattle Chess HUD.
    /// Fonts: Share Tech Mono and Stardos Stencil (SIL Open Font License, Resources/Fonts).
    /// </summary>
    public static class BriefingStyle
    {
        /// <summary>Primary warm-cream body text color.</summary>
        public static readonly Color Green = new Color(0.93f, 0.90f, 0.80f);
        /// <summary>Bright ivory-gold highlight for headings and hovered/active controls.</summary>
        public static readonly Color BrightGreen = new Color(1.00f, 0.94f, 0.76f);
        /// <summary>Muted olive-sage secondary text color for captions and sub-labels.</summary>
        public static readonly Color DimGreen = new Color(0.70f, 0.73f, 0.65f);
        /// <summary>Aviation gold for selected options, titles, and primary badges.</summary>
        public static readonly Color Amber = new Color(0.98f, 0.78f, 0.22f);

        /// <summary>The text size for styles that don't set one.</summary>
        public const int DefaultSize = 13;

        static Font mono, stencil;
        static GUISkin skin;

        /// <summary>The monospaced body face.</summary>
        public static Font Mono => mono != null ? mono : mono = Resources.Load<Font>("Fonts/ShareTechMono-Regular");
        /// <summary>The stencil heading face.</summary>
        public static Font Stencil => stencil != null ? stencil : stencil = Resources.Load<Font>("Fonts/StardosStencil-Bold");

        /// <summary>Sets GUI.skin to the unified tactical skin. Only call it inside OnGUI.</summary>
        public static void Use()
        {
            if (skin == null) skin = Build(GUI.skin);
            GUI.skin = skin;
        }

        /// <summary>A heading style: the stencil face in bright aviation gold-ivory.</summary>
        public static GUIStyle Heading(GUIStyle from, int size)
        {
            var st = new GUIStyle(from) { font = Stencil, fontSize = size, fontStyle = FontStyle.Normal };
            st.normal.textColor = Amber;
            return st;
        }

        static GUISkin Build(GUISkin from)
        {
            var s = Object.Instantiate(from);
            s.name = "Briefing";
            s.hideFlags = HideFlags.HideAndDontSave;
            if (Mono != null) s.font = Mono;

            var panel = BevelPlate(new Color(0.09f, 0.11f, 0.08f, 0.90f), new Color(0.66f, 0.60f, 0.42f, 0.78f), new Color(0.24f, 0.27f, 0.19f, 0.45f));
            var off   = BevelPlate(new Color(0.14f, 0.17f, 0.12f, 0.94f), new Color(0.62f, 0.56f, 0.40f, 0.85f), new Color(0.30f, 0.34f, 0.24f, 0.50f));
            var over  = BevelPlate(new Color(0.22f, 0.25f, 0.16f, 0.97f), new Color(0.96f, 0.78f, 0.26f, 0.98f), new Color(0.45f, 0.42f, 0.25f, 0.60f));
            var down  = BevelPlate(new Color(0.28f, 0.23f, 0.10f, 1.00f), new Color(1.00f, 0.84f, 0.32f, 1.00f), new Color(0.62f, 0.50f, 0.18f, 0.75f));
            var field = BevelPlate(new Color(0.06f, 0.08f, 0.06f, 0.95f), new Color(0.55f, 0.50f, 0.36f, 0.85f), new Color(0.14f, 0.17f, 0.12f, 0.40f));
            var border = new RectOffset(4, 4, 4, 4);

            Tint(s.label, Green);
            Tint(s.box, Green);
            s.box.normal.background = panel;
            s.box.border = border;

            Tint(s.button, Green);
            s.button.normal.background = off;
            s.button.hover.background = s.button.focused.background = over;
            s.button.active.background = down;
            s.button.onNormal.background = down;
            s.button.onHover.background = s.button.onActive.background = down;
            s.button.border = border;
            s.button.hover.textColor = BrightGreen;
            s.button.active.textColor = Amber;
            s.button.onNormal.textColor = Amber;

            Tint(s.toggle, Green);
            Tint(s.textField, BrightGreen);
            s.textField.normal.background = field;
            s.textField.hover.background = over;
            s.textField.focused.background = over;
            s.textField.border = border;
            Tint(s.window, Green);

            foreach (var st in new[] { s.label, s.box, s.button, s.toggle, s.textField, s.window })
                if (st.fontSize == 0) st.fontSize = DefaultSize;
            return s;
        }

        static void Tint(GUIStyle st, Color c)
        {
            st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = c;
            st.onNormal.textColor = st.onHover.textColor = st.onActive.textColor = st.onFocused.textColor = c;
        }

        /// <summary>A 16x16 nine-sliced beveled plate with subtle vertical depth shading and notched corners.</summary>
        static Texture2D BevelPlate(Color fill, Color rim, Color topBevel)
        {
            const int N = 16;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool corner = (x == 0 || x == N - 1) && (y == 0 || y == N - 1);
                    bool edge = x == 0 || x == N - 1 || y == 0 || y == N - 1;
                    bool innerTop = y == N - 2 && x > 0 && x < N - 1;
                    Color c;
                    if (corner) c = Color.clear;
                    else if (edge) c = rim;
                    else if (innerTop) c = Color.Lerp(fill, topBevel, 0.7f);
                    else c = Color.Lerp(fill, Color.black, 0.16f * (1f - (float)y / N));
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }
    }
}
