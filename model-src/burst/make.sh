#!/bin/bash
# The shapeshifter: a monkey breaks open and the monster climbs out. Makes everything the game needs for it. Run it in this folder; needs python with numpy, opencv and pillow.
#   victim.py  cuts the monkey of the game along its tears       gore.py    what is inside it. The parts were modelled in Claude 3D Builds (parts.npz holds them, made lighter)
#   anim.py    how the monkey and the monster move, by hand      sim.py     what falls, drags and dangles
#   bake.py    works the whole scene out, 30 pictures a second   blood.py   drops, mist and the blood on the ground
#   faces.py   the two other faces of the monkey                 meat.py    pictures of flesh and veins
#   sounds.py  the sound, at the same moments                    export.py  packs it all for Pack.cs and Burst.cs
# Afterwards let Unity build the scenes again (SceneMaker.Make) and look at it with BurstCheck.MakeAndAll.
set -e
A=../../unity-vr/Assets; mkdir -p tex pack
together() { local p=() c; for c in "$@"; do $c & p+=($!); done; for c in "${p[@]}"; do wait $c; done; }     # at the same time; stops when one of them fails
together "python faces.py tex" "python meat.py tex" "python bake.py"
together "python blood.py" "python sounds.py $A/Sounds/burst.wav"
python export.py pack
cp tex/*.png $A/Textures/; cp pack/*.bytes $A/Models/
