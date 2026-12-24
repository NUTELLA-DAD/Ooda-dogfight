using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ooda.Flight;
using Ooda.Turn.Core;
using Unity.Collections;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Ooda.Turn
{
    /// <summary>
    /// Film mode, for trailers and montages: the director's cut of AI fights, recorded to video with the game's own sound.
    ///
    /// <c>-film &lt;folder&gt;</c> with <c>-dogfightbot 1</c> (and the usual -dogfightcraft, -dogfightstart, -dogfightarena):
    /// the bot flies fights until one has enough action in it, then plays it through the after-action replay's director
    /// (TurnBattle.Director) and records every frame at a locked 30 fps (Time.captureFramerate, so the slow motion is
    /// really slow) to <c>fightN.mp4</c> in the folder, through ffmpeg, with the sound the replay plays captured in step to
    /// <c>fightN.wav</c> (AudioRenderer). Then it flies on until it has filmed enough fights, and quits.
    ///
    /// For a film the director changes in three ways: the flight-path lines are hidden; a gun pass that misses by a whisker
    /// gets its own shot (the target breaking away from the tracers, caption BREAK); and the camera zooms in until the
    /// aircraft it films fills a good part of the frame and keeps it near the middle, turning toward it when it drifts
    /// out of a small box round the centre.
    /// The director's captions are not drawn (the picture is rendered off screen): each frame's shot, caption and where the
    /// aircraft sit in the picture go to <c>fightN.csv</c>, for cutting and titling the film afterwards.
    ///
    /// Switches: -filmfights N how many fights to film (1); -filmtries N the most fights flown looking (20);
    /// -filmscore N the least action a fight needs (missiles 2 each, kills 3, near-miss breaks 1; default 6);
    /// -filmturns N the turn limit of each fight (30); -filmkits Missiles,Radar every fighter's loadout (Missiles, and Radar on
    /// the jets); -filmrange Close|Medium|Far how far apart the fights start; -filmsize 1920x1080; -filmffmpeg &lt;path to ffmpeg.exe&gt; (ffmpeg on the PATH).
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the film's numbers ----------

        /// <summary>The frame rate the film is recorded at.</summary>
        const int FilmFps = 30;
        /// <summary>Near misses from one shooter on one target, this close together (s), make one pass.</summary>
        const float FilmBreakGap = 1.0f;
        /// <summary>The fewest near-miss packets that make a pass worth a BREAK shot.</summary>
        const int FilmBreakPackets = 3;
        /// <summary>The box round the centre the filmed aircraft may wander in, as a share of half the vertical field of view.</summary>
        const float FilmCentreBox = 0.16f;
        /// <summary>How fast the camera turns to bring a wandering aircraft back into the box (per second, eased).</summary>
        const float FilmCentreEase = 7f;
        /// <summary>How much of the frame's height the filmed aircraft should fill (the camera zooms in to it, never out).</summary>
        const float FilmFill = 0.5f;
        /// <summary>The same for the target of a gun pass, smaller: the shooter is in the foreground and the tracers need room.</summary>
        const float FilmGunsFill = 0.3f;
        /// <summary>A fighter's size for that, m (wingspan and length are both about 11 to 12 m; a bomber is Scale times it).</summary>
        const float FilmPlaneM = 12f;
        /// <summary>The narrowest lens the film zooms to, degrees of vertical field of view.</summary>
        const float FilmMinFov = 6f;

        string filmDir, filmFfmpeg = "ffmpeg";
        bool filming;
        int filmTries, filmMaxTries = 20, filmWanted = 1, filmDone, filmMinScore = 6;
        int filmW = 1920, filmH = 1080;
        RenderTexture filmRt;
        Texture2D filmTex;
        byte[] filmBytes;
        Process filmEnc;
        Stream filmPipe;
        readonly List<float> filmAudio = new List<float>();
        bool filmAudioOn;
        int filmShotSeen = -1;
        Quaternion filmTurn = Quaternion.identity;
        float filmFov = 50;

        /// <summary>From BotSetUp: is this a film run? Reads the film's switches and arms every fighter with missiles.</summary>
        void FilmSetUp(string[] args)
        {
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            filmDir = Arg("-film");
            if (filmDir == null) return;
            Directory.CreateDirectory(filmDir);
            if (int.TryParse(Arg("-filmfights"), out int n)) filmWanted = Math.Max(1, n);
            if (int.TryParse(Arg("-filmtries"), out n)) filmMaxTries = Math.Max(1, n);
            if (int.TryParse(Arg("-filmscore"), out n)) filmMinScore = n;
            if (int.TryParse(Arg("-filmturns"), out n)) botTurnLimit = Math.Max(1, n);
            if (Arg("-filmffmpeg") is string ff) filmFfmpeg = ff;
            if (Arg("-filmsize") is string size)
            {
                var wh = size.Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h)) { filmW = w & ~1; filmH = h & ~1; }
            }
            if (Enum.TryParse(Arg("-filmrange") ?? "", true, out DogfightSetup.Range range)) dogSetup.range = range;   // how far apart they start
            // every fighter carries missiles (and the jets radar missiles), with its guns, flares and chaff as always
            var kits = (Arg("-filmkits") ?? "Missiles,Radar").Split(',').Select(x => Enum.TryParse(x.Trim(), true, out Kit k) ? k : Kit.Missiles).ToArray();
            var l = new Loadout(kits[0], kits.Length > 1 ? kits[1] : Kit.Predictor);
            dogSetup.arcade = true;
            dogSetup.bomberDefense = false;
            dogSetup.customBoard = false;
            dogSetup.oursLoadouts = Enumerable.Repeat(l, dogSetup.ours.Length).ToArray();
            dogSetup.theirsLoadouts = Enumerable.Repeat(l, dogSetup.theirs.Length).ToArray();
            dogSetup.FitLoadouts();
            Application.runInBackground = true;
            botFights = int.MaxValue;
            director = true;
        }

        /// <summary>From BotUpdate when a fight is over: true when film mode took it (filming it, or flying another).</summary>
        bool FilmFightOver()
        {
            if (filmDir == null) return false;
            if (filming) return true;
            filmTries++;
            DirectorBuild();   // the moments on the tape, to judge the fight by
            int missiles = dChains.Count, kills = dMoments.Count(m => m.downed), breaks = dShots.Count(s => s.caption == "BREAK");
            int fooled = dShots.Count(s => s.kind == ShotKind.Evade), hits = dShots.Count(s => s.kind == ShotKind.Impact);
            int score = 2 * missiles + 3 * kills + breaks;
            Debug.Log($"OODA film: fight {filmTries} over after {tape.Count} turns: {missiles} missiles ({hits} hit, {fooled} shaken off), {kills} down, {breaks} breaks; score {score} (wants {filmMinScore})");
            if (score < filmMinScore && filmTries < filmMaxTries) { Restart(); return true; }
            if (score < filmMinScore) Debug.Log("OODA film: out of tries; filming the last fight anyway.");
            StartCoroutine(FilmRun());
            return true;
        }

        IEnumerator FilmRun()
        {
            filming = true;
            int no = ++filmDone;
            string stem = Path.Combine(filmDir, $"fight{no}");
            StartReplay();
            director = true;
            if (gauge != null) gauge.gameObject.SetActive(false);
            var cam = view.Cam;
            filmRt = new RenderTexture(filmW, filmH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            filmTex = new Texture2D(filmW, filmH, TextureFormat.RGB24, false);
            filmBytes = new byte[filmW * filmH * 3];
            cam.targetTexture = filmRt;
            Time.captureFramerate = FilmFps;
            File.WriteAllText(stem + "-shots.txt", string.Join("\n", dShots.Select((s, i) =>
                $"{i}\t{s.from:F2}-{s.to:F2}\t{s.kind}\tx{s.speed:0.##}\t{(HasView(s.a) ? TapeName(s.a) : "-")}\t{(HasView(s.b) ? TapeName(s.b) : "-")}\t{s.caption}\t{s.sub}")));
            var csv = new StringBuilder("frame,tape,shot,kind,caption,sub,ax,ay,az,bx,by,bz,firingA,firingB,flares,speed\n");

            filmEnc = StartEncoder(stem + ".mp4");
            filmPipe = filmEnc?.StandardInput.BaseStream;
            filmAudio.Clear();
            Ooda.Audio.GameAudio.Silent = false;
            filmAudioOn = AudioRenderer.Start();
            if (!filmAudioOn) Debug.LogWarning("OODA film: AudioRenderer would not start; the film will be silent.");

            int frame = 0;
            yield return null;   // the replay's first frame shown, the director's first shot placed
            while (replaying && !replayAtEnd)
            {
                yield return new WaitForEndOfFrame();
                // the picture
                var was = RenderTexture.active;
                RenderTexture.active = filmRt;
                filmTex.ReadPixels(new Rect(0, 0, filmW, filmH), 0, 0, false);
                RenderTexture.active = was;
                filmTex.GetRawTextureData<byte>().CopyTo(filmBytes);
                try { filmPipe?.Write(filmBytes, 0, filmBytes.Length); }
                catch (Exception e) { Debug.LogError($"OODA film: ffmpeg stopped taking frames ({e.Message})"); filmPipe = null; }
                // the sound of the same frame
                if (filmAudioOn)
                {
                    int count = AudioRenderer.GetSampleCountForCaptureFrame();
                    int ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                    if (count > 0)
                    {
                        using var buf = new NativeArray<float>(count * ch, Allocator.Temp);
                        AudioRenderer.Render(buf);
                        for (int i = 0; i < buf.Length; i++) filmAudio.Add(buf[i]);
                    }
                }
                csv.Append(FilmRow(frame++, cam));
                if (frame > FilmFps * 60 * 6) break;   // six minutes at most: a stuck replay
            }

            if (filmAudioOn) AudioRenderer.Stop();
            Ooda.Audio.GameAudio.Silent = true;
            Time.captureFramerate = 0;
            cam.targetTexture = null;
            File.WriteAllText(stem + ".csv", csv.ToString());
            WriteWav(stem + ".wav", filmAudio, AudioSettings.outputSampleRate, AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
            try { filmPipe?.Close(); } catch (Exception) { }
            if (filmEnc != null) { filmEnc.WaitForExit(120000); filmEnc.Dispose(); filmEnc = null; }
            filmPipe = null;
            Destroy(filmRt); Destroy(filmTex);
            Debug.Log($"OODA film: fight {no} filmed, {frame} frames ({frame / (float)FilmFps:F1} s), to {stem}.mp4");
            StopReplay();
            filming = false;
            if (filmDone >= filmWanted)
            {
                Debug.Log("OODA film: done.");
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
                bot = false;
                yield break;
            }
            filmTries = 0;
            Restart();
        }

        Process StartEncoder(string path)
        {
            var psi = new ProcessStartInfo
            {
                FileName = filmFfmpeg,
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {filmW}x{filmH} -r {FilmFps} -i - -vf vflip -c:v libx264 -preset fast -crf 14 -pix_fmt yuv420p \"{path}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            };
            try { return Process.Start(psi); }
            catch (Exception e) { Debug.LogError($"OODA film: could not start ffmpeg ({filmFfmpeg}): {e.Message}"); return null; }
        }

        /// <summary>One line of the film's log: the shot, its caption, and where its two aircraft sit in the picture (0..1, z behind the camera if negative).</summary>
        string FilmRow(int frame, Camera cam)
        {
            var inv = CultureInfo.InvariantCulture;
            int i = dShots.Count > 0 ? ShotAt(DNow) : -1;
            var sh = i >= 0 ? dShots[i] : null;
            string Vp(int s)
            {
                if (!HasView(s)) return ",,";
                var v = cam.WorldToViewportPoint(Pos(s));
                return string.Format(inv, "{0:F3},{1:F3},{2:F0}", v.x, v.y, v.z);
            }
            bool Firing(int s)
            {
                if (s < 0 || tape.Count == 0) return false;
                var t = tape[rTurn];
                var fr = s < t.result.frames.Length ? t.result.frames[s] : null;
                return fr != null && fr[Mathf.Min(fr.Length - 1, ReplayFrameNo(t))].firing;
            }
            int flares = 0;
            if (tape.Count > 0)
            {
                var r = tape[rTurn].result;
                int now = ReplayFrameNo(tape[rTurn]);
                foreach (var f in r.flares) if (now >= f.startFrame && now < f.startFrame + f.points.Count) flares++;
            }
            string Q(string x) => x == null ? "" : "\"" + x.Replace("\"", "'") + "\"";
            return string.Format(inv, "{0},{1:F3},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11:F2}\n",
                frame, DNow, i, sh?.kind.ToString() ?? "", Q(sh?.caption), Q(sh?.sub), Vp(sh?.a ?? -1), Vp(sh?.b ?? -1),
                Firing(sh?.a ?? -1) ? 1 : 0, Firing(sh?.b ?? -1) ? 1 : 0, flares, ReplaySpeeds[rSpeed] * dSpeed);
        }

        static void WriteWav(string path, List<float> samples, int rate, int channels)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Count * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }

        // ---------- the director's extra shot: breaking away from a stream of tracers ----------

        /// <summary>
        /// From DirectorBuild, in film mode only: gun passes that missed by a whisker (FilmBreakPackets near-miss packets or
        /// more from one shooter on one target, with no hit among them) become shots over the shooter's shoulder at the
        /// target rolling away from the tracers, captioned BREAK. The harder the target rolls, the more the shot is wanted.
        /// </summary>
        void FilmBreakShots(List<Shot> wanted)
        {
            if (filmDir == null) return;
            var near = new List<(float t, int owner, int target)>();
            for (int k = 0; k < tape.Count; k++)
            {
                var r = tape[k].result;
                foreach (var tr in r.traces)
                    if (!tr.missile && !tr.shell && tr.Near && HasView(tr.owner) && HasView(tr.closestTarget) && tapeSide[tr.owner] != tapeSide[tr.closestTarget])
                        near.Add((dTurnStart[k] + (float)(tr.startFrame * r.dt), tr.owner, tr.closestTarget));
            }
            near.Sort((x, y) => x.t.CompareTo(y.t));
            var used = new bool[near.Count];
            for (int i = 0; i < near.Count; i++)
            {
                if (used[i]) continue;
                var (t0, owner, target) = near[i];
                float t1 = t0; int count = 1;
                used[i] = true;
                for (int j = i + 1; j < near.Count && near[j].t - t1 < FilmBreakGap; j++)
                {
                    if (used[j] || near[j].owner != owner || near[j].target != target) continue;
                    used[j] = true; t1 = near[j].t; count++;
                }
                if (count < FilmBreakPackets) continue;
                // no hits on the target in the pass (that is a GUNS shot already), and the target still flying
                bool hit = dMoments.Exists(m => m.target == target && m.at < t1 + 0.6f && m.end > t0 - 0.6f && m.kind != MomentKind.Missile);
                if (hit || TapeDown(target, t1)) continue;
                float roll = RollOver(target, t0 - 0.4f, t1 + 0.8f);
                wanted.Add(new Shot
                {
                    kind = ShotKind.Guns, from = t0 - 0.9f, to = t1 + 0.9f, a = owner, b = target, speed = 0.55f,
                    priority = 2.5f + Mathf.Clamp01(roll / 180f), side = (i & 1) == 0 ? 1 : -1,
                    caption = "BREAK", sub = $"{TapeName(target)} rolls out of {TapeName(owner)}'s guns",
                });
            }
        }

        /// <summary>How far aircraft s rolls between T0 and T1, in degrees (the sum of its bank's changes).</summary>
        float RollOver(int s, float T0, float T1)
        {
            float total = 0, last = float.NaN;
            for (float T = Mathf.Max(0, T0); T <= Mathf.Min(DTotal, T1); T += 0.1f)
            {
                int k = TurnAt(T);
                var r = tape[k].result;
                var fr = s < r.frames.Length ? r.frames[s] : null;
                if (fr == null || fr.Length == 0) continue;
                var f = fr[Mathf.Clamp(Mathf.RoundToInt((T - dTurnStart[k]) / (float)r.dt), 0, fr.Length - 1)];
                Vector3 fwd = UnityFrame.Pos(f.vel), up = UnityFrame.Pos(f.up);
                if (fwd.sqrMagnitude < 1e-4f || up.sqrMagnitude < 1e-4f) continue;
                fwd.Normalize();
                Vector3 level = Vector3.ProjectOnPlane(Vector3.up, fwd);
                if (level.sqrMagnitude < 1e-4f) continue;
                float bank = Vector3.SignedAngle(level, Vector3.ProjectOnPlane(up, fwd), fwd);
                if (!float.IsNaN(last)) total += Mathf.Abs(Mathf.DeltaAngle(last, bank));
                last = bank;
            }
            return total;
        }

        // ---------- keeping the aircraft in the middle ----------

        /// <summary>What a shot is about, for the camera to keep near the middle of the frame; false when it has nothing to keep.</summary>
        bool FilmSubject(Shot sh, out Vector3 at)
        {
            at = default;
            int a = HasView(sh.a) ? sh.a : -1, b = HasView(sh.b) ? sh.b : -1;
            switch (sh.kind)
            {
                case ShotKind.TwoShot:
                    if (a < 0 || b < 0) goto default;
                    at = (Pos(a) + Pos(b)) * 0.5f; return true;
                case ShotKind.MissileCam:
                case ShotKind.Guns:
                case ShotKind.Impact:
                case ShotKind.Evade:
                case ShotKind.Kill:
                    if (b >= 0) { at = Pos(b); return true; }
                    goto default;
                default:
                    if (a < 0) return false;
                    at = Pos(a); return true;
            }
        }

        /// <summary>
        /// In film mode, after the director has placed the camera: zoom in until the aircraft fills enough of the frame
        /// (FilmFill; both of them in a two-shot), and turn toward it when it strays out of a small box round the middle
        /// (FilmCentreBox). Both ease, so the picture never jerks, and start afresh on each cut. Never wider than the
        /// director's own lens.
        /// </summary>
        void FilmCompose(Shot sh)
        {
            if (filmDir == null || !filming || view == null) return;
            Vector3 pos = view.cinePos, look = view.cineLook - pos;
            if (look.sqrMagnitude < 1e-4f || !FilmSubject(sh, out var at)) return;
            Vector3 to = at - pos;
            if (to.sqrMagnitude < 1e-2f || Vector3.Dot(to, look) <= 0 && sh.kind == ShotKind.MissileCam) return;
            bool fresh = dShot != filmShotSeen;
            if (fresh) filmShotSeen = dShot;
            float k = fresh ? 1 : 1 - Mathf.Exp(-FilmCentreEase * Time.unscaledDeltaTime);

            // the lens: tight enough that the aircraft is FilmFill of the frame's height
            float fov = view.cineFov, want = fov;
            int a = HasView(sh.a) ? sh.a : -1, b = HasView(sh.b) ? sh.b : -1;
            float Span(int s, Vector3 p) => 2f * Mathf.Atan(FilmPlaneM * 0.5f * Scale(s) / Mathf.Max(1f, Vector3.Distance(p, pos))) * Mathf.Rad2Deg;
            switch (sh.kind)
            {
                case ShotKind.Impact: case ShotKind.Evade: case ShotKind.Kill: case ShotKind.Chase: case ShotKind.Flyby:
                {
                    int s = sh.kind == ShotKind.Chase || sh.kind == ShotKind.Flyby || b < 0 ? a : b;
                    if (s >= 0) want = Span(s, Pos(s)) / FilmFill;
                    break;
                }
                case ShotKind.Guns:
                    if (b >= 0) want = Span(b, Pos(b)) / FilmGunsFill;
                    break;
                case ShotKind.TwoShot:
                    if (a >= 0 && b >= 0)
                    {
                        // both in: their spread across the screen's width, and a plane's size round each
                        float aspect = filmW / (float)filmH;
                        float spread = Vector3.Angle(Pos(a) - pos, Pos(b) - pos) + Span(a, Pos(a)) + Span(b, Pos(b));
                        float h = spread / 0.7f;   // their spread is 70 % of the width
                        want = 2f * Mathf.Atan(Mathf.Tan(h * 0.5f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg;
                        want = Mathf.Max(want, Span(a, Pos(a)) / FilmFill);
                    }
                    break;
            }
            want = Mathf.Clamp(want, FilmMinFov, fov);
            filmFov = fresh ? want : Mathf.Lerp(filmFov, want, k);
            view.cineFov = filmFov;

            // the aim: back into the box round the middle
            float box = filmFov * 0.5f * FilmCentreBox;
            float off = Vector3.Angle(look, to);
            Quaternion turn = off > box ? Quaternion.FromToRotation(look, Vector3.Slerp(look.normalized, to.normalized, (off - box) / off)) : Quaternion.identity;
            filmTurn = fresh ? turn : Quaternion.Slerp(filmTurn, turn, k);
            view.cineLook = pos + filmTurn * look;
        }
    }
}
