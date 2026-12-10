"""Lantern Point Links: an original clifftop links on the north shore of Lake Superior (designed by Claude, Dec 2026).
Course yards: x east, y south (the game's frame). The lake lies to the south.
Everything the generator needs is here: hole lines (tee -> bends -> green), pars, the shoreline, the clubhouse, the range,
and per-hole bunker and green notes."""

# name, par, hole line (tee ... green), fairway start (yd from tee; 0 = none), fairway width, green size (len, wid), tilt %
HOLES = [
    # FRONT NINE: west along the cliffs, out to the far promontory, back inland
    dict(par=4, line=[(-70, 120), (-250, 150), (-470, 175)], fw=(180, 40), g=(30, 22), tilt=1.6,
         note='Opener along the bluff; the lake runs the whole left side.'),
    dict(par=3, line=[(-505, 140), (-655, 262)], fw=(0, 0), g=(26, 24), tilt=1.4,
         note='Across Gull Cove to the promontory green.'),
    dict(par=5, line=[(-700, 180), (-850, -40), (-865, -330)], fw=(175, 42), g=(32, 22), tilt=1.7,
         note='Turns away from the lake and climbs north.'),
    dict(par=4, line=[(-820, -385), (-620, -420), (-425, -425)], fw=(190, 38), g=(28, 22), tilt=1.5,
         note='Doglegs gently through the spruce.'),
    dict(par=3, line=[(-385, -455), (-255, -605)], fw=(0, 0), g=(28, 24), tilt=1.3,
         note='Uphill to a green cut into the ridge.'),
    dict(par=4, line=[(-205, -655), (-220, -470), (-240, -270)], fw=(150, 36), g=(26, 22), tilt=1.8,
         note='Downhill, short, tempting.'),
    dict(par=5, line=[(-290, -225), (-560, -255), (-775, -150)], fw=(170, 40), g=(30, 23), tilt=1.5,
         note='Three-shotter back west across the heath.'),
    dict(par=3, line=[(-760, -85), (-615, 25)], fw=(0, 0), g=(25, 22), tilt=1.6,
         note='Short iron to a green ringed by pots.'),
    dict(par=5, line=[(-565, 55), (-310, 65), (-75, 15)], fw=(185, 40), g=(30, 24), tilt=1.4,
         note='Home along the heath to the clubhouse.'),
    # BACK NINE: inland loop east, then the cliffs and the cove, finishing on the Point under the lighthouse
    dict(par=4, line=[(110, -55), (210, -230), (300, -370)], fw=(185, 38), g=(28, 22), tilt=1.5,
         note='North away from the water.'),
    dict(par=5, line=[(360, -405), (690, -520), (865, -420)], fw=(180, 40), g=(32, 23), tilt=1.6,
         note='Long and east along the ridge.'),
    dict(par=3, line=[(905, -365), (985, -195)], fw=(0, 0), g=(26, 24), tilt=1.4,
         note='Falls toward the lake.'),
    dict(par=4, line=[(1005, -155), (1030, 60), (1050, 265)], fw=(190, 40), g=(30, 23), tilt=1.5,
         note='Down to a green perched over the water.'),
    dict(par=4, line=[(1060, 345), (860, 300), (760, 222)], fw=(170, 36), g=(26, 22), tilt=1.6,
         note='West along the cliff edge.'),
    dict(par=3, line=[(712, 172), (490, 132)], fw=(0, 0), g=(28, 26), tilt=1.4,
         note='The signature: all carry over the cove and its beach.'),
    dict(par=4, line=[(450, 95), (470, -110), (520, -285)], fw=(175, 36), g=(26, 22), tilt=1.7,
         note='Back inland up the slope.'),
    dict(par=4, line=[(470, -330), (350, -180), (220, -40)], fw=(185, 38), g=(28, 22), tilt=1.5,
         note='Down the hill toward the lake again.'),
    dict(par=4, line=[(215, 5), (190, 190), (45, 395)], fw=(200, 38), g=(32, 24), tilt=1.3,
         note='Out onto Lantern Point; the lighthouse behind the green.'),
]
HCP = [7, 15, 3, 9, 13, 17, 5, 11, 1, 10, 4, 16, 2, 8, 12, 18, 14, 6]

# Shoreline, west to east (the lake is south of this line). Gull Cove (hole 2), the Point (18), Beacon Cove (15).
SHORE = [(-2400, 330), (-1200, 300), (-980, 285), (-800, 280), (-700, 300), (-680, 315), (-640, 318), (-605, 300),
         (-590, 255), (-565, 210), (-535, 195), (-500, 205), (-470, 230), (-420, 250), (-300, 255), (-200, 262),
         (-140, 285), (-110, 340), (-70, 420), (-20, 468), (40, 478), (95, 455), (135, 400), (160, 330), (190, 285),
         (250, 268), (360, 262), (420, 245), (470, 215), (500, 160), (540, 120), (590, 105), (640, 125), (670, 160),
         (700, 230), (760, 280), (880, 330), (1000, 370), (1100, 360), (1200, 380), (2400, 420)]
LAKE_Z = 183.2      # Lake Superior, m
BEACH = (470, 690)  # x range of the cove's pebble beach (no cliff)

CLUBHOUSE = [(-40, 30), (25, 30), (25, 55), (5, 55), (5, 75), (-40, 75)]
PARKING = [(40, 40), (110, 40), (110, 95), (40, 95)]
RANGE = [(-135, -70), (35, -70), (45, -380), (-145, -380)]
RANGE_TEE = (-45, -80)
LIGHTHOUSE = (25, 455)
OUTLINE = [(-960, 330), (-960, -760), (1120, -760), (1120, 420), (-960, 420)]
