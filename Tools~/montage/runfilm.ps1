# Runs one film session: .\runfilm.ps1 <game exe> <name> <craft ours> <craft theirs> <start> <arena> [fights] [score]
param([string]$exe, [string]$name, [string]$ours, [string]$theirs, [string]$start, [string]$arena, [int]$fights = 2, [int]$score = 6, [string]$range = "Medium")
$out = "C:\OODA\montage-shots\$name"
New-Item -ItemType Directory -Force $out | Out-Null
$ff = (Get-Command ffmpeg).Source
$a = @('-dogfightbot','1','-dogfightcraft',$ours,$theirs,'-dogfightstart',$start,'-dogfightarena',$arena,
       '-film',$out,'-filmfights',"$fights",'-filmscore',"$score",'-filmtries','16','-filmrange',$range,'-filmffmpeg',$ff,
       '-screen-fullscreen','0','-screen-width','960','-screen-height','540','-logFile',"$out\player.log")
$p = Start-Process -FilePath $exe -ArgumentList $a -PassThru
$p.WaitForExit()
Select-String -Path "$out\player.log" -Pattern 'OODA film' | ForEach-Object { $_.Line }
