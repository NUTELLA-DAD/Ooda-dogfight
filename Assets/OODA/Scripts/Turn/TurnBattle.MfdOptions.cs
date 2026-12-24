using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The gun screen's options page, on the Cloud Duel's lean screen (the OPT button under the glass): the chessboard
    /// grid on or off and its squares smaller or larger, the camera, and the main menu. With these here the lean screen
    /// has nothing in its corners: the CAM and MENU pills at the top right are not drawn while the gun screen is. (Esc
    /// still opens the menu and V still changes the camera.) A square is a weapon's reach across (the guns' reach
    /// to start with), or your tightest turn's radius; the enemy's cones are drawn whatever the grid does.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>How many sizes the grid's squares can be drawn at (see BoardGridFt).</summary>
        const int BoardGridSizes = 4;

        /// <summary>
        /// The grid's square, ft, and its name, at size step k, smallest first. The first is your tightest turn's radius
        /// at corner speed. The others are a weapon's reach, so counting squares to the enemy says what can reach it:
        /// the guns' best range, the guns' whole reach (the size it starts at), and the heat-seeker's reach from behind.
        /// </summary>
        double BoardGridFt(int k, out string name)
        {
            switch (k)
            {
                case 0: name = "YOUR TIGHTEST TURN"; BoardSizes(); return boardSquareFt;
                case 1: name = "GUNS BEST RANGE"; return 1500;
                case 2: name = "GUNS REACH"; return 3000;
                default: name = "IR REACH"; return Ooda.Turn.Core.Seeker.ReachFt(1.0);
            }
        }

        /// <summary>The options page is on the glass.</summary>
        bool mfdOptions;
        /// <summary>The grid's squares are not drawn (the cones still are).</summary>
        bool boardGridOff;
        /// <summary>Which size the grid is drawn at (BoardGridFt).</summary>
        int boardGridStep = 2;
        /// <summary>The frame the lean gun screen was last drawn in: while it is drawn, it has the camera and menu buttons.</summary>
        int mfdLeanFrame = -10;

        /// <summary>The gun screen has the camera and the menu just now, so the pills at the top right are left out.</summary>
        bool MfdHasMenu => HudControlsOn && Time.frameCount - mfdLeanFrame <= 1;

        /// <summary>The page, in v. Its buttons work while the turn plays too (the camera and the menu are wanted then).</summary>
        void MfdOptionsPage(Rect v)
        {
            var st = Derive(mfdText, "opt.row");
            st.alignment = TextAnchor.MiddleLeft; st.wordWrap = false;
            st.normal.textColor = MfdGreen;
            GUI.Label(new Rect(v.x, v.y, v.width, 14), "OPTIONS", st);
            // a button that is not stopped by the playout's lock, as the glass's other buttons are
            bool Press(Rect r, string text, bool enabled)
            {
                bool lockWas = controlsLocked; controlsLocked = false;
                bool hit = GlassButton(r, text, enabled) && !menuOpen;
                controlsLocked = lockWas;
                return hit;
            }
            float rowH = Mathf.Clamp((v.height - 18 - 12) / 3f, 16f, 26f), lw = 62f, x = v.x + lw, w = v.width - lw, y = v.y + 18;
            float third = (w - 8) / 3f;

            // the grid: on or off, and its squares smaller or larger
            double square = BoardGridFt(boardGridStep, out string squareName);
            st.normal.textColor = boardGridOff ? MfdDim : MfdGreen;
            GUI.Label(new Rect(v.x, y, lw, rowH), "GRID", st);
            if (Press(new Rect(x, y, third, rowH - 3), boardGridOff ? "OFF" : "ON", true)) boardGridOff = !boardGridOff;
            if (Press(new Rect(x + third + 4, y, third, rowH - 3), "SMALLER", !boardGridOff && boardGridStep > 0)) boardGridStep--;
            if (Press(new Rect(x + 2 * (third + 4), y, third, rowH - 3), "LARGER", !boardGridOff && boardGridStep < BoardGridSizes - 1)) boardGridStep++;
            y += rowH;
            st.normal.textColor = MfdDim;
            GUI.Label(new Rect(x, y - 3, w, 13), boardGridOff ? "" : $"1 SQUARE = {squareName}, {square:N0} FT", Derive(mfdSmall, "opt.note"));
            y += 12;

            // the camera, and the main menu
            st.normal.textColor = MfdGreen;
            GUI.Label(new Rect(v.x, y, lw, rowH), "CAMERA", st);
            if (view != null && Press(new Rect(x, y, w, rowH - 3), $"{view.focus}".ToUpperInvariant() + "  (V: NEXT)", true)) view.NextFocus();
            y += rowH;
            if (Press(new Rect(v.x, y, v.width, rowH - 3), "MAIN MENU  (ESC)", true)) OpenMenu(true);
        }
    }
}
