#!/usr/bin/env python3
"""Write the deepened copy of a reviewed picture that is too pale for the paper it lies on.

    python3 Tools/Art/tone_picture.py Assets/Art/Interface/breads/melon_pan.png \\
        Assets/Art/Interface/breads/melon_pan_toned.png

The rule is Assets/Scripts/Core/PictureTone.cs: every pixel keeps its place and its transparency, and
its colour is raised to a power between Fill (pale filling) and Line (drawn lines) chosen by the pixel's
own relative luminance. Nothing is drawn and nothing gets lighter. The editor test
OrderPictureToneTests compares the written file with the reviewed one pixel by pixel, so a copy made
any other way fails CI. Needs Pillow and numpy; CI does not run this script.
"""
import sys

import numpy as np
from PIL import Image

FILL, LINE = 1.5, 3.5
PALE, DRAWN = .8, .45


def tone(picture):
    pixels = np.asarray(picture.convert('RGBA')).astype(np.float64)
    colour = pixels[..., :3] / 255
    linear = np.where(colour <= .04045, colour / 12.92, ((colour + .055) / 1.055) ** 2.4)
    luminance = (.2126 * linear[..., 0] + .7152 * linear[..., 1] + .0722 * linear[..., 2])[..., None]
    step = np.clip((PALE - luminance) / (PALE - DRAWN), 0, 1)
    step = step * step * (3 - 2 * step)
    pixels[..., :3] = np.floor(255 * colour ** (FILL + (LINE - FILL) * step) + .5)
    return Image.fromarray(pixels.astype(np.uint8), 'RGBA')


def main(source, target):
    picture = Image.open(source)
    if picture.mode != 'RGBA':
        raise ValueError(f'{source} is {picture.mode}, expected RGBA')
    tone(picture).save(target, optimize=True)


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
