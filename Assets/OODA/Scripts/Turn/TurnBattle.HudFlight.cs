using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The flight's pieces at the top of the screen (the roster of your aircraft, the orders bar under it with its
    /// formations, and the question when some of your aircraft have no plan) in the lean screen's look: thin green
    /// lines on the sky with no dark plates, the aircraft you are flying faintly filled. The painted cockpit's
    /// detailed view keeps its brass-edged cards. TurnBattle.Flight.cs draws both through these.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>How strongly the lean screen fills the piece that is picked (alpha).</summary>
        const float FlLitAlpha = 0.2f;

        /// <summary>The picked piece's colour (gold on a card, green on the lean screen).</summary>
        Color FlGold => DuelHudOn ? HudGreen : ChessGold;
        /// <summary>Plain words.</summary>
        Color FlCream => DuelHudOn ? HudGreen : ChessCream;
        /// <summary>Quiet words, and pieces that cannot be clicked.</summary>
        Color FlMuted => DuelHudOn ? HudDim : ChessMuted;
        /// <summary>Locked in, or ready.</summary>
        Color FlGreen => DuelHudOn ? HudGreen : ChessGreen;
        /// <summary>A card's edge.</summary>
        Color FlEdge => DuelHudOn ? HudDim : ChessPanelEdge;
        /// <summary>The fill of the picked piece: the card's own colour, or a faint green on the lean screen.</summary>
        Color FlLit(Color card) => DuelHudOn ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, FlLitAlpha) : card;

        /// <summary>A piece's background: a brass-edged card, or a thin green frame on the lean screen.</summary>
        void FlCard(Rect r)
        {
            if (DuelHudOn) HudFrame(r); else DrawChessCard(r);
        }
    }
}
