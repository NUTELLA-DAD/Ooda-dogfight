using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// Where the nose can be at the end of the turn: for each direction around the nose (phi, 0 = the pilot's
    /// "up" (a pull), 90 = right wing, 180 = a push, measured in the aircraft's frame at the start of the
    /// turn) the furthest arrow the autopilot really gets the nose to by the end of turnSec at full power,
    /// found by flying it. The player's arrow is held inside this shell (the overpull band lies beyond it).
    ///
    /// The ring is where the nose arrives, not the most it swings: a turn flown flat out never eases off, and
    /// easing off to stop on an arrow costs some of that swing (the G takes time to come off), so an arrow on
    /// the old "most it swings" ring fell short of it. And the most it swings counted the nose sagging under
    /// gravity in any direction as reach toward the asked one. So each direction is flown to arrows further
    /// and further out until the nose no longer arrives on them, and the ring sits on the last that it does.
    /// </summary>
    public class Envelope
    {
        public const int Directions = 24;
        /// <summary>An arrow counts as reached when the nose ends this close to it (degrees), or within ArriveShare of its angle, whichever is more.</summary>
        public const double ArriveDeg = 2, ArriveShare = 0.06;
        /// <summary>Halvings of the search for each direction's ring: 5 finds it to 1/32 of the flat-out swing (a degree or two).</summary>
        public const int SearchSteps = 5;
        public Vec3d fwd, up, right;           // the start frame
        public double[] maxAngle = new double[Directions];   // radians from fwd
        public Vec3d[] rim = new Vec3d[Directions];          // the flight path actually reached flying to each ring point
        public double turnSec;

        /// <summary>
        /// Fly the shell. With arrive false only the flat-out swing is flown (about a sixth of the work): the AI pilots use
        /// that, since they judge every arrow they try by flying it anyway and only need directions to try.
        /// </summary>
        public static Envelope Compute(FlightModel start, double turnSec, bool arrive = true)
        {
            var e = new Envelope { fwd = start.Forward, up = start.Up, right = start.Right, turnSec = turnSec };
            int steps = (int)Math.Round(turnSec / Battle.StepSec);
            for (int k = 0; k < Directions; k++)
            {
                double phi = 2 * Math.PI * k / Directions;
                // First flat out toward the far side: the most the nose swings at all is the most the ring can be
                var m = start.Clone();
                Vec3d far = e.Direction(phi, 175 * Math.PI / 180);
                double most = 0;
                for (int s = 0; s < steps; s++)
                {
                    m.Step(AutoPilot.Controls(m, far, 1, true), Battle.StepSec);
                    most = Math.Max(most, Angle(e.fwd, m.Forward));
                }
                if (!arrive) { e.maxAngle[k] = most; e.rim[k] = m.Forward; continue; }
                // Then the furthest arrow toward phi that the nose really arrives on (by halving between 0 and the most)
                double lo = 0, hi = most;
                Vec3d loEnd = e.fwd;
                if (Arrives(e, start, phi, hi, steps, out Vec3d hiEnd)) { lo = hi; loEnd = hiEnd; }
                else
                    for (int it = 0; it < SearchSteps; it++)
                    {
                        double mid = 0.5 * (lo + hi);
                        if (Arrives(e, start, phi, mid, steps, out Vec3d end)) { lo = mid; loEnd = end; }
                        else hi = mid;
                    }
                e.maxAngle[k] = lo;
                e.rim[k] = lo > 0 ? loEnd : start.Forward;
            }
            return e;
        }

        /// <summary>Fly the autopilot to the arrow theta toward phi for the turn: does the nose end on it (and not departed)?</summary>
        static bool Arrives(Envelope e, FlightModel start, double phi, double theta, int steps, out Vec3d end)
        {
            var m = start.Clone();
            Vec3d aim = e.Direction(phi, theta);
            for (int s = 0; s < steps; s++) m.Step(AutoPilot.Controls(m, aim, 1, true), Battle.StepSec);
            end = m.Forward;
            double tol = Math.Max(ArriveDeg * Math.PI / 180, ArriveShare * theta);
            return !m.Departed && Angle(aim, end) <= tol;
        }

        /// <summary>The direction theta from the start nose, around it by phi.</summary>
        public Vec3d Direction(double phi, double theta)
        {
            Vec3d side = up * Math.Cos(phi) + right * Math.Sin(phi);
            return fwd * Math.Cos(theta) + side * Math.Sin(theta);
        }

        /// <summary>A direction's phi and theta in the start frame.</summary>
        public void Polar(Vec3d d, out double phi, out double theta)
        {
            d = d.Normalized;
            theta = Angle(fwd, d);
            phi = Math.Atan2(Vec3d.Dot(d, right), Vec3d.Dot(d, up));
            if (phi < 0) phi += 2 * Math.PI;
        }

        /// <summary>The most turn available toward phi, between the flown directions.</summary>
        public double MaxAngle(double phi)
        {
            double f = phi / (2 * Math.PI) * Directions;
            int i = ((int)Math.Floor(f) % Directions + Directions) % Directions;
            double u = f - Math.Floor(f);
            return maxAngle[i] * (1 - u) + maxAngle[(i + 1) % Directions] * u;
        }

        /// <summary>How far past the ring the arrow may go to overpull (radians beyond the ring).</summary>
        public const double OverpullRange = 25 * Math.PI / 180;

        /// <summary>The furthest the arrow may go toward phi: the ring plus the overpull band.</summary>
        public double OuterAngle(double phi) => Math.Min(Math.PI * 0.97, MaxAngle(phi) + OverpullRange);

        /// <summary>Hold a wanted direction inside the shell (or, allowing overpull, inside the outer band).</summary>
        public Vec3d Clamp(Vec3d d, bool allowOverpull = false)
        {
            Polar(d, out double phi, out double theta);
            double max = allowOverpull ? OuterAngle(phi) : MaxAngle(phi);
            return theta <= max ? d.Normalized : Direction(phi, max);
        }

        /// <summary>0 inside the ring, rising to 1 at the outer edge of the overpull band.</summary>
        public double Overpull(Vec3d d)
        {
            Polar(d, out double phi, out double theta);
            double max = MaxAngle(phi);
            return Math.Max(0, Math.Min(1, (theta - max) / Math.Max(1e-6, OuterAngle(phi) - max)));
        }

        public static double Angle(Vec3d a, Vec3d b) => Math.Acos(Math.Max(-1, Math.Min(1, Vec3d.Dot(a.Normalized, b.Normalized))));
    }
}
