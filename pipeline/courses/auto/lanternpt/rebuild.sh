#!/bin/bash
# Rebuild Lantern Point from design.py through to the test harness (run from golf/)
set -e
cd /home/claude/golf
python3 auto/lanternpt/gen.py | grep -E "^card|bunkers|trees"
(cd auto/lanternpt && python3 ../build_course.py lanternpt ../../run_lanternpt | grep -E "snapped|BAD|mismatch|origin" || true)
python3 auto/setup_lidar.py lanternpt run_lanternpt >/dev/null
python3 -c "import json;f='lidar2/regshift.json';o=json.load(open(f));o['lanternpt']=[0,0];json.dump(o,open(f,'w'))"
python3 lidar2/build_patches2.py lanternpt >/dev/null 2>&1
python3 sc3/soften.py lanternpt 99 3.2 2>&1 | tail -1
python3 auto/build_wide.py lanternpt
(cd auto/lanternpt && python3 ../consts.py lanternpt LPL ../../run_lanternpt)
python3 auto/inject_auto.py lanternpt | tail -1
sed -i 's#^// Lantern Point, MN: Lantern Point Links (player request): OpenStreetMap, USGS NED/3DEP, USDA NAIP#// Lantern Point, MN: Lantern Point Links (original course designed by Claude; terrain, map and trees from pipeline/courses/auto/lanternpt/design.py)#' work/index.html
grep -c 'original course designed by Claude' work/index.html
python3 /home/claude/golf-go/pipeline/ranges/sync.py work/index.html | tail -1
[ -f pipeline_extras_done ] && python3 clubs/extras.py apply work/index.html work/ground.js lanternpt | tail -2 || true
python3 test/mkharness.py work/index.html work/test/index.html && cp work/greens.js work/ground.js work/trees.js work/test/
