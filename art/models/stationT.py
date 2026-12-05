"""The grand station: the small station's house and wing with a clock tower and a hall beyond it (station.build(grand=True))."""
from models import station

BAKE_EDGE = 2.0               # the game shader draws brick and slate; baked shading every 2 m is enough
def build(): return station.build(grand=True)
