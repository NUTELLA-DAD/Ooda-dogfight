using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The air hazards (balloon tethers, cable-car ropes, radio masts and their guys, the balloons) as plain shapes in feet,
    /// so the AI can steer round them when it plans off the main thread, where the physics colliders can't be asked.
    /// A path segment hits a wire if it passes within the wire's radius, and a balloon if it passes within its radius.
    /// </summary>
    public class WireSet
    {
        readonly List<Vec3d> a = new List<Vec3d>(), b = new List<Vec3d>();
        readonly List<double> r = new List<double>();
        readonly List<Vec3d> lo = new List<Vec3d>(), hi = new List<Vec3d>();   // each shape's bounding box, for a quick reject

        public int Count => a.Count + boxMid.Count;

        // solid boxes (a room's furniture in the Quest room mode: RoomArena), each turned any way: its middle, three unit axes and half sizes, feet
        readonly List<Vec3d> boxMid = new List<Vec3d>(), boxU = new List<Vec3d>(), boxV = new List<Vec3d>(), boxW = new List<Vec3d>(), boxHalf = new List<Vec3d>();
        readonly List<Vec3d> boxLo = new List<Vec3d>(), boxHi = new List<Vec3d>();

        /// <summary>A solid box: its middle, its three axes (unit, square to each other) and its half sizes along them, all in feet.</summary>
        public void AddBox(Vec3d mid, Vec3d u, Vec3d v, Vec3d w, Vec3d half)
        {
            boxMid.Add(mid); boxU.Add(u); boxV.Add(v); boxW.Add(w); boxHalf.Add(half);
            Vec3d e = new Vec3d(Math.Abs(u.x) * half.x + Math.Abs(v.x) * half.y + Math.Abs(w.x) * half.z,
                                Math.Abs(u.y) * half.x + Math.Abs(v.y) * half.y + Math.Abs(w.y) * half.z,
                                Math.Abs(u.z) * half.x + Math.Abs(v.z) * half.y + Math.Abs(w.z) * half.z);
            boxLo.Add(mid - e); boxHi.Add(mid + e);
        }

        /// <summary>A wire (or a balloon, as a zero-length wire) from p to q with this radius, all in feet.</summary>
        public void Add(Vec3d p, Vec3d q, double radiusFt)
        {
            a.Add(p); b.Add(q); r.Add(radiusFt);
            lo.Add(new Vec3d(Math.Min(p.x, q.x) - radiusFt, Math.Min(p.y, q.y) - radiusFt, Math.Min(p.z, q.z) - radiusFt));
            hi.Add(new Vec3d(Math.Max(p.x, q.x) + radiusFt, Math.Max(p.y, q.y) + radiusFt, Math.Max(p.z, q.z) + radiusFt));
        }

        /// <summary>True if the segment p0 to p1 (feet) passes through any shape.</summary>
        public bool Hit(Vec3d p0, Vec3d p1)
        {
            double minX = Math.Min(p0.x, p1.x), maxX = Math.Max(p0.x, p1.x);
            double minY = Math.Min(p0.y, p1.y), maxY = Math.Max(p0.y, p1.y);
            double minZ = Math.Min(p0.z, p1.z), maxZ = Math.Max(p0.z, p1.z);
            for (int k = 0; k < a.Count; k++)
            {
                if (maxX < lo[k].x || minX > hi[k].x || maxY < lo[k].y || minY > hi[k].y || maxZ < lo[k].z || minZ > hi[k].z) continue;
                if (SegmentDistanceSq(p0, p1, a[k], b[k]) <= r[k] * r[k]) return true;
            }
            for (int k = 0; k < boxMid.Count; k++)
            {
                if (maxX < boxLo[k].x || minX > boxHi[k].x || maxY < boxLo[k].y || minY > boxHi[k].y || maxZ < boxLo[k].z || minZ > boxHi[k].z) continue;
                if (SegmentHitsBox(p0, p1, k)) return true;
            }
            return false;
        }

        /// <summary>Whether the segment p0 to p1 passes through box k (the slab test in the box's own frame).</summary>
        bool SegmentHitsBox(Vec3d p0, Vec3d p1, int k)
        {
            Vec3d o = p0 - boxMid[k], d = p1 - p0;
            double t0 = 0, t1 = 1;
            for (int ax = 0; ax < 3; ax++)
            {
                Vec3d n = ax == 0 ? boxU[k] : ax == 1 ? boxV[k] : boxW[k];
                double h = ax == 0 ? boxHalf[k].x : ax == 1 ? boxHalf[k].y : boxHalf[k].z;
                double os = Vec3d.Dot(o, n), ds = Vec3d.Dot(d, n);
                if (Math.Abs(ds) < 1e-12) { if (os < -h || os > h) return false; continue; }
                double ta = (-h - os) / ds, tb = (h - os) / ds;
                if (ta > tb) { double tmp = ta; ta = tb; tb = tmp; }
                if (ta > t0) t0 = ta;
                if (tb < t1) t1 = tb;
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>The squared closest distance between segments p0-p1 and q0-q1.</summary>
        static double SegmentDistanceSq(Vec3d p0, Vec3d p1, Vec3d q0, Vec3d q1)
        {
            Vec3d d1 = p1 - p0, d2 = q1 - q0, w = p0 - q0;
            double aa = Vec3d.Dot(d1, d1), ee = Vec3d.Dot(d2, d2), ff = Vec3d.Dot(d2, w);
            double s, t;
            if (aa <= 1e-9 && ee <= 1e-9) return Vec3d.Dot(w, w);
            if (aa <= 1e-9) { s = 0; t = Clamp01(ff / ee); }
            else
            {
                double cc = Vec3d.Dot(d1, w);
                if (ee <= 1e-9) { t = 0; s = Clamp01(-cc / aa); }
                else
                {
                    double bb = Vec3d.Dot(d1, d2), denom = aa * ee - bb * bb;
                    s = denom > 1e-9 ? Clamp01((bb * ff - cc * ee) / denom) : 0;
                    t = (bb * s + ff) / ee;
                    if (t < 0) { t = 0; s = Clamp01(-cc / aa); }
                    else if (t > 1) { t = 1; s = Clamp01((bb - cc) / aa); }
                }
            }
            Vec3d gap = (p0 + d1 * s) - (q0 + d2 * t);
            return Vec3d.Dot(gap, gap);
        }

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
