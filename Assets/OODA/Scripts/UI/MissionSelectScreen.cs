using System;
using System.Collections;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.UI
{
    /// <summary>
    /// The mission briefing, after the squadron briefing's Ready: your flight gathered round a map table on the apron
    /// (BriefingStage.ShowTable), the island drawn on it as a painted map from the terrain itself with the city out at sea
    /// to the east and the cloud sea to the south-east, a numbered pin at each of the Alpine Campaign's missions (Campaign.All) and a dotted route joining them.
    /// The missions are listed top left, the picked one's name, objective, wingmen, bandits and difficulty on the right.
    /// Launch Mission flies the dogfight over the picked mission's arena with the flight and the start picked before;
    /// Back returns to the squadron briefing. ↑ ↓ (or 1 to 6, or a click on a pin) pick, Enter launches, Esc goes back.
    /// </summary>
    public class MissionSelectScreen
    {
        public enum Result { None, Back, Pick, Launch }
        public enum Tab { Map = 0, ChessBoard = 1 }

        public bool open;
        /// <summary>Picked campaign mission index (0..Campaign.Count-1), or -1 for Random Arena.</summary>
        public int picked;
        /// <summary>Active tab on the briefing table: 01 Arena Map or 02 3D Chess Board.</summary>
        public Tab activeTab = Tab.Map;

        BriefingStage stage;
        float t;
        bool draggingBoard;
        bool draggingPiece;
        bool hasSelectedPiece;
        bool selOurs = true;
        int selIdx = 0;
        Vector2 dragLast;

        // the map texture: the whole island, the Alps on the left, the east lands (the city, the desert) on the right
        const int TexW = 1024, TexH = 640;
        const float MapW0 = -15400f, MapW1 = 30800f, MapS0 = -12800f;   // the world from past the islets in the west to past them in the east, m
        const float Scale = (TexW - 48f) / (MapW1 - MapW0);             // pixels a metre
        const float MapPy0 = (TexH - 25600f * Scale) / 2;               // the island and its ring of islets, 25.6 km north to south, centred
        // the cloud sea is out to the south-east, off this map: its pin stands in the sea off the south-east coast, among
        // a few painted clouds
        static readonly Vector2 CloudPx = WorldPx(26800f, -11300f);
        static Texture2D map;

        int PreviewArenaIndex => picked >= 0 ? Campaign.Get(picked).arena : 0;

        /// <summary>Open on the stage the squadron briefing stands on: the table goes up, the pick starts on the setup's arena (or -1 for random).</summary>
        public void Open(BriefingStage on, Tab startTab = Tab.Map)
        {
            stage = on;
            open = true;
            activeTab = startTab;
            draggingBoard = false;
            draggingPiece = false;
            hasSelectedPiece = true;
            selOurs = true;
            selIdx = 0;
            var s = DogfightSetupScreen.Chosen;
            picked = s.randomArena ? -1 : Campaign.OfArena(s.arena);
            if (!s.randomArena && picked < 0) picked = 0;
            if (map == null) map = Paint();
            var uv = new Vector2[Campaign.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = MissionUv(i);
            stage.ShowTable(map, uv);
            if (activeTab == Tab.ChessBoard)
            {
                stage.ShowChessBoard(s, PreviewArenaIndex);
                stage.SetSelectedChessPiece(hasSelectedPiece, selOurs, selIdx);
            }
        }

        public void SetTab(Tab tab)
        {
            if (activeTab == tab) return;
            activeTab = tab;
            draggingBoard = false;
            draggingPiece = false;
            if (stage == null || !stage.TableUp) return;
            if (activeTab == Tab.ChessBoard)
            {
                stage.ShowChessBoard(DogfightSetupScreen.Chosen, PreviewArenaIndex);
                stage.SetSelectedChessPiece(hasSelectedPiece, selOurs, selIdx);
            }
            else { stage.HideChessBoard(); stage.PlaceTableCamera(); }
        }

        public void Close()
        {
            open = false;
            draggingBoard = false;
            draggingPiece = false;
            if (stage != null) stage.HideTable();
        }

        /// <summary>Fix the picked arena (or Random Arena when picked == -1) in the setup and keep it for next time.</summary>
        public void Commit()
        {
            var s = DogfightSetupScreen.Chosen;
            if (picked < 0) s.randomArena = true;
            else { s.randomArena = false; s.arena = Campaign.Get(picked).arena; }
            DogfightSetupScreen.Save();
        }

        void Pick(int i)
        {
            // -1 is Random Arena, 0..Campaign.Count-1 are the named arenas
            int total = Campaign.Count + 1;
            int idx = ((i + 1) % total + total) % total;
            picked = idx - 1;
        }

        void ClampSelection(DogfightSetup s)
        {
            if (s == null) return;
            int max = selOurs ? s.Ours : s.Theirs;
            if (selIdx >= max) selIdx = Mathf.Max(0, max - 1);
        }

        void AdjustSelectedPiece(DogfightSetup s, float dAltFt, float dHdgDeg)
        {
            if (s == null) return;
            ClampSelection(s);
            if (!s.customBoard) s.SeedBoardFromPreset(0);
            s.FitBoard();
            var arr = selOurs ? s.oursBoard : s.theirsBoard;
            if (arr == null || selIdx < 0 || selIdx >= arr.Length) return;
            var p = arr[selIdx];
            p.altOffsetFt = Mathf.Clamp(p.altOffsetFt + dAltFt, -3000f, 3000f);
            p.headingDeg = Mathf.Repeat(p.headingDeg + dHdgDeg, 360f);
            arr[selIdx] = p;
        }

        /// <summary>Keys and the pad, from Update while open.</summary>
        public Result Keys()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool Kb(Func<Keyboard, UnityEngine.InputSystem.Controls.ButtonControl> k) => kb != null && k(kb).wasPressedThisFrame;
            bool Pad(Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b) => pad != null && b(pad).wasPressedThisFrame;
            if (Kb(k => k.escapeKey) || Kb(k => k.backspaceKey) || Pad(p => p.buttonEast)) return Result.Back;
            if (Kb(k => k.enterKey) || Kb(k => k.numpadEnterKey) || Pad(p => p.buttonSouth) || Pad(p => p.startButton)) return Result.Launch;
            if (Kb(k => k.tabKey) || Pad(p => p.rightShoulder) || Pad(p => p.leftShoulder))
            {
                SetTab(activeTab == Tab.Map ? Tab.ChessBoard : Tab.Map);
                return Result.None;
            }
            if (activeTab == Tab.Map)
            {
                if (Kb(k => k.upArrowKey) || Kb(k => k.wKey) || Kb(k => k.leftArrowKey) || Kb(k => k.aKey) || Pad(p => p.dpad.up) || Pad(p => p.dpad.left)) Pick(picked - 1);
                if (Kb(k => k.downArrowKey) || Kb(k => k.sKey) || Kb(k => k.rightArrowKey) || Kb(k => k.dKey) || Pad(p => p.dpad.down) || Pad(p => p.dpad.right)) Pick(picked + 1);
                if (kb != null)
                {
                    if (kb[Key.Digit0].wasPressedThisFrame || kb[Key.Numpad0].wasPressedThisFrame) picked = -1;
                    for (int i = 0; i < Campaign.Count && i < 9; i++)
                        if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) picked = i;
                }
            }
            else
            {
                var s = DogfightSetupScreen.Chosen;
                if (Kb(k => k.bKey)) s.bomberDefense = !s.bomberDefense;
                if (Kb(k => k.qKey)) AdjustSelectedPiece(s, 0f, -15f);
                if (Kb(k => k.eKey)) AdjustSelectedPiece(s, 0f, 15f);
                if (Kb(k => k.rKey)) s.customBoard = false;
                if (Kb(k => k.upArrowKey) || Kb(k => k.wKey))
                {
                    if (s.customBoard && hasSelectedPiece) AdjustSelectedPiece(s, 500f, 0f);
                    else s.oursAltOffsetFt = Mathf.Clamp(s.oursAltOffsetFt + 500, -3000, 3000);
                }
                if (Kb(k => k.downArrowKey) || Kb(k => k.sKey))
                {
                    if (s.customBoard && hasSelectedPiece) AdjustSelectedPiece(s, -500f, 0f);
                    else s.oursAltOffsetFt = Mathf.Clamp(s.oursAltOffsetFt - 500, -3000, 3000);
                }
                if (Kb(k => k.aKey) || Kb(k => k.leftArrowKey)) stage?.OrbitChessBoard(-15f, 0f);
                if (Kb(k => k.dKey) || Kb(k => k.rightArrowKey)) stage?.OrbitChessBoard(15f, 0f);
            }
            return Result.None;
        }

        /// <summary>Every frame while open: the pins or the 3D chess board miniatures and camera.</summary>
        public void Tick(float dt)
        {
            t += dt;
            if (stage == null) return;
            if (activeTab == Tab.ChessBoard)
            {
                stage.SyncChessBoard(DogfightSetupScreen.Chosen, PreviewArenaIndex);
                stage.PlaceChessCamera();
            }
            else
            {
                stage.TablePins(picked, t);
            }
        }

        // ---------- drawing ----------

        static readonly Color Olive = new Color(0.25f, 0.27f, 0.16f), OliveDark = new Color(0.13f, 0.14f, 0.08f), Cream = new Color(0.95f, 0.91f, 0.78f),
                              Ink = new Color(0.17f, 0.18f, 0.10f), Gold = new Color(0.98f, 0.78f, 0.22f), Brick = new Color(0.62f, 0.10f, 0.08f),
                              Brown = new Color(0.30f, 0.18f, 0.06f), BlueTag = new Color(0.36f, 0.76f, 1.00f), RedTag = new Color(1.00f, 0.42f, 0.36f);

        GUIStyle overLine, title, campaign, item, itemOn, panelTitle, panelText, rowLabel, rowValue, back, launch, badge, badgeOn, hint, tabOff, tabOn, miniBtn, miniBtnOn, smallLabel;
        Texture2D white, shade, panel, disc, discOn;

        void Styles()
        {
            if (title != null) return;
            white = Texture2D.whiteTexture;
            GUIStyle Stencil(int size, Color ink, Texture2D bg = null, Texture2D hot = null, TextAnchor align = TextAnchor.MiddleCenter)
            {
                var st = new GUIStyle(GUI.skin.label) { font = BriefingStyle.Stencil, fontSize = size, alignment = align, wordWrap = false, clipping = TextClipping.Overflow };
                st.normal.textColor = st.hover.textColor = st.active.textColor = ink;
                if (bg != null) { st.normal.background = bg; st.border = new RectOffset(6, 6, 6, 6); st.padding = new RectOffset(14, 10, 2, 2); }
                if (hot != null) { st.hover.background = hot; st.active.background = hot; }
                return st;
            }
            var olive = Plate(new Color(0.30f, 0.32f, 0.20f), new Color(0.85f, 0.80f, 0.62f), new Color(0.18f, 0.19f, 0.11f));
            var oliveHot = Plate(new Color(0.38f, 0.41f, 0.25f), Gold, new Color(0.18f, 0.19f, 0.11f));
            var gold = Plate(Gold, new Color(0.45f, 0.30f, 0.05f), new Color(1f, 0.92f, 0.55f));
            var goldHot = Plate(new Color(1f, 0.86f, 0.38f), new Color(0.45f, 0.30f, 0.05f), Color.white);
            panel = Plate(new Color(0.20f, 0.22f, 0.13f, 0.94f), new Color(0.80f, 0.74f, 0.55f), new Color(0.10f, 0.11f, 0.06f));
            title = Stencil(44, Cream, align: TextAnchor.MiddleLeft);
            campaign = Stencil(20, Cream, align: TextAnchor.MiddleCenter);
            item = Stencil(21, Cream, olive, oliveHot, TextAnchor.MiddleLeft);
            itemOn = Stencil(23, Brown, gold, goldHot, TextAnchor.MiddleLeft);
            tabOff = Stencil(21, Cream, olive, oliveHot, TextAnchor.MiddleCenter);
            tabOn = Stencil(22, Brown, gold, goldHot, TextAnchor.MiddleCenter);
            miniBtn = Stencil(15, Cream, olive, oliveHot, TextAnchor.MiddleCenter);
            miniBtn.padding = new RectOffset(4, 4, 2, 2);
            miniBtnOn = Stencil(15, Brown, gold, goldHot, TextAnchor.MiddleCenter);
            miniBtnOn.padding = new RectOffset(4, 4, 2, 2);
            smallLabel = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            smallLabel.normal.textColor = Cream;
            panelTitle = Stencil(26, Cream);
            panelText = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, alignment = TextAnchor.UpperCenter };
            panelText.normal.textColor = Cream;
            rowLabel = Stencil(17, Cream, olive, null, TextAnchor.MiddleLeft);
            rowValue = Stencil(20, Gold, align: TextAnchor.MiddleRight);
            overLine = Stencil(16, Gold);
            back = Stencil(24, Cream, olive, oliveHot);
            launch = Stencil(38, Brown, gold, goldHot);
            badge = Stencil(15, Ink);
            badgeOn = Stencil(19, Cream);
            hint = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(0.92f, 0.88f, 0.74f);
            shade = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            shade.SetPixel(0, 0, new Color(0.06f, 0.05f, 0.03f, 0.65f));
            shade.Apply();
            disc = Disc(Cream, Brown);
            discOn = Disc(Brick, Gold);
        }

        /// <summary>Draw it (inside OnGUI, after BriefingStyle.Use). Returns Back, Pick or Launch when one is pressed.</summary>
        public Result Draw(float sw, float sh)
        {
            Styles();
            var result = Result.None;
            float k = Mathf.Min(sw / 1280f, sh / 720f);
            var keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1)) * keep;
            float w = sw / k, h = sh / k;
            var s = DogfightSetupScreen.Chosen;

            // Top wash + Two-Tab Navigation Header (01 ARENA MAP | 02 3D CHESS BOARD)
            for (int i = 0; i < 12; i++) Fill(new Rect(0, i * 8, w, 8), new Color(0.05f, 0.04f, 0.02f, 0.72f * (1f - i / 13f)));
            var hdrStyle = activeTab == Tab.Map ? title : new GUIStyle(title) { fontSize = 34 };
            Shadow(new Rect(28, 12, 340, 52), activeTab == Tab.Map ? "ARENA MAP" : "3D CHESS BOARD", hdrStyle);

            float tabW = 244f, tabGap = 12f, tabsX = w * 0.5f - tabW - tabGap * 0.5f + 26f;
            if (GUI.Button(new Rect(tabsX, 14, tabW, 46), "01   ARENA MAP", activeTab == Tab.Map ? tabOn : tabOff))
                SetTab(Tab.Map);
            if (GUI.Button(new Rect(tabsX + tabW + tabGap, 14, tabW, 46), "02   3D CHESS BOARD", activeTab == Tab.ChessBoard ? tabOn : tabOff))
                SetTab(Tab.ChessBoard);

            if (activeTab == Tab.Map) DrawMapTab(w, h, k, s, ref result);
            else DrawChessBoardTab(w, h, k, s, ref result);

            GUI.matrix = keep;
            return result;
        }

        void DrawMapTab(float w, float h, float k, DogfightSetup s, ref Result result)
        {
            bool random = picked < 0;
            var m = random ? default : Campaign.Get(picked);

            // a dark wash down the left behind the list
            for (int i = 0; i < 24; i++) Fill(new Rect(i * 16, 68, 16, h - 68), new Color(0.05f, 0.04f, 0.02f, 0.48f * (1f - i / 24f)));

            Fill(new Rect(36, 82, 50, 3), Cream);
            Shadow(new Rect(96, 68, 240, 28), Campaign.Name.ToUpperInvariant(), campaign);
            Fill(new Rect(346, 82, 50, 3), Cream);

            // the list: 00 Random Arena followed by the nine named arenas
            float rowStep = 47f, rowH = 40f;
            if (GUI.Button(new Rect(28 + (random ? 6 : 0), 102, 330, rowH), "00   RANDOM ARENA", random ? itemOn : item)) picked = -1;
            for (int i = 0; i < Campaign.Count; i++)
            {
                var r = new Rect(28 + (i == picked ? 6 : 0), 102 + (i + 1) * rowStep, 330, rowH);
                if (GUI.Button(r, $"{i + 1:00}   {Campaign.Get(i).title}", i == picked ? itemOn : item)) picked = i;
            }

            // numbered badges over each map pin
            if (stage != null && stage.TableUp && !stage.ChessBoardUp)
            {
                int n = Campaign.Count;
                var pinAt = new Vector2[n];
                var badgeAt = new Vector2[n];
                var seen = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 sp = stage.OnScreen(stage.PinTop(i));
                    seen[i] = sp.z > 0;
                    pinAt[i] = new Vector2(sp.x / k, sp.y / k);
                    badgeAt[i] = pinAt[i] + Vector2.down * (i == picked ? 21 : 15);
                }
                for (int pass = 0; pass < 3; pass++)
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            if (i == j || i == picked || !seen[i] || !seen[j]) continue;
                            if (j != picked && j > i) continue;
                            float need = (i == picked ? 21 : 15) + (j == picked ? 21 : 15) + 12;
                            Vector2 d = badgeAt[i] - badgeAt[j];
                            if (d.magnitude >= need) continue;
                            if (d.sqrMagnitude < 1f) d = new Vector2(-1, -1);
                            badgeAt[i] = badgeAt[j] + d.normalized * need;
                        }
                int startOrder = picked >= 0 ? picked + 1 : 0;
                for (int order = 0; order < n; order++)
                {
                    int i = (startOrder + order) % n;
                    if (!seen[i]) continue;
                    bool on = i == picked;
                    float r = on ? 21 : 15;
                    var at = new Rect(badgeAt[i].x - r, badgeAt[i].y - r, 2 * r, 2 * r);
                    Rule(pinAt[i], badgeAt[i], 2.5f, on ? Gold : Brown);
                    GUI.DrawTexture(at, on ? discOn : disc);
                    if (GUI.Button(at, $"{i + 1:00}", on ? badgeOn : badge)) picked = i;
                }
            }

            // picked arena summary card
            var pr = new Rect(w - 300, 136, 284, 288);
            GUI.DrawTexture(pr, panel);
            Shadow(new Rect(pr.x, pr.y + 12, pr.width, 40), random ? "RANDOM ARENA" : m.title, panelTitle);
            Fill(new Rect(pr.x + 24, pr.y + 56, pr.width - 48, 2), new Color(0.85f, 0.80f, 0.62f, 0.7f));
            GUI.Label(new Rect(pr.x + 14, pr.y + 62, pr.width - 28, 46), random ? "Picks a fresh arena at random every time you launch or restart." : m.objective, panelText);
            Shadow(new Rect(pr.x, pr.y + 110, pr.width, 24), random ? "ALL 9 ARENAS" : "OVER " + Arenas.Get(m.arena).name.ToUpperInvariant(), overLine);
            float ry = pr.y + 138;
            Row(new Rect(pr.x + 18, ry, pr.width - 36, 30), "MODE", s.bomberDefense ? "BOMBER DEF." : "DOGFIGHT"); ry += 35;
            Row(new Rect(pr.x + 18, ry, pr.width - 36, 30), "WINGMEN", (s.Ours - 1).ToString()); ry += 35;
            Row(new Rect(pr.x + 18, ry, pr.width - 36, 30), "BANDITS", s.Theirs.ToString()); ry += 35;
            Row(new Rect(pr.x + 18, ry, pr.width - 36, 30), "DIFFICULTY", random ? "VARIES" : Campaign.Difficulty(m.difficulty));

            // bottom actions: clean clearance above single-line hint strip
            if (GUI.Button(new Rect(28, h - 100, 160, 56), "< BACK", back)) result = Result.Back;
            if (GUI.Button(new Rect(w - 906, h - 104, 266, 60), "3D CHESS BOARD >", back)) SetTab(Tab.ChessBoard);
            if (GUI.Button(new Rect(w - 624, h - 104, 220, 60), "USE ARENA", back)) result = Result.Pick;
            if (GUI.Button(new Rect(w - 388, h - 110, 360, 72), "LAUNCH FIGHT", launch)) result = Result.Launch;
            var oneHint = new GUIStyle(hint) { wordWrap = false, fontSize = 14 };
            GUI.DrawTexture(new Rect(w / 2 - 380, h - 28, 760, 22), shade);
            GUI.Label(new Rect(w / 2 - 380, h - 28, 760, 22), "0 random  ·  ↑ ↓ or pin to pick  ·  Tab 3D Chess Board  ·  Enter launch  ·  Esc back", oneHint);
        }

        /// <summary>Interactive 3D Chess Board tab: drop any aircraft miniature anywhere on the 8x8 3D board,
        /// orbit the camera, pick base &amp; per-side/per-piece heights and headings, or toggle Bomber Defense.</summary>
        void DrawChessBoardTab(float w, float h, float k, DogfightSetup s, ref Result result)
        {
            ClampSelection(s);
            stage?.SetSelectedChessPiece(hasSelectedPiece, selOurs, selIdx);

            var leftPanel = new Rect(20, 74, 326, h - 190);
            var rightPanel = new Rect(w - 336, 74, 316, h - 190);

            // Interactive 3D Board mouse handling:
            //   Left-drag a miniature aircraft -> drop it anywhere on the 8x8 board!
            //   Left-drag empty board OR Right-drag -> orbit the 3D camera!
            //   Mouse wheel over the board -> raise / lower the selected aircraft!
            var e = Event.current;
            if (e != null)
            {
                bool overPanels = leftPanel.Contains(e.mousePosition) || rightPanel.Contains(e.mousePosition) || e.mousePosition.y < 70 || e.mousePosition.y > h - 112;
                if (e.type == EventType.MouseDown && !overPanels)
                {
                    if (e.button == 0 && stage != null && stage.PickChessPiece(e.mousePosition, k, out bool pOurs, out int pIdx))
                    {
                        hasSelectedPiece = true;
                        selOurs = pOurs;
                        selIdx = pIdx;
                        draggingPiece = true;
                        draggingBoard = false;
                        if (!s.customBoard) s.SeedBoardFromPreset(0);
                        stage.SetSelectedChessPiece(true, selOurs, selIdx);
                        stage.DragChessPiece(s, e.mousePosition, k, selOurs, selIdx);
                        e.Use();
                    }
                    else if (e.button == 0 || e.button == 1)
                    {
                        draggingBoard = true;
                        draggingPiece = false;
                        dragLast = e.mousePosition;
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseDrag && draggingPiece)
                {
                    stage?.DragChessPiece(s, e.mousePosition, k, selOurs, selIdx);
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && draggingBoard)
                {
                    Vector2 d = e.mousePosition - dragLast;
                    dragLast = e.mousePosition;
                    stage?.OrbitChessBoard(d.x * 0.45f, d.y * 0.30f);
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && (draggingPiece || draggingBoard))
                {
                    draggingPiece = false;
                    draggingBoard = false;
                }
                else if (e.type == EventType.ScrollWheel && !overPanels && hasSelectedPiece)
                {
                    float delta = -Mathf.Sign(e.delta.y) * 250f;
                    AdjustSelectedPiece(s, delta, 0f);
                    e.Use();
                }
            }

            // Floating 3D altitude callouts right above the Blue & Red miniature aircraft leads on the 3D Chess Board
            if (stage != null && stage.ChessBoardUp && stage.ChessHasLeads)
            {
                DrawLeadCallout(stage.ChessOurLeadScreen(), k, s.bomberDefense ? $"YOUR {DogfightSetup.BomberShort(s.bomberKind).ToUpperInvariant()}" : "YOUR FLIGHT",
                    $"{stage.ChessOurAltFt:N0} ft", s.bomberDefense ? Gold : BlueTag);
                DrawLeadCallout(stage.ChessTheirLeadScreen(), k, "BANDITS", $"{stage.ChessTheirAltFt:N0} ft", RedTag);
                int diff = Mathf.RoundToInt((float)(stage.ChessOurAltFt - stage.ChessTheirAltFt));
                string deltaTxt = s.customBoard ? "CUSTOM BOARD  ·  DRAG ANY PLANE"
                                : diff == 0 ? "LEVEL ALTITUDE" : diff > 0 ? $"OUR ADVANTAGE  +{diff:N0} ft" : $"BANDIT HIGH  {diff:N0} ft";
                var deltaBox = new Rect(w * 0.5f - 175, 74, 350, 30);
                GUI.DrawTexture(deltaBox, shade);
                var ds = new GUIStyle(overLine) { fontSize = 14 };
                ds.normal.textColor = s.customBoard ? Gold : diff > 0 ? BlueTag : diff < 0 ? RedTag : Gold;
                Shadow(deltaBox, deltaTxt, ds);
            }

            // ---- Left Panel: Engagement Geometry, Bomber Defense, Range & Speed ----
            GUI.DrawTexture(leftPanel, panel);
            float lx = leftPanel.x + 14, lw = leftPanel.width - 28, ly = leftPanel.y + 8;
            Shadow(new Rect(lx, ly, lw, 30), "ENGAGEMENT SETUP", panelTitle); ly += 34;
            Fill(new Rect(lx, ly, lw, 2), new Color(0.85f, 0.80f, 0.62f, 0.6f)); ly += 7;

            // Bomber Defense Toggle (featured prominently right in the dogfight selection!)
            Shadow(new Rect(lx, ly, lw, 19), "BOMBER DEFENSE (B)", overLine); ly += 21;
            float halfW = (lw - 8) * 0.5f;
            if (GUI.Button(new Rect(lx, ly, halfW, 30), "FIGHTERS", !s.bomberDefense ? miniBtnOn : miniBtn)) s.bomberDefense = false;
            if (GUI.Button(new Rect(lx + halfW + 8, ly, halfW, 30), "BOMBER DEF", s.bomberDefense ? miniBtnOn : miniBtn)) s.bomberDefense = true;
            ly += 35;

            if (s.bomberDefense)
            {
                float bw4 = (lw - 12) / 4f;
                string[] bTags = { "B-17", "B-25", "LANC", "HE 111" };
                for (int b = 0; b < 4; b++)
                {
                    var bk = (BomberKind)b;
                    if (GUI.Button(new Rect(lx + b * (bw4 + 4), ly, bw4, 26), bTags[b], s.bomberKind == bk ? miniBtnOn : miniBtn))
                        s.bomberKind = bk;
                }
                ly += 30;
                var noteSt = new GUIStyle(smallLabel) { alignment = TextAnchor.UpperLeft, fontSize = 11 };
                GUI.Label(new Rect(lx, ly, lw, 42), "4 engine throttles + 1,100 ft manual gunners.\nLose all bombers = automatic win for bandits!", noteSt);
                ly += 44;
            }
            else
            {
                var noteSt = new GUIStyle(smallLabel) { alignment = TextAnchor.UpperLeft, fontSize = 11 };
                GUI.Label(new Rect(lx, ly, lw, 24), "Toggle Bomber Def for 4-throttle bomber + gunners.", noteSt);
                ly += 26;
            }

            // 8 Engagement Geometry buttons (2 columns x 4 rows; picking a preset snaps back from custom board)
            Shadow(new Rect(lx, ly, lw, 19), "START GEOMETRY PRESETS", overLine); ly += 21;
            string[] geoLabels = { "RANDOM", "HEAD-ON", "SIDE BY SIDE", "ON THEIR SIX", "THEIR SIX", "CROSSING", "HIGH PERCH", "BOUNCED" };
            for (int i = 0; i < 8; i++)
            {
                bool on = !s.customBoard && (i == 0 ? s.randomStart : !s.randomStart && (int)s.start == i - 1);
                float gx = lx + (i % 2) * (halfW + 8), gy = ly + (i / 2) * 30;
                if (GUI.Button(new Rect(gx, gy, halfW, 26), geoLabels[i], on ? miniBtnOn : miniBtn))
                {
                    s.customBoard = false;
                    if (i == 0) s.randomStart = true;
                    else { s.randomStart = false; s.start = (Scenarios.Start)(i - 1); }
                }
            }
            ly += 4 * 30 + 6;

            // Range & Speed selectors
            Shadow(new Rect(lx, ly, lw, 19), "STARTING RANGE", overLine); ly += 21;
            float bw3 = (lw - 12) / 3f;
            string[] ranges = { "CLOSE", "MEDIUM", "FAR" };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(lx + i * (bw3 + 6), ly, bw3, 26), ranges[i], !s.customBoard && (int)s.range == i ? miniBtnOn : miniBtn))
                {
                    s.customBoard = false;
                    s.range = (DogfightSetup.Range)i;
                }
            ly += 32;

            Shadow(new Rect(lx, ly, lw, 19), "AIRSPEED", overLine); ly += 21;
            string[] speeds = { "220 KT", "300 KT", "380 KT" };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(lx + i * (bw3 + 6), ly, bw3, 26), speeds[i], (int)s.speed == i ? miniBtnOn : miniBtn))
                    s.speed = (DogfightSetup.Pace)i;

            // ---- Right Panel: Interactive 3D Board & Height Controls ----
            GUI.DrawTexture(rightPanel, panel);
            float rx = rightPanel.x + 14, rw = rightPanel.width - 28, ry = rightPanel.y + 8;
            Shadow(new Rect(rx, ry, rw, 28), "3D BOARD & HEIGHTS", panelTitle); ry += 32;
            Fill(new Rect(rx, ry, rw, 2), new Color(0.85f, 0.80f, 0.62f, 0.6f)); ry += 6;

            Shadow(new Rect(rx, ry, rw, 18), "BASE ALTITUDE DECK", overLine); ry += 20;
            float rbw3 = (rw - 12) / 3f;
            string[] heights = { "LOW", "MEDIUM", "HIGH" };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(rx + i * (rbw3 + 6), ry, rbw3, 26), heights[i], (int)s.height == i ? miniBtnOn : miniBtn))
                    s.height = (DogfightSetup.Height)i;
            ry += 32;

            // Side-wide altitude bars (in customBoard mode, shifting a side bar shifts all pieces on that side together)
            int prevOurs = s.oursAltOffsetFt;
            DrawAltStepper(new Rect(rx, ry, rw, 74), s.bomberDefense ? "YOUR BOMBER / SIDE" : "YOUR FLIGHT ALT", ref s.oursAltOffsetFt, BlueTag); ry += 79;
            if (s.customBoard && s.oursAltOffsetFt != prevOurs)
            {
                s.FitBoard();
                float dAlt = s.oursAltOffsetFt - prevOurs;
                for (int i = 0; i < s.oursBoard.Length; i++) { var p = s.oursBoard[i]; p.altOffsetFt = Mathf.Clamp(p.altOffsetFt + dAlt, -3000f, 3000f); s.oursBoard[i] = p; }
            }

            int prevTheirs = s.theirsAltOffsetFt;
            DrawAltStepper(new Rect(rx, ry, rw, 74), "BANDITS ALTITUDE", ref s.theirsAltOffsetFt, RedTag); ry += 80;
            if (s.customBoard && s.theirsAltOffsetFt != prevTheirs)
            {
                s.FitBoard();
                float dAlt = s.theirsAltOffsetFt - prevTheirs;
                for (int i = 0; i < s.theirsBoard.Length; i++) { var p = s.theirsBoard[i]; p.altOffsetFt = Mathf.Clamp(p.altOffsetFt + dAlt, -3000f, 3000f); s.theirsBoard[i] = p; }
            }

            // Selected Piece fine-control card (drag ANY plane on the board, or step alt/heading/face-foe here!)
            DrawSelectedPieceCard(new Rect(rx, ry, rw, 118), s); ry += 124;

            // Quick tactical presets + Reset Board / Reset Camera
            float rhalf = (rw - 8) * 0.5f;
            if (GUI.Button(new Rect(rx, ry, rhalf, 26), "LEVEL (0 / 0)", miniBtn))
            {
                s.oursAltOffsetFt = 0; s.theirsAltOffsetFt = 0;
                if (s.customBoard)
                {
                    s.FitBoard();
                    for (int i = 0; i < s.oursBoard.Length; i++) { var p = s.oursBoard[i]; p.altOffsetFt = 0; s.oursBoard[i] = p; }
                    for (int i = 0; i < s.theirsBoard.Length; i++) { var p = s.theirsBoard[i]; p.altOffsetFt = 0; s.theirsBoard[i] = p; }
                }
            }
            if (GUI.Button(new Rect(rx + rhalf + 8, ry, rhalf, 26), "OURS +2,000", miniBtn))
            {
                s.oursAltOffsetFt = 1500; s.theirsAltOffsetFt = -500;
                if (s.customBoard)
                {
                    s.FitBoard();
                    for (int i = 0; i < s.oursBoard.Length; i++) { var p = s.oursBoard[i]; p.altOffsetFt = 1500; s.oursBoard[i] = p; }
                    for (int i = 0; i < s.theirsBoard.Length; i++) { var p = s.theirsBoard[i]; p.altOffsetFt = -500; s.theirsBoard[i] = p; }
                }
            }
            ry += 30;
            if (GUI.Button(new Rect(rx, ry, rhalf, 26), "RESET BOARD (R)", s.customBoard ? miniBtnOn : miniBtn)) s.customBoard = false;
            if (GUI.Button(new Rect(rx + rhalf + 8, ry, rhalf, 26), "RESET CAMERA", miniBtn)) stage?.ResetChessOrbit();
            ry += 30;

            var arenaName = picked < 0 ? "RANDOM ARENA" : Arenas.Get(Campaign.Get(picked).arena).name.ToUpperInvariant();
            var footSt = new GUIStyle(smallLabel) { alignment = TextAnchor.UpperLeft, fontSize = 11 };
            GUI.Label(new Rect(rx, ry, rw, 30), $"Arena: {arenaName}\nLeft-drag any plane to drop anywhere.", footSt);

            // Bottom action bar (clean separation above hint strip)
            if (GUI.Button(new Rect(28, h - 100, 210, 56), "< ARENA MAP", back)) SetTab(Tab.Map);
            if (GUI.Button(new Rect(w - 636, h - 104, 232, 60), "USE SETUP", back)) result = Result.Pick;
            if (GUI.Button(new Rect(w - 388, h - 110, 360, 72), "LAUNCH FIGHT", launch)) result = Result.Launch;
            var oneHint = new GUIStyle(hint) { wordWrap = false, fontSize = 14 };
            GUI.DrawTexture(new Rect(w / 2 - 440, h - 28, 880, 22), shade);
            GUI.Label(new Rect(w / 2 - 440, h - 28, 880, 22), "Drag any plane to drop  ·  Right-drag orbit  ·  Q/E rotate  ·  Scroll alt  ·  R reset  ·  B Bomber Def", oneHint);
        }

        void DrawSelectedPieceCard(Rect r, DogfightSetup s)
        {
            Color accent = selOurs ? (s.bomberDefense && selIdx == 0 ? Gold : BlueTag) : RedTag;
            Fill(r, new Color(0.11f, 0.12f, 0.08f, 0.88f));
            Fill(new Rect(r.x, r.y, r.width, 3), accent);

            string pLabel = selOurs
                ? (s.bomberDefense && selIdx == 0 ? $"YOUR {DogfightSetup.BomberShort(s.bomberKind).ToUpperInvariant()}" : $"OUR {DogfightSetup.Short(s.ours[selIdx]).ToUpperInvariant()} #{selIdx + 1}")
                : $"BANDIT {DogfightSetup.Short(s.theirs[selIdx]).ToUpperInvariant()} #{selIdx + 1}";
            float hdg = 0f;
            float altFt = selOurs ? s.oursAltOffsetFt : s.theirsAltOffsetFt;
            if (stage != null && stage.TryGetChessPiece(selOurs, selIdx, out var pi))
            {
                pLabel = pi.label;
                hdg = pi.headingDeg;
                altFt = (float)pi.altFt;
            }
            var lbl = new GUIStyle(overLine) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            lbl.normal.textColor = accent;
            GUI.Label(new Rect(r.x + 8, r.y + 5, r.width - 90, 20), pLabel, lbl);
            var hdgSt = new GUIStyle(rowValue) { fontSize = 14 };
            Shadow(new Rect(r.x + 8, r.y + 5, r.width - 16, 20), $"HDG {Mathf.RoundToInt(hdg):000}°", hdgSt);

            var sub = new GUIStyle(smallLabel) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
            string posLine = s.customBoard && (selOurs ? s.oursBoard : s.theirsBoard) != null
                ? $"X {(selOurs ? s.oursBoard[selIdx].xFt : s.theirsBoard[selIdx].xFt):+0;-0;0} · Y {(selOurs ? s.oursBoard[selIdx].yFt : s.theirsBoard[selIdx].yFt):+0;-0;0} ft · {altFt:N0} ft"
                : $"ALT {altFt:N0} ft  (click & drag plane on board)";
            GUI.Label(new Rect(r.x + 8, r.y + 25, r.width - 16, 18), posLine, sub);

            float bw = (r.width - 28) / 3f;
            float row1 = r.y + 48, row2 = r.y + 80;
            if (GUI.Button(new Rect(r.x + 8, row1, bw, 26), "ALT -500", miniBtn)) AdjustSelectedPiece(s, -500f, 0f);
            if (GUI.Button(new Rect(r.x + 14 + bw, row1, bw, 26), "ALT +500", miniBtn)) AdjustSelectedPiece(s, 500f, 0f);
            if (GUI.Button(new Rect(r.x + 20 + bw * 2, row1, bw, 26), "FACE FOE", miniBtn)) FaceNearestEnemy(s);

            if (GUI.Button(new Rect(r.x + 8, row2, bw, 26), "TURN -30°", miniBtn)) AdjustSelectedPiece(s, 0f, -30f);
            if (GUI.Button(new Rect(r.x + 14 + bw, row2, bw, 26), "TURN +30°", miniBtn)) AdjustSelectedPiece(s, 0f, 30f);
            if (GUI.Button(new Rect(r.x + 20 + bw * 2, row2, bw, 26), "NEXT", miniBtn))
            {
                int total = s.Ours + s.Theirs;
                int cur = (selOurs ? selIdx : s.Ours + selIdx);
                int next = (cur + 1) % Math.Max(1, total);
                selOurs = next < s.Ours;
                selIdx = selOurs ? next : next - s.Ours;
                hasSelectedPiece = true;
            }
        }

        void FaceNearestEnemy(DogfightSetup s)
        {
            if (s == null) return;
            if (!s.customBoard) s.SeedBoardFromPreset(0);
            s.FitBoard();
            var mine = selOurs ? s.oursBoard : s.theirsBoard;
            var foes = selOurs ? s.theirsBoard : s.oursBoard;
            if (mine == null || foes == null || selIdx >= mine.Length || foes.Length == 0) return;
            var p = mine[selIdx];
            float bestD = float.MaxValue;
            var target = foes[0];
            for (int i = 0; i < foes.Length; i++)
            {
                float d = (foes[i].xFt - p.xFt) * (foes[i].xFt - p.xFt) + (foes[i].yFt - p.yFt) * (foes[i].yFt - p.yFt);
                if (d < bestD) { bestD = d; target = foes[i]; }
            }
            float dx = target.xFt - p.xFt, dy = target.yFt - p.yFt;
            if (dx * dx + dy * dy > 1f)
            {
                p.headingDeg = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 360f);
                mine[selIdx] = p;
            }
        }

        void DrawLeadCallout(Vector3 screenPt, float k, string who, string altText, Color col)
        {
            if (screenPt.z <= 0f) return;
            float sx = screenPt.x / k, sy = screenPt.y / k - 36f;
            var box = new Rect(sx - 76, sy - 24, 152, 46);
            Fill(box, new Color(0.08f, 0.09f, 0.06f, 0.88f));
            Fill(new Rect(box.x, box.y, box.width, 3), col);
            var st = new GUIStyle(overLine) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = col;
            GUI.Label(new Rect(box.x, box.y + 4, box.width, 18), who, st);
            var val = new GUIStyle(overLine) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            val.normal.textColor = Cream;
            GUI.Label(new Rect(box.x, box.y + 23, box.width, 20), altText, val);
        }

        void DrawAltStepper(Rect r, string labelText, ref int offsetFt, Color accent)
        {
            Fill(r, new Color(0.11f, 0.12f, 0.08f, 0.85f));
            Fill(new Rect(r.x, r.y, r.width, 3), accent);
            var lbl = new GUIStyle(overLine) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            lbl.normal.textColor = accent;
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 96, 20), labelText, lbl);
            var valSt = new GUIStyle(rowValue) { fontSize = 15 };
            string sign = offsetFt > 0 ? "+" : "";
            Shadow(new Rect(r.x + 8, r.y + 4, r.width - 16, 20), $"{sign}{offsetFt:N0} ft", valSt);

            // Interactive clickable height bar (-3000 to +3000 ft)
            float barY = r.y + 26, barH = 14, barX = r.x + 8, barW = r.width - 16;
            Fill(new Rect(barX, barY, barW, barH), new Color(0.05f, 0.06f, 0.04f, 0.95f));
            float norm = Mathf.InverseLerp(-3000f, 3000f, offsetFt);
            Fill(new Rect(barX + barW * 0.5f - 1, barY, 2, barH), new Color(0.85f, 0.80f, 0.62f, 0.55f));
            float fillX = norm >= 0.5f ? barX + barW * 0.5f : barX + barW * norm;
            float fillW = Mathf.Abs(norm - 0.5f) * barW;
            if (fillW > 1f) Fill(new Rect(fillX, barY + 2, fillW, barH - 4), accent);
            Fill(new Rect(barX + norm * (barW - 8), barY - 2, 8, barH + 4), Gold);
            if (Event.current != null && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseDrag) &&
                Event.current.button == 0 && new Rect(barX, barY - 4, barW, barH + 8).Contains(Event.current.mousePosition))
            {
                float u = Mathf.Clamp01((Event.current.mousePosition.x - barX) / barW);
                offsetFt = Mathf.RoundToInt(Mathf.Lerp(-3000f, 3000f, u) / 500f) * 500;
                Event.current.Use();
            }

            float btnY = r.y + 45, bw = (r.width - 28) / 3f;
            if (GUI.Button(new Rect(r.x + 8, btnY, bw, 24), "-500", miniBtn)) offsetFt = Mathf.Clamp(offsetFt - 500, -3000, 3000);
            if (GUI.Button(new Rect(r.x + 14 + bw, btnY, bw, 24), "LEVEL", offsetFt == 0 ? miniBtnOn : miniBtn)) offsetFt = 0;
            if (GUI.Button(new Rect(r.x + 20 + bw * 2, btnY, bw, 24), "+500", miniBtn)) offsetFt = Mathf.Clamp(offsetFt + 500, -3000, 3000);
        }

        void Row(Rect r, string label, string value)
        {
            GUI.Label(r, label, rowLabel);
            Shadow(new Rect(r.x, r.y, r.width - 12, r.height), value, rowValue);
        }

        /// <summary>A straight line between two GUI points (under the briefing's scaled GUI.matrix).</summary>
        void Rule(Vector2 a, Vector2 b, float width, Color col)
        {
            var d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            var keep = GUI.matrix;
            GUI.matrix = keep * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one) * Matrix4x4.Translate(-a);
            Fill(new Rect(a.x, a.y - width / 2, d.magnitude, width), col);
            GUI.matrix = keep;
        }

        void Fill(Rect r, Color c)
        {
            var keep = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = keep;
        }

        static void Shadow(Rect r, string text, GUIStyle st)
        {
            var c = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
        }

        /// <summary>A 16 x 16 nine-slice plate: a fill, a 2-pixel rim, and a 1-pixel bevel line just inside it.</summary>
        static Texture2D Plate(Color fill, Color rim, Color bevel)
        {
            const int N = 16;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(N - 1 - x, N - 1 - y));
                    bool corner = (x < 1 || x > N - 2) && (y < 1 || y > N - 2);
                    var c = corner ? Color.clear : e < 2 ? rim : e == 2 ? bevel : fill;
                    if (e > 2) c = Color.Lerp(c, Color.black, 0.10f * (1f - (float)y / N));
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        /// <summary>A round badge: a fill in a rim, soft at the edge.</summary>
        static Texture2D Disc(Color fill, Color rim)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    Color c = r < 0.8f ? fill : rim;
                    c.a = Mathf.Clamp01((1f - r) * 24f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        // ---------- the map ----------

        /// <summary>Where mission i's pin stands on the map texture, 0 to 1 (v north).</summary>
        static Vector2 MissionUv(int i)
        {
            int ar = Campaign.Get(i).arena;
            var a = Arenas.Get(ar);
            var p = Arenas.IsCloud(ar) ? CloudPx : WorldPx((float)a.x, (float)a.z);
            return new Vector2(p.x / TexW, p.y / TexH);
        }

        static Vector2 WorldPx(float x, float z) => new Vector2(24 + (x - MapW0) * Scale, MapPy0 + (z - MapS0) * Scale);
        static Vector2 PxWorld(float px, float py) => new Vector2((px - 24) / Scale + MapW0, (py - MapPy0) / Scale + MapS0);

        // the island's two lakes (as AlpineLayout lays them out: centre, half-axes, level, metres)
        static readonly (float x, float z, float rx, float rz, float level)[] Lakes = { (0, -1750, 340, 880, 175), (4350, 5820, 240, 150, 1098) };

        /// <summary>
        /// The island painted as an old campaign map, from the terrain's own heights: a teal sea with paler shallows and an inked
        /// coast, meadows and the farmland's patchwork low down, woods up the slopes, rock and snow on the peaks, contour
        /// lines every 250 m, shaded from the north-west; the lakes, the runway, the city's blocks and river on the east coast,
        /// the desert's sand south and east of it with its pyramids and obelisks inked in;
        /// the campaign's route dotted in gold from pin to pin; on parchment with a worn, darkened edge.
        /// </summary>
        static Texture2D Paint()
        {
            var terrain = Terrain.activeTerrain;
            var city = City.Skyline;
            var east = Eastland.Land;
            var hgt = new float[TexW * TexH];      // metres; < 0 the sea
            var kind = new byte[TexW * TexH];      // 0 sea, 1 land, 2 lake, 3 city ground, 4 tower, 5 river, 6 stone
            Bounds tb = default;
            if (terrain != null) { var d = terrain.terrainData; tb = new Bounds(terrain.transform.position + d.size / 2, d.size); }
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                {
                    int i = y * TexW + x;
                    hgt[i] = -1;
                    var w = PxWorld(x + 0.5f, y + 0.5f);
                    float wx = w.x, wz = w.y;
                    if (city != null && city.Over(wx, wz))
                    {
                        float top = (float)city.HeightM(wx, wz);
                        hgt[i] = top;
                        kind[i] = (byte)(Mathf.Abs(wx - City.CentreX) < City.RiverHalfM ? 5 : top > City.StreetM + 0.5f ? 4 : 3);
                    }
                    else if (Eastland.Over(wx, wz))
                    {
                        float g = (float)east.GroundM(wx, wz);
                        hgt[i] = g;
                        bool damRiver = wz > Eastland.DamRiverFromZ && wx < City.CentreX && Eastland.DamRiverDistance(wx, wz, out _) < Eastland.DamRiverHalfM + 30f;
                        if (g < 1.5f) { if (g > -20f && g < -4f && (Eastland.ValleyWeight(wx, wz) > 0.5f || damRiver)) kind[i] = 5; continue; }   // the rivers and the oasis
                        kind[i] = (byte)(east.MonumentM(wx, wz) > g + 0.5f ? 6 : 1);
                        if (g <= Eastland.ReservoirLevelM + 0.5f && Eastland.ReservoirR(wx, wz) < 1.05 && wz < Eastland.DamZ) kind[i] = 2;   // the reservoir
                    }
                    else
                    {
                        if (terrain == null || wx < tb.min.x || wx > tb.max.x || wz < tb.min.z || wz > tb.max.z) continue;
                        float g = terrain.SampleHeight(new Vector3(wx, 0, wz)) + terrain.transform.position.y;
                        hgt[i] = g;
                        if (g < 1.5f) continue;
                        kind[i] = 1;
                        foreach (var l in Lakes)
                        {
                            float ex = (wx - l.x) / l.rx, ez = (wz - l.z) / l.rz;
                            if (ex * ex + ez * ez < 1.3f && g <= l.level + 2f) kind[i] = 2;
                        }
                    }
                }

            // how close the nearest land is, for the shallows (a few passes of a cheap spread)
            var near = new float[TexW * TexH];
            for (int i = 0; i < near.Length; i++) near[i] = kind[i] == 0 ? 0 : 1;
            for (int pass = 0; pass < 10; pass++)
                for (int y = 1; y < TexH - 1; y++)
                    for (int x = 1; x < TexW - 1; x++)
                    {
                        int i = y * TexW + x;
                        if (kind[i] != 0) continue;
                        float n = Mathf.Max(Mathf.Max(near[i - 1], near[i + 1]), Mathf.Max(near[i - TexW], near[i + TexW]));
                        near[i] = Mathf.Max(near[i], n * 0.88f);
                    }

            var px = new Color32[TexW * TexH];
            var sea = new Color(0.33f, 0.58f, 0.62f);
            var shallow = new Color(0.58f, 0.78f, 0.74f);
            var lake = new Color(0.30f, 0.66f, 0.72f);
            var paper = new Color(0.90f, 0.82f, 0.62f);
            var ink = new Color(0.27f, 0.18f, 0.09f);
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                {
                    int i = y * TexW + x;
                    Color c;
                    byte kd = kind[i];
                    bool coast = false;
                    if (x > 0 && y > 0 && x < TexW - 1 && y < TexH - 1)
                        coast = (kd == 0) != (kind[i - 1] == 0) || (kd == 0) != (kind[i + TexW] == 0) || (kd == 2) != (kind[i - 1] == 2) || (kd == 2) != (kind[i + TexW] == 2);
                    if (kd == 0) c = Color.Lerp(sea, shallow, near[i] * near[i]);
                    else if (kd == 2 || kd == 5) c = lake;
                    else if (kd == 3) c = new Color(0.78f, 0.75f, 0.68f);
                    else if (kd == 6) c = new Color(0.42f, 0.30f, 0.17f);     // a pyramid or an obelisk, inked in
                    else if (kd == 4)
                    {
                        float tall = Mathf.InverseLerp(0, 300, hgt[i]);
                        c = Color.Lerp(new Color(0.62f, 0.58f, 0.54f), new Color(0.36f, 0.34f, 0.36f), tall);
                    }
                    else
                    {
                        float g = hgt[i];
                        var w = PxWorld(x + 0.5f, y + 0.5f);
                        float wx = w.x, wz = w.y;
                        // meadow low down, the farmland's patchwork of fields in the south, woods, then rock and snow
                        var meadow = new Color(0.60f, 0.71f, 0.37f);
                        if (wz < -3200 && g < 320)
                        {
                            int fx = Mathf.FloorToInt(wx / 420f), fz = Mathf.FloorToInt(wz / 300f);
                            float hsh = Hash(fx, fz);
                            meadow = hsh < 0.35f ? new Color(0.86f, 0.76f, 0.42f) : hsh < 0.6f ? new Color(0.68f, 0.76f, 0.38f) : hsh < 0.8f ? new Color(0.55f, 0.68f, 0.34f) : new Color(0.74f, 0.66f, 0.40f);
                        }
                        var woods = new Color(0.27f, 0.46f, 0.24f);
                        float woodsAmt = Mathf.Clamp01(Mathf.InverseLerp(150, 450, g) * (0.65f + 0.5f * Mathf.PerlinNoise(wx * 0.0015f, wz * 0.0015f)));
                        c = Color.Lerp(meadow, woods, woodsAmt);
                        c = Color.Lerp(c, new Color(0.58f, 0.54f, 0.48f), Mathf.InverseLerp(1450, 1750, g));
                        c = Color.Lerp(c, new Color(0.97f, 0.97f, 0.95f), Mathf.InverseLerp(1850, 2100, g));
                        // the east lands: sand in the desert, the river's valley green with fields
                        if (wx > Eastland.X0 - 1 && Island.MainCoastM(wx, wz) < 500)
                        {
                            float dw = (float)Eastland.DesertWeight(wx, wz) * (1 - (float)Eastland.ValleyWeight(wx, wz));
                            var green = Color.Lerp(new Color(0.60f, 0.71f, 0.37f), woods, Mathf.Clamp01((float)Eastland.FoothillWeight(wx, wz) * Mathf.InverseLerp(45, 130, g)));
                            c = Color.Lerp(green, new Color(0.90f, 0.79f, 0.52f), dw);
                            c = Color.Lerp(c, new Color(0.78f, 0.47f, 0.30f), (float)Eastland.MesaWeight(wx, wz));     // Red Canyon's mesas
                        }
                        else if (Island.InCrater(wx, wz)) c = new Color(0.93f, 0.45f, 0.16f);
                        // shaded from the north-west
                        float dx = hgt[y * TexW + Mathf.Min(TexW - 1, x + 1)] - hgt[y * TexW + Mathf.Max(0, x - 1)];
                        float dz = hgt[Mathf.Min(TexH - 1, y + 1) * TexW + x] - hgt[Mathf.Max(0, y - 1) * TexW + x];
                        float lit = Mathf.Clamp(1f - (dx - dz) * 0.0045f, 0.55f, 1.3f);
                        c *= lit;
                        // a contour every 250 m
                        int band = Mathf.FloorToInt(g / 250f);
                        if (x > 0 && y > 0 && (Mathf.FloorToInt(hgt[i - 1] / 250f) != band || Mathf.FloorToInt(hgt[i - TexW] / 250f) != band) && hgt[i - 1] > 1.5f && hgt[i - TexW] > 1.5f)
                            c = Color.Lerp(c, ink, 0.22f);
                    }
                    if (coast) c = Color.Lerp(c, ink, 0.75f);
                    px[i] = c;
                }

            // the runway, if the scene has it
            var rs = GameObject.Find("RunwayStart");
            var re = GameObject.Find("RunwayEnd");
            if (rs != null && re != null)
                Line(px, WorldPx(rs.transform.position.x, rs.transform.position.z), WorldPx(re.transform.position.x, re.transform.position.z), 2.2f, new Color(0.35f, 0.33f, 0.30f));
            // the pyramids and the obelisks, bigger than life so they read: a shaded triangle each, a dot each
            foreach (var py in Eastland.Pyramids)
            {
                var c = WorldPx(py.x, py.z);
                float r = Mathf.Max(3f, py.half * Scale * 1.6f);
                for (int y = (int)(c.y - r); y <= (int)(c.y + r); y++)
                    for (int x = (int)(c.x - r); x <= (int)(c.x + r); x++)
                    {
                        if (x < 0 || y < 0 || x >= TexW || y >= TexH) continue;
                        float u = (x + 0.5f - c.x) / r, v = (y + 0.5f - c.y) / r;   // v up the texture is north; the apex points north
                        if (v < -1 || v > 1 || Mathf.Abs(u) > (1 - v) / 2) continue;
                        px[y * TexW + x] = u < 0 ? new Color(0.93f, 0.80f, 0.50f) : new Color(0.62f, 0.47f, 0.27f);
                    }
            }
            foreach (var o in Eastland.Obelisks) Dot(px, WorldPx(o.x, o.z), 1.1f, ink);
            PaintClouds(px, CloudPx, ink);
            // the route from pin to pin
            for (int m = 0; m + 1 < Campaign.Count; m++)
            {
                Vector2 a = Vector2.Scale(MissionUv(m), new Vector2(TexW, TexH)), b = Vector2.Scale(MissionUv(m + 1), new Vector2(TexW, TexH));
                float len = Vector2.Distance(a, b);
                for (float d = 16; d < len - 12; d += 13)
                {
                    var p = Vector2.Lerp(a, b, d / len);
                    Dot(px, p, 4.2f, ink);
                    Dot(px, p, 3f, new Color(1f, 0.82f, 0.25f));
                }
            }

            // parchment: a wash of paper over it all, a little grain, darker toward the worn edge, and an inked frame
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                {
                    int i = y * TexW + x;
                    float edge = Mathf.Min(Mathf.Min(x, TexW - 1 - x), Mathf.Min(y, TexH - 1 - y));
                    Color c = edge < 14 ? paper : (Color)px[i];
                    c = Color.Lerp(c, paper, 0.16f);
                    c *= 0.96f + 0.06f * Mathf.PerlinNoise(x * 0.11f, y * 0.11f) + 0.03f * (Hash(x, y) - 0.5f);
                    float u = (x + 0.5f) / TexW - 0.5f, v = (y + 0.5f) / TexH - 0.5f;
                    c = Color.Lerp(c, new Color(0.45f, 0.30f, 0.15f), Mathf.Clamp01((u * u * 2.2f + v * v * 2.6f) - 0.32f) * 0.9f);
                    if (edge >= 14 && edge < 17) c = Color.Lerp(c, ink, 0.8f);
                    c.a = 1;
                    px[i] = c;
                }

            var t = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "CampaignMap", hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>The cloud sea on the map: a mass of round puffs, inked round the outside, heaped about c.</summary>
        static void PaintClouds(Color32[] px, Vector2 c, Color ink)
        {
            var puffs = new (Vector2 at, float r)[16];
            for (int k = 0; k < puffs.Length; k++)
            {
                float a = Hash(k, 11) * 6.2832f, d = Mathf.Sqrt(Hash(k, 12));
                puffs[k] = (c + new Vector2(Mathf.Cos(a) * 64f, Mathf.Sin(a) * 36f) * d, 9f + 9f * Hash(k, 13) * (1.2f - d));
            }
            var shade = new Color(0.78f, 0.80f, 0.93f);
            foreach (var p in puffs) Dot(px, p.at, p.r + 1.8f, ink);
            foreach (var p in puffs) Dot(px, p.at, p.r, shade);
            foreach (var p in puffs) Dot(px, p.at + new Vector2(-0.25f, 0.3f) * p.r, p.r * 0.72f, new Color(0.98f, 0.98f, 1f));
        }

        static void Dot(Color32[] px, Vector2 c, float r, Color col)
        {
            for (int y = (int)(c.y - r - 1); y <= (int)(c.y + r + 1); y++)
                for (int x = (int)(c.x - r - 1); x <= (int)(c.x + r + 1); x++)
                {
                    if (x < 0 || y < 0 || x >= TexW || y >= TexH) continue;
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    if (a > 0) px[y * TexW + x] = Color.Lerp(px[y * TexW + x], col, a);
                }
        }

        static void Line(Color32[] px, Vector2 a, Vector2 b, float r, Color col)
        {
            float len = Vector2.Distance(a, b);
            for (float d = 0; d <= len; d += 0.7f) Dot(px, Vector2.Lerp(a, b, len > 0 ? d / len : 0), r, col);
        }

        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xffff) / 65535f; }

        // ---------- the self-test: -missionshots <folder> ----------

        /// <summary>Save the open briefing as a BMP for the first and third missions picked, then the last (the cloud sea).</summary>
        public IEnumerator Shots(string folder)
        {
            foreach (int i in new[] { 0, 2, Campaign.Count - 1 })
            {
                picked = i;
                yield return new WaitForSecondsRealtime(1.2f);
                yield return DogfightSetupScreen.Grab(System.IO.Path.Combine(folder, $"mission_{i + 1:00}.bmp"));
            }
            // Also capture the 02 3D CHESS BOARD tab with Bomber Defense + staggered heights
            var s = DogfightSetupScreen.Chosen;
            s.bomberDefense = true;
            s.bomberKind = BomberKind.B17;
            s.oursAltOffsetFt = 1500;
            s.theirsAltOffsetFt = -1000;
            s.start = Scenarios.Start.Crossing;
            SetTab(Tab.ChessBoard);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return DogfightSetupScreen.Grab(System.IO.Path.Combine(folder, "mission_chessboard.bmp"));
            SetTab(Tab.Map);
        }
    }
}
