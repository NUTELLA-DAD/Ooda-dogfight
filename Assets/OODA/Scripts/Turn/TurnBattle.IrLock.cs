using System;
using Ooda.Audio;
using Ooda.Flight;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The heat-seeker's lock on the screen (the Cloud Duel; the rules are Seeker.Watch and Battle.TrackIrLocks). Three
    /// things out in the view, so the eyes stay on the fight:
    ///
    /// The seeker circle: a ring ahead of your nose the size of the seeker's cone (Seeker.ConeDeg). Put the bandit in it.
    /// Beside it the lock light: dark with nothing, flashing amber while the seeker tracks toward a lock or the lock is
    /// shaky (lost and won back within Seeker.ShakySec), steady red on a solid lock.
    ///
    /// The lock ring on the bandit in the circle: it closes over the second of tracking, then turns solid red with SHOOT.
    /// If the seeker can't take it, the ring is grey and says why: TOO FAR, TOO CLOSE, TOO COLD, CLOUD. Beside it the range
    /// bar: the bandit's range as a mark on a scale to RangeBarFt, and a bracket where a lock is possible as it looks now
    /// (from Missile.MinRangeFt to the seeker's reach), which grows when it runs hot and shrinks when it throttles back or
    /// turns toward you.
    ///
    /// Sound: a growl while the seeker tracks heat, a steady high tone on a lock, while the turn plays (GameAudio.Seeker).
    /// While you plan it shows the lock as the last turn ended it. The seeker's state each moment of the turn is in the
    /// recording (AircraftFrame.irStatus and the rest), so the playout shows it as it was.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>How far ahead the seeker circle is drawn, m (far enough that the chase view looks along it).</summary>
        const float SeekerCircleAtM = 600f;
        /// <summary>The range bar's scale, ft: from the plane to this.</summary>
        const double RangeBarFt = 12000;
        static readonly Color LockRed = new Color(1f, 0.22f, 0.18f, 1f);
        static readonly Color LockAmber = new Color(1f, 0.72f, 0.2f, 1f);
        static readonly Color LockGrey = new Color(0.72f, 0.75f, 0.78f, 0.85f);
        // On the lean screen the seeker's display is the head-up display's green like the rest: bright green for a lock
        // or a lock to be had, dim green for none. (Amber stays for the sun in the seeker; the detailed view keeps red.)
        Color IrLocked => DuelHudOn ? HudGreen : LockRed;
        Color IrCan => DuelHudOn ? HudGreen : LockAmber;
        Color IrNone => DuelHudOn ? HudDim : LockGrey;
        Color IrPlain => DuelHudOn ? HudGreen : ChessCream;

        Texture2D ringTex;

        /// <summary>Whether the lock display is up now: the duel, missiles left, the live fight (not the replay or the briefing).</summary>
        bool IrLockShown => cloudDuel && battle != null && !briefing && !replaying && battle.missiles[0] > 0 && !battle.Out(0) && SetReady(WeaponSet.Heat)
                            && (phase == Phase.Planning || phase == Phase.Thinking || phase == Phase.Playing);

        /// <summary>The seeker's state now: the playout's frame while the turn plays, else the battle as the last turn ended.</summary>
        AircraftFrame IrLockNow()
        {
            if (phase == Phase.Playing && last != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 0)
                return last.frames[0][Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.frames[0].Length - 1)];
            return new AircraftFrame
            {
                irStatus = battle.irStatus[0], irSeen = battle.irSeen[0], irLockTarget = battle.irLockTarget[0], irLockSec = battle.irLockSec[0],
                irRangeFt = battle.irRangeFt[0], irReachFt = battle.irReachFt[0], irLight = battle.IrLight(0),
            };
        }

        /// <summary>Each frame: the growl or the lock tone while the turn plays.</summary>
        void IrLockSound()
        {
            if (!IrLockShown || phase != Phase.Playing) return;
            var f = IrLockNow();
            int mode = f.irLight == Seeker.Light.Steady || f.irStatus == Seeker.Status.Locked ? 2
                     : f.irStatus == Seeker.Status.Tracking || f.irLockSec > 0 ? 1 : 0;
            GameAudio.Seeker(mode);
        }

        /// <summary>A world point on the GUI (scaled points, y down); false when it is behind the camera.</summary>
        bool OnGui(Camera cam, Vector3 world, out Vector2 at)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            at = new Vector2(s.x, Screen.height - s.y) / guiScale;
            return s.z > 0.5f;
        }

        void ScreenRing(Vector2 centre, float radius, Color c)
        {
            if (ringTex == null)
            {
                const int N = 128;
                ringTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                        float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.94f) / 0.04f);   // a thin ring at the edge, soft both sides
                        ringTex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                ringTex.Apply();
            }
            var old = GUI.color; GUI.color = c;
            GUI.DrawTexture(new Rect(centre.x - radius, centre.y - radius, radius * 2, radius * 2), ringTex);
            GUI.color = old;
        }

        void IrLockGui(float sw, float sh)
        {
            if (!IrLockShown || RangeViewOn || small == null || view == null || view.Cam == null || views.Length == 0 || views[0] == null) return;
            if (Event.current.type != EventType.Repaint) return;
            var cam = view.Cam;
            var f = IrLockNow();
            var me = views[0].transform;

            // the seeker circle ahead of the nose, and the lock light beside it
            Vector3 nose = me.position + me.forward * SeekerCircleAtM;
            Vector3 edge = me.position + (me.forward * Mathf.Cos((float)Seeker.ConeDeg * Mathf.Deg2Rad) + me.up * Mathf.Sin((float)Seeker.ConeDeg * Mathf.Deg2Rad)) * SeekerCircleAtM;
            if (OnGui(cam, nose, out Vector2 c) && OnGui(cam, edge, out Vector2 e))
            {
                float r = Mathf.Clamp(Vector2.Distance(c, e), 14f, sh * 0.3f);
                bool sun = f.irStatus == Seeker.Status.Sun;
                ScreenRing(c, r, sun ? LockAmber : DuelHudOn ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.8f) : new Color(0.92f, 0.95f, 0.9f, 0.7f));
                Vector2 lp = c + new Vector2(r * 0.75f + 10f, -r * 0.75f - 6f);
                var lightRect = new Rect(lp.x, lp.y, 14f, 14f);
                bool blinkOn = Mathf.Repeat(Time.unscaledTime, 0.25f) < 0.13f;
                Color lc = f.irLight == Seeker.Light.Steady ? IrLocked : f.irLight == Seeker.Light.Flash && blinkOn ? IrCan : new Color(0.15f, 0.15f, 0.15f, 0.8f);
                Fill(new Rect(lightRect.x - 2, lightRect.y - 2, 18f, 18f), new Color(0, 0, 0, 0.55f));
                Fill(lightRect, lc);
                var tag = Kept(small, "IrLock.Tag", g => { g.fontSize = 10; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperLeft; g.wordWrap = false; });
                tag.normal.textColor = f.irLight == Seeker.Light.Off ? (DuelHudOn ? HudDim : ChessMuted) : lc.a > 0.9f ? lc : IrCan;
                Shadow(new Rect(lightRect.xMax + 5f, lightRect.y, 60f, 16f), sun ? "SUN" : "LOCK", tag);
            }

            // the lock ring and the range bar on the bandit in the cone
            int j = f.irStatus == Seeker.Status.None || f.irStatus == Seeker.Status.Sun ? -1 : f.irSeen;
            if (j < 0 || j >= views.Length || views[j] == null || !views[j].isActiveAndEnabled) return;
            if (!OnGui(cam, views[j].transform.position, out Vector2 b)) return;
            bool locked = f.irStatus == Seeker.Status.Locked;
            bool can = locked || f.irStatus == Seeker.Status.Tracking;
            float baseR = 18f;
            float t = Mathf.Clamp01((float)(f.irLockTarget == j ? f.irLockSec / Seeker.LockSec : 0));
            float rr = can ? Mathf.Lerp(baseR * 2.4f, baseR, t) : baseR * 1.4f;
            Color rc = locked ? IrLocked : can ? IrCan : IrNone;
            ScreenRing(b, rr, rc);
            if (locked) { ScreenRing(b, rr - 2f, rc); ScreenRing(b, rr - 4f, rc); }   // solid: three rings deep
            string word = locked ? "SHOOT" : f.irStatus switch
            {
                Seeker.Status.TooFar => "TOO FAR",
                Seeker.Status.TooClose => "TOO CLOSE",
                Seeker.Status.TooCold => "TOO COLD",
                Seeker.Status.Cloud => "CLOUD",
                _ => null,
            };
            if (word != null)
            {
                var w = Kept(small, "IrLock.Word", g => { g.fontSize = 13; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
                w.normal.textColor = rc;
                Shadow(new Rect(b.x - 60f, b.y + baseR * 2.4f + 2f, 120f, 18f), word, w);
            }

            // the range bar: the scale from the plane (bottom) to RangeBarFt (top), the bracket where a lock is possible, the bandit's mark
            const float H = 64f, Wd = 5f;
            var bar = new Rect(b.x + baseR * 2.4f + 8f, b.y - H / 2f, Wd, H);
            float Y(double ft) => bar.yMax - Mathf.Clamp01((float)(ft / RangeBarFt)) * H;
            Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), new Color(0, 0, 0, 0.5f));
            Fill(bar, new Color(0.3f, 0.32f, 0.35f, 0.7f));
            if (f.irReachFt > Missile.MinRangeFt)
            {
                float top = Y(f.irReachFt), bottom = Y(Missile.MinRangeFt);
                { Color band = IrCan; Fill(new Rect(bar.x, top, bar.width, bottom - top), new Color(band.r, band.g, band.b, 0.75f)); }
                Fill(new Rect(bar.x - 3f, top - 1f, bar.width + 6f, 2f), IrCan);
                Fill(new Rect(bar.x - 3f, bottom - 1f, bar.width + 6f, 2f), IrCan);
            }
            float my = Y(f.irRangeFt);
            Fill(new Rect(bar.x - 5f, my - 1.5f, bar.width + 10f, 3f), DuelHudOn ? HudGreen : Color.white);
            var num = Kept(small, "IrLock.Num", g => { g.fontSize = 10; g.alignment = TextAnchor.MiddleLeft; g.wordWrap = false; });
            num.normal.textColor = IrPlain;
            Shadow(new Rect(bar.xMax + 7f, my - 8f, 80f, 16f), $"{f.irRangeFt / 1000:0.0}k ft", num);
        }
    }
}
