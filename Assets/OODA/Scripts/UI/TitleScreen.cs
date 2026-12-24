using System.Collections.Generic;
using System.Linq;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ooda.UI
{
    /// <summary>
    /// The opening screen: the squadron's close formation (the P-51s' two finger-fours over the B-17 vic, laid out as
    /// Scenarios.Squadron lays them out) flying up the valley route on rails, a camera that cuts between slow cinematic
    /// shots every few seconds, and the title with a short menu: Play (Enter, Space or pad A) flies the dogfight as last set up straight away, Customize opens
    /// the squadron briefing to change it, Training starts the lessons and More holds the other modes. The turn battle reads
    /// the mission from ChosenMission.
    /// </summary>
    public partial class TitleScreen : MonoBehaviour
    {
        /// <summary>The game's name, as the player sees it on the title and the briefing bar (the build's product name is set to match in Project Settings).</summary>
        public const string GameName = "Furball";

        /// <summary>The mission picked here (TurnBattle.Mission's order: Squadron, Escort, Dogfight, ValleyRun, TownStrike), for the battle to read.</summary>
        public static int? ChosenMission;
        /// <summary>The dogfight's sides picked here: your planes and the enemy's, 1 to 4 each.</summary>
        public static int ChosenOurs = 1, ChosenTheirs = 1;

        public GameObject fighterPrefab, bomberPrefab;
        [Tooltip("The dogfight's turn prefabs by Craft (P-51, Spitfire, Bf 109, F-4, ...), parked on the squadron briefing's apron.")]
        public GameObject[] craftPrefabs;
        [Tooltip("The bomber prefabs by BomberKind (B17, B25, Lancaster, He111) for the 3D Chess Board miniatures.")]
        public GameObject[] bomberPrefabs;
        [Tooltip("The route the formation flies (metres, x east, y height, z north): the escort route up the valley.")]
        public Vector3[] route;
        public Camera cam;
        public Terrain terrain;
        public string battleScene = "TurnBattle";
        [Tooltip("The jet test: the Phantom in free flight with an afterburner, on its own away from the WW2 missions (OODA > Build Jet Test).")]
        public string jetScene = "JetTest";
        public float kias = 135;
        public float shotSec = 7f, fadeSec = 0.6f;
        [Tooltip("The squadron's spacing, scaled down for the camera: tighter than the battle flies it.")]
        public float formationScale = 0.65f;

        // Play flies the dogfight; the squadron battle and All-Out War are under More. The others (Escort, Valley Run,
        // Town Strike) are still in the battle, M cycles to them there, and the self-tests below can start them.
        const string SquadronNote = "8 P-51s and 3 B-17s against 8 Bf 109s and the flak";
        const string WarNote = "12 B-17s in a combat box and 16 P-51s against 20 Bf 109s in waves: the big raid";
        int pick = 2;   // a TurnBattle.Mission number: the dogfight by default

        struct Member { public Transform t; public Vector3 offset; public float phase; }   // offset: right, up, back from the lead bomber (m)
        readonly List<Member> members = new List<Member>();
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> along = new List<float>();
        float distance, clock;
        int shot;
        Vector3 flybyAt;

        static bool tutorialFromArgs, cloudDuelFromArgs;

        void Start()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-strikeshots") >= 0) { pick = 4; Play(); return; }   // the Town Strike self-test (see TurnBattle.StrikeShots)
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-squadshots") >= 0 || System.Array.IndexOf(args, "-castleshots") >= 0) { pick = System.Array.IndexOf(args, "-war") >= 0 ? (int)TurnBattle.Mission.AllOutWar : 0; Play(); return; }   // (-war: the same self-tests in All-Out War)   // the squad controls' and the castle raid's self-tests (see TurnBattle.SquadShots, TurnBattle.CastleShots)
            if (System.Array.IndexOf(args, "-dogfight") >= 0 || System.Array.IndexOf(args, "-dogfightbot") >= 0 || System.Array.IndexOf(args, "-damageshots") >= 0 || System.Array.IndexOf(args, "-grappleshots") >= 0 || System.Array.IndexOf(args, "-portalshots") >= 0) { pick = 2; LoadBattle(); return; }   // straight into the one on one (the bot flies it, see TurnBattle.Bot)
            if (!cloudDuelFromArgs && System.Array.IndexOf(args, "-cloudduel") >= 0) { cloudDuelFromArgs = true; ChosenMission = (int)TurnBattle.Mission.Dogfight; SceneManager.LoadScene(battleScene); return; }   // -cloudduel: straight into the Cloud Duel (TurnBattle.CloudDuelSetUp reads it), once
            if (!tutorialFromArgs && System.Array.IndexOf(args, "-tutorial") >= 0) { tutorialFromArgs = true; ChosenMission = (int)TurnBattle.Mission.Dogfight; SceneManager.LoadScene(battleScene); return; }   // -tutorial N: straight into lesson N (TurnBattle.TutorialSetUp reads N), once
            if (cam == null) cam = Camera.main;
            setup.stage.craftPrefabs = craftPrefabs != null && craftPrefabs.Length > 0 ? craftPrefabs : new[] { fighterPrefab };
            setup.stage.bomberPrefabs = bomberPrefabs != null && bomberPrefabs.Length > 0 ? bomberPrefabs : new[] { bomberPrefab };
            hangar.stage.craftPrefabs = setup.stage.craftPrefabs;
            hangar.stage.bomberPrefabs = setup.stage.bomberPrefabs;
            HangarScreen.Reconcile();   // the player's own plane and pilot lead the dogfight (and a lead their rank hasn't unlocked gives way)
            if (terrain == null) terrain = Terrain.activeTerrain;
            cam.farClipPlane = 30000f;
            BuildPath();
            BuildFormation();
            StartShot(0);
            int ss = System.Array.IndexOf(args, "-setupshots");   // the dogfight briefing's self-test (see DogfightSetupScreen.Shots)
            if (ss >= 0 && ss + 1 < args.Length) StartCoroutine(setup.Shots(args[ss + 1]));
            int ms = System.Array.IndexOf(args, "-missionshots");   // the mission briefing's self-test
            if (ms >= 0 && ms + 1 < args.Length) StartCoroutine(MissionShots(args[ms + 1]));
            LobbyFromCommandLine();   // the online self-test: -nethost or -netjoin
        }

        // ---------- the formation on rails ----------

        void BuildPath()
        {
            // a smooth curve through the route points, with the distance along it
            for (int s = 0; s + 1 < route.Length; s++)
            {
                Vector3 p0 = route[Mathf.Max(0, s - 1)], p1 = route[s], p2 = route[s + 1], p3 = route[Mathf.Min(route.Length - 1, s + 2)];
                for (int k = 0; k < 40; k++)
                {
                    float t = k / 40f;
                    path.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
                }
            }
            path.Add(route[route.Length - 1]);
            along.Add(0);
            for (int i = 1; i < path.Count; i++) along.Add(along[i - 1] + Vector3.Distance(path[i - 1], path[i]));
        }

        void BuildFormation()
        {
            var ft = route.Select(p => UnityFrame.Pos(p)).ToArray();
            var battle = Scenarios.Squadron(ft, null, 8, 3, kias);
            // the lead bomber's frame at the start, for each of our aircraft's place in it
            var lead = battle.planes[2];
            Vector3 lp = UnityFrame.Pos(lead.state.pos), lf = UnityFrame.Dir(lead.state.vel);
            lf = new Vector3(lf.x, 0, lf.z).normalized;
            Vector3 lr = Vector3.Cross(Vector3.up, lf);
            var root = new GameObject("Formation").transform;
            for (int i = 0; i < battle.Count; i++)
            {
                if (battle.side[i] != 0) continue;
                bool bomber = battle.routes[i] != null;
                var go = Instantiate(bomber ? bomberPrefab : fighterPrefab, root);
                go.name = (bomber ? "B17 " : "P51 ") + i;
                var view = go.GetComponent<TurnAircraftView>();
                if (view != null) view.Bind(battle.planes[i]);   // the propellers and the pilots follow its throttle and G
                Vector3 d = UnityFrame.Pos(battle.planes[i].state.pos) - lp;
                members.Add(new Member { t = go.transform, offset = new Vector3(Vector3.Dot(d, lr), d.y, -Vector3.Dot(d, lf)) * formationScale, phase = i * 1.7f });
            }
        }

        /// <summary>Where the lead bomber is on the path, which way it's flying, and how much it's banked into the curve.</summary>
        void Lead(float dist, out Vector3 pos, out Vector3 fwd, out float bankDeg)
        {
            dist = Mathf.Repeat(dist, along[along.Count - 1]);
            int i = Mathf.Max(1, along.BinarySearch(dist) is int b && b >= 0 ? b : ~b);
            i = Mathf.Min(i, path.Count - 1);
            float u = Mathf.InverseLerp(along[i - 1], along[i], dist);
            pos = Vector3.Lerp(path[i - 1], path[i], u);
            fwd = (path[i] - path[i - 1]).normalized;
            Vector3 ahead = (path[Mathf.Min(i + 8, path.Count - 1)] - path[Mathf.Min(i + 7, path.Count - 2)]).normalized;
            bankDeg = Mathf.Clamp(Vector3.SignedAngle(new Vector3(fwd.x, 0, fwd.z), new Vector3(ahead.x, 0, ahead.z), Vector3.up) * 6f, -25f, 25f);
        }

        void Update()
        {
            if (along.Count == 0) return;   // skipped straight to the battle (-dogfight): no route was laid out
            bool onApron = setup.open || hangar.open;
            Ooda.Audio.GameAudio.Engine(onApron ? 0.12f : 0.4f, 0.55f, false, onApron ? 0.2f : 0.6f);   // the formation's engines and the wind, quieter on the airfield
            float speed = kias * 0.5144f * 1.04f;   // true airspeed at the valley's height, m/s
            distance += speed * Time.deltaTime;
            if (distance > along[along.Count - 1] - 200f) distance = 0;   // round again from the start
            Lead(distance, out var p, out var f, out float bank);
            var flat = new Vector3(f.x, 0, f.z).normalized;
            var r = Vector3.Cross(Vector3.up, flat);
            var rot = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, 0, -bank);
            foreach (var m in members)
            {
                // a gentle bob and weave, as in real close formation
                float t = Time.time + m.phase;
                Vector3 jiggle = new Vector3(Mathf.Sin(t * 0.7f) * 1.5f, Mathf.Sin(t * 0.9f) * 1.2f, Mathf.Sin(t * 0.5f) * 2f);
                m.t.position = p + r * (m.offset.x + jiggle.x) + Vector3.up * (m.offset.y + jiggle.y) - flat * (m.offset.z + jiggle.z);
                m.t.rotation = rot * Quaternion.Euler(Mathf.Sin(t * 0.8f) * 1.5f, 0, Mathf.Sin(t * 0.6f) * 3f);
            }

            clock += Time.deltaTime;
            if (clock > shotSec && !onApron) StartShot(shot + 1);
            setup.Tick(cam, Time.deltaTime);   // the briefing's airfield: built while it is open, and it holds the camera then
            hangar.Tick(cam, Time.deltaTime);  // the hangar's showroom, the same way
            if (missions.open) missions.Tick(Time.deltaTime);
            if (!onApron) PlaceCamera(p, flat, r);

            if (LobbyUpdate()) return;   // the online panel is open: it takes the keys
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (missions.open) { MissionKeys(missions.Keys()); return; }   // the mission briefing, after the squadron briefing's Ready
            if (setup.open) { SetupKeys(setup.Keys()); return; }   // the dogfight's briefing has the keys while it is up
            if (hangar.open) { HangarKeys(hangar.Keys()); return; }   // and the hangar while it is
            if (settingsOpen) { if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) || pad != null && pad.buttonEast.wasPressedThisFrame) settingsOpen = false; return; }
            if (moreModesOpen) { if (kb != null && kb.dKey.wasPressedThisFrame) { moreModesOpen = false; PlayCloudDuel(); return; } if (kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame) moreModesOpen = false; return; }
            if (offerOpen)   // training offered: Enter or T takes it, Esc goes back to the title
            {
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame) || pad != null && pad.buttonSouth.wasPressedThisFrame) { offerOpen = false; PlayTutorial(); }
                else if (kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame) { offerOpen = false; customizeNext = false; }
                return;
            }
            if (kb != null && kb.oKey.wasPressedThisFrame) { OpenLobby(); return; }
            if (kb != null && kb.tKey.wasPressedThisFrame) { PlayTutorial(); return; }
            if (kb != null && kb.dKey.wasPressedThisFrame) { PlayCloudDuel(); return; }   // the Cloud Duel prototype
            // C (pad X) opens the squadron briefing to change the fight; M (pad Y) the other modes
            if ((kb != null && kb.cKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame)) { Customize(); return; }
            if ((kb != null && kb.mKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame)) { moreModesOpen = true; return; }
            if ((kb != null && kb.hKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)) { OpenHangar(); return; }
            pick = 2;   // Play is always the dogfight: the other missions are picked by name under More
            // the dogfight's sides: up and down yours, page up and down (or the bumpers) theirs (the briefing sets the rest)
            {
                var dog = DogfightSetupScreen.Chosen;
                if ((kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) || (pad != null && pad.dpad.up.wasPressedThisFrame)) dog.ours = DogfightSetup.Resize(dog.ours, dog.Ours + 1);
                if ((kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) || (pad != null && pad.dpad.down.wasPressedThisFrame)) dog.ours = DogfightSetup.Resize(dog.ours, dog.Ours - 1);
                if ((kb != null && kb.pageUpKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame)) dog.theirs = DogfightSetup.Resize(dog.theirs, dog.Theirs + 1);
                if ((kb != null && kb.pageDownKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame)) dog.theirs = DogfightSetup.Resize(dog.theirs, dog.Theirs - 1);
            }
            if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))) Play();
            if (kb != null && kb.qKey.wasPressedThisFrame) QuickOneOnOne();
            if (kb != null && kb.jKey.wasPressedThisFrame) PlayJet();
        }

        // ---------- the cinematic camera ----------

        public const int ShotCount = 5;

        public void StartShot(int n)
        {
            shot = n % ShotCount;
            clock = 0;
            Lead(distance, out var p, out var f, out _);
            var flat = new Vector3(f.x, 0, f.z).normalized;
            // the fly-by: a camera standing off the route ahead and to one side, low, that the formation passes
            Lead(distance + kias * 0.5144f * shotSec * 0.55f, out var ahead, out var af, out _);
            var ar = Vector3.Cross(Vector3.up, new Vector3(af.x, 0, af.z).normalized);
            flybyAt = ahead + ar * 110f + Vector3.down * 20f;
        }

        void PlaceCamera(Vector3 p, Vector3 fwd, Vector3 right)
        {
            Vector3 centre = p + (Vector3.up * 90f - fwd * 180f) * formationScale;   // the middle of the whole formation
            float t = clock;
            Vector3 at, look;
            switch (shot)
            {
                case 0: // a slow swing round behind and above
                {
                    float a = Mathf.Lerp(-0.9f, 0.9f, t / shotSec);
                    at = centre - fwd * Mathf.Cos(a) * 260f + right * Mathf.Sin(a) * 260f + Vector3.up * 70f;
                    look = centre;
                    break;
                }
                case 1: // the fly-by
                    at = flybyAt;
                    look = centre;
                    break;
                case 2: // low behind, the whole formation above
                    at = p - fwd * 320f + Vector3.up * (25f + 6f * Mathf.Sin(t * 0.4f)) + right * 30f * Mathf.Sin(t * 0.3f);
                    look = p + fwd * 80f + Vector3.up * 70f;
                    break;
                case 3: // close beside one of the P-51s and its pilot
                {
                    var w = members.FirstOrDefault(m => m.t.name.StartsWith("P51 5")).t ?? members[0].t;
                    at = w.position + w.right * (9f - t * 0.3f) + w.up * 2.2f + w.forward * (6f - t * 0.6f);
                    look = w.position + w.up * 0.6f;
                    break;
                }
                default: // high and wide: the formation small in the valley
                    at = p - fwd * 1300f + Vector3.up * 650f + right * (300f + t * 15f);
                    look = p + fwd * 500f;
                    break;
            }
            // never inside the rock
            if (terrain != null)
            {
                float g = terrain.SampleHeight(at) + terrain.transform.position.y + 25f;
                if (at.y < g) at.y = g;
            }
            cam.transform.position = at;
            cam.transform.LookAt(look);
            cam.nearClipPlane = shot == 3 ? 0.3f : 1f;
            cam.fieldOfView = shot == 3 ? 40f : shot == 4 ? 45f : 55f;
        }

        // ---------- the menu ----------

        public void Play()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool selfTest = System.Array.Exists(args, a => a.EndsWith("shots"));   // -castleshots, -squadshots, -strikeshots: no one is there to answer the offer
            if (Ooda.App.Progress.OfferTraining && !offerOpen && !offerAnswered && !selfTest) { offerOpen = true; return; }   // a new player: training first?
            offerOpen = false;
            if (customizeNext) { customizeNext = false; setup.open = true; return; }   // Customize, after the training offer
            LoadBattle();   // Play flies straight in with the fight last set up (Customize changes it)
        }

        /// <summary>Customize was what was pressed, so the briefing opens once the training offer is answered.</summary>
        bool customizeNext;

        /// <summary>The squadron briefing, to change the planes, pilots, arena, start and rules before flying.</summary>
        public void Customize()
        {
            pick = 2;
            customizeNext = true;
            Play();
        }

        /// <summary>The first time Play is pressed by someone who has flown no lesson: training is offered, once.</summary>
        bool offerOpen, offerAnswered;

        void OfferGUI(float sw, float sh)
        {
            float w = 620, h = 230, x = (sw - w) / 2, y = (sh - h) / 2;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Label(new Rect(x, y + 18, w, 40), "First time flying?", sub);
            var body = new GUIStyle(note) { wordWrap = true };
            GUI.Label(new Rect(x + 30, y + 64, w - 60, 70), $"Training teaches a dogfight in {Tutorial.Count} short lessons: planning a turn, turning hard, guns, and getting out of trouble.", body);
            if (GUI.Button(new Rect(x + 30, y + h - 76, 270, 52), "Start training", picked)) { offerOpen = false; PlayTutorial(); }
            if (GUI.Button(new Rect(x + w - 300, y + h - 76, 270, 52), "Skip, just fly", button)) { Ooda.App.Progress.SkippedTraining = true; offerAnswered = true; Play(); }
        }

        /// <summary>Into the turn battle with the picked mission (and the dogfight's setup, DogfightSetupScreen.Chosen).</summary>
        public void LoadBattle()
        {
            ChosenMission = pick;
            ChosenOurs = DogfightSetupScreen.Chosen.Ours; ChosenTheirs = DogfightSetupScreen.Chosen.Theirs;
            SceneManager.LoadScene(battleScene);
        }

        /// <summary>One-click tactical 1v1: P-51D Mustang vs Bf 109 G-6, random start, pure dogfighting chess.</summary>
        public void QuickOneOnOne()
        {
            pick = 2;
            DogfightSetupScreen.Chosen = new DogfightSetup();
            LoadBattle();
        }

        /// <summary>The dogfight's briefing, opened by Play with Dogfight picked.</summary>
        readonly DogfightSetupScreen setup = new DogfightSetupScreen();

        void SetupKeys(DogfightSetupScreen.Result r)
        {
            if (r == DogfightSetupScreen.Result.Back) { setup.open = false; setupOnline = false; }
            else if (r == DogfightSetupScreen.Result.Map) { DogfightSetupScreen.Save(); missions.Open(setup.stage); }   // optional 3D map table when player clicks Arena
            else if (r == DogfightSetupScreen.Result.Fly)
            {
                DogfightSetupScreen.Save();
                setup.open = false;
                if (setupOnline) { setupOnline = false; StartOnline(); }
                else LoadBattle();
            }
        }

        /// <summary>The hangar: the player's own plane, pilot and paint (HangarScreen).</summary>
        readonly HangarScreen hangar = new HangarScreen();

        public void OpenHangar() => hangar.Open();

        void HangarKeys(HangarScreen.Result r)
        {
            if (r == HangarScreen.Result.Back) hangar.open = false;
            else if (r == HangarScreen.Result.Fly) { hangar.open = false; pick = 2; Play(); }   // into the dogfight in the plane just picked
        }

        /// <summary>The map table on the squadron briefing's apron, opened on demand when changing the arena.</summary>
        readonly MissionSelectScreen missions = new MissionSelectScreen();

        void MissionKeys(MissionSelectScreen.Result r)
        {
            if (r == MissionSelectScreen.Result.Back) missions.Close();   // back to the squadron briefing
            else if (r == MissionSelectScreen.Result.Pick)
            {
                missions.Commit();
                missions.Close();   // keep the new arena and return to the briefing
            }
            else if (r == MissionSelectScreen.Result.Launch)
            {
                missions.Commit();
                missions.Close();
                setup.open = false;
                if (setupOnline) { setupOnline = false; StartOnline(); }   // online: the friend gets the same setup
                else LoadBattle();
            }
        }

        /// <summary>-missionshots folder: the squadron briefing, then the mission briefing with three missions picked, each saved as a BMP; then quit.</summary>
        System.Collections.IEnumerator MissionShots(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            // a full flight round the table, as in the concept: the tiger leading, the bear, the fox and the penguin (not kept for next time)
            DogfightSetupScreen.Chosen = new DogfightSetup
            {
                ours = new[] { Craft.Mustang, Craft.Su27, Craft.Zero, Craft.Spitfire }, theirs = new[] { Craft.Bf109, Craft.Bf109, Craft.Bf109 },
                oursPilots = new[] { PilotKind.Tiger, PilotKind.Bear, PilotKind.Fox, PilotKind.Penguin }, theirsPilots = new[] { PilotKind.Usual, PilotKind.Usual, PilotKind.Usual },
                randomStart = false, start = Scenarios.Start.HeadOn,
            };
            setup.open = true;
            yield return new WaitForSecondsRealtime(4f);
            missions.Open(setup.stage);
            yield return new WaitForSecondsRealtime(2f);
            yield return missions.Shots(folder);
            missions.Close();
            setup.open = false;
            Application.Quit();
        }

        /// <summary>Training: the dogfight's lessons, one goal at a time (TurnBattle.Tutorial.cs).</summary>
        public void PlayTutorial()
        {
            TurnBattle.TutorialRequested = true;
            int done = Ooda.App.Progress.LessonsDone;
            TurnBattle.TutorialStartLesson = done < Tutorial.Count ? done : 0;   // on from where they left off; all done, from the top
            ChosenMission = (int)TurnBattle.Mission.Dogfight;
            SceneManager.LoadScene(battleScene);
        }

        /// <summary>The Cloud Duel prototype: a one on one over the Cloud Sea with hand-fired missiles (TurnBattle.CloudDuel.cs).</summary>
        public void PlayCloudDuel()
        {
            TurnBattle.CloudDuelRequested = true;
            ChosenMission = (int)TurnBattle.Mission.Dogfight;
            SceneManager.LoadScene(battleScene);
        }

        bool settingsOpen, moreModesOpen;

        void MoreModesGUI(float sw, float sh)
        {
            bool hasJet = Application.CanStreamedLevelBeLoaded(jetScene);
            float w = 560, h = (hasJet ? 430 : 354) + 70, x = (sw - w) / 2, y = (sh - h) / 2;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Label(new Rect(x, y + 14, w, 40), "MORE MODES", sub);
            float bx = x + 32, bw = w - 64, ry = y + 66;
            if (GUI.Button(new Rect(bx, ry, bw, 56), "Cloud Duel (prototype, D)\nP-51 v Bf 109 in the clouds: turn-circle board, missiles fired by hand", button))
            { moreModesOpen = false; PlayCloudDuel(); }
            ry += 70;
            if (GUI.Button(new Rect(bx, ry, bw, 56), "Online (O)\nA dogfight with a friend on another machine", button))
            { moreModesOpen = false; OpenLobby(); }
            ry += 70;
            if (GUI.Button(new Rect(bx, ry, bw, 56), "Squadron Battle\n" + SquadronNote, button))
            { moreModesOpen = false; pick = 0; LoadBattle(); }
            ry += 70;
            if (GUI.Button(new Rect(bx, ry, bw, 56), "All-Out War\n" + WarNote, button))
            { moreModesOpen = false; pick = (int)TurnBattle.Mission.AllOutWar; LoadBattle(); }
            ry += 70;
            if (hasJet)
            {
                if (GUI.Button(new Rect(bx, ry, bw, 56), "Jet Test (J)\nFree-flight F-4 Phantom sandbox with afterburner", button))
                { moreModesOpen = false; PlayJet(); }
                ry += 70;
            }
            if (GUI.Button(new Rect(x + (w - 200) / 2, y + h - 58, 200, 42), "Close (Esc)", picked)) moreModesOpen = false;
        }

        void SettingsGUI(float sw, float sh)
        {
            float w = 520, h = SettingsPanel.Height + 150, x = (sw - w) / 2, y = (sh - h) / 2;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Label(new Rect(x, y + 14, w, 40), "Settings", sub);
            SettingsPanel.Draw(x + 30, y + 66, w - 60, hint);
            if (GUI.Button(new Rect(x + (w - 200) / 2, y + h - 64, 200, 44), "Done (Esc)", picked)) settingsOpen = false;
        }

        void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        /// <summary>The jet test, if it has been built into the game.</summary>
        public void PlayJet()
        {
            if (Application.CanStreamedLevelBeLoaded(jetScene)) SceneManager.LoadScene(jetScene);
            else Debug.LogWarning("OODA: no jet test in the build: run OODA > Build Jet Test.");
        }

        GUIStyle title, sub, button, picked, note, hint;
        Texture2D black;

        void OnGUI()
        {
            BriefingStyle.Use();
            if (title == null)
            {
                title = BriefingStyle.Heading(GUI.skin.label, 120);
                title.alignment = TextAnchor.MiddleCenter;
                sub = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
                sub.normal.textColor = BriefingStyle.BrightGreen;
                button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
                picked = new GUIStyle(button) { fontStyle = FontStyle.Bold };
                picked.normal.textColor = picked.hover.textColor = BriefingStyle.Amber;
                note = new GUIStyle(sub) { fontSize = 19 };
                note.normal.textColor = BriefingStyle.Green;
                hint = new GUIStyle(note) { fontSize = 15 };
                black = new Texture2D(1, 1);
                black.SetPixel(0, 0, Color.black);
                black.Apply();
            }
            float sw = Screen.width, sh = Screen.height;
            var unscaled = GUI.matrix;
            // a dip to black between the shots
            float fade = Mathf.Max(Mathf.InverseLerp(fadeSec, 0f, clock), Mathf.InverseLerp(shotSec - fadeSec, shotSec, clock));
            if (fade > 0 && !setup.open && !hangar.open) { GUI.color = new Color(1, 1, 1, fade); GUI.DrawTexture(new Rect(0, 0, sw, sh), black); GUI.color = Color.white; }

            if (missions.open) { MissionKeys(missions.Draw(sw, sh)); return; }
            if (setup.open) { SetupKeys(setup.Draw(sw, sh)); return; }
            if (hangar.open) { HangarKeys(hangar.Draw(sw, sh)); return; }
            // the title's own text and buttons are laid out for a 1600 x 900 screen and scaled up on a bigger one, as the battle's are
            float k = Mathf.Clamp(Mathf.Min(sh / 900f, sw / 1600f), 1f, 2.5f);
            GUI.matrix = unscaled * Matrix4x4.Scale(new Vector3(k, k, 1));
            sw /= k; sh /= k;
            Shadowed(new Rect(0, sh * 0.08f, sw, 140), GameName.ToUpperInvariant(), title);
            Shadowed(new Rect(0, sh * 0.08f + 130, sw, 40), "Observe  ·  Orient  ·  Decide  ·  Act", sub);
            Shadowed(new Rect(0, sh * 0.08f + 168, sw, 32), "Tactical Dogfighting Over the Alps", note);

            if (lobbyOpen) { LobbyGUI(sw, sh); return; }
            if (offerOpen) { OfferGUI(sw, sh); return; }
            if (settingsOpen) { SettingsGUI(sw, sh); return; }
            if (moreModesOpen) { MoreModesGUI(sw, sh); return; }

            // Top-right corner: the two small utility buttons
            if (GUI.Button(new Rect(sw - 296, 20, 134, 40), "Settings", button)) settingsOpen = true;
            if (GUI.Button(new Rect(sw - 152, 20, 128, 40), "Quit", button)) QuitGame();

            // The main menu: one big PLAY that flies straight into the fight described over it, and three smaller
            // buttons under it. Everything else (the planes, pilots, arena and rules) is under Customize, and the other
            // modes (online, the squadron raids, the jet test) are under More.
            var dog = DogfightSetupScreen.Chosen;
            string modeTag = dog.arcade ? "Arcade" : "Tactical";
            string arenaTag = dog.randomArena ? "Random arena" : Arenas.Get(dog.arena).name;
            string matchDesc = dog.bomberDefense
                ? $"Bomber Defense ({DogfightSetup.BomberShort(dog.bomberKind)}{(dog.Ours > 1 ? $" + {dog.Ours - 1} escort" : "")}) vs {DogfightSetup.Describe(dog.theirs)}"
                : $"{dog.Ours} v {dog.Theirs}: {DogfightSetup.Describe(dog.ours)} vs {DogfightSetup.Describe(dog.theirs)}";
            float playW = 360, playH = 72, heroY = sh - 250;
            Shadowed(new Rect(0, heroY - 34, sw, 28), $"{matchDesc}  ·  {modeTag}  ·  {arenaTag}", note);
            if (GUI.Button(new Rect((sw - playW) / 2, heroY, playW, playH), "PLAY", picked)) { pick = 2; Play(); }

            int lessons = Ooda.App.Progress.LessonsDone;
            string training = lessons == 0 ? "Training" : lessons < Tutorial.Count ? $"Training {lessons + 1}/{Tutorial.Count}" : "Training ✓";
            float secW = 200, secGap = 14, secX = (sw - (4 * secW + 3 * secGap)) / 2, secY = heroY + playH + 16;
            // the hangar: the player's own plane, pilot and paint, with a nudge when a new rank has opened something
            bool newRank = Ooda.App.PlayerHangar.NewRank;
            if (GUI.Button(new Rect(secX, secY, secW, 46), newRank ? "Hangar  ★ New!" : "Hangar", newRank ? picked : button)) OpenHangar();
            if (GUI.Button(new Rect(secX + (secW + secGap), secY, secW, 46), "Customize", button)) Customize();
            if (GUI.Button(new Rect(secX + 2 * (secW + secGap), secY, secW, 46), training, lessons < Tutorial.Count ? picked : button)) PlayTutorial();
            if (GUI.Button(new Rect(secX + 3 * (secW + secGap), secY, secW, 46), "More...", button)) moreModesOpen = true;

            Shadowed(new Rect(0, secY + 58, sw, 24), "Enter: play   ·   H: hangar   ·   C: customize   ·   T: training   ·   M: more modes", hint);
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.6f);
            float off = Mathf.Clamp(style.fontSize / 14f, 1f, 3f);   // a small line's shadow sits close under it, or it reads as a second copy
            GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }
    }
}
