using System;
using System.Collections.Generic;

namespace Ooda.Turn.Core
{
    // ---------- the paint a player can put on their own plane ----------

    /// <summary>The whole-plane paint: the factory paint the model comes with, or one of the wartime schemes laid over it.
    /// New ones go on the end (the numbers are saved).</summary>
    public enum Camo { Factory, OliveDrab, NaturalMetal, RafDayFighter, Desert, LuftwaffeGrey, NavyBlue, Winter, Jungle, NightBlack, PacificTricolour }

    /// <summary>A coloured nose: the cowling and spinner in one colour, a checkerboard ring, or only the spinner.</summary>
    public enum NoseStyle { None, Solid, Checkers, SpinnerOnly }

    /// <summary>Unit stripes: a band round the fuselage, a coloured tail, both, or coloured wing tips.</summary>
    public enum StripeStyle { None, FuselageBand, TailTip, BandAndTail, WingTips }

    /// <summary>D-Day's black and white bands: round the wings and the rear fuselage (June 1944), or round the fuselage
    /// only (the later months, when the wings' were painted out).</summary>
    public enum InvasionStripes { None, Full, FuselageOnly }

    /// <summary>The national markings on the wings and the fuselage sides. Factory leaves the model's own.</summary>
    public enum Insignia { Factory, UsStar, RafRoundel, LuftwaffeCross, SovietStar, Hinomaru, FrenchRoundel }

    /// <summary>The picture on the nose. Kill marks paint a star for every fight the player has won (up to MaxKillMarks).</summary>
    public enum NoseArt { None, SharkMouth, Flames, Lightning, KillMarks }

    /// <summary>
    /// One plane's paint as the player picked it in the hangar: the scheme over the whole plane, and the markings on top
    /// of it (nose, stripes, invasion stripes, insignia, nose art), each colour a number in Hangar.Colours. Pure data; the
    /// game turns it into the shader's markings (Ooda.Flight.PaintJob). Saved as a short line of numbers (ToText), so a
    /// save from before a new option was added still reads, with the new option off.
    /// </summary>
    [Serializable]
    public struct PaintScheme : IEquatable<PaintScheme>
    {
        public Camo camo;
        public NoseStyle nose;
        public int noseColour;
        public StripeStyle stripes;
        public int stripeColour;
        public InvasionStripes invasion;
        public Insignia insignia;
        public NoseArt art;
        public int artColour;

        /// <summary>The plane as it comes from the factory: nothing painted over it.</summary>
        public static PaintScheme Factory => new PaintScheme { noseColour = 1, stripeColour = 0, artColour = 0 };

        /// <summary>True when nothing would be painted: the shader's markings can stay off.</summary>
        public bool IsFactory => camo == Camo.Factory && nose == NoseStyle.None && stripes == StripeStyle.None
                                 && invasion == InvasionStripes.None && insignia == Insignia.Factory && art == NoseArt.None;

        /// <summary>The scheme as a line of numbers, in the order of the fields ("3.2.1.0.0.1.2.4.0").</summary>
        public string ToText() => string.Join(".", new[] { (int)camo, (int)nose, noseColour, (int)stripes, stripeColour, (int)invasion, (int)insignia, (int)art, artColour });

        /// <summary>A scheme back from ToText. Anything missing or out of range falls back to the factory's choice, so an old
        /// or damaged save never breaks the hangar.</summary>
        public static PaintScheme FromText(string text)
        {
            var s = Factory;
            if (string.IsNullOrEmpty(text)) return s;
            var parts = text.Split('.');
            int At(int i, int fallback, int count)
            {
                if (i >= parts.Length || !int.TryParse(parts[i], out int v)) return fallback;
                return v >= 0 && v < count ? v : fallback;
            }
            s.camo = (Camo)At(0, 0, Hangar.Count<Camo>());
            s.nose = (NoseStyle)At(1, 0, Hangar.Count<NoseStyle>());
            s.noseColour = At(2, s.noseColour, Hangar.Colours.Length);
            s.stripes = (StripeStyle)At(3, 0, Hangar.Count<StripeStyle>());
            s.stripeColour = At(4, s.stripeColour, Hangar.Colours.Length);
            s.invasion = (InvasionStripes)At(5, 0, Hangar.Count<InvasionStripes>());
            s.insignia = (Insignia)At(6, 0, Hangar.Count<Insignia>());
            s.art = (NoseArt)At(7, 0, Hangar.Count<NoseArt>());
            s.artColour = At(8, s.artColour, Hangar.Colours.Length);
            return s;
        }

        public bool Equals(PaintScheme o) => ToText() == o.ToText();
        public override bool Equals(object o) => o is PaintScheme p && Equals(p);
        public override int GetHashCode() => ToText().GetHashCode();
    }

    /// <summary>
    /// The hangar's rules, with no Unity in them: the ranks a player climbs by flying, what each rank unlocks (aircraft,
    /// pilots and some of the paint), and the paint's colours and schemes. Every number that tunes it sits here.
    ///
    /// Experience comes from the record the game already keeps (Ooda.App.Progress): fights won, drawn and lost and
    /// training lessons finished, so a player who flew before the hangar existed starts with the rank they earned.
    /// A lost fight still counts for something, so a new player always moves on.
    /// </summary>
    public static class Hangar
    {
        // ---------- experience and rank ----------

        /// <summary>Experience for each fight won, drawn and lost, and for each training lesson finished.</summary>
        public const int XpWin = 100, XpDraw = 40, XpLoss = 25, XpLesson = 50;

        /// <summary>The most kill marks the nose has room for.</summary>
        public const int MaxKillMarks = 20;

        /// <summary>A rank: its name and the experience it takes.</summary>
        public readonly struct Rank
        {
            public readonly string name;
            public readonly int xp;
            public Rank(string name, int xp) { this.name = name; this.xp = xp; }
        }

        /// <summary>The ladder, lowest first. About two fights a rank at the start, eight or more near the top.</summary>
        public static readonly Rank[] Ranks =
        {
            new Rank("Cadet", 0),
            new Rank("Pilot Officer", 150),
            new Rank("Flying Officer", 400),
            new Rank("Flight Lieutenant", 750),
            new Rank("Squadron Leader", 1200),
            new Rank("Wing Commander", 1800),
            new Rank("Group Captain", 2600),
            new Rank("Air Commodore", 3600),
            new Rank("Ace", 5000),
        };

        /// <summary>Experience from the player's record.</summary>
        public static int Xp(int wins, int draws, int losses, int lessons) =>
            Math.Max(0, wins) * XpWin + Math.Max(0, draws) * XpDraw + Math.Max(0, losses) * XpLoss + Math.Max(0, lessons) * XpLesson;

        /// <summary>The rank (a number into Ranks) that much experience has earned.</summary>
        public static int RankOf(int xp)
        {
            int r = 0;
            for (int i = 0; i < Ranks.Length; i++) if (xp >= Ranks[i].xp) r = i;
            return r;
        }

        /// <summary>How far through the current rank toward the next (0 to 1; 1 at the top rank).</summary>
        public static double RankProgress(int xp)
        {
            int r = RankOf(xp);
            if (r >= Ranks.Length - 1) return 1;
            return (xp - Ranks[r].xp) / (double)(Ranks[r + 1].xp - Ranks[r].xp);
        }

        // ---------- what each rank unlocks ----------

        /// <summary>The rank each aircraft unlocks at, for the player's own plane: the three famous fighters from the start,
        /// the other piston fighters through the middle ranks, the Me 262 and then the radar jets at the top.</summary>
        public static int RankFor(Craft c) => c switch
        {
            Craft.Mustang or Craft.Spitfire or Craft.Hurricane => 0,
            Craft.Bf109 or Craft.Zero => 1,
            Craft.P47 or Craft.Yak3 => 2,
            Craft.Fw190 or Craft.Hellcat => 3,
            Craft.Corsair or Craft.P38 => 4,
            Craft.Me262 => 5,
            Craft.Phantom => 6,
            _ => 7,   // the F-15 and the Su-27
        };

        /// <summary>The rank each pilot unlocks at: most of the cast from the start, the odder ones earned.</summary>
        public static int RankFor(PilotKind p) => p switch
        {
            PilotKind.Lion or PilotKind.Penguin => 1,
            PilotKind.Koi => 2,
            PilotKind.Wizard => 3,
            PilotKind.Skeleton => 5,
            PilotKind.Spectre => 8,
            _ => 0,   // the type's usual pilot, the tiger, the wolf, the fox and the bear
        };

        /// <summary>The rank each whole-plane scheme unlocks at.</summary>
        public static int RankFor(Camo c) => c switch
        {
            Camo.Desert or Camo.LuftwaffeGrey => 1,
            Camo.NavyBlue or Camo.Winter => 2,
            Camo.Jungle or Camo.PacificTricolour => 3,
            Camo.NightBlack => 4,
            _ => 0,
        };

        /// <summary>The rank each piece of nose art unlocks at (kill marks from the start: they grow with the wins).</summary>
        public static int RankFor(NoseArt a) => a switch
        {
            NoseArt.SharkMouth => 1,
            NoseArt.Flames => 2,
            NoseArt.Lightning => 3,
            _ => 0,
        };

        /// <summary>A paint colour: its name, its colour (sRGB, 0 to 1), and the rank it unlocks at.</summary>
        public readonly struct Colour
        {
            public readonly string name;
            public readonly float r, g, b;
            public readonly int rank;
            public Colour(string name, float r, float g, float b, int rank = 0) { this.name = name; this.r = r; this.g = g; this.b = b; this.rank = rank; }
        }

        /// <summary>The colours for the nose, the stripes and the nose art: the squadron colours of the war, and two earned ones.</summary>
        public static readonly Colour[] Colours =
        {
            new Colour("Red", 0.78f, 0.12f, 0.10f),
            new Colour("Yellow", 0.96f, 0.78f, 0.12f),
            new Colour("Blue", 0.16f, 0.32f, 0.70f),
            new Colour("White", 0.93f, 0.93f, 0.90f),
            new Colour("Black", 0.06f, 0.06f, 0.07f),
            new Colour("Green", 0.20f, 0.52f, 0.22f),
            new Colour("Orange", 0.95f, 0.45f, 0.10f),
            new Colour("Sky", 0.62f, 0.78f, 0.68f),     // the RAF's "Sky" duck-egg green, for the fuselage band
            new Colour("Purple", 0.45f, 0.20f, 0.60f, 2),
            new Colour("Ace Gold", 0.95f, 0.72f, 0.22f, 8),
        };

        public static bool Unlocked(Craft c, int rank) => rank >= RankFor(c);
        public static bool Unlocked(PilotKind p, int rank) => rank >= RankFor(p);
        public static bool Unlocked(Camo c, int rank) => rank >= RankFor(c);
        public static bool Unlocked(NoseArt a, int rank) => rank >= RankFor(a);
        public static bool ColourUnlocked(int colour, int rank) => colour >= 0 && colour < Colours.Length && rank >= Colours[colour].rank;

        /// <summary>A scheme with anything the rank hasn't earned taken back to the factory's (or the first colour), so a save
        /// edited by hand, or one from a different rank ladder, never flies paint the player hasn't earned.</summary>
        public static PaintScheme Allowed(PaintScheme s, int rank)
        {
            if (!Unlocked(s.camo, rank)) s.camo = Camo.Factory;
            if (!Unlocked(s.art, rank)) s.art = NoseArt.None;
            if (!ColourUnlocked(s.noseColour, rank)) s.noseColour = 0;
            if (!ColourUnlocked(s.stripeColour, rank)) s.stripeColour = 0;
            if (!ColourUnlocked(s.artColour, rank)) s.artColour = 0;
            return s;
        }

        /// <summary>What the next rank brings, in a line for the hangar ("Bf 109, A6M Zero, the Lion, Desert"), or null at the top.</summary>
        public static string NextUnlocks(int rank)
        {
            int next = rank + 1;
            if (next >= Ranks.Length) return null;
            var names = new List<string>();
            foreach (Craft c in Enum.GetValues(typeof(Craft))) if (RankFor(c) == next) names.Add(DogfightSetup.Name(c));
            foreach (PilotKind p in Enum.GetValues(typeof(PilotKind))) if (p != PilotKind.Usual && RankFor(p) == next) names.Add("the " + DogfightSetup.Name(p));
            foreach (Camo c in Enum.GetValues(typeof(Camo))) if (RankFor(c) == next) names.Add(Name(c) + " paint");
            foreach (NoseArt a in Enum.GetValues(typeof(NoseArt))) if (RankFor(a) == next) names.Add(Name(a));
            foreach (var c in Colours) if (c.rank == next) names.Add(c.name);
            return names.Count == 0 ? "" : string.Join(", ", names);
        }

        // ---------- the paint's names and looks ----------

        public static string Name(Camo c) => c switch
        {
            Camo.Factory => "Factory",
            Camo.OliveDrab => "Olive Drab",
            Camo.NaturalMetal => "Bare Metal",
            Camo.RafDayFighter => "RAF Day Fighter",
            Camo.Desert => "Desert",
            Camo.LuftwaffeGrey => "Luftwaffe Greys",
            Camo.NavyBlue => "Navy Blue",
            Camo.Winter => "Winter White",
            Camo.Jungle => "Jungle",
            Camo.NightBlack => "Night Black",
            Camo.PacificTricolour => "Pacific Tricolour",
            _ => c.ToString(),
        };

        public static string Name(NoseStyle n) => n switch
        {
            NoseStyle.None => "None", NoseStyle.Solid => "Painted Nose", NoseStyle.Checkers => "Checkerboard", NoseStyle.SpinnerOnly => "Spinner Only", _ => n.ToString(),
        };

        public static string Name(StripeStyle s) => s switch
        {
            StripeStyle.None => "None", StripeStyle.FuselageBand => "Fuselage Band", StripeStyle.TailTip => "Coloured Tail",
            StripeStyle.BandAndTail => "Band and Tail", StripeStyle.WingTips => "Wing Tips", _ => s.ToString(),
        };

        public static string Name(InvasionStripes i) => i switch
        {
            InvasionStripes.None => "None", InvasionStripes.Full => "Wings and Fuselage", InvasionStripes.FuselageOnly => "Fuselage Only", _ => i.ToString(),
        };

        public static string Name(Insignia i) => i switch
        {
            Insignia.Factory => "Factory", Insignia.UsStar => "US Star and Bar", Insignia.RafRoundel => "RAF Roundel", Insignia.LuftwaffeCross => "Luftwaffe Cross",
            Insignia.SovietStar => "Soviet Red Star", Insignia.Hinomaru => "Hinomaru", Insignia.FrenchRoundel => "French Roundel", _ => i.ToString(),
        };

        public static string Name(NoseArt a) => a switch
        {
            NoseArt.None => "None", NoseArt.SharkMouth => "Shark Mouth", NoseArt.Flames => "Flames", NoseArt.Lightning => "Lightning Bolt", NoseArt.KillMarks => "Kill Marks", _ => a.ToString(),
        };

        /// <summary>How a scheme's colours are laid on: one colour; soft-edged blotches; hard-edged splinters; small mottled
        /// spots; or three tones by how the surface faces (dark on top, a middle tone on the sides, light beneath).</summary>
        public enum Pattern { Solid, Blotches, Splinter, Mottle, Tricolour }

        /// <summary>A whole-plane scheme's look: the pattern, its two upper colours and the underside's (sRGB, 0 to 1), how
        /// big its patches are (metres), and how metallic and glossy the paint is (0 to 1).</summary>
        public readonly struct CamoLook
        {
            public readonly Pattern pattern;
            public readonly float[] top1, top2, under;
            public readonly float patchM, metal, gloss;
            public CamoLook(Pattern pattern, float[] top1, float[] top2, float[] under, float patchM, float metal, float gloss)
            { this.pattern = pattern; this.top1 = top1; this.top2 = top2; this.under = under; this.patchM = patchM; this.metal = metal; this.gloss = gloss; }
        }

        static float[] C(float r, float g, float b) => new[] { r, g, b };

        // The colours are the wartime paint standards, read off published chips (FS 595 and the RAF, RLM and Japanese
        // equivalents) and lifted a little so they read on the toon shading.
        public static CamoLook Look(Camo c) => c switch
        {
            // USAAF Olive Drab 41 over Neutral Gray 43
            Camo.OliveDrab => new CamoLook(Pattern.Solid, C(0.34f, 0.34f, 0.21f), C(0.34f, 0.34f, 0.21f), C(0.55f, 0.56f, 0.55f), 2.5f, 0f, 0.25f),
            // polished aluminium, as the late P-51s flew
            Camo.NaturalMetal => new CamoLook(Pattern.Solid, C(0.80f, 0.81f, 0.83f), C(0.80f, 0.81f, 0.83f), C(0.80f, 0.81f, 0.83f), 2.5f, 0.9f, 0.78f),
            // RAF Dark Green and Ocean Grey over Medium Sea Grey
            Camo.RafDayFighter => new CamoLook(Pattern.Blotches, C(0.27f, 0.31f, 0.19f), C(0.46f, 0.48f, 0.50f), C(0.63f, 0.65f, 0.65f), 2.2f, 0f, 0.3f),
            // RAF Dark Earth and Middle Stone over Azure Blue
            Camo.Desert => new CamoLook(Pattern.Blotches, C(0.44f, 0.33f, 0.21f), C(0.69f, 0.57f, 0.35f), C(0.46f, 0.63f, 0.80f), 2.4f, 0f, 0.25f),
            // RLM 74 and 75 splinter over RLM 76
            Camo.LuftwaffeGrey => new CamoLook(Pattern.Splinter, C(0.33f, 0.36f, 0.38f), C(0.46f, 0.46f, 0.50f), C(0.70f, 0.76f, 0.80f), 1.8f, 0f, 0.3f),
            // US Navy Glossy Sea Blue all over
            Camo.NavyBlue => new CamoLook(Pattern.Solid, C(0.13f, 0.17f, 0.28f), C(0.13f, 0.17f, 0.28f), C(0.13f, 0.17f, 0.28f), 2.5f, 0.1f, 0.75f),
            // white distemper over the summer greys, worn
            Camo.Winter => new CamoLook(Pattern.Mottle, C(0.90f, 0.91f, 0.90f), C(0.55f, 0.58f, 0.57f), C(0.78f, 0.80f, 0.80f), 0.9f, 0f, 0.2f),
            // greens and brown over light grey, as in Burma and the Pacific islands
            Camo.Jungle => new CamoLook(Pattern.Blotches, C(0.29f, 0.36f, 0.20f), C(0.42f, 0.32f, 0.21f), C(0.60f, 0.62f, 0.58f), 2.0f, 0f, 0.25f),
            // RAF night fighter black, matt
            Camo.NightBlack => new CamoLook(Pattern.Solid, C(0.08f, 0.08f, 0.09f), C(0.08f, 0.08f, 0.09f), C(0.08f, 0.08f, 0.09f), 2.5f, 0f, 0.15f),
            // US Navy 1943: Sea Blue on top, Intermediate Blue on the sides, Insignia White beneath
            Camo.PacificTricolour => new CamoLook(Pattern.Tricolour, C(0.18f, 0.25f, 0.36f), C(0.34f, 0.44f, 0.56f), C(0.88f, 0.89f, 0.87f), 2.5f, 0f, 0.3f),
            _ => new CamoLook(Pattern.Solid, C(1, 1, 1), C(1, 1, 1), C(1, 1, 1), 2.5f, 0f, 0.3f),
        };

        /// <summary>A scheme each type flew in the war, for its "Wartime" button: the hangar starts each plane on it if the
        /// player has never painted that plane.</summary>
        public static PaintScheme Wartime(Craft c)
        {
            var s = PaintScheme.Factory;
            switch (c)
            {
                case Craft.Mustang: s.camo = Camo.NaturalMetal; s.nose = NoseStyle.Checkers; s.noseColour = 1; s.invasion = InvasionStripes.FuselageOnly; s.insignia = Insignia.UsStar; break;   // 357th FG style
                case Craft.P47: s.camo = Camo.OliveDrab; s.nose = NoseStyle.Solid; s.noseColour = 0; s.invasion = InvasionStripes.Full; s.insignia = Insignia.UsStar; break;   // 56th FG red nose on D-Day
                case Craft.P38: s.camo = Camo.NaturalMetal; s.nose = NoseStyle.Solid; s.noseColour = 4; s.insignia = Insignia.UsStar; break;
                case Craft.Spitfire: case Craft.Hurricane: s.camo = Camo.RafDayFighter; s.stripes = StripeStyle.FuselageBand; s.stripeColour = 7; s.insignia = Insignia.RafRoundel; s.nose = NoseStyle.SpinnerOnly; s.noseColour = 7; break;
                case Craft.Bf109: case Craft.Fw190: case Craft.Me262: s.camo = Camo.LuftwaffeGrey; s.nose = NoseStyle.SpinnerOnly; s.noseColour = 4; s.stripes = StripeStyle.FuselageBand; s.stripeColour = 1; s.insignia = Insignia.LuftwaffeCross; break;
                case Craft.Zero: s.insignia = Insignia.Hinomaru; s.nose = NoseStyle.Solid; s.noseColour = 4; break;
                case Craft.Yak3: s.insignia = Insignia.SovietStar; s.nose = NoseStyle.SpinnerOnly; s.noseColour = 0; break;
                case Craft.Corsair: case Craft.Hellcat: s.camo = Camo.PacificTricolour; s.insignia = Insignia.UsStar; break;
                case Craft.Su27: s.insignia = Insignia.SovietStar; break;
                default: s.insignia = Insignia.UsStar; break;
            }
            return s;
        }

        /// <summary>How many options an enum has.</summary>
        public static int Count<T>() where T : Enum => Enum.GetValues(typeof(T)).Length;
    }
}
