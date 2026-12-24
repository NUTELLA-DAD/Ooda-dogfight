using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The gun screen's systems page, on the Cloud Duel's lean screen: your aircraft seen from above, nose up, with each
    /// system's part of it in green while whole, yellow once damaged (it flies worse) and red once out. The engine is
    /// the nose, the fuel is the middle of the fuselage, the wings are the wings, and the flight controls are the tail
    /// and the ailerons at the wingtips. It takes the place of the row of ENG / FUEL / CTRL / WING lamps. The SYS
    /// button under the glass opens and shuts it; it opens by itself when something is newly damaged, so a hit is not
    /// missed while the glass shows the timeline, and SYS blinks in the damage's colour while the page is shut.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The systems page is on the glass.</summary>
        bool mfdSystems;
        /// <summary>How bad the damage was when last looked at (a damaged system counts 1, one that is out 2): a rise opens the page.</summary>
        int mfdSystemsWorst;

        /// <summary>The colour and the word for system k (0 engine, 1 fuel, 2 controls, 3 wings) on the glass, and how bad it is (0 whole, 1 damaged, 2 out).</summary>
        int MfdSystem(int k, out Color colour, out string word)
        {
            Color lamp = sysOk; word = LightNames[k];
            SystemLightState(k, ref lamp, ref word);
            int bad = lamp == sysOut ? 2 : lamp == sysHurt ? 1 : 0;
            colour = bad == 2 ? MfdRed : bad == 1 ? sysHurt : MfdGreen;
            return bad;
        }

        /// <summary>Looks at the damage each frame the glass is drawn: opens the page when it has got worse. Gives the worst state now (0, 1 or 2).</summary>
        int MfdSystemsWatch()
        {
            int sum = 0, worst = 0;
            for (int k = 0; k < 4; k++) { int b = MfdSystem(k, out _, out _); sum += b; if (b > worst) worst = b; }
            if (sum > mfdSystemsWorst) { mfdSystems = true; mfdOptions = false; }
            mfdSystemsWorst = sum;   // (a new fight starts whole, which brings this back down)
            return worst;
        }

        /// <summary>The page itself, in v: the silhouette on the left, the four systems by name and state on the right.</summary>
        void MfdSystemsPage(Rect v)
        {
            var colour = new Color[4]; var word = new string[4]; var bad = new int[4];
            for (int k = 0; k < 4; k++) bad[k] = MfdSystem(k, out colour[k], out word[k]);
            var st = Derive(mfdText, "sys.row");
            st.alignment = TextAnchor.MiddleLeft; st.wordWrap = false;
            st.normal.textColor = MfdGreen;
            GUI.Label(new Rect(v.x, v.y, v.width, 14), "SYSTEMS", st);

            // the silhouette, nose up, drawn to a unit that fits the room: 20 units long, 22 across the wings
            Rect a = new Rect(v.x, v.y + 16, v.width * 0.56f, v.height - 16);
            float u = Mathf.Min(a.height / 21f, a.width / 23f);
            Vector2 c = new Vector2(a.center.x, a.y + (a.height - 20 * u) / 2);
            void Part(float x, float y, float w, float h, Color col) => Fill(new Rect(c.x + x * u, c.y + y * u, w * u - 1, h * u - 1), col);
            Color eng = colour[0], fuel = colour[1], ctrl = colour[2], wing = colour[3];
            // the engine: the spinner and the nose
            Part(-0.5f, 0, 1, 1, eng); Part(-1.2f, 1, 2.4f, 4, eng);
            // the fuel: the fuselage's middle, between the wings
            Part(-1.2f, 5, 2.4f, 5, fuel);
            // the wings, tapering to the tips, and the fuselage behind them (which is the wings' colour too: the frame)
            Part(-11, 6, 9.8f, 2.2f, wing); Part(1.2f, 6, 9.8f, 2.2f, wing);
            Part(-7.5f, 8.2f, 6.3f, 1.3f, wing); Part(1.2f, 8.2f, 6.3f, 1.3f, wing);
            Part(-0.9f, 10, 1.8f, 6, wing);
            // the controls: the ailerons at the tips' trailing edge, the tailplane and the rudder
            Part(-11, 8.2f, 3.5f, 1.0f, ctrl); Part(7.5f, 8.2f, 3.5f, 1.0f, ctrl);
            Part(-4, 16, 8, 1.8f, ctrl); Part(-0.5f, 17.8f, 1, 2.2f, ctrl);

            // the four by name, each in its colour, with its state in a word
            float lx = a.xMax + 6, lh = Mathf.Min(22f, (v.height - 18) / 4f);
            for (int k = 0; k < 4; k++)
            {
                Rect r = new Rect(lx, v.y + 18 + k * lh, v.xMax - lx, lh);
                Fill(new Rect(r.x, r.y + lh / 2 - 4, 8, 8), colour[k]);
                st.normal.textColor = colour[k];
                GUI.Label(new Rect(r.x + 13, r.y, r.width - 13, lh), $"{word[k]}  {(bad[k] == 2 ? "OUT" : bad[k] == 1 ? "HIT" : "OK")}", st);
            }
        }
    }
}
