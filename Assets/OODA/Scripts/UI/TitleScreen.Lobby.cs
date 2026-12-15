using System.Linq;
using Ooda.Net;
using Ooda.Online;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ooda.UI
{
    /// <summary>
    /// The online panel (O, or the Online button): host a dogfight and get a room code, or join a friend's with their code
    /// (through Unity Relay, Online/RelayLink.cs: nobody's address is typed or shown), and once you are both
    /// in, the host picks co-op or versus and the sides and starts it. Both games then load the battle with the same
    /// setup (NetSession.Current carries it across). The friend needs the same build of the game. The self-tests
    /// (-nethost, -netjoin address) still connect directly, and an address typed in the code box joins directly too.
    /// </summary>
    public partial class TitleScreen
    {
        bool lobbyOpen;
        string joinAddress, myName, lobbyError;
        bool lobbyVersus = true;
        int lobbyTurnTimerSec = 30;
        static readonly int[] TimerChoices = { 0, 20, 30, 45 };
        float copiedNoticeUntil;
        /// <summary>Host directly on this PC's port (the command line's -nethost) instead of opening a room on the relay.</summary>
        bool hostDirect;
        /// <summary>The dogfight's briefing is open for the online fight: Fly starts it for both of you.</summary>
        bool setupOnline;

        NetSession Lobby => NetSession.Current;

        static string GameVersion => $"{Application.version} {Application.buildGUID}".Trim();

        /// <summary>The online self-test from the command line: -nethost [-netsides O T] [-netversus] [-nettimer S], or -netjoin address. True: it is running.</summary>
        bool LobbyFromCommandLine()
        {
            var args = System.Environment.GetCommandLineArgs();
            int h = System.Array.IndexOf(args, "-nethost"), j = System.Array.IndexOf(args, "-netjoin");
            if (h < 0 && j < 0) return false;
            OpenLobby();
            int sd = System.Array.IndexOf(args, "-netsides");
            int o = 2, t = 2;
            if (sd >= 0 && sd + 2 < args.Length) { int.TryParse(args[sd + 1], out o); int.TryParse(args[sd + 2], out t); }
            var dog = DogfightSetupScreen.Chosen;
            dog.ours = DogfightSetup.Resize(dog.ours, Mathf.Clamp(o, 1, 4));
            dog.theirs = DogfightSetup.Resize(dog.theirs, Mathf.Clamp(t, 1, 4));
            lobbyVersus = System.Array.IndexOf(args, "-netversus") >= 0;
            int tm = System.Array.IndexOf(args, "-nettimer");
            if (tm >= 0 && tm + 1 < args.Length && int.TryParse(args[tm + 1], out int sec)) lobbyTurnTimerSec = Mathf.Max(0, sec);
            else lobbyTurnTimerSec = 0;   // CLI self-tests default to unlimited unless -nettimer is passed
            autoStart = h >= 0;
            if (h >= 0) { hostDirect = true; HostGame(); }
            else if (j + 1 < args.Length) { joinAddress = args[j + 1]; JoinGame(); }
            return true;
        }

        bool autoStart;

        void OpenLobby()
        {
            lobbyOpen = true;
            lobbyError = null;
            if (joinAddress == null) joinAddress = "";   // a room code is new every time, and an address is never kept
            if (myName == null) myName = PlayerPrefs.GetString("OODA.Name", System.Environment.UserName);
            Application.runInBackground = true;   // the hello and the start come in while the window is behind another
        }

        void CloseLobby()
        {
            Lobby?.Close();
            lobbyOpen = false;
        }

        void HostGame()
        {
            lobbyError = null;
            Lobby?.Close();
            PlayerPrefs.SetString("OODA.Name", myName);
            try { NetSession.Current = hostDirect ? NetSession.Host(GameVersion, myName) : new NetSession(RelayLink.Host(), GameVersion, myName); }
            catch (System.Exception e) { lobbyError = hostDirect ? $"Could not host on port {NetLink.DefaultPort}: {e.Message}" : $"Could not open a room: {e.Message}"; }
        }

        void JoinGame()
        {
            lobbyError = null;
            PlayerPrefs.SetString("OODA.Name", myName);
            if (RelayLink.LooksLikeCode(joinAddress))
            {
                Lobby?.Close();
                try { NetSession.Current = new NetSession(RelayLink.Join(joinAddress), GameVersion, myName); }
                catch (System.Exception e) { lobbyError = $"Could not join: {e.Message}"; }
                return;
            }
            // an address (it has a dot or a colon): straight to that machine, as the self-tests do
            if (!NetLink.ParseAddress(joinAddress, out var host, out int port)) { lobbyError = "Type your friend's room code (or LAN IP like 127.0.0.1) first."; return; }
            Lobby?.Close();
            NetSession.Current = NetSession.Join(host, port, GameVersion, myName);
        }

        /// <summary>The host picks the planes and the start on the dogfight's briefing; its Fly starts the online fight.</summary>
        void OpenOnlineBriefing()
        {
            if (Lobby == null || !Lobby.Online || !Lobby.IsHost) return;
            setup.open = true;
            setupOnline = true;
        }

        /// <summary>The host starts the fight: the briefing's setup, its random start fixed, to the friend; then both load the battle.</summary>
        void StartOnline()
        {
            var s = Lobby;
            if (s == null || !s.Online || !s.IsHost) return;
            var dog = DogfightSetupScreen.Chosen.Copy();
            if (lobbyVersus) dog.easyAimOurs = false;   // no easy aim when the other side is a person too
            dog = dog.Resolved(new System.Random());
            s.setup = new SetupMsg { dogfight = dog.ToBytes(), versus = lobbyVersus, fight = 1, turnTimerSec = lobbyTurnTimerSec };
            s.Send(Msg.Setup, s.setup);
            ChosenMission = 2;
            SceneManager.LoadScene(battleScene);
        }

        /// <summary>Every frame while the panel is open: the link's news, the friend's start, Esc to close. True: it took the frame.</summary>
        bool LobbyUpdate()
        {
            if (!lobbyOpen) return false;
            var kb = Keyboard.current;
            var s = Lobby;
            s?.Pump();
            if (missions.open) { MissionKeys(missions.Keys()); return true; }   // the mission briefing for the online fight
            if (setup.open) { SetupKeys(setup.Keys()); return true; }   // the briefing for the online fight
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { CloseLobby(); return true; }
            if (s == null) return true;
            while (s.TryNext(out var type, out var data))
            {
                if (type != Msg.Setup || s.IsHost) continue;
                s.setup = NetSession.Read<SetupMsg>(data);
                ChosenMission = 2;
                SceneManager.LoadScene(battleScene);
                return true;
            }
            if (autoStart && s.IsHost && s.Online) { autoStart = false; StartOnline(); return true; }
            if (s.IsHost && s.Online && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) OpenOnlineBriefing();
            return true;
        }

        string LobbyStatus(NetSession s)
        {
            if (lobbyError != null) return lobbyError;
            if (s == null) return "Host a dogfight for a room code, or join a friend's code / LAN address.";
            if (s.Problem != null) return s.Problem;
            if (s.IsHost)
            {
                if (!s.link.Connected)
                {
                    if (!(s.link is RelayLink room)) return "Hosting directly on LAN (port 7777). Waiting for your friend to join...";
                    return room.JoinCode == null ? "Opening a Unity Relay room..." : $"Room code:  {room.JoinCode}   — share with your friend!";
                }
                return s.Ready ? $"{s.friendName} joined! Configure mode & timer, then launch." : "Someone is connecting...";
            }
            if (!s.link.Connected) return $"Connecting to {s.link.PeerAddress}...";
            return s.Ready ? $"Connected to {s.friendName}. Waiting for them to launch the dogfight." : "Connected, saying hello...";
        }

        void LobbyGUI(float sw, float sh)
        {
            var s = Lobby;
            float w = 760, x = (sw - w) / 2, y = sh - 450;
            Shadowed(new Rect(0, y, sw, 40), "Online Multiplayer", sub);
            y += 46;
            Shadowed(new Rect(x - 100, y, w + 200, 48), LobbyStatus(s), note);
            y += 54;

            if (s == null || s.Problem != null)
            {
                GUI.Label(new Rect(x, y + 8, 120, 34), "Callsign", hint);
                myName = GUI.TextField(new Rect(x + 130, y, 220, 40), myName ?? "", 24, button);
                y += 52;
                if (GUI.Button(new Rect(x, y, 250, 48), "Host Online Room", picked)) { hostDirect = false; HostGame(); }
                GUI.Label(new Rect(x + 266, y + 10, 36, 34), "or", hint);
                joinAddress = GUI.TextField(new Rect(x + 306, y, 290, 48), joinAddress ?? "", 64, button);
                if (GUI.Button(new Rect(x + 608, y, 152, 48), "Join", picked)) JoinGame();
                y += 60;
                Shadowed(new Rect(x - 100, y, w + 200, 46), "Host creates a 6-letter Relay code for a friend anywhere, or type a code / LAN IP (e.g. 127.0.0.1) to Join.", hint);
            }
            else if (s.IsHost && !s.link.Connected && s.link is RelayLink room && !string.IsNullOrEmpty(room.JoinCode))
            {
                string copyLbl = Time.unscaledTime < copiedNoticeUntil ? "✓ Copied!" : $"Copy Room Code ({room.JoinCode})";
                if (GUI.Button(new Rect((sw - 340) / 2, y, 340, 48), copyLbl, picked))
                {
                    GUIUtility.systemCopyBuffer = room.JoinCode;
                    copiedNoticeUntil = Time.unscaledTime + 2.5f;
                }
                y += 62;
            }
            else if (s.IsHost && s.Online)
            {
                if (GUI.Button(new Rect(x + 20, y, 340, 44), (lobbyVersus ? "▶ " : "") + $"PvP Versus: You vs {s.friendName}", lobbyVersus ? picked : button)) lobbyVersus = true;
                if (GUI.Button(new Rect(x + 390, y, 340, 44), (!lobbyVersus ? "▶ " : "") + "Co-op: Both vs AI", !lobbyVersus ? picked : button)) lobbyVersus = false;
                y += 52;
                Shadowed(new Rect(x - 100, y, w + 200, 28),
                    lobbyVersus ? "Simultaneous 3 s turns with What-If enemy sandbox & reach cone — zero mind-reading."
                                : $"You share your flight with {s.friendName} (live wingman draft ghosts) against the AI.", hint);
                y += 38;

                // Optional PvP Turn Timer row
                GUI.Label(new Rect(x + 20, y + 6, 130, 32), "Turn Timer", hint);
                for (int i = 0; i < TimerChoices.Length; i++)
                {
                    int sec = TimerChoices[i];
                    string tLbl = sec == 0 ? "Unlimited" : $"{sec} s";
                    bool sel = lobbyTurnTimerSec == sec;
                    if (GUI.Button(new Rect(x + 160 + i * 145, y, 132, 38), (sel ? "▶ " : "") + tLbl, sel ? picked : button))
                        lobbyTurnTimerSec = sec;
                }
                y += 54;

                if (GUI.Button(new Rect((sw - 380) / 2, y, 380, 56), "Pick Planes & Launch Fight", picked)) OpenOnlineBriefing();
                y += 64;
            }
            if (s != null && GUI.Button(new Rect((sw - 200) / 2, sh - 80, 200, 44), "Leave", button)) { s.Close(); lobbyError = null; }
            if (GUI.Button(new Rect(24, sh - 72, 212, 48), "Back (Esc)", button)) CloseLobby();
        }
    }
}
