using System;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The gun screen's radar page on the Cloud Duel's lean display: a classic round scope seen from above. You are at
    /// the centre with your nose up the glass; the radar's cone (60 degrees either side of the nose) is marked, a line
    /// sweeps across it and back, and each enemy your radar has is a blip that is brightest under the sweep and fades
    /// as it moves away (one flying square across the beam drops off the scope, as it drops off the radar), with a short tick for where it is heading
    /// and a box round the one tracked (red once locked). Missiles in the air are small dots (yours white, theirs red).
    /// The rings are your weapons' reaches (guns, heat-seeker, radar missile), those that fit on the scope, so a blip
    /// inside a ring is in that weapon's range. The scope's own range steps out to keep the nearest enemy on it.
    /// The radar only runs with the radar missiles live; with it off the scope says so and shows no blips.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The sweep's time across the cone and back, in real seconds, and how dim a blip gets when the sweep is a whole cone away.</summary>
        const float PpiSweepSec = 3f, PpiBlipFloor = 0.3f;
        /// <summary>The ranges the scope can show to its edge, ft: it uses the smallest that holds the nearest enemy with room to spare.</summary>
        static readonly double[] PpiRangesFt = { 6000, 15000, 36000, 60000 };

        /// <summary>A ring of n dots round c (IMGUI has no circles), kept inside clip.</summary>
        static void MfdRing(Vector2 c, float radius, int n, Color col, Rect clip)
        {
            for (int k = 0; k < n; k++)
            {
                float a = 2 * Mathf.PI * k / n;
                var p = new Vector2(c.x + Mathf.Cos(a) * radius, c.y + Mathf.Sin(a) * radius);
                if (clip.Contains(p)) Fill(new Rect(p.x - 0.75f, p.y - 0.75f, 1.5f, 1.5f), col);
            }
        }

        /// <summary>The scope, in v.</summary>
        void MfdRadarPpi(Rect v)
        {
            // while the turn plays, everything is read from the turn's frames at this moment (as the boxes in the world are)
            bool playing = phase == Phase.Playing && last != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 0;
            int now = playing ? Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.frames[0].Length - 1) : 0;
            AircraftFrame At(int q) => playing && q < last.frames.Length && last.frames[q] != null ? last.frames[q][Mathf.Min(now, last.frames[q].Length - 1)] : default;
            Vec3d at0 = playing ? At(0).pos : battle.planes[0].state.pos;
            Vec3d nose = playing ? At(0).Nose : battle.planes[0].Forward;
            int track = playing ? At(0).radarTrack : battle.radarTrack[0];
            bool lockedNow = playing ? At(0).radarLocked : battle.Locked(0);
            Vec3d PosOf(int q) => playing ? At(q).pos : battle.planes[q].state.pos;
            Vec3d VelOf(int q) => playing ? At(q).vel : battle.planes[q].state.vel;
            bool on = RadarOnNow(0);
            var st = Derive(mfdText, "ppi.head");
            st.wordWrap = false; st.alignment = TextAnchor.MiddleLeft;
            st.normal.textColor = on ? MfdGreen : MfdDim;
            GUI.Label(new Rect(v.x, v.y, v.width, 14), on ? (lockedNow ? "RADAR  LOCK" : track >= 0 ? "RADAR  TRACKING" : "RADAR  SEARCH") : "RADAR OFF", st);

            // your heading on the level: up the glass. (Straight up or down, keep north up.)
            double fx = nose.x, fy = nose.y, fl = Math.Sqrt(fx * fx + fy * fy);
            if (fl < 1e-6) { fx = 0; fy = 1; } else { fx /= fl; fy /= fl; }

            // the scope's range: the smallest that holds the nearest enemy with a fifth to spare
            double nearest = double.PositiveInfinity;
            for (int j = 0; j < battle.Count; j++)
                if (battle.side[j] != battle.side[0] && !battle.Out(j)) nearest = Math.Min(nearest, (PosOf(j) - at0).Length);
            double reach = PpiRangesFt[PpiRangesFt.Length - 1];
            foreach (double r in PpiRangesFt) if (nearest * 1.2 <= r) { reach = r; break; }

            Rect plot = new Rect(v.x, v.y + 16, v.width, v.height - 16);
            var c = plot.center;
            float rad = Mathf.Min(plot.width, plot.height) / 2 - 2;
            Color faint = new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.3f);
            MfdRing(c, rad, 72, MfdDim, plot);
            Fill(new Rect(c.x - rad, c.y, 2 * rad, 1), new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.12f));
            Fill(new Rect(c.x, c.y - rad, 1, 2 * rad), new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.12f));
            var dim = Derive(mfdSmall, "ppi.ring");
            dim.wordWrap = false; dim.alignment = TextAnchor.MiddleLeft; dim.normal.textColor = MfdDim;
            GUI.Label(new Rect(c.x + rad * 0.72f, c.y - rad * 0.72f - 12, 80, 11), $"{reach / 1000:0}K FT", dim);
            // the weapons' reaches that fit: guns, the heat-seeker from behind, the radar missile head-on
            void Ring(double ft, string name)
            {
                if (ft > reach * 0.98 || ft < reach * 0.12) return;
                float rr = (float)(ft / reach) * rad;
                MfdRing(c, rr, 40, faint, plot);
                GUI.Label(new Rect(c.x + 3, c.y - rr - 11, 70, 11), name, dim);
            }
            Ring(3000, "GUNS");
            Ring(Seeker.ReachFt(1.0), "IR");
            Ring(Radar.ShotMaxFt(500), "RADAR MSL");
            // you, at the centre, nose up
            Fill(new Rect(c.x - 1, c.y - 6, 2, 10), MfdGreen); Fill(new Rect(c.x - 5, c.y - 1, 10, 2), MfdGreen);

            bool Place(Vec3d at, out Vector2 p, out float bearing)
            {
                Vec3d d = at - at0;
                double ahead = d.x * fx + d.y * fy, right = d.x * fy - d.y * fx;
                p = new Vector2(c.x + (float)(right / reach) * rad, c.y - (float)(ahead / reach) * rad);
                bearing = Mathf.Repeat(Mathf.Atan2((float)right, (float)ahead) * Mathf.Rad2Deg, 360f);
                return right * right + ahead * ahead <= reach * reach;
            }

            if (!on)
            {
                dim.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(plot.x, plot.yMax - 13, plot.width, 12), "RUNS ONLY WITH THE RADAR MISSILES LIVE", dim);
                return;
            }
            // the radar's cone: it looks this far either side of the nose and no farther round, so its edges are drawn
            float cone = (float)Radar.ConeDeg;
            foreach (float edge in new[] { -cone, cone })
                MfdLine(c, c + new Vector2(Mathf.Sin(edge * Mathf.Deg2Rad), -Mathf.Cos(edge * Mathf.Deg2Rad)) * rad, 1, faint, plot);
            // the sweep: a line swinging from one edge of the cone to the other and back, with a short fading tail
            float swing = Mathf.PingPong(Time.unscaledTime / PpiSweepSec * 2f, 1f), sweep = Mathf.Lerp(-cone, cone, swing);
            bool rightward = Mathf.Repeat(Time.unscaledTime / PpiSweepSec * 2f, 2f) < 1f;
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Clamp(sweep - (rightward ? 1 : -1) * k * 3f, -cone, cone) * Mathf.Deg2Rad;
                MfdLine(c, c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * rad, 1, new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.8f - k * 0.17f), plot);
            }
            // the enemies the radar has (the same test as the boxes in the world: in the cone and in range, and not
            // flying square across the beam unless already tracked), each as bright as the sweep is near it
            for (int j = 0; j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j)) continue;
                Vec3d tPos = PosOf(j), tVel = VelOf(j);
                bool tracked = track == j, locked = tracked && lockedNow;
                if (!tracked && !Radar.DopplerSees(at0, nose, battle.combat[0].radarRangeFt, tPos, tVel)) continue;
                if (!Place(tPos, out var p, out float brg)) continue;
                float off = Mathf.Abs(Mathf.DeltaAngle(sweep, brg)) / (2f * cone);   // 0 under the sweep, 1 a whole cone away
                Color col = locked ? MfdRed : MfdGreen;
                col.a = Mathf.Lerp(1f, PpiBlipFloor, Mathf.Clamp01(off));
                Fill(new Rect(p.x - 3, p.y - 3, 7, 7), col);
                var tick = new Vector2((float)(tVel.x * fy - tVel.y * fx), -(float)(tVel.x * fx + tVel.y * fy));
                if (tick.magnitude > 1e-3f) MfdLine(p, p + tick.normalized * 12, 1, col, plot);
                if (tracked)
                {
                    Color bc = locked ? MfdRed : MfdGreen;
                    Rect box = new Rect(p.x - 8, p.y - 8, 17, 17);
                    Fill(new Rect(box.x, box.y, box.width, 1), bc); Fill(new Rect(box.x, box.yMax - 1, box.width, 1), bc);
                    Fill(new Rect(box.x, box.y, 1, box.height), bc); Fill(new Rect(box.xMax - 1, box.y, 1, box.height), bc);
                }
                dim.alignment = TextAnchor.MiddleLeft;
                dim.normal.textColor = col;
                double range = (tPos - at0).Length;
                GUI.Label(new Rect(p.x + 10, p.y - 6, 80, 11), $"{range / 1000:0.0}K  {RangeBand(range)}", dim);
            }
            // missiles in the air: yours white, theirs red
            foreach (var b in battle.bullets)
                if (b is Missile ms && Place(ms.pos, out var mp, out _))
                    Fill(new Rect(mp.x - 1, mp.y - 1, 3, 3), ms.owner == 0 ? Color.white : MfdRed);
        }

        /// <summary>A range in a word: the nearest of your weapons that reaches that far (guns, heat-seeker, radar missile), or FAR.</summary>
        static string RangeBand(double ft) =>
            ft <= 1500 ? "GUNS BEST" : ft <= 3000 ? "GUNS" : ft <= Seeker.ReachFt(1.0) ? "IR" : ft <= Radar.ShotMaxFt(500) ? "RADAR MSL" : "FAR";
    }
}
