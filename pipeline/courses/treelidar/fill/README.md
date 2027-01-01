# Filling the woods (Jan 2027, first used on Whispering Pines)
The measured crowns (tree_all.py) cover only about half of the canopy the survey sees: each crown is cut below its top and the
drawn crown is about 0.84 of it, so closed woods look like an orchard.
1. `canopy_job.py` (as `lidar job.py`): the canopy's height and lowest branches on a 1-yd grid in course yards (set the transform, box and EPT).
2. `fill.py`: trees for canopy no crown covers (biggest gaps first; height and lowest branches from the survey), kept off mown ground, sand, water and
   the tee-shot lines; crowns in closed woods widened up to 1.35x; the woods' outline (COURSE.polys.wood) for the leaf-and-dirt floor.
3. `ins.py`: into trees.js. Then rebake the light. Paths are the session's scratch folder: edit before use.
Whispering Pines: 5,007 -> 7,092 trees, canopy covered 55% -> 85%. The 420-a-hole cap on full trees is unchanged.
