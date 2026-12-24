// Checks of the hangar's rules without Unity (see Turn/Core/Hangar.cs): the rank ladder climbs, experience from the record
// lands on the right rank, every aircraft and pilot unlocks at a rank on the ladder (and the start has at least three
// planes and the usual pilots), the next-rank line names what it brings, paint schemes survive a save and read back from
// old, short or damaged lines, and Allowed takes back paint the rank hasn't earned.
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    static int Main()
    {
        Console.WriteLine("The rank ladder");
        for (int i = 1; i < Hangar.Ranks.Length; i++)
            Check(Hangar.Ranks[i].xp > Hangar.Ranks[i - 1].xp, $"{Hangar.Ranks[i].name} ({Hangar.Ranks[i].xp} XP) takes more than {Hangar.Ranks[i - 1].name}");
        Check(Hangar.Ranks[0].xp == 0, "a new player starts at the first rank");
        Check(Hangar.RankOf(0) == 0 && Hangar.RankOf(149) == 0 && Hangar.RankOf(150) == 1, "150 XP makes Pilot Officer, 149 doesn't");
        Check(Hangar.RankOf(int.MaxValue / 2) == Hangar.Ranks.Length - 1, "the top rank caps the ladder");
        Check(Hangar.Xp(1, 0, 0, 1) == 150, "a win and a lesson make the first rank up");
        Check(Hangar.Xp(-3, 0, 0, 0) == 0, "a negative count gives nothing");
        Check(Math.Abs(Hangar.RankProgress(275) - 0.5) < 1e-9, "275 XP is halfway from Pilot Officer to Flying Officer");
        Check(Hangar.RankProgress(999999) == 1, "progress at the top is full");
        // how many fights to the top for a player who wins half and loses half, after the lessons
        int fights = 0;
        while (Hangar.RankOf(Hangar.Xp(fights / 2, 0, fights - fights / 2, 6)) < Hangar.Ranks.Length - 1) fights++;
        Console.WriteLine($"    a player winning half their fights reaches {Hangar.Ranks[^1].name} after {fights} fights");
        Check(fights > 30 && fights < 120, "the top takes more than 30 fights and fewer than 120");

        Console.WriteLine("Unlocks");
        var crafts = (Craft[])Enum.GetValues(typeof(Craft));
        foreach (var c in crafts)
            Check(Hangar.RankFor(c) >= 0 && Hangar.RankFor(c) < Hangar.Ranks.Length, $"{DogfightSetup.Name(c)} unlocks at {Hangar.Ranks[Hangar.RankFor(c)].name}");
        Check(crafts.Count(c => Hangar.Unlocked(c, 0)) >= 3, "at least three aircraft from the start");
        Check(Hangar.Unlocked(Craft.Mustang, 0), "the P-51 from the start (Quick 1 v 1 and the scene's own plane fly it)");
        Check(crafts.All(c => Hangar.Unlocked(c, Hangar.Ranks.Length - 1)), "everything unlocked at the top");
        foreach (PilotKind p in Enum.GetValues(typeof(PilotKind)))
            Check(Hangar.RankFor(p) < Hangar.Ranks.Length, $"the {DogfightSetup.Name(p)} unlocks at {Hangar.Ranks[Hangar.RankFor(p)].name}");
        Check(new[] { PilotKind.Usual, PilotKind.Tiger, PilotKind.Wolf, PilotKind.Fox, PilotKind.Bear }.All(p => Hangar.Unlocked(p, 0)), "every type's usual pilot from the start");
        foreach (Camo c in Enum.GetValues(typeof(Camo))) Check(Hangar.RankFor(c) < Hangar.Ranks.Length, $"{Hangar.Name(c)} paint unlocks at {Hangar.Ranks[Hangar.RankFor(c)].name}");
        for (int r = 0; r < Hangar.Ranks.Length - 1; r++)
        {
            string next = Hangar.NextUnlocks(r);
            Check(!string.IsNullOrEmpty(next), $"{Hangar.Ranks[r + 1].name} brings: {next}");
        }
        Check(Hangar.NextUnlocks(Hangar.Ranks.Length - 1) == null, "nothing after the top");

        Console.WriteLine("Paint schemes");
        var s = new PaintScheme { camo = Camo.Desert, nose = NoseStyle.Checkers, noseColour = 2, stripes = StripeStyle.BandAndTail, stripeColour = 5, invasion = InvasionStripes.Full, insignia = Insignia.RafRoundel, art = NoseArt.SharkMouth, artColour = 3 };
        Check(PaintScheme.FromText(s.ToText()).Equals(s), $"a scheme reads back from its save ({s.ToText()})");
        Check(PaintScheme.FromText("").IsFactory && PaintScheme.FromText(null).IsFactory, "no save is the factory paint");
        var shortSave = PaintScheme.FromText("4.2");
        Check(shortSave.camo == Camo.Desert && shortSave.nose == NoseStyle.Checkers && shortSave.invasion == InvasionStripes.None, "a short (older) save keeps what it has and leaves the rest off");
        var bad = PaintScheme.FromText("99.x.-1.3");
        Check(bad.camo == Camo.Factory && bad.nose == NoseStyle.None && bad.stripes == StripeStyle.BandAndTail, "out-of-range and garbled numbers fall back, good ones are kept");
        Check(PaintScheme.Factory.IsFactory && !s.IsFactory, "the factory paint paints nothing, a chosen scheme does");
        foreach (var c in crafts) Check(PaintScheme.FromText(Hangar.Wartime(c).ToText()).Equals(Hangar.Wartime(c)), $"{DogfightSetup.Name(c)}'s wartime scheme saves ({Hangar.Name(Hangar.Wartime(c).camo)}, {Hangar.Name(Hangar.Wartime(c).insignia)})");
        var earned = new PaintScheme { camo = Camo.NightBlack, art = NoseArt.Lightning, noseColour = 9, stripeColour = 8, artColour = 1 };
        var cadet = Hangar.Allowed(earned, 0);
        Check(cadet.camo == Camo.Factory && cadet.art == NoseArt.None && cadet.noseColour == 0 && cadet.stripeColour == 0 && cadet.artColour == 1, "a cadet's save loses the paint a cadet hasn't earned, keeps the rest");
        Check(Hangar.Allowed(earned, Hangar.Ranks.Length - 1).Equals(earned), "the top rank keeps it all");
        foreach (Camo c in Enum.GetValues(typeof(Camo)))
        {
            var l = Hangar.Look(c);
            bool inRange = new[] { l.top1, l.top2, l.under }.All(a => a.Length == 3 && a.All(v => v >= 0 && v <= 1)) && l.patchM > 0;
            Check(inRange, $"{Hangar.Name(c)}'s colours are in range");
        }

        Console.WriteLine(fails == 0 ? "All hangar checks pass." : $"{fails} hangar check(s) FAILED.");
        return fails;
    }
}
