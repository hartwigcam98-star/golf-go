# Dream courses (Unity app)

Courses made of holes from the courses already in the Unity app (Cam, Dec 19 2026): **Dream 18** (the best 18 holes, par 71-74)
and **Dream Par 3** (the best 18 par 3s). Unity only: in the app every hole is its own set of files, so a Dream course is just
those files copied into one more course folder. The web game has no Dream courses.

## Files
- `dream.json`: each Dream course: id, name, the line under its name, the course whose driving range it uses, and its holes in order as
  `[source course id, source hole number, why it's here]`. The "why" opens the hole's tip on the hole card.
- `build.py`: `python3 pipeline/dream/build.py` (from the repo root). For each course it writes:
  - `unity/Assets/Courses/<id>/`: each hole's own files from its course, renumbered (`hNN.json`'s `"hole"` too, so the top bar shows
    the Dream number; its `"course"` stays the source course's name, so the top bar reads e.g. "Hazeltine National · Chaska, MN");
    that course's ground textures and flag per hole (`hNN_turf_g.jpg`, `hNN_flag.png`, ...); the range (`h19*`); `light_bounds.json`
  - `unity/Assets/Resources/<id>/tips.json`: the card, three tee sets (Back/Middle/Forward = each source course's own first three sets),
    `"mix": true` and per hole `towns`, `ambs` (sound region), `deserts`, `covers`; `rtown` (the range's town)
  - `unity/Assets/Resources/<id>/hero.jpg`: three of its courses' pictures side by side
  - `Resources/courses.json` (state `"DR"`) and `Resources/pins_v3.json` (each hole's spots from its course)

## In the game
- `HoleTest.cs`: `Mix` (tips.json `"mix"`) makes the ground textures, flag, town, sound region and desert/cover lie names come from the
  hole, not the course (`CourseTexPath`, `HoleTown`, `HoleAmb`, `HoleDesert`, `HoleCover`). Nothing changes for any other course.
- `GolfGoBuild.cs`: `hNN_flag.png` is imported like `flag.png` (sRGB).
- Home screen: a "Dream courses" card under the map opens state `DR` (`HomeScreen.cs`, `HomeFlow.cs`). `export_home.js` keeps the
  `DR` entries at the end of `courses.json` when it rewrites it. `export_extras.js` and `export_tees.js` skip them (not web courses).
- Each Dream course is downloaded like any other course (its own bundle, built by the next TestFlight build).

## When a source course changes
Its holes in a Dream course are copies: re-run `build.py` after re-exporting a course (export_all.sh, export_tees.js,
export_extras.js) or changing pins_v3, and commit the Dream folders with it.

## Checks
- Sim parity: the copied hole files are the same bytes as their courses' (only the hole number in `hNN.json` changes), and
  the source courses' `round_cases_<id>.json` cover them, so the Dream courses have no cases of their own (their wind would differ:
  it comes from the round seed and the hole's number).
- The look check: run "Unity test to TestFlight" with Pictures only = `dream18,dreampar3` (18 tee views each, on the unity-shots branch).
