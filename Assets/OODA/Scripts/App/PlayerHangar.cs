using System;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.App
{
    /// <summary>
    /// The player's own plane, pilot and paint, kept between runs (PlayerPrefs), and the rank their record has earned
    /// (Turn/Core/Hangar.cs holds the rules). The hangar on the title screen changes them; the squadron briefing's lead
    /// and the battle's own plane fly them. The command-line switch -unlockall opens everything, for testing.
    /// </summary>
    public static class PlayerHangar
    {
        const string CraftKey = "Hangar.Craft", PilotKey = "Hangar.Pilot", PaintKey = "Hangar.Paint.", SeenRankKey = "Hangar.SeenRank";

        /// <summary>-unlockall on the command line: every plane, pilot and paint open, whatever the record.</summary>
        public static bool UnlockAll => unlockAll ??= Array.IndexOf(Environment.GetCommandLineArgs(), "-unlockall") >= 0;
        static bool? unlockAll;

        /// <summary>Experience from the record: fights won, drawn and lost, and lessons finished.</summary>
        public static int Xp => Hangar.Xp(Progress.Wins, Progress.Draws, Progress.Losses, Progress.LessonsDone);

        /// <summary>The rank earned (a number into Hangar.Ranks); the top one with -unlockall.</summary>
        public static int Rank => UnlockAll ? Hangar.Ranks.Length - 1 : Hangar.RankOf(Xp);

        /// <summary>True once the player has picked a plane in the hangar (until then the briefing's lead is theirs).</summary>
        public static bool HasCraft => PlayerPrefs.HasKey(CraftKey);

        /// <summary>The player's plane: the one picked here if it's still unlocked, else the P-51.</summary>
        public static Craft Craft
        {
            get
            {
                int v = PlayerPrefs.GetInt(CraftKey, (int)Craft.Mustang);
                var c = Enum.IsDefined(typeof(Craft), v) ? (Craft)v : Craft.Mustang;
                return Hangar.Unlocked(c, Rank) ? c : Craft.Mustang;
            }
            set { if (Hangar.Unlocked(value, Rank)) { PlayerPrefs.SetInt(CraftKey, (int)value); PlayerPrefs.Save(); } }
        }

        /// <summary>The player's pilot (Usual: the type's own).</summary>
        public static PilotKind Pilot
        {
            get
            {
                int v = PlayerPrefs.GetInt(PilotKey, (int)PilotKind.Usual);
                var p = Enum.IsDefined(typeof(PilotKind), v) ? (PilotKind)v : PilotKind.Usual;
                return Hangar.Unlocked(p, Rank) ? p : PilotKind.Usual;
            }
            set { if (Hangar.Unlocked(value, Rank)) { PlayerPrefs.SetInt(PilotKey, (int)value); PlayerPrefs.Save(); } }
        }

        /// <summary>The paint the player put on a type (each type keeps its own), with anything not yet earned taken off.
        /// A type never painted comes as the factory made it.</summary>
        public static PaintScheme PaintFor(Craft c) => Hangar.Allowed(PaintScheme.FromText(PlayerPrefs.GetString(PaintKey + c, "")), Rank);

        public static void SetPaint(Craft c, PaintScheme s)
        {
            PlayerPrefs.SetString(PaintKey + c, Hangar.Allowed(s, Rank).ToText());
            PlayerPrefs.Save();
        }

        /// <summary>How many stars the Kill Marks nose art paints: one for each fight won.</summary>
        public static int KillMarks => Mathf.Min(Progress.Wins, Hangar.MaxKillMarks);

        /// <summary>True when the player has climbed a rank since they last opened the hangar (the title shows it).</summary>
        public static bool NewRank => Rank > PlayerPrefs.GetInt(SeenRankKey, 0);

        /// <summary>The hangar was opened: the new rank has been seen.</summary>
        public static void RankSeen()
        {
            PlayerPrefs.SetInt(SeenRankKey, Rank);
            PlayerPrefs.Save();
        }
    }
}
