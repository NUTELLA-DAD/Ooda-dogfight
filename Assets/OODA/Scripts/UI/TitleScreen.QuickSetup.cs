using System;
using Ooda.Turn;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.UI
{
    /// <summary>
    /// The title's streamlined main menu, in three parts. **Play** is a short list of the few things worth changing before
    /// a dogfight (how many planes each side has, what the enemy flies, the arena and how good the enemy pilots are), each
    /// stepped with left and right, over the big PLAY button. Play flies it by the Cloud Duel's rules: that is the game's
    /// normal play now (TurnBattle.CloudDuel). **Your Character** (work in progress) is the
    /// player's own plane, pilot and paint: it opens the hangar (HangarScreen). **Future Features** holds every other mode
    /// (training, the full squadron briefing, online, the raids, the jet test): they all still work from there, but they
    /// are kept off the main screen while the game is streamlined round the dogfight.
    /// </summary>
    public partial class TitleScreen
    {
        // ---------- the quick setup list ----------

        /// <summary>The rows of the quick setup list, top to bottom.</summary>
        enum QuickRow { Flight, Enemies, EnemyPlane, Arena, Skill }
        const int QuickRows = 5;
        static readonly string[] QuickRowNames = { "YOUR FLIGHT", "ENEMIES", "ENEMY PLANE", "ARENA", "ENEMY PILOTS" };

        /// <summary>The row the up and down keys are on; left and right change it.</summary>
        int quickRow;

        /// <summary>The enemy types the quick list steps through: every type, in the enum's order.</summary>
        static readonly Craft[] QuickEnemyCraft = (Craft[])Enum.GetValues(typeof(Craft));

        // the layout of the two cards, in the title's 1600 x 900 space
        const float CardW = 470, CardH = 330, CardGap = 36, RowH = 34, PlayH = 64;

        /// <summary>What a row shows now.</summary>
        static string QuickValue(QuickRow row)
        {
            var dog = DogfightSetupScreen.Chosen;
            switch (row)
            {
                case QuickRow.Flight: return dog.Ours == 1 ? "Just you" : $"You + {dog.Ours - 1} wingm{(dog.Ours == 2 ? "an" : "en")}";
                case QuickRow.Enemies: return dog.Theirs == 1 ? "1 bandit" : $"{dog.Theirs} bandits";
                case QuickRow.EnemyPlane: return dog.theirs.Length > 0 && Array.TrueForAll(dog.theirs, c => c == dog.theirs[0]) ? DogfightSetup.Name(dog.theirs[0]) : "Mixed";
                case QuickRow.Arena: return dog.randomArena ? "Random" : Arenas.Get(dog.arena).name;
                default: return SettingsPanel.EnemySkillName;
            }
        }

        /// <summary>Step a row's value one way or the other (dir is -1 or +1), and keep the setup for next time.</summary>
        static void QuickStep(QuickRow row, int dir)
        {
            var dog = DogfightSetupScreen.Chosen;
            switch (row)
            {
                case QuickRow.Flight: dog.ours = DogfightSetup.Resize(dog.ours, dog.Ours + dir); break;
                case QuickRow.Enemies: dog.theirs = DogfightSetup.Resize(dog.theirs, dog.Theirs + dir); break;
                case QuickRow.EnemyPlane:
                {
                    int i = Array.IndexOf(QuickEnemyCraft, dog.theirs[0]);
                    var c = QuickEnemyCraft[(i + dir + QuickEnemyCraft.Length) % QuickEnemyCraft.Length];
                    for (int k = 0; k < dog.theirs.Length; k++) dog.theirs[k] = c;   // the whole enemy flight flies the one type
                    break;
                }
                case QuickRow.Arena:
                {
                    // Random first, then every arena in order, round and round
                    int at = dog.randomArena ? -1 : dog.arena;
                    at += dir;
                    if (at >= Arenas.Count) at = -1;
                    if (at < -1) at = Arenas.Count - 1;
                    dog.randomArena = at < 0;
                    if (at >= 0) dog.arena = at;
                    break;
                }
                case QuickRow.Skill:
                {
                    int n = 3;   // Rookie, Regular, Ace (SettingsPanel)
                    SettingsPanel.EnemySkill = (SettingsPanel.EnemySkill + dir + n) % n;
                    return;   // kept by the settings, not the setup
                }
            }
            dog.FitPilots();
            dog.FitLoadouts();
            if (dog.customBoard) dog.FitBoard();
            DogfightSetupScreen.Save();
        }

        /// <summary>The quick list's keys: up and down pick a row, left and right change it.</summary>
        void QuickKeys(Keyboard kb, Gamepad pad)
        {
            if ((kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) || (pad != null && pad.dpad.up.wasPressedThisFrame)) quickRow = (quickRow + QuickRows - 1) % QuickRows;
            if ((kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) || (pad != null && pad.dpad.down.wasPressedThisFrame)) quickRow = (quickRow + 1) % QuickRows;
            if ((kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) || (pad != null && pad.dpad.left.wasPressedThisFrame)) QuickStep((QuickRow)quickRow, -1);
            if ((kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) || (pad != null && pad.dpad.right.wasPressedThisFrame)) QuickStep((QuickRow)quickRow, +1);
        }

        /// <summary>Play was pressed on the main menu (or Fly in the hangar): the battle about to load is the normal game.</summary>
        bool normalPlay;

        /// <summary>
        /// Play from the main menu: the game's normal play, the quick list's fight flown by the Cloud Duel's rules (missiles
        /// fired by hand, flares, guns that overheat, the turn-circle board: TurnBattle.CloudDuel, CloudDuel.Rules). Bomber
        /// Defense, if it was left on in the full briefing, is switched off here.
        /// </summary>
        void PlayFromMenu()
        {
            pick = 2;
            var dog = DogfightSetupScreen.Chosen;
            if (dog.bomberDefense) { dog.bomberDefense = false; DogfightSetupScreen.Save(); }
            normalPlay = true;
            Play();   // (if the training offer comes up first, its Skip comes back through Play with this still set)
        }

        // ---------- the main menu ----------

        GUIStyle cardHead, rowName, rowValue, rowValueOn, rowValueLeft, wip;

        void MainMenuGUI(float sw, float sh)
        {
            if (cardHead == null)
            {
                cardHead = new GUIStyle(sub) { fontSize = 24, fontStyle = FontStyle.Bold };
                rowName = new GUIStyle(hint) { alignment = TextAnchor.MiddleLeft, fontSize = 15 };
                rowValue = new GUIStyle(note) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
                rowValueOn = new GUIStyle(rowValue) { fontStyle = FontStyle.Bold };
                rowValueOn.normal.textColor = BriefingStyle.Amber;
                rowValueLeft = new GUIStyle(rowValue) { alignment = TextAnchor.MiddleLeft };
                wip = new GUIStyle(hint) { fontSize = 14, fontStyle = FontStyle.Bold };
                wip.normal.textColor = BriefingStyle.Amber;
            }

            float top = sh - 120 - CardH;
            float leftX = (sw - (2 * CardW + CardGap)) / 2, rightX = leftX + CardW + CardGap;

            // --- PLAY: the quick setup list over the big button ---
            var playCard = new Rect(leftX, top, CardW, CardH);
            GUI.Box(playCard, GUIContent.none);
            GUI.Box(playCard, GUIContent.none);
            GUI.Label(new Rect(playCard.x, playCard.y + 8, CardW, 30), "PLAY", cardHead);
            float ry = playCard.y + 44;
            for (int i = 0; i < QuickRows; i++)
            {
                var row = (QuickRow)i;
                bool on = i == quickRow;
                float rx = playCard.x + 18, rw = CardW - 36;
                GUI.Label(new Rect(rx, ry, 150, RowH), QuickRowNames[i], rowName);
                float vx = rx + 150, vw = rw - 150;
                if (GUI.Button(new Rect(vx, ry + 3, 30, RowH - 6), "◀", button)) { quickRow = i; QuickStep(row, -1); }
                if (GUI.Button(new Rect(vx + 32, ry, vw - 64, RowH), QuickValue(row), on ? rowValueOn : rowValue)) quickRow = i;
                if (GUI.Button(new Rect(vx + vw - 30, ry + 3, 30, RowH - 6), "▶", button)) { quickRow = i; QuickStep(row, +1); }
                ry += RowH;
            }
            if (GUI.Button(new Rect(playCard.x + 18, playCard.yMax - PlayH - 14, CardW - 36, PlayH), "PLAY", picked)) PlayFromMenu();

            // --- YOUR CHARACTER: the player's plane, pilot and rank, and the way into the hangar ---
            var charCard = new Rect(rightX, top, CardW, CardH);
            GUI.Box(charCard, GUIContent.none);
            GUI.Box(charCard, GUIContent.none);
            GUI.Label(new Rect(charCard.x, charCard.y + 8, CardW, 30), "YOUR CHARACTER", cardHead);
            GUI.Label(new Rect(charCard.x, charCard.y + 38, CardW, 20), "WORK IN PROGRESS", wip);
            int rank = Ooda.App.PlayerHangar.Rank;
            float cy = charCard.y + 70;
            void Line(string name, string value)
            {
                GUI.Label(new Rect(charCard.x + 24, cy, 130, RowH), name, rowName);
                GUI.Label(new Rect(charCard.x + 154, cy, CardW - 178, RowH), value, rowValueLeft);
                cy += RowH;
            }
            Line("AIRCRAFT", DogfightSetup.Name(Ooda.App.PlayerHangar.Craft));
            Line("PILOT", DogfightSetup.Name(Ooda.App.PlayerHangar.Pilot));
            Line("RANK", Hangar.Ranks[rank].name);
            Line("EXPERIENCE", rank >= Hangar.Ranks.Length - 1 ? $"{Ooda.App.PlayerHangar.Xp} XP (top rank)" : $"{Ooda.App.PlayerHangar.Xp} / {Hangar.Ranks[rank + 1].xp} XP");
            bool newRank = Ooda.App.PlayerHangar.NewRank;
            string open = newRank ? "LOADOUT  ★ New!" : "LOADOUT";
            if (GUI.Button(new Rect(charCard.x + 18, charCard.yMax - PlayH - 14, CardW - 36, PlayH), open, newRank ? picked : button)) OpenHangar();

            // --- under both: the way into everything else ---
            float ffW = 300;
            if (GUI.Button(new Rect((sw - ffW) / 2, top + CardH + 16, ffW, 42), "Future Features", button)) futureOpen = true;
            Shadowed(new Rect(0, top + CardH + 66, sw, 24), "Enter: play   ·   arrows: setup   ·   Y: your character   ·   F: future features", hint);
        }

        // ---------- Future Features: every other mode, still playable ----------

        bool futureOpen;

        void FutureGUI(float sw, float sh)
        {
            bool hasJet = Application.CanStreamedLevelBeLoaded(jetScene);
            int items = hasJet ? 6 : 5;
            float w = 620, h = 120 + items * 66 + 60, x = (sw - w) / 2, y = Mathf.Max(20, (sh - h) / 2);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Label(new Rect(x, y + 14, w, 36), "FUTURE FEATURES", sub);
            GUI.Label(new Rect(x, y + 50, w, 24), "Still being built. They all fly, but expect rough edges.", hint);
            float bx = x + 32, bw = w - 64, ry = y + 90;
            int lessons = Ooda.App.Progress.LessonsDone;
            string trainingNote = lessons == 0 ? $"{Tutorial.Count} short lessons on how a dogfight works"
                : lessons < Tutorial.Count ? $"On to lesson {lessons + 1} of {Tutorial.Count}" : "Every lesson done: fly them again from the top";
            bool Item(string label, string blurb)
            {
                bool hit = GUI.Button(new Rect(bx, ry, bw, 56), label + "\n" + blurb, button);
                ry += 66;
                return hit;
            }
            if (Item("Training (T)", trainingNote)) { futureOpen = false; PlayTutorial(); }
            if (Item("Full Squadron Briefing (C)", "Every plane and pilot, the start, the 3D chess board, Bomber Defense")) { futureOpen = false; Customize(); }
            if (Item("Online (O)", "A dogfight with a friend on another machine")) { futureOpen = false; OpenLobby(); }
            if (Item("Squadron Battle", SquadronNote)) { futureOpen = false; pick = 0; LoadBattle(); }
            if (Item("All-Out War", WarNote)) { futureOpen = false; pick = (int)TurnBattle.Mission.AllOutWar; LoadBattle(); }
            if (hasJet && Item("Jet Test (J)", "Free-flight F-4 Phantom sandbox with afterburner")) { futureOpen = false; PlayJet(); }
            if (GUI.Button(new Rect(x + (w - 200) / 2, y + h - 56, 200, 42), "Close (Esc)", picked)) futureOpen = false;
        }
    }
}
