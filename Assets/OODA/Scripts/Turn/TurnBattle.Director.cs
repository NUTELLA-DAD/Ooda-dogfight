using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The replay's director: the after-action plays as one cut film rather than a camera parked on one aircraft.
    ///
    /// When the replay starts it reads the whole tape for its key moments: every missile from launch to the end of its
    /// flight (followed across turns), every gun pass that connects, every kill (by gun, missile, flak or the ground).
    /// From them it cuts a shot list over the whole fight: a launch from beside the shooter, then the camera rides the
    /// missile with its target ahead, a slow-motion orbit of the impact (or of the target shaking it off); an
    /// over-the-shoulder shot down the gun line; a slow orbit of each kill. Between the moments it fills with chase,
    /// flyby and two-shots of whoever is about to act, runs the lulls a little faster, and cuts out long ones
    /// altogether, so the film keeps to the action. Captions name each moment, black bars frame the picture, and the
    /// scrub bar marks every moment (Page Down / Page Up, or . and , jump to the next or last).
    ///
    /// Any hand on the camera (drag, wheel, Tab, V, C) hands it back to you; D (or the Director button) gives it back.
    /// </summary>
    public partial class TurnBattle
    {
        enum ShotKind { Chase, Flyby, TwoShot, Launch, MissileCam, Impact, Evade, Guns, Kill, Skip }

        enum MomentKind { Missile, Guns, Kill }

        /// <summary>One thing worth seeing, in seconds of the whole tape.</summary>
        class Moment
        {
            public MomentKind kind;
            public float at, end, killAt = -1;
            public int shooter = -1, target = -1, chain = -1;
            public bool downed, crash;   // crash: lost with no hit to show for it
        }

        /// <summary>One missile from launch to the end of its flight: its trace in each turn it flew.</summary>
        class MissileChain
        {
            public int owner, target = -1;
            public bool hit, radar, downed;
            public float launch, end;
            public readonly List<Vector2Int> legs = new List<Vector2Int>();   // (turn, trace index)
        }

        class Shot
        {
            public ShotKind kind;
            public float from, to, speed = 1, priority;
            public int a = -1, b = -1, chain = -1;
            public float side = 1;
            public Vector3 anchor;         // a flyby: where the camera stands; an impact: the missile's approach
            public string caption, sub;
        }

        readonly List<MissileChain> dChains = new List<MissileChain>();
        readonly List<Moment> dMoments = new List<Moment>();
        readonly List<Shot> dShots = new List<Shot>();
        float[] dTurnStart = new float[1];

        bool director = true;
        int dShot = -1;
        float dSpeed = 1, dShotAge, dBars, dCaptionAt = -10, dPointerMoved = -10, dTitleUntil;
        bool dCut;
        Vector3 dPosOff, dLookOff;
        float dFov = 50;
        string dCaption, dSub;

        bool Directing => director && replaying && dShots.Count > 0 && view != null;

        // ---------- reading the tape ----------

        int TurnAt(float T)
        {
            int k = 0;
            while (k < tape.Count - 1 && T >= dTurnStart[k + 1]) k++;
            return k;
        }

        float DTotal => dTurnStart[dTurnStart.Length - 1];
        float DNow => replaying && rTurn < dTurnStart.Length ? dTurnStart[rTurn] + rT : 0;

        bool HasView(int s) => s >= 0 && s < tapeViews.Count && tapeViews[s] != null;

        /// <summary>Where tape aircraft s is at T seconds into the tape (Unity metres), and whether it is down then.</summary>
        bool TapePos(int s, float T, out Vector3 p, out bool down)
        {
            p = default; down = false;
            if (tape.Count == 0 || s < 0) return false;
            int k = TurnAt(T);
            var r = tape[k].result;
            var fr = s < r.frames.Length ? r.frames[s] : null;
            if (fr == null || fr.Length == 0) return false;
            float f = (T - dTurnStart[k]) / (float)r.dt;
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, fr.Length - 1), j = Mathf.Min(i + 1, fr.Length - 1);
            p = Vector3.Lerp(UnityFrame.Pos(fr[i].pos), UnityFrame.Pos(fr[j].pos), Mathf.Clamp01(f - i));
            down = fr[i].down;
            return true;
        }

        bool TapeDown(int s, float T) => !TapePos(s, T, out _, out bool d) || d;

        /// <summary>A missile's head and heading at T, between its launch and the end of its flight.</summary>
        bool MissileHead(MissileChain c, float T, out Vector3 head, out Vector3 dir)
        {
            head = default; dir = Vector3.forward;
            foreach (var leg in c.legs)
            {
                var r = tape[leg.x].result;
                var tr = r.traces[leg.y];
                int n = tr.points.Count;
                if (n == 0) continue;
                float f = (T - dTurnStart[leg.x]) / (float)r.dt - tr.startFrame;
                if (f < -0.01f || f > n - 1 + 0.01f) continue;
                if (n == 1) { head = UnityFrame.Pos(tr.points[0]); return true; }
                int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 2);
                Vector3 a = UnityFrame.Pos(tr.points[i]), b = UnityFrame.Pos(tr.points[i + 1]);
                head = Vector3.Lerp(a, b, Mathf.Clamp01(f - i));
                if ((b - a).sqrMagnitude > 1e-4f) dir = (b - a).normalized;
                return true;
            }
            return false;
        }

        /// <summary>The nearest aircraft still flying at T on the other side from s (any side when s is a flak site).</summary>
        int NearestFoe(int s, Vector3 at, float T)
        {
            int best = -1; float bestD = float.PositiveInfinity;
            for (int o = 0; o < tapeViews.Count; o++)
            {
                if (o == s || !HasView(o) || (s >= 0 && s < tapeSide.Count && tapeSide[o] == tapeSide[s])) continue;
                if (!TapePos(o, T, out var p, out bool down) || down) continue;
                float d = (p - at).sqrMagnitude + (tapeBomber[o] ? 1e10f : 0);
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        // ---------- the shot list ----------

        /// <summary>At the start of the replay: the moments on the tape, and the film cut from them.</summary>
        void DirectorBuild()
        {
            dChains.Clear(); dMoments.Clear(); dShots.Clear();
            dShot = -1;
            int nT = tape.Count;
            dTurnStart = new float[nT + 1];
            for (int k = 0; k < nT; k++) dTurnStart[k + 1] = dTurnStart[k] + tape[k].Sec;
            float total = DTotal;
            if (nT == 0 || total <= 0) return;

            FindMissiles();
            var hits = new List<(float t, HitEvent h)>();
            for (int k = 0; k < nT; k++)
                foreach (var h in tape[k].result.hits)
                    hits.Add((dTurnStart[k] + (float)(h.time - tape[k].result.startTime), h));
            hits.Sort((x, y) => x.t.CompareTo(y.t));
            var used = new bool[hits.Count];

            // the missiles' ends: which hit, on whom
            for (int c = 0; c < dChains.Count; c++)
            {
                var ch = dChains[c];
                float slack = 2f * (float)tape[ch.legs[ch.legs.Count - 1].x].result.dt + 0.05f;
                for (int i = 0; i < hits.Count && ch.hit; i++)
                {
                    if (used[i] || hits[i].h.shooter != ch.owner || Mathf.Abs(hits[i].t - ch.end) > slack) continue;
                    used[i] = true;
                    ch.target = hits[i].h.target;
                    ch.downed |= hits[i].h.downed;
                }
                if (ch.target < 0 && MissileHead(ch, ch.end, out var endAt, out _)) ch.target = NearestFoe(ch.owner, endAt, ch.end);
                dMoments.Add(new Moment { kind = MomentKind.Missile, at = ch.launch, end = ch.end, shooter = ch.owner, target = ch.target, chain = c, downed = ch.downed, killAt = ch.downed ? ch.end : -1 });
            }

            // gun passes that connected: the hits of one shooter on one target, a moment apart at most
            for (int i = 0; i < hits.Count; i++)
            {
                if (used[i] || hits[i].h.target < 0) continue;
                var h = hits[i].h;
                var m = new Moment { kind = h.shooter >= 0 ? MomentKind.Guns : MomentKind.Kill, at = hits[i].t, end = hits[i].t, shooter = h.shooter, target = h.target };
                used[i] = true;
                if (h.downed) { m.downed = true; m.killAt = hits[i].t; }
                for (int j = i + 1; j < hits.Count && hits[j].t - m.end < 1.2f; j++)
                {
                    if (used[j] || hits[j].h.shooter != h.shooter || hits[j].h.target != h.target) continue;
                    used[j] = true;
                    m.end = hits[j].t;
                    if (hits[j].h.downed && !m.downed) { m.downed = true; m.killAt = hits[j].t; }
                }
                if (m.kind == MomentKind.Kill && !m.downed) continue;   // flak peppering: not worth a cut
                if (m.kind == MomentKind.Kill) m.at = m.killAt;
                dMoments.Add(m);
            }

            // aircraft lost with no hit to show for it: into the ground, a spin, a collision
            for (int s = 0; s < tapeViews.Count; s++)
            {
                if (!HasView(s)) continue;
                float lostAt = -1;
                for (int k = 0; k < nT && lostAt < 0; k++)
                {
                    var fr = s < tape[k].result.frames.Length ? tape[k].result.frames[s] : null;
                    if (fr == null) continue;
                    for (int f = 0; f < fr.Length; f++) if (fr[f].down) { lostAt = dTurnStart[k] + (float)(f * tape[k].result.dt); break; }
                }
                if (lostAt < 0) continue;
                bool shown = dMoments.Exists(m => m.downed && m.target == s && Mathf.Abs(m.killAt - lostAt) < 1.5f);
                if (!shown) dMoments.Add(new Moment { kind = MomentKind.Kill, at = lostAt, end = lostAt, killAt = lostAt, target = s, downed = true, crash = true });
            }
            dMoments.Sort((x, y) => x.at.CompareTo(y.at));

            // each moment's shots, the most important placed first, the rest into what time is left
            var wanted = new List<Shot>();
            int sideFlip = 0;
            foreach (var m in dMoments)
            {
                float side = (sideFlip++ & 1) == 0 ? 1 : -1;
                switch (m.kind)
                {
                    case MomentKind.Missile:
                    {
                        var ch = dChains[m.chain];
                        string call = ch.radar ? "FOX THREE" : "FOX TWO";
                        string who = HasView(m.shooter) ? TapeName(m.shooter) : "Ground fire";
                        string sub = m.target >= 0 ? $"{who} fires on {TapeName(m.target)}" : $"{who} fires";
                        bool launchShot = HasView(m.shooter) && m.end - m.at > 1.6f;
                        if (launchShot)
                            wanted.Add(new Shot { kind = ShotKind.Launch, from = m.at - 0.7f, to = m.at + 0.8f, a = m.shooter, b = m.target, chain = m.chain, speed = 0.55f, priority = 3, side = side, caption = call, sub = sub });
                        wanted.Add(new Shot { kind = ShotKind.MissileCam, from = launchShot ? m.at + 0.8f : m.at - 0.2f, to = m.end - 0.12f, a = m.shooter, b = m.target, chain = m.chain, speed = 0.85f, priority = 4, side = side, caption = launchShot ? null : call, sub = launchShot ? null : sub });
                        Vector3 approach = Vector3.forward;
                        if (MissileHead(ch, m.end, out _, out var dir)) approach = dir;
                        if (ch.hit && HasView(m.target))
                            wanted.Add(new Shot { kind = ShotKind.Impact, from = m.end - 0.12f, to = m.end + (m.downed ? 2.6f : 1.5f), a = m.shooter, b = m.target, chain = m.chain, speed = 0.22f, priority = 5, side = side, anchor = approach, caption = m.downed ? "SPLASH" : "HIT", sub = m.downed ? $"{TapeName(m.target)} goes down" : $"{TapeName(m.target)} takes the missile" });
                        else if (HasView(m.target))
                            wanted.Add(new Shot { kind = ShotKind.Evade, from = m.end - 0.12f, to = m.end + 1.3f, a = m.shooter, b = m.target, chain = m.chain, speed = 0.7f, priority = 2, side = side, anchor = approach, caption = "DEFEATED", sub = $"{TapeName(m.target)} shakes the missile" });
                        break;
                    }
                    case MomentKind.Guns:
                        if (HasView(m.shooter) && HasView(m.target))
                            wanted.Add(new Shot { kind = ShotKind.Guns, from = m.at - 1.4f, to = (m.downed ? m.killAt : m.end) + 0.35f, a = m.shooter, b = m.target, speed = 0.6f, priority = 3, side = side, caption = "GUNS", sub = $"{TapeName(m.shooter)} on {TapeName(m.target)}" });
                        if (m.downed && HasView(m.target))
                            wanted.Add(new Shot { kind = ShotKind.Kill, from = m.killAt + 0.35f, to = m.killAt + 2.8f, a = m.shooter, b = m.target, speed = 0.3f, priority = 5, side = side, caption = "SPLASH", sub = HasView(m.shooter) ? $"{TapeName(m.shooter)} gets {TapeName(m.target)}" : $"{TapeName(m.target)} goes down" });
                        break;
                    case MomentKind.Kill:
                        if (HasView(m.target))
                            wanted.Add(new Shot { kind = ShotKind.Kill, from = m.at - 0.5f, to = m.at + 2.5f, a = m.shooter, b = m.target, speed = 0.35f, priority = 5, side = side, caption = m.crash ? "DOWN" : "FLAK", sub = $"{TapeName(m.target)} goes down" });
                        break;
                }
            }
            FilmBreakShots(wanted);   // film mode: near misses the target rolls away from (TurnBattle.Film)
            wanted.Sort((x, y) => y.priority != x.priority ? y.priority.CompareTo(x.priority) : x.from.CompareTo(y.from));
            foreach (var w in wanted) PlaceShot(w, total);
            dShots.Sort((x, y) => x.from.CompareTo(y.from));

            // the time between: fillers of whoever acts next, the long lulls cut out
            var film = new List<Shot>();
            float at0 = 0;
            int fill = 0;
            for (int i = 0; i <= dShots.Count; i++)
            {
                float gapEnd = i < dShots.Count ? dShots[i].from : total;
                if (gapEnd - at0 > 0.05f) FillGap(film, at0, gapEnd, i < dShots.Count ? dShots[i] : null, ref fill, total);
                if (i < dShots.Count) { film.Add(dShots[i]); at0 = dShots[i].to; }
            }
            dShots.Clear();
            dShots.AddRange(film);
        }

        /// <summary>Every missile launched on the tape (fresh that turn), followed into the turns it flies on through.</summary>
        void FindMissiles()
        {
            int nT = tape.Count;
            var used = new HashSet<Vector2Int>();
            for (int k = 0; k < nT; k++)
            {
                var r = tape[k].result;
                for (int ti = 0; ti < r.traces.Count; ti++)
                {
                    var tr = r.traces[ti];
                    if (!tr.missile || tr.points.Count < 2 || used.Contains(new Vector2Int(k, ti)) || tr.age0 > r.dt * 0.75) continue;
                    var c = new MissileChain { owner = tr.owner, radar = tr.radar, launch = dTurnStart[k] + (float)(tr.startFrame * r.dt) };
                    c.legs.Add(new Vector2Int(k, ti));
                    used.Add(new Vector2Int(k, ti));
                    var at = tr; int atK = k;
                    // still flying as its turn ends: the same missile goes on from where it was, in the next turn
                    while (!at.hit && at.startFrame + at.points.Count >= tape[atK].result.FrameCount - 1 && atK + 1 < nT)
                    {
                        Vector3 end = UnityFrame.Pos(at.points[at.points.Count - 1]);
                        var nr = tape[atK + 1].result;
                        int best = -1; float bestD = 250f * 250f;
                        for (int tj = 0; tj < nr.traces.Count; tj++)
                        {
                            var t2 = nr.traces[tj];
                            if (!t2.missile || t2.owner != tr.owner || t2.startFrame > 1 || t2.age0 <= 0 || t2.points.Count == 0 || used.Contains(new Vector2Int(atK + 1, tj))) continue;
                            float d = (UnityFrame.Pos(t2.points[0]) - end).sqrMagnitude;
                            if (d < bestD) { bestD = d; best = tj; }
                        }
                        if (best < 0) break;
                        atK++;
                        at = nr.traces[best];
                        c.legs.Add(new Vector2Int(atK, best));
                        used.Add(new Vector2Int(atK, best));
                    }
                    c.end = dTurnStart[atK] + (float)((at.startFrame + at.points.Count - 1) * tape[atK].result.dt);
                    c.hit = at.hit;
                    dChains.Add(c);
                }
            }
        }

        /// <summary>Put a shot into the film where nothing more important is already: into the longest free stretch of its time.</summary>
        void PlaceShot(Shot w, float total)
        {
            float from = Mathf.Max(0, w.from), to = Mathf.Min(total, w.to);
            var pieces = new List<Vector2> { new Vector2(from, to) };
            foreach (var s in dShots)
            {
                var next = new List<Vector2>();
                foreach (var p in pieces)
                {
                    if (s.to <= p.x || s.from >= p.y) { next.Add(p); continue; }
                    if (s.from > p.x) next.Add(new Vector2(p.x, s.from));
                    if (s.to < p.y) next.Add(new Vector2(s.to, p.y));
                }
                pieces = next;
            }
            Vector2 best = Vector2.zero;
            foreach (var p in pieces) if (p.y - p.x > best.y - best.x) best = p;
            if (best.y - best.x < 0.6f) return;
            w.from = best.x; w.to = best.y;
            dShots.Add(w);
        }

        void FillGap(List<Shot> film, float from, float to, Shot next, ref int fill, float total)
        {
            float len = to - from;
            bool opening = from <= 0.01f, closing = next == null;
            // a long lull: a few seconds of it, then cut to just before the next moment (or to the end)
            if (len > 9f && !(opening && closing))
            {
                float keepIn = opening ? 3.5f : 2.5f, keepOut = closing ? 0f : 3.5f;
                FillGap(film, from, from + keepIn, null, ref fill, total);
                film.Add(new Shot { kind = ShotKind.Skip, from = from + keepIn, to = to - keepOut });
                if (keepOut > 0) FillGap(film, to - keepOut, to, next, ref fill, total);
                return;
            }
            int count = Mathf.Max(1, Mathf.RoundToInt(len / 3.2f));
            float each = len / count;
            int hero = next != null ? (HasView(next.a) ? next.a : next.b) : -1;
            for (int k = 0; k < count; k++)
            {
                float a = from + k * each, b = a + each;
                int s = hero >= 0 && !TapeDown(hero, a) ? hero : Hero(a);
                if (s < 0) { film.Add(new Shot { kind = ShotKind.Chase, from = a, to = b, a = FirstFollow(), speed = 1.3f }); continue; }
                TapePos(s, a, out var pa, out _);
                int foe = next != null && k == count - 1 && HasView(next.b) && next.b != s ? next.b : NearestFoe(s, pa, a);
                ShotKind kind;
                if (next != null && k == count - 1 && foe >= 0) kind = ShotKind.TwoShot;   // the set-up: both in frame before it happens
                else kind = (fill++ % 3) switch { 0 => ShotKind.Chase, 1 => ShotKind.Flyby, _ => foe >= 0 ? ShotKind.TwoShot : ShotKind.Chase };
                var shot = new Shot { kind = kind, from = a, to = b, a = s, b = foe, speed = kind == ShotKind.TwoShot && next != null && k == count - 1 ? 1f : 1.35f, side = (fill & 1) == 0 ? 1 : -1 };
                if (kind == ShotKind.Flyby) shot.anchor = FlybySpot(s, a + each * 0.6f, shot.side);
                film.Add(shot);
            }
        }

        /// <summary>Who to film when nothing is happening: your lead while flying, else anyone flying.</summary>
        int Hero(float T)
        {
            int lead = FirstFollow();
            if (HasView(lead) && !TapeDown(lead, T)) return lead;
            for (int s = 0; s < tapeViews.Count; s++) if (HasView(s) && !TapeDown(s, T)) return s;
            return HasView(lead) ? lead : -1;
        }

        /// <summary>Where to stand for a flyby: beside where s will be at T, a little above, so it sweeps past.</summary>
        Vector3 FlybySpot(int s, float T, float side)
        {
            TapePos(s, T, out var p, out _);
            TapePos(s, T + 0.1f, out var q, out _);
            Vector3 v = q - p;
            if (v.sqrMagnitude < 1e-4f) v = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, v).normalized;
            if (right.sqrMagnitude < 0.5f) right = Vector3.right;
            float sc = Scale(s);
            return p + right * side * 30f * sc + Vector3.up * 5f * sc + v.normalized * 12f * sc;
        }

        float Scale(int s) => s >= 0 && s < tapeBomber.Count && tapeBomber[s] ? 2.2f : 1f;

        // ---------- each frame ----------

        int ShotAt(float T)
        {
            int i = 0;
            while (i < dShots.Count - 1 && T >= dShots[i + 1].from) i++;
            return i;
        }

        /// <summary>Before the frame is shown: through any cut-out lull, and the playback speed the shot wants.</summary>
        void DirectorPreFrame()
        {
            if (!Directing) return;
            float T = DNow;
            var sh = dShots[ShotAt(T)];
            if (sh.kind == ShotKind.Skip && !replayAtEnd)
            {
                if (sh.to >= DTotal - 0.01f) { SeekTape(DTotal); rT = tape[rTurn].Sec; replayAtEnd = true; }
                else SeekTape(sh.to + 0.001f);
                T = DNow;
                sh = dShots[ShotAt(T)];
            }
            float want = ShotSpeed(sh, T);
            dSpeed = dShot < 0 || ShotAt(T) != dShot ? want : Mathf.Lerp(dSpeed, want, 1 - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        }

        /// <summary>How fast the tape runs in this shot: slow at the impact and the kill, easing back after.</summary>
        static float ShotSpeed(Shot sh, float T)
        {
            float u = T - sh.from;
            switch (sh.kind)
            {
                case ShotKind.Impact: return Mathf.Lerp(0.22f, 0.75f, Mathf.InverseLerp(0.5f, 1.6f, u));
                case ShotKind.Kill: return Mathf.Lerp(0.3f, 0.8f, Mathf.InverseLerp(0.6f, 2.2f, u));
                default: return sh.speed;
            }
        }

        /// <summary>After the frame is shown (every aircraft where the tape has it): where the camera goes.</summary>
        void DirectorCamera()
        {
            if (!Directing) { if (view != null) view.cinePose = false; return; }
            float T = DNow;
            int i = ShotAt(T);
            var sh = dShots[i];
            if (i != dShot)
            {
                dShot = i;
                dShotAge = 0;
                dCut = true;
                if (sh.caption != null) { dCaption = sh.caption; dSub = sh.sub; dCaptionAt = Time.unscaledTime; }
                int subject = HasView(sh.a) ? sh.a : sh.b;
                if (HasView(subject) && subject != rFollow) Follow(subject);
                view.focus = TurnCamera.Focus.Player;
            }
            else dShotAge += Time.unscaledDeltaTime;

            Frame(sh, T, out var posAnchor, out var posOff, out var lookAnchor, out var lookOff, out float fov, out float ease);
            float k = 1 - Mathf.Exp(-ease * Time.unscaledDeltaTime);
            if (dCut) { dPosOff = posOff; dLookOff = lookOff; dFov = fov; dCut = false; }
            else
            {
                dPosOff = Vector3.Lerp(dPosOff, posOff, k);
                dLookOff = Vector3.Lerp(dLookOff, lookOff, k);
                dFov = Mathf.Lerp(dFov, fov, k);
            }
            view.cinePose = true;
            view.cinePos = posAnchor + dPosOff;
            view.cineLook = lookAnchor + dLookOff;
            view.cineFov = dFov;
            FilmCompose(sh);   // film mode: keep the aircraft near the middle (TurnBattle.Film)
        }

        Vector3 Pos(int s) => HasView(s) ? tapeViews[s].transform.position : Vector3.zero;
        Vector3 Fwd(int s) => HasView(s) ? tapeViews[s].transform.forward : Vector3.forward;

        /// <summary>
        /// The camera for a shot, as offsets from what it films (posAnchor, lookAnchor): the director eases the offsets,
        /// not the world positions, so it keeps up with a 400 kt fighter or a missile without trailing behind.
        /// </summary>
        void Frame(Shot sh, float T, out Vector3 posAnchor, out Vector3 posOff, out Vector3 lookAnchor, out Vector3 lookOff, out float fov, out float ease)
        {
            Vector3 up = Vector3.up;
            int a = HasView(sh.a) ? sh.a : -1, b = HasView(sh.b) ? sh.b : -1;
            int subject = a >= 0 ? a : b >= 0 ? b : rFollow;
            float sc = Scale(subject);
            Vector3 pA = Pos(subject), fA = Fwd(subject);
            posAnchor = lookAnchor = pA;
            lookOff = fA * 30f * sc;
            posOff = -fA * 32f * sc + up * 8f * sc;
            fov = 55f; ease = 3f;
            switch (sh.kind)
            {
                case ShotKind.Chase:
                {
                    // behind and above, drifting slowly side to side
                    Vector3 right = Vector3.Cross(up, fA).normalized;
                    posOff = -fA * 30f * sc + up * 7f * sc + right * Mathf.Sin(dShotAge * 0.35f) * 9f * sc * sh.side;
                    break;
                }
                case ShotKind.Flyby:
                {
                    // standing still beside its path, panning (and zooming) as it sweeps past
                    posAnchor = Vector3.zero; posOff = sh.anchor;
                    lookOff = Vector3.zero;
                    float d = Vector3.Distance(sh.anchor, pA);
                    fov = Mathf.Clamp(2f * Mathf.Atan(22f * sc / Mathf.Max(1f, d)) * Mathf.Rad2Deg * 2.4f, 16f, 60f);
                    ease = 6f;
                    break;
                }
                case ShotKind.TwoShot:
                {
                    if (b < 0 || a < 0) break;
                    Vector3 pB = Pos(b), mid = (pA + pB) * 0.5f, line = pB - pA;
                    float sep = line.magnitude;
                    Vector3 across = Vector3.Cross(up, line).normalized;
                    if (across.sqrMagnitude < 0.5f) across = Vector3.right;
                    posAnchor = lookAnchor = mid;
                    posOff = across * sh.side * Mathf.Max(70f, sep * 0.75f) + up * Mathf.Max(14f, sep * 0.18f) - line.normalized * sep * 0.25f;
                    lookOff = Vector3.zero;
                    fov = 50f; ease = 2.5f;
                    break;
                }
                case ShotKind.Launch:
                {
                    // low beside the shooter, looking down the line the missile will fly
                    Vector3 right = tapeViews[subject].transform.right;
                    posOff = right * sh.side * 13f * sc - fA * 5f * sc - up * 2.5f * sc;
                    lookOff = fA * 90f;
                    fov = 48f; ease = 8f;
                    break;
                }
                case ShotKind.MissileCam:
                {
                    var ch = sh.chain >= 0 ? dChains[sh.chain] : null;
                    if (ch == null || !MissileHead(ch, T, out var head, out var dir)) break;
                    // riding just behind the missile, its target ahead in the frame as it closes
                    Vector3 right = Vector3.Cross(up, dir).normalized;
                    posAnchor = lookAnchor = head;
                    posOff = -dir * 15f + up * 3.5f + right * sh.side * 3f;
                    lookOff = dir * 80f;
                    if (b >= 0)
                    {
                        Vector3 toB = Pos(b) - head;
                        float w = Mathf.Lerp(0.25f, 0.85f, Mathf.InverseLerp(1500f, 150f, toB.magnitude));
                        lookOff = Vector3.Lerp(dir * 80f, toB, w);
                    }
                    fov = 60f; ease = 9f;
                    break;
                }
                case ShotKind.Impact:
                case ShotKind.Evade:
                case ShotKind.Kill:
                {
                    // a slow orbit of the one hit (or missed), starting three-quarters on from where the missile came
                    int s = b >= 0 ? b : subject;
                    float r = (sh.kind == ShotKind.Kill ? 60f : sh.kind == ShotKind.Evade ? 70f : 46f) * Scale(s);
                    Vector3 start = sh.kind == ShotKind.Kill ? Vector3.Cross(up, Fwd(s)) : -sh.anchor;
                    start.y = 0;
                    if (start.sqrMagnitude < 1e-3f) start = -Fwd(s);
                    start.y = 0;
                    if (start.sqrMagnitude < 1e-3f) start = Vector3.back;
                    float ang = sh.side * (50f + dShotAge * (sh.kind == ShotKind.Kill ? 10f : 16f));
                    posAnchor = lookAnchor = Pos(s);
                    posOff = Quaternion.Euler(0, ang, 0) * start.normalized * r + up * r * 0.3f;
                    lookOff = Vector3.zero;
                    fov = 45f; ease = 5f;
                    break;
                }
                case ShotKind.Guns:
                {
                    if (b < 0) break;
                    // over the shooter's shoulder, down the gun line at the target
                    Vector3 line = Pos(b) - pA;
                    float d = line.magnitude;
                    Vector3 dir = d > 1f ? line / d : fA;
                    Vector3 right = Vector3.Cross(up, dir).normalized;
                    posOff = -dir * 24f * sc + up * 6f * sc + right * sh.side * 6f * sc;
                    lookOff = line * 0.85f;
                    fov = Mathf.Clamp(2f * Mathf.Atan(28f / Mathf.Max(1f, d)) * Mathf.Rad2Deg * 2.6f, 24f, 58f);
                    ease = 7f;
                    break;
                }
            }
        }

        // ---------- the director on and off ----------

        void DirectorStart()
        {
            DirectorBuild();
            dShot = -1; dSpeed = 1; dBars = director ? 1 : 0;
            dCaption = null; dCaptionAt = -10;
            dTitleUntil = Time.unscaledTime + 3.4f;
            if (Directing) view.focus = TurnCamera.Focus.Player;
        }

        /// <summary>A hand on the camera: the director lets go, and the orbit takes over behind the one in view.</summary>
        void DirectorOff()
        {
            if (!director) return;
            director = false;
            if (view == null) return;
            view.cinePose = false;
            Follow(rFollow);
            view.BehindPlayer();
            view.Snap();
            Notice("Free camera   (D: the director takes it back)");
        }

        void ToggleDirector()
        {
            if (director) { DirectorOff(); return; }
            director = true;
            dShot = -1;
            Notice("Director's cut");
        }

        void DirectorStop()
        {
            if (view != null) view.cinePose = false;
        }

        /// <summary>Jump to the next (dir 1) or last (dir -1) key moment, a little before it.</summary>
        void JumpMoment(int dir)
        {
            if (dMoments.Count == 0) { StepTurn(dir); return; }
            float T = DNow;
            Moment pick = null;
            if (dir > 0) { foreach (var m in dMoments) if (m.at - 1.2f > T + 0.2f) { pick = m; break; } }
            else for (int i = dMoments.Count - 1; i >= 0; i--) if (dMoments[i].at - 1.2f < T - 1.5f) { pick = dMoments[i]; break; }
            if (pick == null) { if (dir < 0) SeekTape(0); return; }
            SeekTape(Mathf.Max(0, pick.at - 1.2f));
            replayPaused = false;
        }

        // ---------- on screen ----------

        Color MomentColor(Moment m) => m.downed ? new Color(1f, 0.3f, 0.25f) : m.kind == MomentKind.Missile ? new Color(1f, 0.65f, 0.2f) : new Color(1f, 0.95f, 0.45f);

        /// <summary>A mark on the scrub bar at each key moment.</summary>
        void MomentTicks(float bx, float by, float bw, float total)
        {
            if (total <= 0) return;
            foreach (var m in dMoments)
            {
                float x = bx + bw * Mathf.Clamp01(m.at / total);
                Fill(new Rect(x - 1.5f, by - 6, 3, 8), MomentColor(m));
            }
        }

        /// <summary>The letterbox, the title card, the caption of each moment and the end card.</summary>
        void DirectorGUI(float sw, float sh)
        {
            dBars = Mathf.MoveTowards(dBars, Directing ? 1 : 0, Time.unscaledDeltaTime * 2.5f);
            if (dBars > 0.001f)
            {
                float h = sh * 0.085f * Mathf.SmoothStep(0, 1, dBars);
                Fill(new Rect(0, 0, sw, h), Color.black);
                Fill(new Rect(0, sh - h, sw, h), Color.black);
            }
            if (!Directing) return;

            var bigC = Kept(big, "TurnBattle.Director:big", s => { s.alignment = TextAnchor.MiddleCenter; s.fontSize = 46; });
            var subC = Kept(label, "TurnBattle.Director:sub", s => { s.alignment = TextAnchor.MiddleCenter; s.fontSize = 20; s.normal.textColor = Color.white; });
            float now = Time.unscaledTime;

            if (now < dTitleUntil)
            {
                float a = Mathf.Clamp01((dTitleUntil - now) / 0.6f) * Mathf.Clamp01((3.4f - (dTitleUntil - now)) / 0.4f);
                int kills = dMoments.FindAll(m => m.downed).Count, missiles = dChains.Count;
                GUI.color = new Color(1, 1, 1, a);
                GUI.Label(new Rect(0, sh * 0.36f, sw, 60), "AFTER ACTION", bigC);
                GUI.Label(new Rect(0, sh * 0.36f + 58, sw, 28), $"{tape.Count} turns   {missiles} missile{(missiles == 1 ? "" : "s")} fired   {kills} down", subC);
                GUI.color = Color.white;
            }
            else if (replayAtEnd)
            {
                GUI.Label(new Rect(0, sh * 0.38f, sw, 60), "END OF ACTION", bigC);
                GUI.Label(new Rect(0, sh * 0.38f + 58, sw, 28), "Space to watch again   Backspace to leave", subC);
            }
            else if (dCaption != null)
            {
                float age = now - dCaptionAt;
                float a = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((3.0f - age) / 0.6f);
                if (a > 0.001f)
                {
                    float y = sh * 0.66f;
                    GUI.color = new Color(1, 1, 1, a);
                    GUI.Label(new Rect(0, y, sw, 56), dCaption, bigC);
                    if (!string.IsNullOrEmpty(dSub)) GUI.Label(new Rect(0, y + 52, sw, 28), dSub, subC);
                    GUI.color = Color.white;
                }
            }
        }

        /// <summary>While the director runs, the controls show only when the pointer moves, the replay is paused, or it ends.</summary>
        bool ReplayControlsShown => !Directing || replayPaused || replayAtEnd || Time.unscaledTime - dPointerMoved < 3f;
    }
}
