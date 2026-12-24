using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The chessboard under the Cloud Duel: a grid laid flat at your height whose squares are each one turn radius of your
    /// own aircraft at its corner speed (the speed where it turns quickest), so your best turn fits a 2 x 2 block of
    /// squares exactly. Your tightest circle at your speed now is drawn on it, left and right: at corner speed it fills
    /// the block; faster, it spills out past it; slower, it hardly shrinks (below corner the stall caps the G, so the
    /// radius stays about the same) but it takes longer to go round. The enemy's circles are drawn on the same squares,
    /// so who can turn inside whom reads straight off the board. Plain C#, feet and knots.
    /// </summary>
    public static class TurnGrid
    {
        /// <summary>Within this many knots of corner speed counts as "at corner" for the grid's colours.</summary>
        public const double CornerBandKt = 15;
        /// <summary>The slowest and fastest speeds the corner search tries, knots indicated.</summary>
        public const double SearchLoKias = 60, SearchHiKias = 700;

        /// <summary>The radius of the tightest level turn at this speed and height, ft (infinity when it can't pull past 1 G).</summary>
        public static double RadiusFt(AircraftNumbers n, double kias, double altFt, double liftFactor = 1)
        {
            double g = Math.Min(n.StallLimitG(kias) * liftFactor, n.maxG);
            if (g <= 1.0001) return double.PositiveInfinity;
            double v = Atmosphere.IasToTasKt(kias, altFt) / Atmosphere.FtpsToKt;   // ft/s
            return v * v / (Atmosphere.GFtps2 * Math.Sqrt(g * g - 1));
        }

        /// <summary>The turn rate of the tightest level turn at this speed and height, degrees a second.</summary>
        public static double RateDps(AircraftNumbers n, double kias, double altFt, double liftFactor = 1)
        {
            double g = Math.Min(n.StallLimitG(kias) * liftFactor, n.maxG);
            if (g <= 1.0001) return 0;
            double v = Atmosphere.IasToTasKt(kias, altFt) / Atmosphere.FtpsToKt;
            return Atmosphere.GFtps2 * Math.Sqrt(g * g - 1) / v * 180 / Math.PI;
        }

        /// <summary>The corner speed (knots indicated: the quickest turn) at this height, and the turn's radius there, ft.</summary>
        public static double CornerKias(AircraftNumbers n, double altFt, out double radiusFt)
        {
            double best = 0, bestKias = SearchLoKias;
            for (double k = SearchLoKias; k <= SearchHiKias; k += 1)
            {
                double r = RateDps(n, k, altFt);
                if (r > best + 1e-9) { best = r; bestKias = k; }
            }
            radiusFt = RadiusFt(n, bestKias, altFt);
            return bestKias;
        }

        /// <summary>The side of one square for this aircraft at this height, ft: its turn radius at corner speed.</summary>
        public static double SquareFt(AircraftNumbers n, double altFt)
        {
            CornerKias(n, altFt, out double r);
            return r;
        }

        /// <summary>Where you stand against corner speed.</summary>
        public enum Fit { Slow, Corner, Fast }

        public static Fit FitOf(double kias, double cornerKias) =>
            kias < cornerKias - CornerBandKt ? Fit.Slow : kias > cornerKias + CornerBandKt ? Fit.Fast : Fit.Corner;

        /// <summary>
        /// The centres of an aircraft's tightest level circles, left and right, flat at its height (ft), and their radius.
        /// The centres sit square to its track over the ground. False when it can't turn (too slow to pull past 1 G).
        /// </summary>
        public static bool Circles(FlightModel m, out Vec3d left, out Vec3d right, out double radiusFt)
        {
            left = right = m.state.pos;
            radiusFt = RadiusFt(m.numbers, m.Kias, m.AltFt, m.systems.LiftFactor);
            Vec3d v = m.state.vel;
            Vec3d h = new Vec3d(v.x, v.y, 0);
            double len = h.Length;
            if (double.IsInfinity(radiusFt) || len < 1)
            {
                Vec3d f = m.Forward; h = new Vec3d(f.x, f.y, 0); len = h.Length;
                if (double.IsInfinity(radiusFt) || len < 1e-6) return false;
            }
            h = h * (1 / len);
            Vec3d toLeft = new Vec3d(-h.y, h.x, 0);
            left = m.state.pos + toLeft * radiusFt;
            right = m.state.pos - toLeft * radiusFt;
            return true;
        }

        /// <summary>The square (column, row) a point falls in on a board of this square size, with a corner at the origin.</summary>
        public static (int col, int row) SquareOf(double xFt, double yFt, double squareFt) =>
            ((int)Math.Floor(xFt / squareFt), (int)Math.Floor(yFt / squareFt));
    }
}
