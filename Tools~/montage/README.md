# The gameplay montage

How `Assets/OODA/Resources/Logos/Montage.mp4` (the 30-second montage after the opening logos) was made, so it can be made again.

1. Build the game, then film AI fights with film mode (`TurnBattle.Film.cs`, see "The menu and the replay" in the main README):
   `.\runfilm.ps1 C:\OODA\OODA.exe props2 Mustang,Spitfire Bf109,Bf109 Defensive ChaletLake 2 7`
   (name, our planes, theirs, start, arena, fights to film, least action score, optional range). Each fight gives
   `fightN.mp4`, `fightN.wav`, `fightN.csv` and `fightN-shots.txt` under `C:\OODA\montage-shots\<name>`.
   The 2026-12-24 montage used props2 (as above), `props3 Mustang,P47 Fw190,Bf109 Neutral VolcanoPeak 2 7 Close`
   and `jets3 Phantom,F15 Su27,Su27 Offensive VolcanoPeak 2 7`. The fights are the same each time for the same switches.
2. `python -I analyze.py C:\OODA\montage-shots` lists every shot and how long its aircraft stays centred;
   `python -I strips.py C:\OODA\montage-shots props2/fight1 ...` draws six frames of each shot, labelled with the frame.
3. Pick the clips into a spec like `spec.json` (source, first frame, frames, caption) and cut it:
   `python -I build.py spec.json montage.mp4`. It letterboxes and captions each clip, joins them with hard cuts on a
   120 BPM beat (15 frames), adds the end card from `OodaFurball.mp4`, and lays the game's sound over `music.js`.
4. For the game: 720p, main profile, no B-frames:
   `ffmpeg -i montage.mp4 -vf scale=1280:720 -c:v libx264 -crf 22 -profile:v main -bf 0 -pix_fmt yuv420p -color_primaries bt709 -color_trc bt709 -colorspace bt709 -c:a aac -b:a 160k -movflags +faststart Montage.mp4`

Needs ffmpeg (with libx264 and drawtext), node and Python.
