# Furball (OODA Dogfight): guide for coding agents

This file is the short version of the project for an agent (Antigravity, Claude, Codex or any other) opening the repo cold. It is read automatically as a workspace rule, so it is kept under Antigravity's 24,000-byte cap per rule file. The full design document is `README.md` (about 120 KB, every mode, control and number): read the section you need from it before changing a feature, and update it when you change one.

## What the game is

Furball (working title OODA Dogfight) is a WW2 dogfighting game in Unity with cartoon animal pilots. Its heart is a **turn-based dogfight**: each turn lasts 3 seconds, both sides plan at once (the player drags a flight-path arrow inside a reach ring, picks throttle and gun bursts), then both fly the turn with the same flight model and it plays back. Around that: a tutorial, dogfights up to 4 v 4, missiles, radar and flares for the jets, loadouts, arcade specials, Town Strike, Squadron and All-Out War raids, systems damage, G-LOC, online play through Unity Relay, a free-flight sandbox (`TestWorld`) and a Jet Test with an F-4.

The flight model is a point-mass model ported from the owner's OODA tool (`dads-debreif`, `src/core/point-mass.js`) to C#. Each aircraft is fitted to wartime and test figures (turn times, top speeds, climb); `Tools~/FlightCoreCheck` prints the table. Keep the fits honest: if you change an aircraft's numbers, rerun the checks and say how its figures moved.

## Opening, running and building

- **Unity 6000.3.26f1** (Unity 6.3), Universal Render Pipeline 17.3, the new Input System, Unity Transport and Multiplayer Services. See `Packages/manifest.json`.
- Clone outside OneDrive (OneDrive locks Unity's `Library` folder), for example `C:\dev\ooda-dogfight`, and add it in Unity Hub with **Add > Add project from disk**. The code editor and Unity open the same folder.
- The game opens on `Assets/OODA/Scenes/Boot.unity`, then `Title.unity`. The build's scene list is Boot, Title, TurnBattle, TestWorld, JetTest (`ProjectSettings/EditorBuildSettings.asset`).
- To play from the editor: open `Title.unity` (or `TurnBattle.unity` straight into a fight) and press Play.
- To make the Windows game: **OODA > Build Windows Game**, or from a terminal:
  `Unity -batchmode -quit -projectPath . -executeMethod Ooda.EditorTools.GameBuild.Windows -buildPath C:\OODA\OODA.exe`
- An agent cannot press Play or see the Game view. After a change, say exactly what the owner should open, run and look at to check it, and run the `Tools~` checks yourself when they cover the code you touched.

## Scenes and prefabs are built by code

Almost nothing in `Scenes/`, `Prefabs/`, `Generated/` or `Settings/` is edited by hand. Editor scripts under `Assets/OODA/Editor/` build them, from the **OODA** menu:

| Menu item | Builds |
|---|---|
| OODA > Build Test World | URP setup, model import settings, materials, the pilot animator, the `P51` prefab, the island and `TestWorld.unity` (`TestWorldBuilder`, `AlpineWorld` and the other `Alpine*` files, `ToonWorld`) |
| OODA > Build Turn Battle | Every other aircraft's prefab, pilots in their seats, `TurnBattle.unity` (`TurnBattleBuilder`, `PilotCast`). Run after Build Test World |
| OODA > Build Title, Build Boot Screen | `Title.unity`, `Boot.unity` |
| OODA > Build Jet Test | The Phantom and `JetTest.unity` |
| OODA > Build Stick and Throttle | The cockpit stick and throttle gauge meshes (needs the source FBX, see Art below; its output is committed) |
| OODA > Add Roads | Rebuilds the road ribbons into the scenes without rebuilding the world |
| OODA > ... Shots, Check ... | Render preview images or check placement (World Shots, Plane Shots, Turn Battle Shots, Check Obstacles and so on) |

So: **change the builder, not the scene.** A hand edit to a scene or prefab is lost the next time someone runs the builder. After a change to a builder, the owner reruns the menu item(s) in Unity and commits the regenerated scenes, prefabs and assets. After merging several branches the repo's habit is one "Rebuild after merging PRs ..." commit with the regenerated files.

Runtime-only looks (`Scripts/Fx/ToonLook.cs`, `ToonSky`) apply as each scene loads, so they need no rebuild.

## Code layout

All game code is under `Assets/OODA/`, in namespaces `Ooda.*`.

| Path | What's in it |
|---|---|
| `Scripts/Flight/Core/` | The flight core, **plain C# with no Unity types** (`Ooda.Flight.Core`): `PointMass`, `AircraftNumbers` (every type's figures, with sources), `FlightModel`, `Atmosphere`. Units are feet, knots and seconds; x east, y north, z up |
| `Scripts/Turn/Core/` | The turn engine, **also plain C#** (`Ooda.Turn.Core`): planning, the AI, guns and `CombatNumbers`, missiles, damage, arenas (`Arenas.cs`), the wire format for online play (`Wire.cs`, `Seating.cs`) |
| `Scripts/Turn/` | The Unity side of the turn battle. `TurnBattle` is one large partial class split by topic across `TurnBattle.*.cs` (Controls, Dogfight, Damage, Director, Net, Cockpit, Bombs and so on); add a new topic as a new partial file rather than growing an old one |
| `Scripts/Flight/` | Free flight: `AircraftController`, `PlaneInput`, `PropellerSpin` |
| `Scripts/Pilot/` | Pilot animation and IK (`PilotControls`, `PilotHeadLook`, `PilotRoster`) |
| `Scripts/UI/` | HUD, title screen (`TitleScreen.*`, the online lobby), gauges |
| `Scripts/Fx/` | Toon look, sky, clouds, effects. Shaders are in `Assets/OODA/Fx/` (`ToonLit`, `ToonTerrain`, `ToonWater`, `ToonSky`, `ToonAtmosphere.hlsl`, `ToonPaint.hlsl`) |
| `Scripts/Net/`, `Scripts/Online/` | TCP link and session, Unity Relay link |
| `Scripts/Audio/`, `Scripts/App/`, `Scripts/Camera/`, `Scripts/Input/` | Sound, app start-up and settings, cameras, input |
| `Editor/` | The builders and shot tools above (`Ooda.EditorTools`) |
| `Art/` | One folder per aircraft or pilot: the cleaned FBX exported from Blender, its textures and `.meta` files |
| `Resources/` | Prefabs and materials loaded by name at runtime |
| `Tools~/` | Checks and tools that run without Unity (Unity ignores folders ending in `~`) |

## The checks (no Unity needed)

Each folder in `Tools~/` except `ArtPipeline` is a small .NET 8 console program that compiles the pure-C# cores (`Flight/Core`, `Turn/Core`) straight from `Assets/` and tests them. Run with `dotnet run` (or `dotnet run -c Release -- <args>`) inside the folder:

- `FlightCoreCheck`: the C# core against the OODA tool's JavaScript (`dotnet run -- <path to dads-debreif>/src/core`), each type's performance table, and the turn engine.
- `DogfightSim`: AI against AI across every pairing and start, for balancing guns and fight pace (`dotnet run -c Release -- 3 -missiles -craft P38,Bf109`).
- `DamageCheck`, `DuelCheck`, `HangarCheck`, `HeatCheck`, `RadarCheck`, `BombCheck`, `SpecialsCheck`, `VerticalCheck`, `SquadronCheck`, `WarCheck`, `TutorialCheck`, `CityCheck`, `SkyscapeCheck`, `NetCheck`, `PerfCheck`: one system each; the first lines of each `Program.cs` say what it checks and its arguments.
- `WorldPreview`, `SoundPreview`: render a world map or make the sound effects.

Because the cores have no Unity types, keep them that way: no `UnityEngine` in `Flight/Core` or `Turn/Core`, or the checks stop compiling. Run the checks that cover what you changed before calling the work done, and report what they printed.

## Art and the art pipeline

- The game only needs what is committed under `Assets/OODA/Art` (the cleaned, reduced FBX files and their textures) and the generated meshes. It plays and builds without any source art.
- The **source** art is not in the repo: the original Hi3D FBX exports (30 to 250 MB each) and the working Blender files (`*.blend`, in versions v2 to v6). The owner keeps them outside git. A few source FBX files are ignored on purpose in `.gitignore` (the mountain, foothill, trees, stick and throttle): the builders made committed `_Near.obj` / `_Far.obj` meshes and gauge meshes from them.
- `Tools~/ArtPipeline` holds the Blender scripts that cleaned, painted, rigged and animated the models (Blender 5.2's `bpy` module installed into Python, run headless, for example `python -I rig.py -- <args>`). They were run from a scratch folder, so the paths at their tops need pointing at your copies of the `.blend` files. Each script's header gives its arguments; specs are in `Tools~/ArtPipeline/specs`.
- Export aircraft and props to Unity with `unity_export.py`, never Blender's FBX exporter on its own: a plain export leaves the root tilted and every empty pointing up, so the cockpit camera stares at the sky and the pilot sits on his back.
- Every pilot shares one rig and six clips (Fly, Instruments, ShakeFist, CheckSix, Cheer, Flinch); `rig.py` fits a new pilot to it and `pilot_anims.py` bakes the clips. Each fighter's cockpit lives under an empty called `Pit`, and its parts named `Pit_` use one atlas.
- Do not commit new large binaries (anything over about 50 MB, raw Hi3D exports, `.blend` files) without asking the owner. GitHub refuses files over 100 MB, and the repo is already about 1.6 GB.

## Conventions

- **Comments and docs are plain English for a reader who doesn't know the code**: full sentences, what a thing is for and why, units given, no jargon where a plain word works. `///` summaries on classes and on anything not obvious. Match the voice of the surrounding file and of `README.md`.
- All the numbers that tune a system sit together at the top of its file or in one numbers class (`AircraftNumbers`, `CombatNumbers`, `ToonLook`), with a comment each. Don't scatter magic numbers.
- Real-world figures carry their source in a comment. Fitted numbers are fitted against the checks, not by eye.
- Command-line switches for testing and comparing (`-nolook`, `-nopaint`, `-dogfightcraft`, `-dogfightpilots`, `-nethost`, `-netbot` ...) are a habit of the project; add one when a new feature wants an A/B comparison or a bot test, and list it in `README.md`.
- Never hand-edit or delete `.meta` files or their GUIDs; Unity links assets by them. A new asset needs its `.meta` committed with it.
- `*.csproj` and `*.sln` at the top level are made by Unity and are ignored; the ones under `Tools~/` are real and committed.
- When a feature changes, update its section in `README.md` in the same change.

## Git workflow

- `main` is the shared branch. Work on a branch, push it, and open a pull request into `main`; the owner merges.
- Several sessions (Claude in the cloud, Antigravity on the owner's PC) work on this repo. Pull `main` before starting, keep each branch to one piece of work, and expect to merge or rebuild scenes after merging (see "Scenes and prefabs are built by code"). Generated scenes and prefabs conflict easily: when two branches both touched a builder, merge the code and rerun the builders rather than hand-merging the `.unity` and `.prefab` files.
- Don't commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds, or the `Shots~/` renders (all ignored).

## Where things stand (December 2026)

Recent work, newest first (see `git log` for detail):
- **The streamlined title menu** (`UI/TitleScreen.QuickSetup.cs`): three parts only, Play (a quick setup list over the PLAY button; it flies the picked fight by the Cloud Duel's rules, `CloudDuel.Rules`, which is the game's normal play now), Your Character (work in progress, opens the hangar) and Future Features (training, the full briefing, online, the raids, the jet test). New modes go under Future Features until the owner promotes them.
- **The hangar** (`UI/HangarScreen.cs`, `Turn/Core/Hangar.cs`, `App/PlayerHangar.cs`, `Flight/PaintJob.cs`, `Flight/PaintLayout.cs`, `Fx/ToonMarkings.hlsl`): the player's own plane (unlocked by rank, earned from their record), pilot and paint (wartime schemes, nose, stripes, invasion stripes, insignia, nose art), drawn by the toon shader in the aircraft's frame with no textures. See "The hangar" in `README.md`.
- **Cloud Duel prototype** (`Turn/Core/CloudDuel.cs`, `Seeker.cs`, `TurnGrid.cs`, `Turn/TurnBattle.CloudDuel.cs`, `TurnBattle.Chessboard.cs`, `Tools~/DuelCheck`): the trimmed-down game's first step, now what Play on the title flies, with the player's picked fight (`-cloudduel` still opens the fixed one). P-51 v Bf 109 in the Cloud Sea, heat-seekers fired by hand with no lock (cloud hides heat, the sun blinds), a turn-circle chessboard with the OODA score's factors on it, and the OODA scale as one ruler of pips. Other modes untouched. See "Cloud Duel" in `README.md`.
- **The arrow flies where it points** (`Flight/Core/FlightModel.cs`, `Turn/Core/AutoPilot.cs`, `Turn/Core/Envelope.cs`): the G no longer sticks on the stall line once a pull touches it (that made small pulls at low speed fly on to a full pull, a band of the stick's travel straight back that gave nothing new); the reach ring is where the nose really arrives; the autopilot no longer overshoots and rolls over, and pushes for small nose-down moves. See "How the arrow is flown" in `README.md`.
- **The horseshoe island** (`Turn/Core/Horseshoe.cs`): the whole island laid out afresh as one piece of land from one function (`Horseshoe.LandM` for the height, `BiomesAt` for what grows there), used by both the Alps' terrain and the east lands. Volcano at the top with lava down to a lagoon, city under the Alps, Red Canyon leading to the castle. Move places there, then run `Tools~/WorldPreview`, `CityCheck`, `SquadronCheck` and `BombCheck`, and rebuild the scenes. It replaces every island layout mentioned below.
- **Open-air light** (`Fx/ToonAtmosphere.hlsl`, `Fx/ToonLand.hlsl`, `Fx/ToonPaint.hlsl`, `Scripts/Fx/SunShafts.cs`, `Scripts/Fx/SkyTime.cs`): the look pass that took the island toward Breath of the Wild's light, distance and grass. **OODA > Island Shots** renders its test pictures; the environment variable `OODA_SHOTS=f,h2,t2` takes only some.
- **3D Chess Board & Bomber Defense** (`UI/BriefingStage.ChessBoard.cs`, `UI/MissionSelectScreen.cs`, `Turn/Core/DogfightSetup.cs` v8, `Turn/TurnBattle.Gunner.cs`, `Editor/BomberCrewBuilder.cs`, `Turn/BomberCrewView.cs`): free drag-and-drop piece placement anywhere on the 8×8 tactical chessboard using matte rough miniature models built from the real aircraft/bomber prefabs; flyable Bomber Defense (`B-17G`, `B-25J`, `Lancaster`, `He 111`) with short-range (`1,100 ft`) manual-aim gunners, automatic win for attackers when all bombers go down (`Battle.AllDefenseBombersDown`), 4 independent engine throttles (`ENG 1`..`ENG 4`) with asymmetric thrust yaw and per-engine prop RPM, and carved translucent flight decks + cut-open waist doors showing two seated animal pilots and two standing open-door waist gunners.
- **Storybook toon island overhaul, Red Canyon & Volcano Isle, and 3D volumetric clouds** (`Turn/Core/Island.cs`, `Eastland.cs`, `Arena.cs`, `Campaign.cs`, `Fx/SeaSurface.cs`, `Fx/TerrainLook.cs`, `Fx/CloudVolume.cs`, `Resources/VolumetricClouds.shader`, `Resources/CloudNoise.compute`): redesigned Alpine & Eastland world with 9 campaign arenas (adding Red Canyon and Volcano Isle), toon water/terrain shaders, weather system, and raymarched volumetric clouds (the owner considers the clouds dialed-in — do not alter `VolumetricClouds.shader`, `CloudNoise.compute`, or `CloudVolume.cs` unless explicitly asked).
- **Earlier milestones**: OODA Initiative wave turn order & What-If sandbox (`OodaInitiative.cs`, `TurnBattle.WhatIf.cs`), cloud light passes, "director's cut" replay with key moments and missile cam, per-aircraft gun punch rebalanced with `DogfightSim`, seven WW2 fighters and four bombers, the toon "look" pass (`ToonLook.cs`), online play through Unity Relay, and radar jets (F-4, F-15, Su-27) with flares and chaff.
