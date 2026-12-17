#!/bin/bash
# Georgia Pines loblolly prototypes (pinegen.py): bake sky light into their colours
mkdir -p out
/tmp/blender/blender -b --factory-startup -P bake_trees.py -- pines.npz atlas_bake.png out 2>&1 | tee out/bake.log | grep -E "\[trees\]|Error|Traceback" | tail -40
cp pines.npz pines.json out/
