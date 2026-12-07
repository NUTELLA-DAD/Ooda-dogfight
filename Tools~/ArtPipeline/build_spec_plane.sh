#!/bin/bash
# Build one spec-pipeline aircraft (the WW2 roster: fw190, hurricane, corsair, p47, hellcat, yak3, me262, b25, he111, ju87, lancaster):
#   build_spec_plane.sh <Prefix> <spec name> <out dir>          e.g.  build_spec_plane.sh Fw190 fw190 /tmp/w/fw190
# DONOR: a fighter blend whose parts are named X_* (the Zero's cockpit, art/blender/v6/donor_fighter.blend in the project files).
# NOPIT=nopit for the crewless bombers (b25, he111, ju87, lancaster: the donor's cockpit is dropped, the glazing is painted).
# PY: a Python with bpy (pip install bpy scipy pillow), run isolated.
# Writes hull.blend, final.blend, every paint job's <Prefix>[_Scheme]_BaseColor.png and _MetallicSmoothness.png, and <Prefix>.fbx;
# copy the FBX and PNGs to Assets/OODA/Art/<Craft>/ (TurnBattleBuilder.Fighters and Bombers list the folders).
set -e
P=$1; N=$2; O=$3; A=$(cd "$(dirname "$0")" && pwd); PY=${PY:-python3}; mkdir -p "$O"
$PY -I "$A/prep_donor.py" -- "${DONOR:?set DONOR}" X "$P" "$O/donor.blend" ${NOPIT:-}
$PY -I "$A/plane_hull.py" -- "$O/donor.blend" "$O/hull.blend" "$O" "$A/specs/${N}_hull.py"
if [ -z "$NOPIT" ]; then $PY -I "$A/cockpit_tub.py" -- "$O/hull.blend" "$O/final.blend" "${P}_Body" -1.80 0.55 -0.30; else cp "$O/hull.blend" "$O/final.blend"; fi
$PY -I "$A/plane_paint.py" "$O" "$O" "$A/specs/${N}_hull.py" "$A/specs/${N}_paint.py"
$PY -I "$A/unity_export.py" -- "$O/final.blend" "$O/$P.fbx"
