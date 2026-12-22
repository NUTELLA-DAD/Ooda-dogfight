using UnityEngine;

namespace Ooda.App
{
    /// <summary>
    /// What the game remembers about the player between runs (PlayerPrefs): how far through training they are, whether
    /// they chose to skip it, and whether they like the help panel open. Nothing here changes a fight.
    /// </summary>
    public static class Progress
    {
        const string LessonsKey = "Training.LessonsDone", SkippedKey = "Training.Skipped", HelpKey = "Help.Open";

        /// <summary>How many training lessons have been finished, counting from the first without a gap (0: none yet).</summary>
        public static int LessonsDone => PlayerPrefs.GetInt(LessonsKey, 0);

        /// <summary>Lesson number lesson (0 the first) was finished.</summary>
        public static void LessonDone(int lesson)
        {
            if (lesson + 1 <= LessonsDone) return;
            PlayerPrefs.SetInt(LessonsKey, lesson + 1);
            PlayerPrefs.Save();
        }

        /// <summary>The player said no to training when first offered it: not asked again.</summary>
        public static bool SkippedTraining
        {
            get => PlayerPrefs.GetInt(SkippedKey, 0) != 0;
            set { PlayerPrefs.SetInt(SkippedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>A player who has neither flown a lesson nor declined: offer training before their first fight.</summary>
        public static bool OfferTraining => LessonsDone == 0 && !SkippedTraining;

        const string WinsKey = "Record.Wins", LossesKey = "Record.Losses", DrawsKey = "Record.Draws";
        public static int Wins => PlayerPrefs.GetInt(WinsKey, 0);
        public static int Losses => PlayerPrefs.GetInt(LossesKey, 0);
        public static int Draws => PlayerPrefs.GetInt(DrawsKey, 0);

        /// <summary>A fight ended: one more on the record.</summary>
        public static void FightFlown(bool won, bool draw)
        {
            string key = draw ? DrawsKey : won ? WinsKey : LossesKey;
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            PlayerPrefs.Save();
        }

        const string HudDetailKey = "Hud.Detail";

        /// <summary>The battle's top-left card shows its details (the bandit's speed and height, its damage): off until the
        /// player clicks the card, then as they left it.</summary>
        public static bool HudDetail
        {
            get => PlayerPrefs.GetInt(HudDetailKey, 0) != 0;
            set { PlayerPrefs.SetInt(HudDetailKey, value ? 1 : 0); }
        }

        /// <summary>The battle's help panel: closed until the player opens it, then as they left it.</summary>
        public static bool HelpOpen
        {
            get => PlayerPrefs.GetInt(HelpKey, 0) != 0;
            set { PlayerPrefs.SetInt(HelpKey, value ? 1 : 0); }
        }
    }
}
