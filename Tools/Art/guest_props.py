#!/usr/bin/env python3
"""Sculpt what the five shop guests wear and carry, so each is known by its outline from above.

    python3 Tools/Art/guest_props.py Assets/Models/Atelier/GuestProps.glb

A school satchel, a flat cap, a book, a basket and a sun hat. Each is fitted to its own cat: the cat's
surface is read from Assets/Models and kept as a distance field, straps lie on the fur, ears come
through the straw. Like pastries.py, every piece is a distance field, meshed, reduced and painted per
corner with the shade between the parts and the fur.

The pieces are written in the standing space of their cat: sole centre at the origin, cat height 1.
Front is -Y here and +Z in the file. Run from the project folder; needs bpy, numpy and scikit-image.
CI does not run this script.
"""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from scipy.ndimage import label, map_coordinates

from pastries import Part, around, capsule, ellipsoid, grain, mix, slab, smax, smin, step, surface, turn

MODELS = Path('Assets/Models')
CREAM, BRASS = (1, .945, .84), (1, .80, .36)
BRICK, EMBER, WINE = (.75, .28, .18), (.90, .42, .27), (.58, .18, .14)
SADDLE, TAN = (.56, .27, .13), (.88, .54, .26)
STRAW, REED = (1, .83, .48), (.86, .60, .27)
WILLOW, BARK, CANE = (.80, .53, .26), (.50, .27, .13), (.86, .58, .29)
# The closest a prop comes to the fur.
GAP = .006


class Fur:
    """The surface of a cat as a distance field, in standing space."""
    low, cell = np.array([-.66, -.66, -.10]), .014

    def __init__(self, model):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=str(MODELS / f'town_hamlet_cat_{model}.glb'))
        added = set(bpy.data.objects) - before
        cat = next(o for o in added if o.type == 'MESH')
        bpy.context.view_layer.update()
        points = np.array([cat.matrix_world @ v.co for v in cat.data.vertices])
        low, high = points.min(0), points.max(0)
        points = (points - [(low[0] + high[0]) / 2, (low[1] + high[1]) / 2, low[2]]) / (high[2] - low[2])
        self.tree = BVHTree.FromPolygons(points.tolist(), [tuple(f.vertices) for f in cat.data.polygons])
        for o in added:
            bpy.data.objects.remove(o)
        count = np.round(np.array([1.32, 1.32, 1.36]) / self.cell).astype(int)
        grid = np.stack(np.meshgrid(*(np.arange(n) for n in count), indexing='ij'), -1) * self.cell + self.low
        far = np.array([self.distance(p) for p in grid.reshape(-1, 3)]).reshape(count)
        # The nearest normal misleads beside sharp edges. Away from the surface, trust what the open air reaches.
        rooms, _ = label(np.abs(far) > self.cell * .9)
        self.grid = np.where(rooms == 0, far, np.where(rooms == rooms[0, 0, 0], 1, -1) * np.abs(far))

    def distance(self, point):
        near, normal, _, far = self.tree.find_nearest(point)
        return math.copysign(far, sum((a - b) * c for a, b, c in zip(point, near, normal)))

    def __call__(self, p):
        at = np.moveaxis((p - self.low) / self.cell, -1, 0)
        return map_coordinates(self.grid, at, order=1, mode='nearest')

    def clear(self, d, p, more=0):
        """Take the cat out of a form."""
        return smax(d, GAP + more - self(p), .006)

    def outward(self, p):
        e = np.eye(3) * self.cell
        way = np.stack([self(p + v) - self(p - v) for v in e], -1)
        return way / np.maximum(np.linalg.norm(way, axis=-1, keepdims=True), 1e-6)

    def lay(self, p, height):
        """Move points along the fur's own normal until they lie this high above it."""
        for _ in range(4):
            p = p + self.outward(p) * (height - self(p))[..., None]
        return p

    def give(self, p):
        """Where the cat is in the way, the cloth gives."""
        return np.where((self(p) < GAP)[..., None], self.lay(p, GAP), p)


class Net:
    """A form with ordered points: a strap laid on the fur, the braided rings of a brim. It is not reduced."""
    def __init__(self, rows, field, paint, loop=False):
        self.rows, self.field, self.paint, self.loop = rows, field, paint, loop

    def surface(self):
        n, m = self.rows.shape[:2]
        at = np.arange(n * m).reshape(n, m)
        nxt = np.roll(at, -1, 0) if self.loop else at[1:]
        at = at if self.loop else at[:-1]
        a, b, c, d = at[:, :-1], at[:, 1:], nxt[:, 1:], nxt[:, :-1]
        faces = np.concatenate([np.stack(t, -1).reshape(-1, 3) for t in ((a, b, c), (a, c, d))])
        points, one = np.unique(self.rows.reshape(-1, 3).round(6), axis=0, return_inverse=True)
        faces = one.reshape(-1)[faces]
        a, b, c = (points[faces[:, i]] for i in range(3))
        out = np.cross(b - a, c - a)
        size = np.linalg.norm(out, axis=1)
        # A ring that closes to a point leaves empty triangles.
        real = size > 1e-9
        middle, out = (a + b + c)[real] / 3, out[real] / size[real, None] * .006
        faces = faces[real]
        if (self.field(middle + out) - self.field(middle - out)).sum() < 0:
            faces = faces[:, ::-1]
        return points, faces


def reach(field, centre, ways, far=.6):
    """The outermost points of a form along rays from its middle, or from a point below each."""
    t = np.linspace(far, 0, 400)
    d = field(centre[..., None, :] + ways[..., None, :] * t[:, None])
    i = np.maximum(np.argmax(d < 0, -1), 1)[..., None]
    out, in_ = np.take_along_axis(d, i - 1, -1), np.take_along_axis(d, i, -1)
    return centre + ways * (t[i] + (t[0] - t[1]) * in_ / np.minimum(in_ - out, -1e-9))


def bend(points, count):
    """A smooth line through a few points."""
    points = np.array(points, float)
    for _ in range(3):
        cut = np.stack([points[:-1] * .75 + points[1:] * .25, points[:-1] * .25 + points[1:] * .75], 1).reshape(-1, 3)
        points = np.concatenate([points[:1], cut, points[-1:]])
    far = np.append(0, np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1)))
    return np.stack([np.interp(np.linspace(0, far[-1], count), far, points[:, i]) for i in range(3)], -1)


def strap(fur, points, wide, thick, paint, count=15):
    """A band of leather lying on the fur."""
    line = fur.lay(bend(points, count), .010)
    ahead = np.gradient(line, axis=0)
    side = np.cross(ahead, fur.outward(line))
    side /= np.linalg.norm(side, axis=1)[:, None]
    section = [(-.5, 0), (-.5, .7), (-.3, 1), (.3, 1), (.5, .7), (.5, 0)]
    rows = np.stack([fur.lay(line + side * (s * wide), .010 + h * thick) for s, h in section], 1)
    return Net(rows, lambda p: path(p, line, .5 * wide), paint)


def tip(p, degrees):
    """Lean a form about X: its top moves to the back."""
    return turn(p[..., [1, 2, 0]], -degrees)[..., [2, 0, 1]]


def roll(p, degrees):
    """Lean a form about Y: its top moves to the left of the cat."""
    return turn(p[..., [0, 2, 1]], -degrees)[..., [0, 2, 1]]


def block(p, half, r):
    d = np.abs(p) - np.asarray(half) + r
    return np.minimum(d.max(-1), 0) + np.linalg.norm(np.maximum(d, 0), axis=-1) - r


def path(p, points, r):
    return np.min([capsule(p, a, b, r) for a, b in zip(points, points[1:])], axis=0)


def box(low, high, cells):
    return dict(low=low, high=high, cells=cells)


# Every function returns the parts of one prop in the standing space of its cat.

def satchel(fur):
    middle, half = np.array([0, .266, .374]), np.array([.246, .130, .121])

    def local(p):
        q = tip(p - middle, 14)
        q[..., 0] = q[..., 0] / (1 - .16 * np.clip(q[..., 2], -.12, .15)) + .006 * np.sin(17 * q[..., 2])
        return q

    def body(p, grow=0):
        q = local(p)
        # Filled leather: the faces swell and the corners stay soft.
        full = .018 * (1 - (q[..., 0] / .29) ** 2) * (1 - (q[..., 2] / .17) ** 2)
        return block(q, half + grow, .042) - full + .002 * grain(p, 4)

    def hem(q):
        return -.034 - .034 * np.sqrt(np.clip(1 - (q[..., 0] / .260) ** 2, 0, 1))

    def flap(p):
        q = local(p)
        d = np.maximum(body(p, .014), -body(p, -.002))
        d = smax(d, hem(q) - q[..., 2], .010)
        return smax(d, -.090 - q[..., 1], .010)

    def pocket(p):
        q = local(p)
        return block(q - [0, half[1] + .014, -.082], (.140, .022, .038), .018) + .002 * grain(p, 7)

    def leather(p, n):
        return mix((.66, .34, .15), TAN, step(-.13, .06, local(p)[..., 2] + .02 * grain(p, 4)))

    def flap_paint(p, n):
        q = local(p)
        c = mix(BRICK, EMBER, step(-.05, .13, q[..., 2] + .02 * grain(p, 4)))
        return mix(c, WINE, .45 * step(.205, .248, np.abs(q[..., 0])))

    def nod(p):
        # The head leans back over the satchel when it looks up.
        return .030 * step(.40, .47, p[..., 2])

    room = box((-.32, .06, .17), (.32, .48, .60), 96)
    parts = [Part(lambda p: fur.clear(body(p), p, nod(p)), leather, 240, **room),
             Part(lambda p: fur.clear(flap(p), p, nod(p)), flap_paint, 400, **room),
             Part(pocket, leather, 90, **box((-.18, .32, .18), (.18, .50, .38), 48))]
    for s in (-1, 1):
        def tongue(p, x=s * .108):
            return block(local(p) - [x, half[1] + .032, -.062], (.023, .013, .064), .010)

        def buckle(p, x=s * .108):
            return block(local(p) - [x, half[1] + .046, -.074], (.035, .013, .025), .012)
        near = box((min(s * .05, s * .17), .32, .18), (max(s * .05, s * .17), .52, .42), 48)
        parts += [Part(tongue, lambda p, n: mix(SADDLE, (.70, .38, .18), step(-.2, .9, n[..., 2])), 40, **near),
                  Part(buckle, lambda p, n: mix((.95, .66, .24), BRASS, step(-.2, .8, n[..., 2])), 44, **near)]
        worn = [(s * .090, -.232, .366), (s * .093, -.246, .335), (s * .100, -.255, .285), (s * .150, -.22, .195),
                (s * .220, -.08, .150), (s * .215, .04, .175), (s * .175, .12, .240), (s * .150, .15, .290)]
        parts.append(strap(fur, worn, .052, .017, lambda p, n: mix(BRICK, EMBER, step(-.4, .8, n[..., 2]))))
    return parts


def cap(fur):
    middle = np.array([0, .000, .955])

    def local(p):
        return roll(tip(p - middle, -9), 4)

    def world(q):
        return tip(roll(q, -4), 9) + middle

    def crown(p):
        q = local(p)
        # Eight cloth panels, full behind and pulled down over the peak in front. The ears press them in.
        a = np.arctan2(q[..., 1] - .03, q[..., 0])
        slim = 1 - .23 * np.exp(-(np.sin(a) / .62) ** 2)
        q[..., :2] = [0, .03] + (q[..., :2] - [0, .03]) / ((1 + .040 * np.abs(np.sin(4 * a))) * slim)[..., None]
        d = ellipsoid(q, (0, .030, .010), np.array([.232, .244, .110]))
        return smin(d, ellipsoid(q, (0, -.130, -.040), np.array([.165, .150, .066])), .06)

    def peak(p):
        q = local(p)
        curve = q[..., 2] + .074 + 1.3 * q[..., 0] ** 2 + .30 * (q[..., 1] + .24)
        outline = np.hypot(q[..., 0] / 1.36, (q[..., 1] + .165) / 1.20) - .163
        return fur.clear(slab(outline, curve, -.014, .014, .013) * .85, p)

    def cloth(p, n):
        q = local(p)
        c = mix((.25, .41, .32), (.41, .60, .46), step(-.07, .10, q[..., 2]))
        seam = np.abs(np.sin(4 * np.arctan2(q[..., 1] - .03, q[..., 0])))
        return mix(c, (.21, .35, .28), .45 * (1 - step(.05, .6, seam)))

    def under(p, n):
        return mix((.18, .31, .25), (.32, .49, .38), step(-.4, .9, n[..., 2]))

    # The seams of the panels run along the net, from the button to the head.
    a, down = np.meshgrid(np.arange(32) * math.pi / 16, np.radians([85, 66, 48, 32, 17, 3, -12, -28]), indexing='ij')
    ways = np.stack([np.cos(a) * np.cos(down), np.sin(a) * np.cos(down), np.sin(down)], -1)
    heart, top = world(np.array([0, .03, 0])), world(np.array([0, .03, .122]))
    return [Net(fur.give(reach(crown, heart, tip(roll(ways, -4), 9))), crown, cloth, loop=True),
            Part(peak, under, 280, **box((-.27, -.42, .72), (.27, -.05, .98), 88)),
            Part(lambda p: ellipsoid(p, top, np.array([.034, .032, .020])) + .002 * grain(p, 14),
                 lambda p, n: mix(BRICK, EMBER, step(-.1, .9, n[..., 2])), 60, cells=26,
                 **around(top, .05))]


def book(fur):
    middle, half = np.array([.394, -.040, .185]), np.array([.062, .120, .152])

    def local(p):
        return tip(turn(roll(p - middle, -4), 7), -9)

    def back(q):
        """The rounded back of the book."""
        d = smax(np.hypot(q[..., 0] / .92, q[..., 1] - half[1] + .058) - .069, half[1] - .060 - q[..., 1], .01)
        return smax(d, np.abs(q[..., 2]) - half[2], .012)

    def cover(p):
        q = local(p)
        # Pages show on three sides.
        inside = block(q - [0, -.030, 0], (half[0] - .017, half[1] + .012, half[2] + .05), .006)
        d = smin(smax(block(q, half, .016), -inside, .008), smax(back(q), -inside, .008), .010)
        return fur.clear(d + .002 * grain(p, 6), p)

    def pages(p):
        q = local(p)
        leaf = .0016 * np.sin(q[..., 0] * 330)
        return fur.clear(block(q - [0, -.012, 0], (half[0] - .015, half[1] - .018, half[2] - .014), .008) + leaf, p)

    def cloth(p, n):
        q = local(p)
        c = mix((.70, .24, .17), (.88, .38, .25), step(-.15, .13, q[..., 2] + .02 * grain(p, 5)))
        return mix(c, WINE, .45 * step(.118, .150, np.abs(q[..., 2])))

    def paper(p, n):
        return mix((1, .955, .87), (.95, .82, .62), .7 * step(.2, 1, np.sin(local(p)[..., 0] * 330)))

    def gold(p, n):
        return mix((.94, .66, .28), (1, .83, .45), step(-.2, .7, n[..., 2] + .4 * grain(p, 6)))

    def fish(p):
        """A pressed fish on the front, the way old children's books carry one."""
        q = local(p) - [half[0], -.012, .010]
        u, v = q[..., 1], q[..., 2]
        body = (np.hypot((u + .012) / .050, v / .031) - 1) * .03
        fin = np.maximum(np.abs(v) - .75 * (u - .022), u - .058)
        return smax(np.minimum(body, fin), np.abs(q[..., 0]) - .009, .006) * .8

    def rib(z):
        return lambda p: smax(np.abs(back(local(p)) - .001) - .007, np.abs(local(p)[..., 2] - z) - .012, .006)

    room = box((.26, -.24, -.02), (.52, .16, .40), 96)
    return [Part(cover, cloth, 420, **room), Part(pages, paper, 240, **room),
            Part(fish, gold, 110, **box((.40, -.16, .10), (.52, .06, .31), 70)),
            Part(rib(-.086), gold, 90, **room), Part(rib(.086), gold, 90, **room)]


def basket(fur):
    middle, tall = np.array([.338, -.058, .030]), .155

    def ring(p):
        q = p - middle
        z = np.clip(q[..., 2] / tall, 0, 1)
        wide = 1 - .20 * (1 - z) ** 1.6
        a = np.arctan2(q[..., 1] / .138, q[..., 0] / .112)
        d = (np.hypot(q[..., 0] / .112, q[..., 1] / .138) / wide - 1) * .112
        return q, a, d

    def weave(p):
        q, a, _ = ring(p)
        row = np.floor(q[..., 2] / .031)
        return np.sin(9 * a + math.pi * row), np.abs((q[..., 2] / .031) % 1 - .5) * 2

    def bowl(p):
        q, a, d = ring(p)
        over, edge = weave(p)
        d = d - .006 * over * (1 - edge ** 2) + .004 * edge ** 4
        d = smax(d, np.abs(q[..., 2] - tall / 2) - tall / 2, .022)
        return fur.clear(d * .8, p)

    def twist(p):
        """Canes wound around the rim and the handle."""
        q, a, _ = ring(p)
        up = np.arctan2(q[..., 2] - tall, -q[..., 1])
        low = np.sin(13 * a + 40 * (q[..., 2] - tall))
        return np.where(q[..., 2] < tall + .024, low, np.sin(17 * up + 90 * q[..., 0]))

    def rim(p):
        q, a, d = ring(p)
        z = q[..., 2] - tall - .004 * np.sin(2 * a)
        return fur.clear(np.hypot(d, z) - .0165 - .0035 * twist(p), p)

    hoop = [middle + [-.014 * math.sin(t) - .010, -.128 * math.cos(t), tall + .248 * math.sin(t) ** .8]
            for t in np.linspace(0, math.pi, 13)]

    def handle(p):
        return fur.clear(path(p, hoop, .0135) - .0030 * twist(p), p)

    def linen(p):
        q, a, d = ring(p)
        r = np.clip(d / .112 + 1, 0, 1)
        top = tall + .030 * (1 - r ** 2) + .010 * np.sin(3 * a + 1) * r
        lid = smax(smax(d + .010, q[..., 2] - top, .02), tall - .04 - q[..., 2], .01)
        return fur.clear(lid * .8 + .003 * grain(p, 9), p)

    def drop(a):
        return .098 - .066 * np.abs(a - .15) / .62

    def fold(p):
        q, a, d = ring(p)
        side = np.maximum(np.abs(a - .15) * .125 - .078, np.abs(q[..., 2] - tall + .020) - .050)
        return np.maximum(np.abs(d - .018) - .008, side)

    # One corner of the cloth hangs over the outer side, with a woven hem.
    folds = []
    over = [(-.030, .018), (.004, .030), (.029, .012)]
    for a in np.linspace(-.47, .77, 7):
        side = np.array([math.cos(a) * .112, math.sin(a) * .138, 0])
        hang = [(.028 - .010 * f + .004 * math.sin(7 * a), .012 - drop(a) * f) for f in (.35, .62, .66, .92, .94)]
        folds.append([middle + side * (1 + d / np.linalg.norm(side)) + [0, 0, tall + z] for d, z in over + hang])

    def willow(p, n):
        over, edge = weave(p)
        c = mix(BARK, WILLOW, step(-.5, .7, over) * (1 - .6 * edge ** 3))
        return mix(c, (.93, .68, .37), .45 * step(.55, 1, over) * (1 - edge))

    def cane(p, n):
        return mix((.56, .31, .14), CANE, .5 + .5 * twist(p))

    def cloth(p, n):
        return mix((.97, .87, .73), CREAM, step(-.2, .7, n[..., 2]))

    def hemmed(p, n):
        q, a, _ = ring(p)
        hem = (tall + .012 - q[..., 2]) / drop(a)
        return mix(cloth(p, n), (.86, .37, .26), step(.63, .65, hem) * (1 - step(.925, .935, hem)))

    room = box((.17, -.24, -.01), (.50, .12, .25), 100)
    return [Part(bowl, willow, 460, **room), Part(rim, cane, 200, **room),
            Part(handle, cane, 200, **box((.26, -.23, .15), (.40, .11, .45), 92)), Part(linen, cloth, 200, **room),
            Net(np.array(folds), fold, hemmed)]


def hat(fur):
    middle = np.array([0, .010, .838])
    turns = np.linspace(0, 2 * math.pi, 28, endpoint=False)

    def local(p):
        return tip(p - middle, 5)

    def world(q):
        return tip(q, -5) + middle

    def edge(a):
        return .496 + .008 * np.sin(4 * a + 1) - .034 * np.maximum(np.sin(a), 0)

    def wave(a, r):
        # The straw droops at the sides and turns up over the eyes.
        return (.012 * np.sin(3 * a + .5) + .006 * np.sin(5 * a + 2) - .035 * np.cos(2 * a) - .012) * step(.30, .50, r)

    def hug(form, height):
        """How far out a ring at this height lies. Pulled tight, it bridges the hollows beside the ears."""
        ways = np.stack([np.cos(turns), np.sin(turns), 0 * turns], -1)
        r = np.linalg.norm(reach(lambda q: form(world(q)), np.array([0, 0, height]), ways)[..., :2], axis=-1)
        r = np.max([np.roll(r, k) for k in (-1, 0, 1)], axis=0)
        return np.mean([np.roll(r, k) for k in (-1, 0, 1)], axis=0)

    def ring(a, r, z):
        return world(np.stack([np.cos(a) * r, np.sin(a) * r, np.broadcast_to(z, a.shape)], -1))

    def brim(p):
        q = local(p)
        a, r = np.arctan2(q[..., 1], q[..., 0]), np.hypot(q[..., 0], q[..., 1])
        return slab(r - edge(a), q[..., 2] - wave(a, r), -.012, .012, .011)

    # Three braids sewn side by side; the last two rings are the underside.
    inner, braids = hug(lambda p: fur(p) - GAP, 0), []
    sewn = [(0, .010), (.26, .015), (.40, .004), (.60, .015), (.74, .004), (.94, .013),
            (1, 0), (.96, -.012), (0, -.012)]
    for i, (t, z) in enumerate(sewn):
        a = turns + (i % 2) * math.pi / len(turns)
        r = inner + (edge(a) - inner) * t
        braids.append(ring(a, r, wave(a, r) + z))

    def snug(p):
        """The part that sits on the head, with round openings for the ears."""
        q = local(p)
        d = smax(np.abs(fur(p) - .016) - .010, -.004 - q[..., 2], .012)
        d = smax(d, np.hypot(q[..., 0], q[..., 1]) - .36, .01)
        for s in (-1, 1):
            d = smax(d, -ellipsoid(p, (s * .245, 0, .93), np.array([.088, .094, .125])), .012)
        return fur.clear(d * .8, p)

    # The crown between the ears: braid over braid up to a rounded top.
    heights = [(.030, 1.0), (.076, 1.03), (.100, .97), (.150, 1.0), (.174, .90), (.222, .80), (.236, .55), (.258, 0)]
    def round_crown(a, k, z, out=0):
        k = k * (1 + .02 * np.sin(3 * a))
        return world(np.stack([(.160 * k + out) * np.cos(a), (.198 * k + out) * np.sin(a) + .004,
                               z + .006 * k * np.sin(2 * a + 1)], -1))

    sides = np.linspace(0, 2 * math.pi, 20, endpoint=False)
    crown = fur.give(np.stack([round_crown(sides + (i % 2) * math.pi / 20, k, z)
                               for i, (z, k) in enumerate(heights)], 1))
    band = fur.give(np.stack([round_crown(sides, 1, z, out) for z, out in
                              ((.052, .012), (.070, .023), (.122, .019), (.134, .004))], 1))

    def dome(p):
        return ellipsoid(local(p), (0, .004, .060), np.array([.166, .204, .172]))

    def straw(p, n):
        q = local(p)
        a, r = np.arctan2(q[..., 1], q[..., 0]), np.hypot(q[..., 0], q[..., 1])
        lift = (q[..., 2] - wave(a, r) - .004) / .011
        c = mix(REED, STRAW, lift)
        return mix(c, (1, .93, .68), .35 * step(.1, .9, np.sin(17 * a)) * step(.5, 1, lift))

    def crown_straw(p, n):
        q = local(p)
        x, y = q[..., 0] / .160, (q[..., 1] - .004) / .198
        level = q[..., 2] - .006 * np.minimum(np.hypot(x, y), 1) * np.sin(2 * np.arctan2(y, x) + 1)
        braid = np.argmin(np.abs(level[..., None] - [z for z, _ in heights]), -1)
        return mix((.90, .65, .31), (1, .85, .52), braid % 2)

    def reed(p, n):
        return mix((.82, .55, .25), (.98, .77, .42), step(-.2, .9, n[..., 2]))

    def silk(p, n):
        return mix((.70, .22, .16), EMBER, step(-.4, .8, n[..., 2] + .3 * grain(p, 6)))

    knot = world(np.array([.122, .190, .108]))
    out, side = np.array([.60, .80, 0]), np.array([.80, -.60, 0])

    def bow(p):
        q = p - knot
        u, v, w = q @ side, q @ out, q[..., 2]
        d = ellipsoid(p, knot, np.array([.028, .028, .026]))
        for s in (-1, 1):
            t = np.stack([(u - s * .058) * .94 + s * w * .34, v - .006, w * .94 - s * (u - s * .058) * .34], -1)
            loop = ellipsoid(t, (0, 0, .006), np.array([.054, .024, .040]))
            d = smin(d, smax(loop, .008 - np.abs(t[..., 2] - .004) - 9 * np.maximum(0, .018 - t[..., 1]), .004), .010)
        return d * .8

    parts = [Net(np.stack(braids, 1), brim, straw, loop=True),
             Part(snug, reed, 200, **box((-.38, -.42, .74), (.38, .42, 1.02), 96)),
             Net(crown, dome, crown_straw, loop=True),
             Net(band, lambda p: smax(dome(p) - .010, np.abs(local(p)[..., 2] - .095) - .035, .01), silk, loop=True),
             Part(bow, silk, 100, cells=56, **around(knot, .13))]
    # Two ends of the ribbon fall over the straw, each cut to a notch.
    for s, long in ((-1, .205), (1, .178)):
        v = np.linspace(.01, long, 7)[:, None]
        across = np.array([-1, 0, 1]) * (.020 + .05 * v) + s * (.016 + .24 * v)
        along = v - .024 * np.array([0, 1, 0]) * (v == long)
        rows = local(knot + side * across[..., None] + out * along[..., None])
        rows[..., 2] = -.12
        up = np.broadcast_to([0, 0, 1.], rows.shape)
        rows = reach(lambda q: np.minimum(snug(world(q)), brim(world(q))), rows, up)
        rows[..., 2] += .012 + .030 * np.exp(-(v / .04) ** 2) + .004 * np.sin(v * 45) + [-.004, .004, -.004]
        rows = world(rows)
        parts.append(Net(rows, lambda p, line=rows[:, 1] - [0, 0, .012]: path(p, line, .02), silk))
    return parts


GUESTS = {'School': ('black', satchel), 'Commuter': ('calico_plump', cap), 'Reader': ('calico_glasses', book),
          'Foodie': ('orange_scarf', basket), 'Neighbour': ('white', hat)}


def shade(points, normals, fields):
    """How much of the light around a point the prop and the cat take away."""
    dark = np.zeros(len(points))
    for far, weight in ((.018, .34), (.045, .33), (.090, .33)):
        near = np.min([f(points + normals * far) for f in fields], axis=0)
        dark += weight * np.clip(1 - near / far, 0, 1)
    return dark


def sculpt(name, model, make):
    fur = Fur(model)
    parts = make(fur)
    pieces = []
    for part in parts:
        reduced = isinstance(part, Part)
        points, faces = surface(part) if reduced else part.surface()
        if reduced:
            # What lies against the fur is never seen.
            faces = faces[(fur(points) > GAP + .0045)[faces].any(1)]
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(points.tolist(), [], faces.tolist())
        piece = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(piece)
        if reduced and len(faces) > part.triangles:
            reduce = piece.modifiers.new('Reduce', 'DECIMATE')
            reduce.ratio = part.triangles / len(faces)
            reduce.use_collapse_triangulate = True
            mesh = bpy.data.meshes.new_from_object(piece.evaluated_get(bpy.context.evaluated_depsgraph_get()))
            piece.modifiers.clear()
            piece.data = mesh
        # Reducing can fold a corner into itself, and loose points stay behind where faces were dropped.
        mesh.validate()
        mesh.shade_smooth()
        count = len(mesh.vertices)
        points, normals = np.empty(count * 3), np.empty(count * 3)
        mesh.vertices.foreach_get('co', points)
        mesh.vertex_normals.foreach_get('vector', normals)
        points, normals = points.reshape(-1, 3), normals.reshape(-1, 3)
        dark = shade(points, normals, [fur] + [p.field for p in parts])[:, None] * np.array([.40, .54, .62])
        colour = np.clip(part.paint(points, normals) * (1 - dark), 0, 1)
        corners = np.empty(len(mesh.loops), int)
        mesh.loops.foreach_get('vertex_index', corners)
        paint = mesh.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER')
        paint.data.foreach_set('color_srgb', np.c_[colour, np.ones(count)][corners].ravel())
        mesh.color_attributes.active_color = paint
        mesh.materials.append(bpy.data.materials['Biscuit'])
        pieces.append(piece)
    with bpy.context.temp_override(active_object=pieces[0], selected_editable_objects=pieces):
        bpy.ops.object.join()
    pieces[0].name = pieces[0].data.name = name
    pieces[0].data.calc_loop_triangles()
    print(f'{name}: {len(pieces[0].data.loop_triangles)} triangles, ' +
          ' x '.join(f'{d:.3f}' for d in pieces[0].dimensions))


def main(target, only=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    clay = bpy.data.materials.new('Biscuit')
    clay.use_backface_culling = True
    for name, value in (('Base Color', (1, 1, 1, 1)), ('Metallic', 0), ('Roughness', .91)):
        clay.node_tree.nodes['Principled BSDF'].inputs[name].default_value = value
    for name, (model, make) in GUESTS.items():
        if not only or name in only:
            sculpt(name, model, make)
    bpy.ops.export_scene.gltf(filepath=target, export_format='GLB', export_yup=True, export_animations=False,
                              export_vertex_color='ACTIVE', export_all_vertex_colors=False)


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2:])
