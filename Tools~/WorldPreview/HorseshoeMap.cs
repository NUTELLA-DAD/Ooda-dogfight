using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ooda.Turn.Core;

namespace Ooda.EditorTools
{
    /// <summary>
    /// The new island from above, straight from the game's own ground (Turn/Core/Horseshoe.cs), and the checks that its parts
    /// are where the design wants them: dotnet run -c Release -- -horseshoe out.ppm. 24 m a pixel.
    /// </summary>
    static class HorseshoeMap
    {
        const int W = 2000, H = 1200;
        const double M = 24, X0 = -16000, Z1 = 14400;
        static int fails;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what); if (!ok) fails++; }

        static readonly (double r, double g, double b)[] Ink =
            { (58, 126, 70), (130, 184, 78), (178, 190, 84), (112, 162, 84), (84, 74, 78), (214, 122, 78), (230, 192, 122), (186, 172, 80) };

        public static int Draw(string path)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            var h = new double[H + 2, W + 2];
            Parallel.For(0, H + 2, j => { for (int i = 0; i < W + 2; i++) h[j, i] = Horseshoe.LandM(X0 + i * M, Z1 - j * M); });
            Console.WriteLine($"The horseshoe: {W * H / 1e6:F1} million points in {t0.ElapsedMilliseconds} ms");

            var img = new byte[W * H * 3];
            Parallel.For(0, H, j =>
            {
                var w = new double[Horseshoe.Kinds];
                for (int i = 0; i < W; i++)
                {
                    double x = X0 + i * M, z = Z1 - j * M, g = h[j, i], gx = (h[j, i + 1] - g) / M, gz = (g - h[j + 1, i]) / M;
                    (double r, double g, double b) c;
                    void Mix((double r, double g, double b) o, double t) { t = Math.Clamp(t, 0, 1); c = (c.r + (o.r - c.r) * t, c.g + (o.g - c.g) * t, c.b + (o.b - c.b) * t); }
                    if (g <= 0)
                    {
                        c = (92, 206, 212); Mix((44, 138, 190), -g / 30); Mix((34, 100, 158), (-g - 28) / 32);
                    }
                    else
                    {
                        Horseshoe.BiomesAt(x, z, w);
                        c = (0, 0, 0);
                        for (int k = 0; k < Horseshoe.Kinds; k++) c = (c.r + Ink[k].r * w[k], c.g + Ink[k].g * w[k], c.b + Ink[k].b * w[k]);
                        double dry = w[Horseshoe.Mesa] + w[Horseshoe.Desert], slope = Math.Sqrt(gx * gx + gz * gz);
                        double vr = Math.Sqrt((x - Horseshoe.VolcanoX) * (x - Horseshoe.VolcanoX) + (z - Horseshoe.VolcanoZ) * (z - Horseshoe.VolcanoZ));
                        double cone = Eastland.Smooth(4200, 3000, vr);
                        Mix((156, 150, 146), Math.Max(Eastland.Smooth(0.6, 1.0, slope), Eastland.Smooth(800, 1050, g)) * (1 - dry));
                        Mix((246, 250, 253), Eastland.Smooth(1150, 1350, g) * (1 - cone) * (1 - dry));
                        Mix((66, 56, 62), cone);
                        if (Horseshoe.CityR(x, z) < 1 && g < 40) Mix((((int)Math.Floor(x / 260)) + ((int)Math.Floor(z / 240))) % 2 == 0 ? (206, 198, 214) : (184, 178, 198), 0.95);
                        if (g < 5 && Horseshoe.InlandM(x, z) < 160) c = (243, 226, 174);
                        double lit = Math.Clamp((0.63 + (-gx * -0.55 + -gz * 0.55) * 1.5) / Math.Sqrt(1 + 2.25 * slope * slope) / 0.63, 0, 1);
                        c = (c.r * (0.42 + 0.65 * lit), c.g * (0.47 + 0.58 * lit), c.b * (0.70 + 0.30 * lit));
                        if (Horseshoe.LakeR(x, z) < 1 || Horseshoe.RiverDistanceM(x, z, out double water) < Horseshoe.RiverHalfM && g < water) c = (56, 195, 207);
                        if (Horseshoe.LavaDistanceM(x, z) < Horseshoe.LavaHalfM * 1.4 || vr < Horseshoe.CraterRadiusM * 0.85) c = (255, 128, 34);
                    }
                    int p = (j * W + i) * 3;
                    img[p] = (byte)Math.Clamp(c.r, 0, 255); img[p + 1] = (byte)Math.Clamp(c.g, 0, 255); img[p + 2] = (byte)Math.Clamp(c.b, 0, 255);
                }
            });
            using (var f = File.Create(path)) { f.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{W} {H}\n255\n")); f.Write(img); }
            Checks(h);
            return fails;
        }

        /// <summary>The colour of a piece of ground on the world map (0 to 1), before its light and shade.</summary>
        public static UnityEngine.Vector3 Colour(double x, double z, double g)
        {
            var w = new double[Horseshoe.Kinds];
            Horseshoe.BiomesAt(x, z, w);
            (double r, double g, double b) c = (0, 0, 0);
            for (int k = 0; k < Horseshoe.Kinds; k++) c = (c.r + Ink[k].r * w[k], c.g + Ink[k].g * w[k], c.b + Ink[k].b * w[k]);
            void Mix((double r, double g, double b) o, double t) { c = (c.r + (o.r - c.r) * t, c.g + (o.g - c.g) * t, c.b + (o.b - c.b) * t); }
            double dry = w[Horseshoe.Mesa] + w[Horseshoe.Desert];
            Mix((156, 150, 146), Eastland.Smooth(800, 1050, g) * (1 - dry));
            Mix((246, 250, 253), Eastland.Smooth(1350, 1600, g) * (1 - dry));
            Mix((66, 56, 62), Horseshoe.AshAt(x, z));
            if (g < 5 && Horseshoe.InlandM(x, z) < 160) c = (243, 226, 174);
            if (Horseshoe.LavaDistanceM(x, z) < Horseshoe.LavaHalfM * 1.4 || Island.InCrater(x, z)) c = (255, 128, 34);
            return new UnityEngine.Vector3((float)c.r, (float)c.g, (float)c.b) / 255f;
        }

        static void Checks(double[,] h)
        {
            double L(double x, double z) => Horseshoe.LandM(x, z);
            // the volcano is the top of everything
            double other = 0, ox = 0, oz = 0;
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
            {
                double x = X0 + i * M, z = Z1 - j * M, dx = x - Horseshoe.VolcanoX, dz = z - Horseshoe.VolcanoZ;
                if (dx * dx + dz * dz > 3500 * 3500 && h[j, i] > other) { other = h[j, i]; ox = x; oz = z; }
            }
            double rim = L(Horseshoe.VolcanoX + Horseshoe.CraterRadiusM + 20, Horseshoe.VolcanoZ);
            Check(rim > other + 600, $"the volcano's rim, {rim:F0} m, stands over every other peak (the next is {other:F0} m at ({ox:F0}, {oz:F0}))");
            // the lava only ever runs down, into the lagoon
            double was = double.MaxValue, worst = 0; double lowest = double.MaxValue;
            for (double z = Horseshoe.VolcanoZ - 700; z > 2500; z -= 100)
            {
                double best = double.MaxValue, at = 0;
                for (double x = 7000; x < 10000; x += 20) { double d = Horseshoe.LavaDistanceM(x, z); if (d < best) { best = d; at = L(x, z); } }
                worst = Math.Max(worst, at - was); was = at; lowest = Math.Min(lowest, at);
            }
            Check(worst < 25 && lowest < 0, $"the lava runs downhill to the lagoon (the most it climbs in 100 m is {worst:F0} m)");
            // the castle on its crag
            double top = L(Horseshoe.CastleX, Horseshoe.CastleZ), round = 0;
            for (int k = 0; k < 36; k++) for (double r = 120; r <= 400; r += 40) round = Math.Max(round, L(Horseshoe.CastleX + r * Math.Cos(k * Math.PI / 18), Horseshoe.CastleZ + r * Math.Sin(k * Math.PI / 18)));
            Check(top > round, $"the castle's crag, {top:F0} m, is the highest ground within 400 m (the next is {round:F0} m)");
            // the canyon: a deep slot all the way, its floor climbing gently to the castle
            double shallow = double.MaxValue; int n = 0, open = 0;
            for (int j = 0; j < H; j += 2) for (int i = 0; i < W; i += 2)
            {
                double x = X0 + i * M, z = Z1 - j * M;
                if (Horseshoe.CanyonDistanceM(x, z, out double floor) > 30 || Horseshoe.InlandM(x, z) < 900) continue;
                n++;
                double[] sides = Enumerable.Range(0, 16).Select(k => L(x + 420 * Math.Cos(k * Math.PI / 8), z + 420 * Math.Sin(k * Math.PI / 8))).OrderBy(v => v).ToArray();
                double deep = sides[8] - L(x, z); shallow = Math.Min(shallow, deep); if (deep < 150) open++;
            }
            Check(n > 100 && open < n / 10, $"the canyon run is a slot at least 150 m deep along {100 - 100.0 * open / n:F0} % of its way (at its shallowest {shallow:F0} m)");
            // the city: flat streets, mountains right behind
            double wall = 0; for (double x = Horseshoe.CityX - 5000; x < Horseshoe.CityX - 2500; x += 50) wall = Math.Max(wall, L(x, Horseshoe.CityZ));
            Check(L(Horseshoe.CityX + 600, Horseshoe.CityZ) < 25 && wall > 900, $"the city lies at {L(Horseshoe.CityX + 600, Horseshoe.CityZ):F0} m with peaks up to {wall:F0} m within 5 km of its middle");
            // the country's shares never jump: a step of 24 m changes no kind by more than a tenth
            double jump = 0; var a = new double[Horseshoe.Kinds]; var b = new double[Horseshoe.Kinds];
            for (double z = -11000; z < 12000; z += 170) for (double x = -8000; x < 25000; x += 170)
            { Horseshoe.BiomesAt(x, z, a); Horseshoe.BiomesAt(x + M, z, b); for (int k = 0; k < a.Length; k++) jump = Math.Max(jump, Math.Abs(a[k] - b[k])); }
            Check(jump < 0.1, $"one kind of country fades into the next (the fastest change is {jump * 100:F0} % in {M:F0} m)");
        }
    }
}
