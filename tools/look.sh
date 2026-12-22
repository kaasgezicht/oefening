#!/bin/bash
# tools/look.sh <png> [x,y,r]: a small copy to look at (960 px wide), or the part within r pixels of (x, y), enlarged. Prints its path.
O="${1%.png}-look.png"
python3 - "$1" "$O" "$2" <<'P'
import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert("RGB")
if sys.argv[3]:
    x, y, r = map(int, sys.argv[3].split(",")); im = im.crop((max(0, x - r), max(0, y - r), x + r, y + r)); im = im.resize((960, 960 * im.height // im.width), Image.LANCZOS)
elif im.width > 960: im = im.resize((960, 960 * im.height // im.width), Image.LANCZOS)
im.save(sys.argv[2])
P
echo "$O"
