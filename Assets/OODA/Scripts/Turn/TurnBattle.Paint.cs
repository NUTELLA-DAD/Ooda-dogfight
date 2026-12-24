using Ooda.App;
using Ooda.Flight;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The player's own plane wears the paint they picked for its type in the hangar (PlayerHangar, PaintJob): in the
    /// dogfight and the training, and on the P-51 they fly in the squadron raids. Not yet online (the paint isn't sent to
    /// the friend, and the seats are swapped there), and not on a Bomber Defense bomber. -factorypaint flies without it, for
    /// comparing.
    /// </summary>
    public partial class TurnBattle
    {
        static bool FactoryPaintOnly => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-factorypaint") >= 0;

        /// <summary>Paint aircraft 0 (the player's) with their scheme for its type. Called once its view is in place.</summary>
        void PaintPlayer()
        {
            if (views == null || views.Length == 0 || views[0] == null || Online || FactoryPaintOnly) return;
            if (battle.combat[0].manualTurret) return;   // a Bomber Defense bomber: its own paint
            Craft c = dogCraft != null && dogCraft.Length > 0 ? dogCraft[0] : Craft.Mustang;   // the raids' own plane is the scene's P-51
            PaintJob.Apply(views[0].gameObject, PlayerHangar.PaintFor(c), PlayerHangar.KillMarks);
        }
    }
}
