# Golf Go: building a requested course (nightly auto-build)

This folder (`pipeline/courses/` in the repo) is the whole course pipeline. Players ask for courses with the in-game
"Request a course" form; each request is a feedback note (kind `course`, message `[Request] <course> — <town>`, `ctx.request`).
The nightly task builds **at most two** courses per night (from two different players) and ships each one only if every check passes.
Each course is made the way hand-built courses are: playable course first (steps 1–6), then its clubhouse measured from the
lidar survey and dressed from photos, and its landmarks (steps 4c and 6b), and finally the Blender pass (step 7b).

## 0. Setup (fresh session)
```
cd /home/claude/golf-go && git pull -q origin main
rm -rf /home/claude/golf && cp -r pipeline/courses /home/claude/golf && mkdir -p /home/claude/golf/{lidar2/data,lidar,work/base,work/test}
cp -r pipeline/clubs /home/claude/golf/clubs && mkdir -p /home/claude/golf/clubs/{data,work}
cd /home/claude/golf && [ -f lidar/game_greens.json ] || echo '{}' > lidar/game_greens.json; [ -f lidar2/cfg.json ] || echo '{}' > lidar2/cfg.json; [ -f lidar2/data/summary.json ] || echo '{"dem":{}}' > lidar2/data/summary.json
pip install --break-system-packages -q opencv-python-headless scipy scikit-image 2>/dev/null
```
Run lidar steps (`lidar2/*`, `sc3/soften.py`, `auto/build_wide.py`, `auto/trees.py`, `auto/setup_lidar.py`) **from /home/claude/golf**.
Run `auto/build_course.py` and `auto/consts.py` **inside /home/claude/golf/auto/<key>/**.
`gh api` REST routes work; GraphQL gh commands are blocked. Background servers die between tool calls: start
`python3 -m http.server` in the same command as the test that uses it.

## 1. Pick the request
- Refresh feedback: `gh api -X POST repos/hartwigcam98-star/golf-go/actions/workflows/feedback.yml/dispatches -f ref=main`, poll
  `gh run list --repo hartwigcam98-star/golf-go --workflow feedback.yml -L 1` until done, `git fetch origin feedback`.
  Notes are `NNNNN/note.json` on that branch (`git show origin/feedback:NNNNN/note.json`).
- Requests = notes with kind `course` and a message starting `[Request]`. State lives in `pipeline/courses/requests.json`
  (`{"<note id>": {"status": "built|skipped|failed|duplicate", "key":..., "why":..., "date":...}}`). Ignore notes already in it.
- Order: the course asked for by the most players first (group requests that are clearly the same course), then oldest.
  One request per player at a time (player_id): only a player's oldest unhandled request is considered; their later
  requests wait (don't record them) until that one is built, skipped or failed. Since Dec 22 2026 the game lets a player queue
  several requests (up to 5 in line, the same course not twice): their later ones are saved here for later nights, built
  oldest first, one per player per night.
- **Skip** (record status `skipped` + why, no build): not a real golf course; outside the lower 48 US states; private club
  (say so, Cam decides later); fewer than 18 holes; (Cam can ask for a short course himself: since Nov 2026 the game plays any hole count; set `"short": true` in meta.json, see inject_auto.py, and the scorecard has that many rows); joke/abusive text. **Duplicate**: already in `COURSES` (check names/towns).
- Take the top **two** buildable requests (from different players). If one can't be built (see 3), record `failed` with the reason
  and try the next one, but build at most two. With two courses, do steps 2–6 for both: one fetch job can carry both
  (two keys in want/holes/steps, two search boxes), and `inject_auto.py` takes both keys. If one course fails its gates,
  inject and ship only the other (re-run inject_auto.py with just that key) and record the failure.

## 2. Research
Search the web for the course's scorecard: back (championship) tees with per-hole par, handicap, yardage. Prefer the club
site, then GolfPass, opengolfapi, 18birdies, Stymie; check that holes sum to the total and pars to the par. If the request
names tees, use those. Also: town, lat/lon, architect/year, turf (bent vs Bermuda), signature holes.
Pick a key (lowercase, 3–15 letters, not used in index.html) and a 3-letter SUF not used (`grep -c "COURSE_XYZ=" index.html`).
`mkdir -p auto/<key>` and write `auto/<key>/scorecard.json`: `{"tees":"Blue tees","yards":6700,"card":[[par,hcp,yds],...18]}`.
**Tee sets:** from the same card take the next two sets shorter than the back tees (exact names as printed, per-hole yards; skip combo
sets) and add them to `pipeline/courses/teecard.json` (in the golf-go repo) as
`"<key>": {"n":"Blue tees","b":[18 back yds],"s":[["White tees",[18 yds]],["Gold tees",[18 yds]]]}` in the game's hole order.
These become the Middle/Forward choices (markers take the colour in the name). No usable card rows: leave it out (the game estimates).

## 3. Fetch (GitHub Actions)
Write a job.json (`auto/mkjob.py` docstring) with a search box ±0.03° round the course, want/holes regex from the
course name. `python3 auto/mkjob.py job.json "/home/claude/golf-go/lidar job.py"`, then push that file to the
**autobuild** branch (not main):
```
cd /home/claude/golf-go && git checkout -q -B autobuild origin/main && git add "lidar job.py" && git commit -qm "Course data job: <name>" && git push -qf origin autobuild && git checkout -q main
```
The push starts `fetch.yml` (~10–30 min). Poll `gh run list --repo hartwigcam98-star/golf-go --workflow fetch.yml -L 1`.
Then `git clone -q --depth 1 -b course-data https://github.com/hartwigcam98-star/golf-go /home/claude/golf/run_<key>`.
Read `summary.json`: `errors`, `osm_golf_courses`, `picked`, `courses.<key>.greens` and `.points` (lidar project names and ground
density per green; good scans are 2020+ with several pts/m²).
- Wrong outline picked (two outlines, resort): rerun with `ids` (and want `^zzz$`). No outline but 18 OSM hole ways: rerun with
  `boxes` round the holes (+150 m). Holes only, no greens: trace greens from the photo (see course-pipeline-7.md in the
  project, Desert Canyon) or record `failed: OSM has no greens`. No OSM holes at all: `failed: course not mapped in
  OpenStreetMap` (tell Cam; he or the player can map it).
- If a course spans two outlines, merge both runs' green point sets (course-pipeline-8.md, Ridges).

## France (since Nov 25 2026; Le Golf National)
The fetch, clubhouse (extras) and measured-trees jobs also work in France: they switch by location to IGN open data
(BD ORTHO 20 cm photo, LiDAR HD terrain model with RGE ALTI 1 m only where it is missing, LiDAR HD classified points,
lidar project name `FR_LiDARHD_<mission>`). Everything downstream is unchanged. For a French course: town `"<Town>, FR"`
in meta.json (the home map shows an FR badge) and `"dot": [958, 470]` (meta.json; a dot beside the badge).
Nightly runs still skip requests outside the lower 48 unless Cam says otherwise.

## 4. Build the map and check it against the photo
`cd auto/<key> && python3 ../build_course.py <key> ../../run_<key> [holeIds.json]` → prints each hole's length vs the card.
Draw it: `python3 auto/draw.py <key> run_<key> /tmp/<key>.jpg 1.0` (from golf/) and **look at it** (Read the image). Check:
every hole runs tee→green the right way, ends on a real green, pars/routing make sense (next tee near the previous green),
nothing absurd. Fix with `auto/<key>/<key>_edits.json` (retag / drop / lines / add / tees; see build_course.py) and rebuild.
Typical fixes: a green mapped as a tee (retag), a reversed hole, back tees missing (zoom with draw.py's window args,
find the tee box, set `tees`). A tee spot must be on a mapped tee or fairway.

## 4b. Driving range
Every course gets one (players choose "Hit the range" on hole 1). In order:
1. **Mapped:** `auto/<key>/<key>_course.json` has `polys.range` (a range 180+ yd long near the clubhouse) → nothing to do.
2. **On the photo:** `python3 auto/draw.py <key> run_<key> /tmp/<key>_r.jpg 0.6 xa ya xb yb` with a window (course yards) round the
   clubhouse and 1st tee; look for the range (striped hitting area, target greens, open field). Pixel (px,py) = course yards
   (xa+px*0.6, ya+py*0.6). Trace it in `pipeline/ranges/traced.json`: `"<key>": {"P":[[x,y],...], "t":[x,y]}` with `t` at the hitting end
   (by the clubhouse / practice tee). Keep it clear of the holes.
3. **Shared:** a resort or neighbour already in the game with the same range → `pipeline/ranges/borrow.json`: `"<key>": "<other key>"`
   (or trace it in this course's yards, as Heritage does with True Blue's).
4. **Not found:** `python3 /home/claude/golf-go/pipeline/ranges/place.py <key> auto/<key>/<key>_course.json` puts one by the clubhouse,
   35+ yd clear of every hole. Say so in the report.

## 4c. Clubhouse and the extras job (start it now; it runs while you do step 5)
1. `python3 clubs/newclub.py find <key> run_<key> /tmp/<key>_club.jpg` (from golf/) lists clubhouse candidates and draws them,
   numbered, over the aerial. **Look at it.** The clubhouse is usually the biggest building by the 1st tee / 18th green with a
   parking lot and a cart staging area. `python3 clubs/newclub.py pick <key> <n>` records it in `pipeline/courses/extras/<key>.json`
   (if the map has no clubhouse there, trace it on the photo and use `pick <key> --ring '[[x,y],...]'`, course yards).
   It prints the "club" request (lat, lon, R). Add `"pref": [<newest lidar project name>]` from `summary.json`
   (`courses.<key>.greens[*].cand`; the newest year, e.g. `MN_Metro_B22` over `MN_TwinCities_2011`).
2. Dispatch the extras job for tonight's course(s) (clubhouse lidar + a clubhouse photo set + a course photo set):
```
REQ='{"<key>":{"club":{"lat":..,"lon":..,"R":..,"pref":["..."]},"name":"<course name>","town":"<town ST>","urls":["<club website>"],"must":"<regex the photo titles must match, e.g. heritage club|heritage golf>"}}'
gh api -X POST repos/hartwigcam98-star/golf-go/actions/workflows/extras.yml/dispatches -f ref=main -f "inputs[req]=$REQ"
```
   Poll `gh run list --repo hartwigcam98-star/golf-go --workflow extras.yml -L 1` (~2–10 min), then
   `git clone -q --depth 1 -b extras-data https://github.com/hartwigcam98-star/golf-go /home/claude/golf/run_extras`.
   Results: `<key>_lidar.npz`, `courseimg/<key>_club.jpg` and `courseimg/<key>_course.jpg` (labelled contact sheets; single
   photos in the folders of the same name), `log.txt`. Many photos are of other places with the same name: trust only
   what matches the map, the aerial and the lidar.

## 5. Lidar greens, ground, trees
From golf/:
```
python3 auto/setup_lidar.py <key> run_<key>
python3 lidar2/register.py <key>            # -> regshift (bunker depth should be clearly negative, -20..-60 cm)
python3 lidar2/reg_pts.py <key>             # best (dx,dy); ptshift = regshift - best -> write to lidar2/ptshift.json
python3 -c "import json;f='lidar2/sigma.json';o=json.load(open(f));o['<key>']=1.3;json.dump(o,open(f,'w'))"
python3 lidar2/build_patches2.py <key>
python3 sc3/soften.py <key> 99 3.2          # REPORT ONLY (99 = touch nothing): prints each green's median slope
python3 auto/build_wide.py <key>
python3 auto/trees.py <key> run_<key>
cd auto/<key> && python3 ../consts.py <key> <SUF> ../../run_<key>
```
**Greens stay real (Cam, Oct 27 2026): never soften or flatten them.** A green with a median over ~4% gets a look
(auto/gview.py): if its outline is off the putting surface, fix the outline, not the surface. Pins must still pass gate 2.
If bunkers show ~0 depth the scan predates the course: no green patches from points (use the 1 m model, unsoftened), and say so in the report.

### 5b. Lidar under the range (only when gate 6 says it's under 90%)
The course grid from `build_wide.py` usually covers the range. When `qa/range.js` reports less than 90%, in the golf-go repo:
`node pipeline/ranges/courses_json.js /home/claude/golf/work/index.html` (adds the new course's greens), then write
`pipeline/ranges/only.json` = `["<key>"]`, `pipeline/ranges/lidar_want.json` = `{"<key>": <box gate 6 printed>}`,
`pipeline/ranges/coords.json` = `{"<key>": [lat, lon]}` and push those to main (it runs `ranges.yml`, ~10–20 min). From the `range-data`
branch take `rlid_<key>.json` into `pipeline/ranges/rlid.json` as `"<key>": [...]`, then set `only.json` back to `[]`, re-run the sync
and gate 6. (The run log shows `greens N rms R`: R under ~1 yd means the patch lines up with the course.)

## 6. Inject, test, gates
Write `auto/<key>/meta.json` (inject_auto.py docstring). day = today's dailyNum + 2
(`python3 -c "import time;print(int(time.time()//86400)+2)"`). Pick an existing emblem that suits it:
gem castle cattail fork barn crown thistle meadow laurel townhall heartlake silverlakes lilypad windmill saguaro sun dove
furnace ridge rose cypress pine pines3 stream cairn oak heron magnolia palmetto bridge column scales dome dunes tusks shell
sedge compass rock peaks canyon loblolly lodge fish paddles loon. turf: `troy` (bentgrass, north), `heritage` (Bermuda,
south), `desertcanyon` (desert; also scen `desert`, trees `az`). trees: `north` (north woods), `south`, `az`, or `default`.
```
cd /home/claude/golf-go && git pull -q origin main
python3 tools/datafiles.py pack /home/claude/golf/work/base_index.html && cp greens.js ground.js trees.js /home/claude/golf/work/base/
cd /home/claude/golf && python3 auto/inject_auto.py <key>
python3 /home/claude/golf-go/pipeline/ranges/sync.py work/index.html     # ranges, range lidar and tee sets from pipeline/ranges + teecard.json
python3 clubs/extras.py apply work/index.html work/ground.js <key>          # clubhouse, look, landmarks (once 6b has written them)
python3 test/mkharness.py work/index.html work/test/index.html && cp work/greens.js work/ground.js work/trees.js work/test/
ln -sfn /home/claude/golf-go/b10 work/test/b10     # the Blender trees: without them every look check shows crude stacked-cone trees
```
### 6b. Clubhouse model, look and landmarks (clubs/; see clubs/MODELLING.md, LOOKKEYS.md, LANDMARKS.md)
0. **Photo pass (required for every course, Cam, Dec 29 2026: it had been skipped on TPC Tampa Bay and Lake Jovita).** The course must look like where it is.
   - **Get photos.** The extras job's search often finds only stock pictures. Then search the web for hole-by-hole reviews (golf blogs) and the club's own
     pages, put those pages in `clubs/photojob.py` and run it on the autobuild branch as `lidar job.py`. Look at every sheet; throw out other courses.
     Aim for a tee view of most holes. Fewer than about 5 real photos: say so in the report and lean on the aerial.
   - **Trees.** List what the photos show (on the mown ground, in the woods, by water, by homes) and compare it with the game's mix for the course
     (`pick...` functions in src/arm-ik.js; render tees and count `t.sp`). The general `south` mix is Alabama/Georgia: no palms, live oaks or cypress.
     Central Florida: `R3T_FL`. A new region gets its own small group there; never change another course's mix. New species go LAST in R3T_SP.
   - **Mown or native.** Compare the photos with the game's golden native grass. A course mown wall to wall gets `polys.rough` from the aerial:
     `auto/mown.py` then `auto/florida_look.py`. TURF `fe` and `k[3]` set the native grass's colour. Look at the preview: woods and marsh stay out.
   - **Water.** `auto/watercheck.py` over the aerial: every pond in the photo is water in the game (OSM often maps ponds as `wetland`: Lake Jovita had three).
   - **Tree sizes.** A course with no lidar has photo trees with no height: check they aren't bushes next to the photos.
   - **Check:** render 6+ tee views (harness, `__camOv`) beside the photos of the same holes and fix what doesn't match, before the gates and the Blender pass.
1. **Model:** `cp run_extras/<key>_lidar.npz clubs/data/ && cd clubs && python3 bk.py prep <key>`, then model the building as
   roof blocks exactly as clubs/MODELLING.md says (look at dsm.jpg, aspect.jpg, facets.txt and the clubhouse photos; write
   blocks.json, fit, Read fit.jpg, iterate to median ≤ 0.3 yd, final.json + notes.txt). Copy `clubs/work/<key>/{final.json,meta.json,notes.txt}`
   to `pipeline/courses/extras/<key>_model/`. Then `python3 clubs/extras.py lid <key>` (from golf/). If the dsm shows no building
   (the survey is older than the clubhouse) or the scan is too sparse to read, skip the model and say so in the report.
2. **Look:** from the clubhouse photos write `"clublook"` into `pipeline/courses/extras/<key>.json` (clubs/LOOKKEYS.md: wall
   colour and material, trim, roof colour, `lo`/`lc`, `clk`, `ch`, `c`, patio `pt`/`um`/`fp`/`rw`; `fh` only when the photos show the
   main floor raised and the survey agrees; `yard:'none'` when it stands in sand, dune grass, prairie or desert). No clear photo of the
   clubhouse: leave clublook out (the region's default look).
3. **Course feel and landmarks:** from the course photos write `"cfeel"` (fountains, pond edges, bridge style) and, only for
   landmarks clearly on this course, `"cfeel2"` (clubs/LANDMARKS.md).
4. **Apply** (after every inject_auto + sync, before mkharness): `python3 clubs/extras.py apply work/index.html work/ground.js <key> [key2]`.
5. **Look at it:** with the harness up on 8766, `node clubs/render/shot2.js 8766 <key> /tmp/cl` and Read `/tmp/cl/<key>.png`:
   the clubhouse must look like a building (roofs closed, nothing floating, walls to the ground, porches on posts) and like
   the photos. Each landmark: `PORT=8766 node clubs/render/lmshot.js '[["<key>",x,y,45,8,"lm1"]]' /tmp/lm` and Read it. Fix or drop.

### 6c. Measured trees (every course, since Nov 2026)
The photo trees from step 5 (`auto/trees.py`) are only a stand-in: every course's trees are then measured from the lidar
(position, height, crown width, lowest branches; `pipeline/courses/treelidar/README.md`), using the harness from step 6:
```
T=/home/claude/golf-go/pipeline/courses/treelidar
[ -d /home/claude/usgs-lidar ] || (git clone -q --depth 1 --filter=blob:none --sparse https://github.com/hobuinc/usgs-lidar /home/claude/usgs-lidar && git -C /home/claude/usgs-lidar sparse-checkout set boundaries)
(cd /home/claude/golf/work/test && setsid -f python3 -m http.server 8766 >/dev/null 2>&1); sleep 2
cd $T && PORT=8766 PAGE=index.html node dump.js /tmp/courses.json && python3 mkcfg.py /tmp/courses.json <key> [key2]
echo '["<key>"]' > only.json      # both keys for two courses
cd /home/claude/golf-go && git checkout -q -B trees-all origin/main
git add pipeline/courses/treelidar/cfg_trees.json pipeline/courses/treelidar/only.json && git commit -qm "Measured trees: <key>" && git push -qf origin trees-all && git checkout -q main
```
Poll `gh run list --repo hartwigcam98-star/golf-go --workflow trees.yml -L 1` (~10–20 min), then
`rm -rf /tmp/td && git clone -q --depth 1 -b trees-data https://github.com/hartwigcam98-star/golf-go /tmp/td`. Read
`/tmp/td/<key>/summary.json` (no `fatal` error; `kept` in the thousands for a wooded course; `reg.depth_m` clearly negative)
and **look at** `/tmp/td/<key>/prev.jpg`: red circles on real tree crowns, blue on roofs. Then put them in the work copy:
`TJ=/home/claude/golf/work/trees.js python3 $T/insL.py /tmp/td <key>` and re-make the harness (step 6's `mkharness.py` + copy
the data files). Gates 1–6 run on the measured trees. No lidar coverage (mkcfg.py says so), or the run failed: the course
keeps its photo trees; say so in the report. Commit `pipeline/courses/treelidar/cfg_trees.json` with the course.

Hero picture: `cd work/test && (python3 -m http.server 8766 >/dev/null 2>&1 &); sleep 2; cd ../../qa && node hero.js '[["<key>",-1]]' /tmp`
then embed (480×270 JPEG q74 data URL) into `auto/<key>/hero.json` as `{"<key>": "data:image/jpeg;base64,..."}` and re-run inject + mkharness.
Look at the hero picture.

**Gates (all must pass, else do not ship):**
1. `node qa/qarun.js <key> /tmp/qa.json 8766`: no flags except a genuine double green ("huge green").
2. Every pinSlope ≤ 2.8.
3. Game total length within 5% of the card, and no hole more than 15% (or 40 yd) off its card (unless a reason is clear).
4. `node qa/smoke.js <key> 8766`: a result on every hole, no page errors (water/holed states are fine).
5. The full page loads with no page errors and the course plays (pick it from its state on the map).
6. `node qa/range.js <key> 8766` prints `RANGE PASS` (range found, tee and target inside it, a ball comes back to the mat).
   Lidar under 90% → step 5b, then re-run.
0. The photo pass (6b step 0) is done: tee views compared with real photos, trees and grass right for the region, all water present.
7. Step 6b's renders look right (or the part that didn't was dropped). A clubhouse model or landmark that can't be made right
   never blocks a course: drop it from extras/<key>.json, re-apply, and ship the course without it.
8. **Green check (since Dec 7 2026, after Whispering Pines shipped with misplaced greens).** Every green outline must sit on its
   real green in at least two independent sources. Run the green-check data job (`qa/greencheck_job.py` as `lidar job.py` on
   `autobuild`: MnGeo photos fsa2025/fsa2023/fsa2021 + smet10 for Minnesota, and the survey binned to 0.5 m: ground and
   first-return intensity, canopy = top − ground), then `R0=40 python3 qa/greencheck2.py <key> run_<key> <job dir> sheet.jpg`
   and look at every row. First-return intensity shows greens (bright, smooth, crisp edge), bunkers and paths (dark).
   A traced green (not from OSM) that doesn't match the photos and the intensity must be moved before shipping. Also report any
   green whose median slope is over 3.2% (soften or say why not). Leaf-off lidar can see through deciduous trees: a short-grass
   reading under trees that every photo shows as canopy is not a green.

## 7. Ship (only after all gates pass)
```
cd /home/claude/golf && python3 sc3/ship.py "New course: <name>" "<name> in <town>: <one line, tees and yardage>. Requested by a player."   # two courses: "New courses: A and B" with one item each
cd /home/claude/golf-go && git status --short
```
`ship.py` finishes with `tools/stamp.py`, which sets the data files' `?v=`, the build stamp (`<meta name="gg-build">` in
index.html and `B` in sw.js: phones on an older copy see it differ, download the new game and offer a Restart) and sw.js `V`.
**Any other change to index.html or the data files: run `python3 tools/stamp.py` before committing** (instead of editing
`?v=` or `V` by hand).
The repo page is kept in pieces: the game code in `src/` and its big data lines (course layouts, surroundings, pictures) in
`data/` (`tools/datafiles.py`). The work copy is the all-in-one page (`datafiles.py pack`, step 6); `stamp.py` splits whatever page `ship.py` writes back, so nothing
else changes. A tool that must read the repo page as one text uses `python3 tools/datafiles.py pack OUT`.
Add an entry for the request to `pipeline/courses/requests.json` (`built`, key, date). Copy any changed pipeline files back
into `pipeline/courses/` (e.g. `auto/<key>/meta.json`, `*_edits.json`, scorecard; not the big json/npz data).
Commit `index.html greens.js ground.js trees.js sw.js pipeline/courses/ pipeline/ranges/` to main ("New course: <name> (player request)")
and push. If the push is rejected, pull, re-copy base, re-inject, re-test gate 5, push again.
For failures/skips: commit only `pipeline/courses/requests.json`.

## 7b. Blender pass (after the course is live; never blocks it)
Every course gets the Blender upgrade: its clubhouse rebuilt and light-baked in Blender, every hole's light baked (real tree
and building shadows, soft sky light), and a before/after card on the Blender page. The export captures the measured trees
from step 6c (its log says `trees measured`; the bake then writes `b10/light/<key>/mt.json`): the game only uses baked light
that matches the trees shown, so a bake made before 6c is ignored. Follow `pipeline/blender/README.md`:
```
P=/home/claude/golf-go/pipeline/blender && git -C /home/claude/golf-go pull -q origin main
bash $P/newcourse.sh setup
bash $P/newcourse.sh export <key> [key2]      # background; Read the log lines it prints
bash $P/newcourse.sh bake <key> [key2]        # background, one GitHub run for both courses
bash $P/newcourse.sh cand <key> [key2]        # Read /home/claude/b10work/shots/sheet_<keys>.jpg and pick a view per course
bash $P/newcourse.sh shoot <key>=<n> [key2=<n>]
```
Read the before/after pictures (README "Checks"). Commit `b10/ blender/ src/ index.html sw.js` to main ("Blender pass: <name>") and push
(on rejection: pull, re-run `python3 $P/mkbake.py`, bump `b10/bake.js?v=` again, push). A part that fails is left out and reported.

## 8. Report to Cam (PushNotification)
Built: "<name> is live" (or both names) + tees/length vs card, its tee sets, where its range came from (mapped / traced / shared / placed),
its photo pass (how many real photos, which holes, what was changed to match), its clubhouse (measured from the survey / map outline only, and why), its look (from photos / default) and any landmarks added, the Blender pass (clubhouse, baked light, before/after card, or what was left out), anything uncertain (pars that disagree, holes short of the card, greens over 4% median),
and "say 'remove <name>' to undo". Skipped/failed: what and why. Nothing to do: no notification.
