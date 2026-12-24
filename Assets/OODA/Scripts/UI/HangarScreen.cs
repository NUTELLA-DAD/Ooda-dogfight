using System;
using System.Collections.Generic;
using Ooda.App;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.UI
{
    /// <summary>
    /// The hangar: the player's own plane, pilot and paint. Their plane stands on the apron with its pilot in front of it
    /// (a showroom on the briefing's set, BriefingStage.Hangar), with three tabs down the left: Aircraft (the ones their
    /// rank has unlocked, the rest showing the rank that opens them), Pilot, and Paint (a wartime scheme over the whole
    /// plane, a coloured nose, unit stripes, invasion stripes, insignia and nose art, each type keeping its own). The bar
    /// along the top shows their rank, how far to the next and what it brings. Drag on the plane to swing round it, the
    /// wheel to come closer. What is picked is kept (PlayerHangar) and flown: it becomes the squadron briefing's lead.
    /// </summary>
    public class HangarScreen
    {
        public enum Result { None, Back, Fly }
        enum Tab { Aircraft, Pilot, Paint }

        public bool open;

        /// <summary>The apron the plane stands on (its own, so the squadron briefing's can come and go apart from it).</summary>
        public readonly BriefingStage stage = new BriefingStage();

        Tab tab = Tab.Aircraft;
        int paintRow;                       // the paint row the arrow keys change
        float yaw = -35f, pitch = 12f, zoom = 1.3f;   // the showroom camera (BriefingStage.PlaceShowroomCamera)
        bool dragging;

        /// <summary>The order the Aircraft tab lists the types in: roughly the order the ranks unlock them.</summary>
        static readonly Craft[] CraftOrder =
        {
            Craft.Mustang, Craft.Spitfire, Craft.Hurricane, Craft.Bf109, Craft.Zero, Craft.P47, Craft.Yak3, Craft.Fw190,
            Craft.Hellcat, Craft.Corsair, Craft.P38, Craft.Me262, Craft.Phantom, Craft.F15, Craft.Su27,
        };
        static readonly PilotKind[] Pilots = (PilotKind[])Enum.GetValues(typeof(PilotKind));

        // the paint tab's rows, in the order they are listed
        const int RowCamo = 0, RowNose = 1, RowStripes = 2, RowInvasion = 3, RowInsignia = 4, RowArt = 5, Rows = 6;
        static readonly string[] RowNames = { "SCHEME", "NOSE", "STRIPES", "INVASION STRIPES", "INSIGNIA", "NOSE ART" };

        GUIStyle bar, title, tabOn, tabOff, rowOn, rowOff, rowLocked, label, small, dim, gold, button, buttonHot;
        Texture2D white;
        static readonly Color Panel = new Color(0.09f, 0.11f, 0.08f, 0.90f), Olive = new Color(0.25f, 0.27f, 0.16f),
                              Cream = new Color(0.95f, 0.91f, 0.78f), Gold = new Color(0.98f, 0.78f, 0.22f), Locked = new Color(0.55f, 0.55f, 0.50f);

        Craft Plane => PlayerHangar.Craft;

        /// <summary>Open the hangar on the player's plane, and put it at the head of the squadron briefing's flight.</summary>
        public void Open()
        {
            open = true;
            yaw = -35f; pitch = 12f; zoom = 1.3f;
            PlayerHangar.RankSeen();
            ToSetup();
        }

        /// <summary>The player's plane and pilot as the squadron briefing's lead (the plane the player flies).</summary>
        public static void ToSetup()
        {
            var s = DogfightSetupScreen.Chosen;
            s.FitPilots();
            s.ours[0] = PlayerHangar.Craft;
            s.oursPilots[0] = PlayerHangar.Pilot;
            s.FitLoadouts();
            DogfightSetupScreen.Save();
        }

        /// <summary>
        /// At start-up: a player who has never opened the hangar keeps the lead they had picked in the briefing (if their rank
        /// has unlocked it); after that the hangar's plane leads. Either way a lead their rank hasn't unlocked gives way.
        /// </summary>
        public static void Reconcile()
        {
            var s = DogfightSetupScreen.Chosen;
            s.FitPilots();
            if (!PlayerHangar.HasCraft && Hangar.Unlocked(s.ours[0], PlayerHangar.Rank))
            {
                PlayerHangar.Craft = s.ours[0];
                if (Hangar.Unlocked(s.oursPilots[0], PlayerHangar.Rank)) PlayerHangar.Pilot = s.oursPilots[0];
            }
            if (s.ours[0] != PlayerHangar.Craft || s.oursPilots[0] != PlayerHangar.Pilot) ToSetup();
        }

        /// <summary>Every frame (from the title's Update): the apron while the hangar is open, its plane, and the camera.</summary>
        public void Tick(Camera cam, float dt)
        {
            if (!open) { if (stage.Built) stage.Close(); dragging = false; return; }
            if (!stage.Built) stage.Open(cam);
            var s = DogfightSetupScreen.Chosen;
            stage.Sync(s);
            stage.ShowLeadOnly();
            stage.Pick(stage.ours.Count > 0 ? stage.ours[0] : null);
            stage.Tick(dt);
            if (!dragging) yaw += dt * 4f;   // a slow turn of the turntable while nobody is swinging it
            stage.PlaceShowroomCamera(yaw, pitch, zoom);
        }

        /// <summary>Keys and the pad, from the title's Update while open: Esc (pad B) back, Enter (pad Start) fly, Tab or the
        /// bumpers change tab, up and down pick, left and right change the picked paint row.</summary>
        public Result Keys()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool Kb(Func<Keyboard, UnityEngine.InputSystem.Controls.ButtonControl> k) => kb != null && k(kb).wasPressedThisFrame;
            bool Pad(Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b) => pad != null && b(pad).wasPressedThisFrame;
            if (Kb(k => k.escapeKey) || Pad(p => p.buttonEast)) return Result.Back;
            if (Kb(k => k.enterKey) || Kb(k => k.numpadEnterKey) || Pad(p => p.startButton)) return Result.Fly;
            if (Kb(k => k.tabKey) || Pad(p => p.rightShoulder)) tab = (Tab)(((int)tab + 1) % 3);
            if (Pad(p => p.leftShoulder)) tab = (Tab)(((int)tab + 2) % 3);
            if (Kb(k => k.digit1Key)) tab = Tab.Aircraft;
            if (Kb(k => k.digit2Key)) tab = Tab.Pilot;
            if (Kb(k => k.digit3Key)) tab = Tab.Paint;
            int dy = (Kb(k => k.downArrowKey) || Kb(k => k.sKey) || Pad(p => p.dpad.down) ? 1 : 0) - (Kb(k => k.upArrowKey) || Kb(k => k.wKey) || Pad(p => p.dpad.up) ? 1 : 0);
            int dx = (Kb(k => k.rightArrowKey) || Kb(k => k.dKey) || Pad(p => p.dpad.right) ? 1 : 0) - (Kb(k => k.leftArrowKey) || Kb(k => k.aKey) || Pad(p => p.dpad.left) ? 1 : 0);
            if (tab == Tab.Aircraft && dy != 0) StepCraft(dy);
            if (tab == Tab.Pilot && dy != 0) StepPilot(dy);
            if (tab == Tab.Paint)
            {
                if (dy != 0) paintRow = (paintRow + dy + Rows) % Rows;
                if (dx != 0) StepPaint(paintRow, dx);
            }
            return Result.None;
        }

        // ---------- the picks ----------

        void SetCraft(Craft c)
        {
            if (!Hangar.Unlocked(c, PlayerHangar.Rank)) return;
            PlayerHangar.Craft = c;
            ToSetup();
        }

        void SetPilot(PilotKind p)
        {
            if (!Hangar.Unlocked(p, PlayerHangar.Rank)) return;
            PlayerHangar.Pilot = p;
            ToSetup();
        }

        /// <summary>The next unlocked type up or down the list.</summary>
        void StepCraft(int by)
        {
            int i = Array.IndexOf(CraftOrder, Plane);
            for (int n = 0; n < CraftOrder.Length; n++)
            {
                i = (i + by + CraftOrder.Length) % CraftOrder.Length;
                if (Hangar.Unlocked(CraftOrder[i], PlayerHangar.Rank)) { SetCraft(CraftOrder[i]); return; }
            }
        }

        void StepPilot(int by)
        {
            int i = Array.IndexOf(Pilots, PlayerHangar.Pilot);
            for (int n = 0; n < Pilots.Length; n++)
            {
                i = (i + by + Pilots.Length) % Pilots.Length;
                if (Hangar.Unlocked(Pilots[i], PlayerHangar.Rank)) { SetPilot(Pilots[i]); return; }
            }
        }

        /// <summary>The next unlocked option of an enum, up or down.</summary>
        static T Next<T>(T now, int by, Func<T, bool> unlocked) where T : Enum
        {
            var all = (T[])Enum.GetValues(typeof(T));
            int i = Array.IndexOf(all, now);
            for (int n = 0; n < all.Length; n++)
            {
                i = (i + by + all.Length) % all.Length;
                if (unlocked(all[i])) return all[i];
            }
            return now;
        }

        void StepPaint(int row, int by)
        {
            var s = PlayerHangar.PaintFor(Plane);
            int rank = PlayerHangar.Rank;
            switch (row)
            {
                case RowCamo: s.camo = Next(s.camo, by, c => Hangar.Unlocked(c, rank)); break;
                case RowNose: s.nose = Next(s.nose, by, _ => true); break;
                case RowStripes: s.stripes = Next(s.stripes, by, _ => true); break;
                case RowInvasion: s.invasion = Next(s.invasion, by, _ => true); break;
                case RowInsignia: s.insignia = Next(s.insignia, by, _ => true); break;
                case RowArt: s.art = Next(s.art, by, a => Hangar.Unlocked(a, rank)); break;
            }
            PlayerHangar.SetPaint(Plane, s);
        }

        static string RowValue(PaintScheme s, int row) => row switch
        {
            RowCamo => Hangar.Name(s.camo),
            RowNose => Hangar.Name(s.nose),
            RowStripes => Hangar.Name(s.stripes),
            RowInvasion => Hangar.Name(s.invasion),
            RowInsignia => Hangar.Name(s.insignia),
            _ => s.art == NoseArt.KillMarks ? $"Kill Marks ({PlayerHangar.KillMarks})" : Hangar.Name(s.art),
        };

        /// <summary>Which colour a row picks, if it picks one (and the paint it is on is showing).</summary>
        static bool RowHasColour(PaintScheme s, int row) =>
            row == RowNose && s.nose != NoseStyle.None || row == RowStripes && s.stripes != StripeStyle.None || row == RowArt && (s.art == NoseArt.Flames || s.art == NoseArt.Lightning || s.art == NoseArt.KillMarks);

        static int ColourOf(PaintScheme s, int row) => row == RowNose ? s.noseColour : row == RowStripes ? s.stripeColour : s.artColour;

        static PaintScheme WithColour(PaintScheme s, int row, int c)
        {
            if (row == RowNose) s.noseColour = c;
            else if (row == RowStripes) s.stripeColour = c;
            else s.artColour = c;
            return s;
        }

        // ---------- drawing ----------

        void Styles()
        {
            if (bar != null) return;
            white = Texture2D.whiteTexture;
            GUIStyle Stencil(int size, Color ink)
            {
                var st = new GUIStyle(GUI.skin.label) { font = BriefingStyle.Stencil, fontSize = size, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                st.normal.textColor = st.hover.textColor = ink;
                return st;
            }
            bar = Stencil(40, Cream);
            bar.alignment = TextAnchor.MiddleCenter;
            title = Stencil(24, Gold);
            tabOn = new GUIStyle(GUI.skin.button) { font = BriefingStyle.Stencil, fontSize = 20 };
            tabOn.normal.textColor = tabOn.hover.textColor = Gold;
            tabOff = new GUIStyle(tabOn);
            tabOff.normal.textColor = tabOff.hover.textColor = Cream;
            rowOff = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 8, 2, 2) };
            rowOn = new GUIStyle(rowOff) { fontStyle = FontStyle.Bold };
            rowOn.normal.textColor = rowOn.hover.textColor = Gold;
            rowLocked = new GUIStyle(rowOff);
            rowLocked.normal.textColor = rowLocked.hover.textColor = Locked;
            label = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            label.normal.textColor = Cream;
            small = new GUIStyle(label) { fontSize = 13, wordWrap = true };
            dim = new GUIStyle(small);
            dim.normal.textColor = BriefingStyle.DimGreen;
            gold = new GUIStyle(label) { fontSize = 15 };
            gold.normal.textColor = Gold;
            button = new GUIStyle(GUI.skin.button) { font = BriefingStyle.Stencil, fontSize = 22 };
            buttonHot = new GUIStyle(button);
            buttonHot.normal.textColor = buttonHot.hover.textColor = Gold;
        }

        void Fill(Rect r, Color c)
        {
            var keep = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = keep;
        }

        /// <summary>Draw the hangar (inside OnGUI, after BriefingStyle.Use). Returns Back or Fly when one is pressed.</summary>
        public Result Draw(float sw, float sh)
        {
            Styles();
            var result = Result.None;
            float k = Mathf.Min(sw / 1280f, sh / 720f);   // laid out for 1280 x 720 and scaled to fit
            var keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1)) * keep;
            float w = sw / k, h = sh / k;
            const float TopH = 74, BotH = 74;
            int rank = PlayerHangar.Rank, xp = PlayerHangar.Xp;

            // the top bar: HANGAR, and the player's rank with a bar to the next
            Fill(new Rect(0, 0, w, TopH), Olive);
            Fill(new Rect(0, TopH - 3, w, 3), new Color(0.13f, 0.14f, 0.08f));
            GUI.Label(new Rect(24, 6, 300, TopH - 12), "HANGAR", new GUIStyle(bar) { alignment = TextAnchor.MiddleLeft });
            var rankSt = new GUIStyle(title) { alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(w - 724, 8, 700, 30), $"{Hangar.Ranks[rank].name.ToUpperInvariant()}  ·  {xp:N0} XP", rankSt);
            var pb = new Rect(w - 424, 42, 400, 12);
            Fill(pb, new Color(0.05f, 0.06f, 0.04f, 0.9f));
            Fill(new Rect(pb.x + 1, pb.y + 1, (pb.width - 2) * (float)Hangar.RankProgress(xp), pb.height - 2), Gold);
            string next = Hangar.NextUnlocks(rank);
            var nextSt = new GUIStyle(dim) { alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Clip };
            GUI.Label(new Rect(w - 924, 54, 900, 18), next == null ? "Top rank: everything is yours" :
                $"{Hangar.Ranks[rank + 1].xp - xp:N0} XP to {Hangar.Ranks[rank + 1].name}: {next}", nextSt);

            // the left panel: three tabs and the picks
            var panel = new Rect(16, TopH + 12, 430, h - TopH - BotH - 24);
            Fill(panel, Panel);
            float tw = (panel.width - 24) / 3f;
            string[] tabs = { "AIRCRAFT", "PILOT", "PAINT" };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(panel.x + 8 + i * (tw + 4), panel.y + 8, tw, 38), tabs[i], (int)tab == i ? tabOn : tabOff)) tab = (Tab)i;
            var body = new Rect(panel.x + 10, panel.y + 56, panel.width - 20, panel.height - 64);
            if (tab == Tab.Aircraft) AircraftTab(body, rank);
            else if (tab == Tab.Pilot) PilotTab(body, rank);
            else PaintTab(body, rank);

            // the bar along the foot: back, and fly in this plane
            float by = h - BotH;
            Fill(new Rect(0, by, w, BotH), Olive);
            if (GUI.Button(new Rect(20, by + 12, 160, BotH - 24), "< BACK", button)) result = Result.Back;
            var plane = Plane;
            string who = DogfightSetupScreen.PilotName(PlayerHangar.Pilot, plane);
            GUI.Label(new Rect(200, by + 8, w - 520, 30), $"{DogfightSetup.Name(plane).ToUpperInvariant()}  ·  {who.ToUpperInvariant()}", new GUIStyle(title) { fontSize = 20 });
            GUI.Label(new Rect(200, by + 38, w - 520, 24), DogfightSetupScreen.RoleLine(plane), dim);
            if (GUI.Button(new Rect(w - 280, by + 10, 260, BotH - 20), "FLY  >", buttonHot)) result = Result.Fly;
            var hint = new GUIStyle(dim) { alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(panel.xMax + 20, by - 24, w - panel.xMax - 40, 20), "Drag to turn the plane  ·  wheel to zoom  ·  Tab changes tab  ·  ↑ ↓ pick  ·  ← → change paint", hint);

            // swinging round the plane: a drag or the wheel anywhere off the panel and the bars
            var e = Event.current;
            bool overView = e.mousePosition.y > TopH && e.mousePosition.y < by && !panel.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && e.button == 0 && overView) { dragging = true; e.Use(); }
            else if (e.type == EventType.MouseDrag && dragging)
            {
                yaw += e.delta.x * 0.4f;
                pitch = Mathf.Clamp(pitch + e.delta.y * 0.25f, BriefingStage.ShowPitchMin, BriefingStage.ShowPitchMax);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp) dragging = false;
            else if (e.type == EventType.ScrollWheel && overView) { zoom = Mathf.Clamp(zoom + e.delta.y * 0.05f, BriefingStage.ShowZoomMin, BriefingStage.ShowZoomMax); e.Use(); }

            GUI.matrix = keep;
            return result;
        }

        void AircraftTab(Rect r, int rank)
        {
            float rowH = Mathf.Min(34, (r.height - 4) / CraftOrder.Length);
            for (int i = 0; i < CraftOrder.Length; i++)
            {
                var c = CraftOrder[i];
                bool unlocked = Hangar.Unlocked(c, rank);
                var row = new Rect(r.x, r.y + i * rowH, r.width, rowH - 3);
                string text = unlocked ? DogfightSetup.Name(c) : $"{DogfightSetup.Name(c)}   (rank: {Hangar.Ranks[Hangar.RankFor(c)].name})";
                if (GUI.Button(row, text, c == Plane ? rowOn : unlocked ? rowOff : rowLocked) && unlocked) SetCraft(c);
                if (c == Plane) Fill(new Rect(row.x, row.y, 4, row.height), Gold);
            }
        }

        void PilotTab(Rect r, int rank)
        {
            float rowH = Mathf.Min(40, (r.height - 60) / Pilots.Length);
            var plane = Plane;
            for (int i = 0; i < Pilots.Length; i++)
            {
                var p = Pilots[i];
                bool unlocked = Hangar.Unlocked(p, rank);
                var row = new Rect(r.x, r.y + i * rowH, r.width, rowH - 3);
                string name = p == PilotKind.Usual ? $"Usual ({DogfightSetup.Name(BriefingStage.UsualOf(plane))})" : DogfightSetup.Name(p);
                string text = unlocked ? name : $"{name}   (rank: {Hangar.Ranks[Hangar.RankFor(p)].name})";
                if (GUI.Button(row, text, p == PlayerHangar.Pilot ? rowOn : unlocked ? rowOff : rowLocked) && unlocked) SetPilot(p);
                if (p == PlayerHangar.Pilot) Fill(new Rect(row.x, row.y, 4, row.height), Gold);
            }
            if (plane == Craft.Phantom)
                GUI.Label(new Rect(r.x, r.y + Pilots.Length * rowH + 8, r.width, 44), "The F-4 keeps its own crew of two, whoever you pick.", dim);
        }

        void PaintTab(Rect r, int rank)
        {
            var plane = Plane;
            var s = PlayerHangar.PaintFor(plane);
            GUI.Label(new Rect(r.x, r.y, r.width, 22), $"Your {DogfightSetup.Short(plane)}'s paint (each type keeps its own)", dim);
            float y = r.y + 28;
            for (int row = 0; row < Rows; row++)
            {
                bool on = row == paintRow;
                if (on) Fill(new Rect(r.x - 4, y - 2, r.width + 8, RowHasColour(s, row) ? 72 : 46), new Color(1f, 0.85f, 0.4f, 0.10f));
                GUI.Label(new Rect(r.x, y, r.width, 18), RowNames[row], on ? gold : new GUIStyle(label) { fontSize = 14 });
                if (GUI.Button(new Rect(r.x, y + 19, 40, 24), "<", rowOff)) { paintRow = row; StepPaint(row, -1); s = PlayerHangar.PaintFor(plane); }
                GUI.Label(new Rect(r.x + 48, y + 19, r.width - 96, 24), RowValue(s, row), new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
                if (GUI.Button(new Rect(r.xMax - 40, y + 19, 40, 24), ">", rowOff)) { paintRow = row; StepPaint(row, 1); s = PlayerHangar.PaintFor(plane); }
                y += 46;
                if (RowHasColour(s, row))
                {
                    // the colour swatches: the ones not yet earned dimmed
                    float sx = r.x, sz = 22;
                    for (int c = 0; c < Hangar.Colours.Length; c++)
                    {
                        var col = Hangar.Colours[c];
                        bool ok = Hangar.ColourUnlocked(c, rank);
                        var sr = new Rect(sx + c * (sz + 6), y, sz, sz);
                        if (ColourOf(s, row) == c) Fill(new Rect(sr.x - 3, sr.y - 3, sr.width + 6, sr.height + 6), Gold);
                        Fill(sr, ok ? new Color(col.r, col.g, col.b) : new Color(col.r, col.g, col.b, 0.25f));
                        if (GUI.Button(sr, new GUIContent("", ok ? col.name : $"{col.name}: {Hangar.Ranks[col.rank].name}"), GUIStyle.none) && ok)
                        {
                            paintRow = row;
                            PlayerHangar.SetPaint(plane, WithColour(s, row, c));
                            s = PlayerHangar.PaintFor(plane);
                        }
                    }
                    y += 28;
                }
            }
            y += 6;
            float bw = (r.width - 10) / 2;
            if (GUI.Button(new Rect(r.x, y, bw, 34), "WARTIME SCHEME", rowOff)) PlayerHangar.SetPaint(plane, Hangar.Wartime(plane));
            if (GUI.Button(new Rect(r.x + bw + 10, y, bw, 34), "FACTORY PAINT", rowOff)) PlayerHangar.SetPaint(plane, PaintScheme.Factory);
            y += 42;
            if (!string.IsNullOrEmpty(GUI.tooltip)) GUI.Label(new Rect(r.x, y, r.width, 20), GUI.tooltip, gold);
            else if (rank < Hangar.Ranks.Length - 1) GUI.Label(new Rect(r.x, y, r.width, 40), "More schemes, nose art and colours open as you climb the ranks.", dim);
        }
    }
}
