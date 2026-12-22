using System;
using System.Collections.Generic;
using System.Linq;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// The Squadron's raid on the Adlerhorst (Turn/Core/Castle.cs): the castle with its red flags on its crag under the
    /// volcano (Fx/CastleScape, there in every mission as part of the island), and before the raid a map of the country round it
    /// on which you pick the run-in track the bombers fly to it: the Canyon Run, Over the Lagoon or the North Sea Gap. The
    /// map draws each track, the castle, the heavy flak guns (with how far each reaches at the bombers' height on the
    /// picked track) and where the Bf 109s will meet you; the panel gives each track's length, height and guns. Fly this
    /// run-in starts the raid; Restart comes back to the map. The ground guns in the Squadron are heavy flak (88s): their
    /// shells burst in black puffs (no tracer), and the scene's light guns are swapped for 88s while it lasts.
    /// </summary>
    public partial class TurnBattle
    {
        [Header("Squadron: the castle raid")]
        [Tooltip("The Squadron is the raid on the castle (pick a run-in track, then get the bombers over it). Off: the old run up the valley.")]
        public bool castleRaid = true;
        public Color trackColor = new Color(1f, 1f, 1f, 0.55f), trackPicked = new Color(1f, 0.82f, 0.25f, 1f), heavyFlakShade = new Color(1f, 0.25f, 0.2f, 0.16f);

        const string RunInPref = "ooda.runin";
        int runIn = -1;
        Ooda.Fx.CastleScape castle;
        Vec3d[][] runInRoutes;
        Vec3d[] heavyGuns;

        bool CanCastle => castleRaid && CanSquadron && grid != null && castle != null;
        /// <summary>The battle is the castle raid (a strike on the castle, not the town's factory).</summary>
        bool CastleStrike => battle != null && battle.strike != null && battle.strike.alertBy == "castle";

        int RunIn
        {
            get
            {
                if (runIn < 0) { try { runIn = PlayerPrefs.GetInt(RunInPref, 0); } catch { runIn = 0; } }
                return Mathf.Clamp(runIn, 0, Castle.Tracks.Length - 1);
            }
            set { runIn = Mathf.Clamp(value, 0, Castle.Tracks.Length - 1); try { PlayerPrefs.SetInt(RunInPref, runIn); } catch { } }
        }

        /// <summary>The castle on its summit (part of the island in every mission).</summary>
        void CastleStart()
        {
            if (terrain != null) castle = Ooda.Fx.CastleScape.Ensure();
        }

        Vec3d CastleFt => Ft(castle.Floor);

        /// <summary>Track k as the bombers fly it (ft), over the island's own ground.</summary>
        Vec3d[] RunInRoute(int k)
        {
            if (runInRoutes == null) runInRoutes = new Vec3d[Castle.Tracks.Length][];
            return runInRoutes[k] ?? (runInRoutes[k] = Castle.Route(Castle.Tracks[k], WorldGroundFt, castle.TopM * Atmosphere.FtPerM));
        }

        /// <summary>The heavy flak's places (ft): the valley's gun sites (the scene's) and the castle's own and the gaps' (Castle.Guns), on the ground.</summary>
        Vec3d[] HeavyGunsFt()
        {
            if (heavyGuns != null) return heavyGuns;
            var list = new List<Vec3d>();
            if (flakSites != null) list.AddRange(flakSites.Where(f => f != null).Select(f => Ft(f.position)));
            foreach (var (x, z) in Castle.Guns)
            {
                var p = new Vector2((float)x, (float)z);
                list.Add(Ft(new Vector3(p.x, GroundM(p), p.y)));
            }
            return heavyGuns = list.ToArray();
        }

        Battle CastleBattle()
        {
            return Scenarios.CastleRaid(RunInRoute(RunIn), CastleFt, HeavyGunsFt(), squadronFighters, squadronBombers, Math.Max(160, bomberKias), squadronGapM);
        }

        /// <summary>After the battle is made: the ground guns as they are in it (an 88 at each heavy one, the scene's light guns hidden; or the light guns back).</summary>
        void SetGroundGuns()
        {
            if (castle == null) return;
            var heavy = battle.flak.Where(g => g.heavy && g.carrier < 0).Select(g => UnityFrame.Pos(g.pos)).ToList();
            if (heavy.Count > 0) castle.PlaceGuns(heavy, flakSites);
            else castle.ClearGuns(flakSites);
        }

        // ---------- in the air: the panel and the outcome ----------

        /// <summary>The raid's state, top middle: the run-in, the fighters left, and how far the castle is (or how many bombers hit it).</summary>
        void CastlePanel(Rect r)
        {
            var s = battle.strike;
            int foes = 0;
            for (int i = 0; i < battle.Count; i++) if (battle.side[i] != 0 && battle.routes[i] == null && !battle.Out(i)) foes++;
            var st = Kept(label, "TurnBattle.Castle:panel", gs_ => { gs_.alignment = TextAnchor.MiddleCenter; gs_.fontStyle = FontStyle.Bold; });
            st.normal.textColor = new Color(1f, 0.45f, 0.35f);
            GUI.Label(new Rect(r.x, r.y + 2, r.width, 24), $"{Castle.Tracks[RunIn].name}: {foes} Bf 109{(foes == 1 ? "" : "s")} up, heavy flak on the way in", st);
            double d = double.PositiveInfinity;
            for (int i = 0; i < battle.Count; i++)
                if (battle.routes[i] != null && !battle.Out(i) && !s.dropped[i])
                {
                    Vec3d v = battle.planes[i].state.pos - s.target;
                    d = Math.Min(d, Math.Sqrt(v.x * v.x + v.y * v.y));
                }
            string next = double.IsInfinity(d) ? "" : $", the next {d * Atmosphere.MPerFt / 1000:F1} km out";
            string togo = s.Dropped == 0 ? (double.IsInfinity(d) ? "" : $"Adlerhorst {d * Atmosphere.MPerFt / 1000:F1} km ahead")
                        : s.bombsLanded == 0 ? $"Bombs away from {s.Dropped} B-17{(s.Dropped > 1 ? "s" : "")}, falling" + next
                        : $"{s.Struck} of {s.Dropped} B-17s' bombs on the Adlerhorst" + (s.bombs.Count > 0 ? ", more falling" : "") + next;
            GUI.Label(new Rect(r.x, r.y + 24, r.width, 22), togo, Kept(label, "TurnBattle.Castle:togo", gs_ => { gs_.alignment = TextAnchor.MiddleCenter; }));
        }

        string CastleOutcome()
        {
            var s = battle.strike;
            int bombers = 0;
            for (int i = 0; i < battle.Count; i++) if (battle.routes[i] != null) bombers++;
            int hit = s.Struck;
            string track = $" ({Castle.Tracks[RunIn].name})";
            if (battle.down[0]) return (battle.crashed[0] ? "You flew into the mountain." : "You were shot down.") + (hit > 0 ? $" The Adlerhorst was hit by {hit} of {bombers} B-17s." : " Mission failed.") + WarTally();
            if (hit == 0) return (s.Dropped == 0 ? "No bomber got over the Adlerhorst." : $"The bombs missed the Adlerhorst: {s.bombsLanded} landed, none within {Castle.BombHitFt * Atmosphere.MPerFt:F0} m of it.") + " Mission failed." + track + WarTally();
            return $"The Adlerhorst was hit by {hit} of {bombers} B-17s. Mission complete!" + track + WarTally();
        }

        // ---------- the flak in playback ----------

        /// <summary>A heavy flak shell this frame: nothing while it flies (no tracer), a black burst the moment it goes off.</summary>
        void ShellBurst(Trace tr, int now, int before)
        {
            if (!tr.burst || tr.points.Count == 0) return;
            int at = tr.startFrame + tr.points.Count - 1;
            if (at <= before || at > now) return;
            Vector3 p = UnityFrame.Pos(tr.points[tr.points.Count - 1]);
            Ooda.Fx.ToonFx.Get().FlakBurst(p, 1f);
            Ooda.Audio.GameAudio.PlayAt(Ooda.Audio.Sfx.Blast, p, 0.35f, 1.35f);
        }

        int FrameAt(double t, double dt) => Mathf.RoundToInt((float)(t / dt));

        // ---------- the map: picking the run-in ----------

        // the view of the castle's country, the volcano to the canyon and the north sea: x east and z north, metres
        static readonly Vector2 NorthCentre = new Vector2(14700, 4700);
        const float NorthHalf = 9000f;
        Texture2D northRelief;
        Rect northRect;
        Vector2 ToNorth(Vector2 w) => new Vector2(northRect.x + (w.x - NorthCentre.x + NorthHalf) / (2 * NorthHalf) * northRect.width,
                                                  northRect.y + (1 - (w.y - NorthCentre.y + NorthHalf) / (2 * NorthHalf)) * northRect.height);
        Vector2 ToNorth(double x, double z) => ToNorth(new Vector2((float)x, (float)z));
        Vector2 ToNorth(Vec3d ft) => ToNorth(new Vector2((float)(ft.x * Atmosphere.MPerFt), (float)(ft.y * Atmosphere.MPerFt)));

        /// <summary>What the picker says about track k: its length, its height and how many guns stand within reach of it on the way in.</summary>
        (double km, double heightM, int guns) TrackFacts(int k)
        {
            var route = RunInRoute(k);
            double h = route[0].z * Atmosphere.MPerFt;
            var guns = HeavyGunsFt();
            double reach = FlakSite.HeavyFlak(new Vec3d(0, 0, 0)).rangeFt;
            int n = 0;
            foreach (var g in guns)
            {
                double dz = route[0].z - g.z;
                double flat = Math.Sqrt(Math.Max(0, reach * reach - dz * dz));
                for (int i = 0; i + 2 < route.Length; i++)
                    if (SegmentDist(g, route[i], route[i + 1]) < flat) { n++; break; }
            }
            return (Castle.LengthM(Castle.Tracks[k]) / 1000, h, n);
        }

        static double SegmentDist(Vec3d p, Vec3d a, Vec3d b)
        {
            double vx = b.x - a.x, vy = b.y - a.y, vv = vx * vx + vy * vy;
            double u = vv > 0 ? Math.Max(0, Math.Min(1, ((p.x - a.x) * vx + (p.y - a.y) * vy) / vv)) : 0;
            double cx = a.x + vx * u - p.x, cy = a.y + vy * u - p.y;
            return Math.Sqrt(cx * cx + cy * cy);
        }

        /// <summary>Pick track k; on the map the battle is made again down it, so the 109s shown are where they will meet you.</summary>
        void PickRunIn(int k)
        {
            if (k == RunIn && battle != null && CastleStrike) return;
            RunIn = k;
            if (briefing) Restart();
        }

        void FlyRunIn()
        {
            flyPlan = true;
            Restart();
            Notice($"{Castle.Tracks[RunIn].name}: the bombers are on their run in. Keep the 109s off them to the castle.");
        }

        void RunInGUI(float sw, float sh)
        {
            if (northRelief == null) northRelief = ReliefOf(NorthCentre, NorthHalf);
            Fill(new Rect(0, 0, sw, sh), new Color(0.06f, 0.07f, 0.08f, 1f));
            float size = Mathf.Min(sh - 40, sw - 420);
            northRect = new Rect(20, 20, size, size);
            GUI.DrawTexture(northRect, northRelief);
            GUI.BeginClip(northRect);
            var keep = northRect;
            northRect = new Rect(0, 0, keep.width, keep.height);

            var small2 = Kept(small, "TurnBattle.Castle:tag", gs_ => { gs_.fontStyle = FontStyle.Bold; });
            void Tag(Vector2 at, string text, Color c)
            {
                var st = Derive(small2, "TurnBattle.Castle:tag2"); st.normal.textColor = new Color(0, 0, 0, 0.85f);
                GUI.Label(new Rect(at.x + 9, at.y - 8, 260, 20), text, st);
                st.normal.textColor = c;
                GUI.Label(new Rect(at.x + 8, at.y - 9, 260, 20), text, st);
            }
            void Line(Vector2 a, Vector2 b, float w, Color c)
            {
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) return;
                var m = GUI.matrix;
                GUI.matrix = m * Matrix4x4.Translate(a) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg)) * Matrix4x4.Translate(-a);
                Fill(new Rect(a.x, a.y - w / 2, len, w), c);
                GUI.matrix = m;
            }
            float pxPerM = northRect.width / (2 * NorthHalf);
            void Ring(Vector2 c, float rPx, float w, Color col)
            {
                const int n = 48;
                for (int k = 0; k < n; k++)
                {
                    float a0 = k * 2 * Mathf.PI / n, a1 = (k + 1) * 2 * Mathf.PI / n;
                    Line(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * rPx, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * rPx, w, col);
                }
            }
            void Disc(Vector2 c, float rPx, Color col)
            {
                for (float y = -rPx; y <= rPx; y += 2f)
                {
                    float half = Mathf.Sqrt(Mathf.Max(0, rPx * rPx - y * y));
                    Fill(new Rect(c.x - half, c.y + y, half * 2, 2f), col);
                }
            }

            int pick = RunIn;
            var picked = RunInRoute(pick);
            // the heavy flak: a shaded disc for how far each gun reaches at the picked track's height, and the gun
            foreach (var g in HeavyGunsFt())
            {
                double dz = picked[0].z - g.z, r = FlakSite.HeavyFlak(g).rangeFt;
                if (dz >= r) continue;
                float reachM = (float)(Math.Sqrt(r * r - dz * dz) * Atmosphere.MPerFt);
                Disc(ToNorth(g), reachM * pxPerM, heavyFlakShade);
            }
            foreach (var g in HeavyGunsFt())
            {
                var at = ToNorth(g);
                MapDot(at, 9, new Color(0.1f, 0.1f, 0.1f));
                MapDot(at, 6, new Color(1f, 0.3f, 0.22f));
            }

            // the tracks: the others thin, the picked one bold; a number at each one's start
            for (int k = 0; k < Castle.Tracks.Length; k++)
            {
                if (k == pick) continue;
                var r = RunInRoute(k);
                for (int i = 0; i + 2 < r.Length; i++) Line(ToNorth(r[i]), ToNorth(r[i + 1]), 3f, trackColor);
            }
            for (int i = 0; i + 1 < picked.Length; i++)
            {
                bool past = i + 2 >= picked.Length;
                Line(ToNorth(picked[i]), ToNorth(picked[i + 1]), past ? 2f : 5f, past ? new Color(trackPicked.r, trackPicked.g, trackPicked.b, 0.4f) : trackPicked);
            }
            // where the Bf 109s meet the bombers: the battle's own enemy lead, if it is this track's
            if (battle != null && CastleStrike)
            {
                var foeAt = ToNorth(battle.planes[1].state.pos);
                MapDot(foeAt, 12, new Color(0.1f, 0.1f, 0.1f));
                MapDot(foeAt, 8, new Color(1f, 0.55f, 0.2f));
                int foes = 0;
                for (int i = 0; i < battle.Count; i++) if (battle.side[i] != 0) foes++;
                Tag(foeAt, AtWar ? $"{foes} Bf 109s, in waves" : $"{foes} Bf 109s", new Color(1f, 0.7f, 0.35f));
            }
            for (int k = 0; k < Castle.Tracks.Length; k++)
            {
                var r = RunInRoute(k);
                var s = ToNorth(r[0]);
                MapDot(s, k == pick ? 22 : 18, k == pick ? Color.white : new Color(0.1f, 0.1f, 0.1f));
                MapDot(s, k == pick ? 16 : 13, k == pick ? trackPicked : new Color(0.3f, 0.7f, 1f));
                var num = Kept(small, "TurnBattle.Castle:num", gs_ => { gs_.fontStyle = FontStyle.Bold; gs_.alignment = TextAnchor.MiddleCenter; });
                num.normal.textColor = Color.black;
                GUI.Label(new Rect(s.x - 10, s.y - 10, 20, 20), $"{k + 1}", num);
                Tag(s + new Vector2(8, 10), Castle.Tracks[k].name, k == pick ? trackPicked : Color.white);
            }
            // the castle
            var c0 = ToNorth(Castle.X, Castle.Z);
            Fill(new Rect(c0.x - 9, c0.y - 6, 18, 12), new Color(0.12f, 0.1f, 0.1f));
            Fill(new Rect(c0.x - 7, c0.y - 4, 14, 9), new Color(0.75f, 0.7f, 0.62f));
            Fill(new Rect(c0.x - 9, c0.y - 12, 5, 7), new Color(0.75f, 0.7f, 0.62f));
            Fill(new Rect(c0.x + 4, c0.y - 12, 5, 7), new Color(0.75f, 0.7f, 0.62f));
            Fill(new Rect(c0.x - 0.5f, c0.y - 22, 1.5f, 18), new Color(0.12f, 0.1f, 0.1f));
            Fill(new Rect(c0.x + 1, c0.y - 22, 9, 6), new Color(0.85f, 0.12f, 0.1f));
            Tag(c0 + new Vector2(6, 12), "Adlerhorst", new Color(1f, 0.45f, 0.4f));
            GUI.EndClip();
            northRect = keep;

            // the panel on the right
            float px = northRect.xMax + 20, pw = sw - px - 20, y = 24;
            var head = Ooda.UI.BriefingStyle.Heading(title, 24); head.wordWrap = true;
            var text = Kept(label, "TurnBattle.Castle:text", gs_ => { gs_.wordWrap = true; gs_.fontSize = 15; });
            GUI.Label(new Rect(px, y, pw, 30), AtWar ? "All-Out War: the Adlerhorst" : "Squadron: raid the Adlerhorst", head); y += 36;
            GUI.Label(new Rect(px, y, pw, AtWar ? 150 : 110), AtWar
                ? $"Everything we have against the castle: {WarNote}. Pick the box's run-in: the first wave meets you on it, the second comes in from the flank. " +
                  "Your other flights break off to fight when the 109s close; Blue stays on you."
                : "The enemy's black castle stands on a crag under the volcano, its red flags flying. Get the B-17s over it. " +
                  "Pick the run-in track they fly: the 109s will meet you on it, and the heavy flak's 88s reach the red shading at its height.", text); y += AtWar ? 140 : 100;

            for (int k = 0; k < Castle.Tracks.Length; k++)
            {
                var (km, hm, guns) = TrackFacts(k);
                var st = Kept(GUI.skin.button, "TurnBattle.Castle:track" + (k == pick ? "on" : "off"), gs_ => { gs_.alignment = TextAnchor.MiddleLeft; gs_.fontStyle = k == pick ? FontStyle.Bold : FontStyle.Normal; gs_.wordWrap = true; });
                st.normal.textColor = st.hover.textColor = k == pick ? trackPicked : GUI.skin.button.normal.textColor;
                if (GUI.Button(new Rect(px, y, pw, 48), $"  {k + 1}   {Castle.Tracks[k].name}\n        {km:F1} km in, at {hm:N0} m, {guns} guns in reach", st)) PickRunIn(k);
                y += 54;
            }
            y += 4;
            GUI.Label(new Rect(px, y, pw, 90), Castle.Tracks[pick].blurb, text); y += 86;
            if (GUI.Button(new Rect(px, y, pw, 48), "Fly this run-in  (Enter)")) { FlyRunIn(); return; }
            y += 56;
            if (GUI.Button(new Rect(px, y, pw, 30), $"Mission: {MissionName}  (M)")) { SwitchMission(); return; }

            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { e.Use(); FlyRunIn(); return; }
                for (int k = 0; k < Castle.Tracks.Length; k++)
                    if (e.keyCode == KeyCode.Alpha1 + k || e.keyCode == KeyCode.Keypad1 + k) { PickRunIn(k); e.Use(); }
                if (e.keyCode == KeyCode.UpArrow) { PickRunIn((pick + Castle.Tracks.Length - 1) % Castle.Tracks.Length); e.Use(); }
                if (e.keyCode == KeyCode.DownArrow) { PickRunIn((pick + 1) % Castle.Tracks.Length); e.Use(); }
                if (e.keyCode == KeyCode.M) { e.Use(); SwitchMission(); }
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && northRect.Contains(e.mousePosition))
            {
                // a click on (or near) a track picks it
                Vector2 m = e.mousePosition - new Vector2(northRect.x, northRect.y);
                var inner = northRect; northRect = new Rect(0, 0, inner.width, inner.height);
                int best = -1; float bestD = 24f;
                for (int k = 0; k < Castle.Tracks.Length; k++)
                {
                    var r = RunInRoute(k);
                    for (int i = 0; i + 2 < r.Length; i++)
                    {
                        Vector2 a = ToNorth(r[i]), b = ToNorth(r[i + 1]);
                        float t = Mathf.Clamp01(Vector2.Dot(m - a, b - a) / Mathf.Max(1e-3f, (b - a).sqrMagnitude));
                        float d = Vector2.Distance(m, a + (b - a) * t);
                        if (d < bestD) { bestD = d; best = k; }
                    }
                }
                northRect = inner;
                if (best >= 0) { PickRunIn(best); e.Use(); }
            }
        }

        /// <summary>The pad on the run-in map: the d-pad picks, A flies, Select switches the mission.</summary>
        void RunInPad()
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            int n = Castle.Tracks.Length;
            if (pad.dpad.up.wasPressedThisFrame) PickRunIn((RunIn + n - 1) % n);
            if (pad.dpad.down.wasPressedThisFrame) PickRunIn((RunIn + 1) % n);
            if (pad.buttonSouth.wasPressedThisFrame) FlyRunIn();
        }

        // ---------- the self-test: -castleshots on the command line ----------

        bool castleShotsStarted;

        void CastleShotsCheck()
        {
            if (castleShotsStarted || Array.IndexOf(Environment.GetCommandLineArgs(), "-castleshots") < 0) return;
            castleShotsStarted = true;
            StartCoroutine(CastleShots());
        }

        /// <summary>
        /// -castleshots (from the title straight into the Squadron, or with -squadron): castle_1 the run-in map, castle_2
        /// the map with Over the Lagoon picked, castle_3 the castle from the valley side, castle_4 close on the keep and its
        /// flags, castle_5 from above as the bombers see it, castle_6 the raid's first turn from behind you, castle_7 the
        /// heavy flak bursting round the formation, castle_8 an 88 in its pit, castle_9 the bombs on the castle;
        /// BMPs beside the game. Then it quits.
        /// </summary>
        System.Collections.IEnumerator CastleShots()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.dataPath);
            System.Collections.IEnumerator Shot(string name, float wait = 1.2f) { yield return new WaitForSeconds(wait); yield return Grab(System.IO.Path.Combine(dir, $"castle_{name}.bmp")); }
            System.Collections.IEnumerator Planning() { while (phase != Phase.Over && (briefing || phase != Phase.Planning || reading != null || thinking != null)) yield return null; }
            PickRunIn(0);
            yield return Shot("1_map", 2f);
            PickRunIn(1);
            yield return Shot("2_map_glacier", 1f);
            PickRunIn(0);
            FlyRunIn();
            yield return Planning();
            var f = castle.Floor;
            Look(f + new Vector3(-260, 70, -380), f + Vector3.up * 18);
            yield return Shot("3_castle", 2f);
            Look(f + new Vector3(-48, 46, -60), f + new Vector3(-9, 34, -8));
            yield return Shot("4_keep_flags", 1f);
            Look(f + new Vector3(-700, 420, -900), f);
            yield return Shot("5_from_the_run_in", 1f);
            view.enabled = true;
            yield return Shot("6_first_turn", 1.5f);
            // fly on until the flak is bursting round the formation, then hold a frame of it
            float speed = playbackSpeed;
            for (int t = 0; t < 40 && phase != Phase.Over; t++)
            {
                yield return Planning();
                if (phase == Phase.Over) break;      // (the raid can be lost before any flak has burst)
                plan.aim = battle.planes[0].Forward; dirty = true;
                Commit();
                while (phase != Phase.Playing && phase != Phase.Over) yield return null;
                bool bursts = last != null && last.traces.Any(tr => tr.shell && tr.burst);
                if (!bursts) { playbackSpeed = 6f; continue; }
                playbackSpeed = 1f;
                var first = last.traces.First(tr => tr.shell && tr.burst);
                float burstT = (first.startFrame + first.points.Count) * (float)last.dt + 0.6f;
                while (phase == Phase.Playing && playT < burstT) yield return null;
                playbackSpeed = 0f;
                var bp = UnityFrame.Pos(first.points[first.points.Count - 1]);
                var me = views[0] != null ? views[0].transform.position : bp;
                Look(me + (me - bp).normalized * 120f + Vector3.up * 40f, bp);
                yield return Shot("7_flak", 0.6f);
                view.enabled = true;
                playbackSpeed = speed;
                break;
            }
            playbackSpeed = speed;
            var g = heavyGuns != null && heavyGuns.Length > 0 ? UnityFrame.Pos(heavyGuns[heavyGuns.Length - 3]) : f;
            Look(g + new Vector3(14, 7, -12), g + Vector3.up * 2.5f);
            yield return Shot("8_gun", 1.5f);
            if (view != null) view.enabled = true;
            // the bombs: fly on (fast) until the first ones land, and look at the castle as they burst
            for (int t = 0; t < 60 && phase != Phase.Over && battle.strike.bombsLanded == 0; t++)
            {
                yield return Planning();
                if (phase == Phase.Over) break;
                plan.aim = battle.planes[0].Forward; dirty = true;
                playbackSpeed = 8f;
                Commit();
                while (phase != Phase.Planning && phase != Phase.Over) yield return null;
            }
            playbackSpeed = speed;
            Look(f + new Vector3(-420, 160, -520), f + Vector3.up * 10);
            yield return Shot("9_bombs", 1.0f);
            Debug.Log($"OODA: castle shots done: {battle.strike.Dropped} bombers dropped, {battle.strike.Struck} on the castle, outcome: {(phase == Phase.Over ? outcome : "still flying")}");
            if (view != null) view.enabled = true;
            Application.Quit();
        }
    }
}
