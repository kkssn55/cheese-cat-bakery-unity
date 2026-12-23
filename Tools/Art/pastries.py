#!/usr/bin/env python3
"""Sculpt the nine loaves of the menu and put them into the pastry model.

    python3 Tools/Art/pastries.py Assets/Models/Atelier/Pastries.glb

Each loaf follows its reviewed picture (Assets/Art/Interface/breads and desserts): the cut face of the
white loaf, melted cheese, the lattice of a melon bun. Every surface is sculpted as a distance field,
meshed, reduced and painted per corner with its own shade between the parts, like the other pieces in
the file. The tools beside them (tray, dough, rolling pin) are written back as they were.

On the shelf a loaf is only about 20 px wide. What names a loaf (a cut, a drip, a sprinkle) is therefore
about 8% of its width or more, and there are few of them: finer detail turns into noise there.

No loaf has a face. Front is -Y here and the customers' side in the shop. All stand on z = 0.
Needs bpy, numpy and scikit-image; CI does not run this script.
"""
import math
import sys

import bpy
import numpy as np
from skimage.measure import marching_cubes

WIDTH = .325
CRUST, CHOCOLATE = (.93, .62, .27), (.40, .205, .125)


def mix(a, b, t):
    t = np.clip(np.asarray(t, float), 0, 1)[..., None]
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ellipsoid(p, centre, radii):
    q = (p - np.asarray(centre)) / radii
    k = np.linalg.norm(q, axis=-1)
    return k * (k - 1) / np.maximum(np.linalg.norm(q / radii, axis=-1), 1e-6)


def capsule(p, a, b, r):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * (b - a), axis=-1) - r


def slab(outline, z, low, high, r):
    """An outline between two heights, with a rounded edge."""
    d = np.stack([outline + r, np.abs(z - (low + high) / 2) - (high - low) / 2 + r], -1)
    return np.minimum(d.max(-1), 0) + np.linalg.norm(np.maximum(d, 0), axis=-1) - r


def rolled(p, a, b, r, bend=0.0):
    """A small piece rolled by hand: a little bent, with one end thicker than the other."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    along = (b - a) / np.linalg.norm(b - a)
    t = np.clip((p - (a + b) / 2) @ along / (np.linalg.norm(b - a) / 2), -1.4, 1.4)
    side = np.cross(along, [.1, .2, 1])
    return capsule(p - np.multiply.outer(bend * (t * t - .4), side), a, b, r) - .08 * r * np.sin(1.7 * t + .6)


def grain(p, scale=1.0):
    """Quiet unevenness without a pattern, about -1..1."""
    x, y, z = (p * scale)[..., 0], (p * scale)[..., 1], (p * scale)[..., 2]
    return (np.sin(7.1 * x + 3.7 * y + 1.3) * np.sin(5.3 * y - 4.1 * z + .4) + .6 * np.sin(13.7 * x - 9.2 * z + 2) *
            np.sin(11.9 * y + 6.4 * x) + .35 * np.sin(23 * x + 17 * y - 19 * z)) / 1.7


def turn(p, degrees):
    a = math.radians(degrees)
    q = p.copy()
    q[..., 0] = p[..., 0] * math.cos(a) + p[..., 1] * math.sin(a)
    q[..., 1] = -p[..., 0] * math.sin(a) + p[..., 1] * math.cos(a)
    return q


class Part:
    def __init__(self, field, paint, triangles, low=(-.6, -.6, -.03), high=(.6, .6, .85), cells=84):
        self.field, self.paint, self.triangles = field, paint, triangles
        self.low, self.high, self.cells = np.array(low, float), np.array(high, float), cells


def around(centre, size):
    c = np.asarray(centre, float)
    return dict(low=c - size, high=c + size)


# Every function returns the parts of one loaf at a width of about 1.

def loaf():
    yaw, length = 22, .235

    def placed(p):
        """The cut leans back a little and shows more of itself to somebody looking down."""
        q = turn(p, yaw)
        q[..., 1] = q[..., 1] - .22 * (q[..., 2] - .27) * step(.12, -.12, q[..., 1])
        return q

    def section(q):
        x, z = q[..., 0], q[..., 2]
        body = np.stack([np.abs(x) - .30, np.abs(z - .212) - .172], -1)
        body = np.linalg.norm(np.maximum(body, 0), axis=-1) + np.minimum(body.max(-1), 0) - .045
        crown = ellipsoid(np.stack([x, 0 * x, z], -1), (0, 0, .405), np.array([.405, 1, .172]))
        return smin(body, crown, .045)

    def crust(p):
        q = placed(p)
        rise = .030 * np.cos(q[..., 1] * math.pi / .1175)
        q[..., 2] = q[..., 2] - rise * step(.27, .54, q[..., 2])
        return slab(section(q), q[..., 1], -length, length, .035) + .004 * grain(p, 2)

    holes = [(-.23, .14), (-.13, .23), (-.01, .12), (.22, .22), (.16, .33), (.24, .445)]

    def crumb(p):
        q = placed(p)
        d = slab(section(q) + .060, q[..., 1], -length - .012, -length + .05, .018) + .003 * grain(p, 4)
        for i, (x, z) in enumerate(holes):
            d = smax(d, -ellipsoid(q, (x, -length - .014, z), np.array([.028 + .010 * (i % 3), .007, .021 + .004 * (i % 2)])), .004)
        return d

    def crust_paint(p, n):
        q = placed(p)
        c = mix((.95, .69, .34), CRUST, step(.05, .34, p[..., 2]))
        c = mix(c, (.84, .49, .19), .85 * step(.34, .54, p[..., 2] + .03 * grain(p, 3)))
        c = mix(c, (.97, .70, .34), .45 * step(.2, .9, np.cos(q[..., 1] * math.pi / .1175)) * step(.49, .59, p[..., 2]))
        return mix(c, (.66, .32, .11), .85 * step(length - .06, length, -q[..., 1]))

    def crumb_paint(p, n):
        q = placed(p)
        c = mix((1, .975, .885), (1, .92, .74), step(-.10, -.055, section(q)))
        for x, z in holes:
            c = mix(c, (.97, .85, .65), 1 - step(.014, .042, np.hypot(q[..., 0] - x, q[..., 2] - z)))
        return c

    return [Part(crust, crust_paint, 2000), Part(crumb, crumb_paint, 2400, cells=120)]


def bun(p, radii, lobes, amount):
    a = np.arctan2(p[..., 1], p[..., 0])
    wave = 1 + amount * np.sin(lobes * a + .7) * (1 - step(.1, .7, p[..., 2] / radii[2]))
    q = p.copy()
    q[..., :2] = p[..., :2] / wave[..., None]
    # The belly is widest a little above the tray.
    d = ellipsoid(q, (0, 0, radii[2] * .30), np.array([radii[0], radii[1], radii[2] * .70]))
    return smax(d, -p[..., 2], .06)


def cheese():
    size = (.50, .43, .50)
    # One sheet of melted cheese that runs down unevenly, as in the picture. The browned blisters
    # differ in size and never lie side by side.
    spots = [(-.27, .06, .095), (.31, .10, .060), (.05, .27, .070), (.17, -.20, .046)]
    runs = [(-.21, -.40, .30, .085), (.13, -.39, .24, .055), (.42, -.20, .20, .060), (-.46, -.05, .16, .050)]

    def edge(p):
        a = np.arctan2(p[..., 1], p[..., 0])
        line = .30 + .035 * np.sin(3 * a + 1.1) + .030 * np.sin(7 * a + .5)
        for x, y, deep, wide in runs:
            line = line - deep * np.exp(-((p[..., 0] - x) ** 2 + (p[..., 1] - y) ** 2) / (2 * wide ** 2))
        return line

    def base(p):
        return bun(p, size, 6, .016) + .004 * grain(p, 2)

    def melted(p):
        d = bun(p, size, 6, .016) - .042 - .008 * grain(p, 2.4)
        for x, y, r in spots:
            top = math.sqrt(max(0, 1 - (x / size[0]) ** 2 - (y / size[1]) ** 2)) * size[2] * .70 + size[2] * .30
            d = smin(d, ellipsoid(p, (x, y, top + .024), np.array([r, r, .032])), .030)
        return smax(d, edge(p) - p[..., 2], .050)

    def base_paint(p, n):
        c = mix((1, .80, .47), (.92, .57, .23), step(.05, .22, p[..., 2]))
        return mix(c, (.79, .44, .18), .80 * step(.16, .32, p[..., 2] + .03 * grain(p, 3)))

    def melted_paint(p, n):
        c = mix((1, .80, .34), (1, .91, .52), step(.12, .50, p[..., 2] + .05 * grain(p, 2)))
        for x, y, r in spots:
            d = np.hypot(p[..., 0] - x, p[..., 1] - y) / r
            c = mix(c, (.95, .60, .20), .90 * (1 - step(.70, 1.22, d)))
            c = mix(c, (.80, .41, .13), .70 * (1 - step(.15, .80, d)))
        return c

    parts = [Part(base, base_paint, 1300), Part(melted, melted_paint, 2900, cells=108)]
    herbs = [(-.13, -.10, .5), (.02, -.16, 2.2), (.05, .03, .1), (-.07, .10, 1.3), (.21, -.03, 1.0)]
    for i, (x, y, a) in enumerate(herbs):
        top = math.sqrt(1 - (x / size[0]) ** 2 - (y / size[1]) ** 2) * size[2] * .70 + size[2] * .30 + .048
        c, end = np.array([x, y, top]), np.array([math.cos(a), math.sin(a), 0]) * .040
        parts.append(Part(lambda p, c=c, end=end: rolled(p, c - end, c + end, .023, .005),
                          lambda p, n, i=i: mix((.33, .50, .14), (.50, .66, .24), np.full(p.shape[:-1], i % 3 / 2)),
                          80, cells=24, **around(c, .085)))
    return parts


def croissant():
    centre, radius, reach = np.array([0, -.235, 0]), .350, 1.80
    # Three rolled layers from the middle to each tip. Every one ends in a lip over the next.
    borders = [.0, .20, .52, .80, 1.3]

    def frame(p):
        q = p - centre
        a = np.arctan2(q[..., 0], q[..., 1])
        t = np.abs(a) / reach
        out = np.hypot(q[..., 0], q[..., 1]) - radius
        return q, t, out, np.arctan2(p[..., 2] - .15, out)

    def layer(t, round_):
        s = t + .045 * np.sin(round_) - .035 * np.cos(round_)
        size, shade, last = np.zeros_like(t), np.zeros_like(t), None
        for i, thick in enumerate((.226, .196, .154, .112)):
            lo, hi = borders[i], borders[i + 1]
            u = np.clip((s - lo) / (hi - lo), 0, 1)
            inside = (s >= lo) & (s < hi) if i else s < hi
            # Rolled dough: each layer comes out from under the last one and swells.
            if i == 0:
                own, end = thick * np.cos(np.clip(t / borders[1], 0, 1.3) * .45), thick * .90
            elif i < 3:
                own, end = thick * (.80 + .20 * np.sin(math.pi * np.clip(.05 + .75 * u, 0, 1))), thick * .92
            else:
                own, end = thick * (1 - .60 * step(.0, .46, u)), 0
            if last:
                own = last + (own - last) * step(.0, .07, s - lo)
            last = end
            size = np.where(inside, own, size)
            if i == 0:
                u = .30 + .70 * np.clip(t / borders[1], 0, 1) ** 2
            elif i == 3:
                u = np.minimum(1.6 * u, .42 + .45 * u)
            shade = np.where(inside, u, shade)
        return size, shade

    def body(p):
        q, t, out, round_ = frame(p)
        size, _ = layer(t, round_)
        tip = np.maximum(t - .99, 0) * reach * radius
        z = (p[..., 2] - size * .86) / .90
        return (np.sqrt(out ** 2 + z ** 2 + tip ** 2) - size) * .72 + .003 * grain(p, 3)

    def paint(p, n):
        q, t, out, round_ = frame(p)
        size, u = layer(t, round_)
        c = mix((1, .79, .40), (.93, .58, .23), step(.35, .85, u + .08 * grain(p, 4)))
        c = mix(c, (.60, .27, .08), .95 * step(.80, .95, u))
        c = mix(c, (.58, .26, .08), .90 * (1 - step(.04, .17, u)) * step(.12, .2, t))
        return mix(c, (.72, .38, .14), .45 * (1 - step(.02, .12, p[..., 2])))

    return [Part(body, paint, 5000, low=(-.62, -.62, -.03), high=(.62, .42, .50), cells=128)]


def melon():
    size = (.50, .47, .50)

    def lattice(p):
        lines = []
        for angle in (36, -36):
            a = math.radians(angle)
            s = p[..., 0] * math.cos(a) + p[..., 1] * math.sin(a)
            # The lattice widens towards the rim, as it does on a rounded top.
            s = np.arcsin(np.clip(s / .56, -1, 1)) * .50
            lines.append(np.abs((s / .245 + .5) % 1 - .5) * .245)
        return np.minimum(*lines)

    def edge(p):
        a = np.arctan2(p[..., 1], p[..., 0])
        return .105 + .018 * np.sin(9 * a + .8) + .010 * np.sin(5 * a)

    def base(p):
        return bun(p, size, 9, .014)

    def shell(p):
        groove = .034 * np.exp(-(lattice(p) / .032) ** 2)
        d = bun(p, size, 9, .014) - .040 + groove - .004 * grain(p, 4)
        return smax(d, edge(p) - p[..., 2], .035)

    def shell_paint(p, n):
        c = mix((1, .80, .40), (1, .89, .56), step(.15, .5, p[..., 2] + .05 * grain(p, 3)))
        c = mix(c, (.93, .60, .22), .20 * step(.35, 1, grain(p, 5)))
        return mix(c, (.83, .44, .15), .95 * (1 - step(.020, .046, lattice(p))))

    return [Part(base, lambda p, n: mix((1, .86, .60), (.94, .67, .33), step(.03, .16, p[..., 2])), 500),
            Part(shell, shell_paint, 4700, cells=132)]


def baguette():
    yaw, cuts = 38, (-.265, .0, .265)

    def shape(q):
        taper = 1 - .38 * step(.18, .56, np.abs(q[..., 0]))
        d = np.sqrt(np.maximum(np.abs(q[..., 0]) - .40, 0) ** 2 + (q[..., 1] / taper) ** 2 +
                    ((q[..., 2] - .145) / (taper * .86)) ** 2) - .172
        return smax(d * .7, -q[..., 2], .04)

    def slash(q, x, grow):
        r = turn(q - np.array([x, 0, 0]), -34)
        return ellipsoid(r, (0, 0, .258), np.array([.178 + grow, .066 + grow, .036 + grow]))

    def crust(p):
        q = turn(p, yaw)
        d = shape(q) + .005 * grain(p, 2.5)
        for x in cuts:
            d = smax(d, -slash(q, x, .016), .020)
            # The lip that lifts beside each cut.
            r = turn(q - np.array([x, 0, 0]), -34)
            d = smin(d, rolled(r, (-.080, .074, .246), (.090, .076, .260), .015, .010), .034)
        return d

    def opened(p, x):
        """The pale inside of a cut. It ends just below the line of the crust."""
        q = turn(p, yaw)
        return smax(slash(q, x, .000), shape(q) / .7 + .006, .010) + .003 * grain(p, 4)

    def crust_paint(p, n):
        q = turn(p, yaw)
        c = mix((.98, .75, .40), (.89, .55, .21), step(.03, .17, p[..., 2] + .03 * grain(p, 4)))
        c = mix(c, (.76, .39, .13), .6 * step(.36, .54, np.abs(q[..., 0])))
        near = np.min([slash(q, x, 0) for x in cuts], axis=0)
        return mix(c, (.78, .42, .15), .85 * (1 - step(.010, .042, near)))

    parts = [Part(crust, crust_paint, 2900, low=(-.6, -.55, -.03), high=(.6, .55, .38), cells=132)]
    for x in cuts:
        c = turn(np.array([[x, 0, .262]]), -yaw)[0]
        parts.append(Part(lambda p, x=x: opened(p, x),
                          lambda p, n: mix((1, .96, .78), (1, .90, .65), .5 + .5 * grain(p, 6)),
                          320, cells=44, **around(c, .20)))
    return parts


def donut():
    ring, thick = .305, .185

    def torus(p, grow=0):
        out = np.hypot(p[..., 0], p[..., 1]) - ring
        return np.sqrt(out ** 2 + ((p[..., 2] - .160) / .88) ** 2) - thick - grow

    def edge(p):
        a, out = np.arctan2(p[..., 1], p[..., 0]), np.hypot(p[..., 0], p[..., 1]) - ring
        wave = .190 + .036 * np.sin(6 * a + .5) + .022 * np.sin(4 * a + 2)
        return np.where(out > 0, wave, .20 + .012 * np.sin(6 * a))

    def glaze(p):
        return smax(torus(p, .024 + .003 * grain(p, 2)), edge(p) - p[..., 2], .036)

    def dough_paint(p, n):
        c = mix((.93, .62, .27), (1, .82, .49), 1 - np.abs(p[..., 2] - .15) / .10)
        return mix(c, (.86, .52, .20), 1 - step(.0, .07, p[..., 2]))

    def glaze_paint(p, n):
        c = mix(CHOCOLATE, (.52, .285, .175), step(.22, .35, p[..., 2] + .02 * grain(p, 3)))
        return mix(c, (.66, .41, .28), .55 * step(.80, .99, n @ np.array([-.38, .33, .86])))

    parts = [Part(lambda p: torus(p), dough_paint, 900), Part(glaze, glaze_paint, 1900, cells=104)]
    tones = [(1, .60, .68), (1, .86, .40), (.60, .84, .72), (1, .95, .88), (.77, .68, .92)]
    # Angle round the ring, lean from its crest, direction of the piece, colour.
    sprinkles = [(357, .42, 1.0, 0), (41, .05, 2.3, 1), (82, .22, .2, 3), (125, .34, 1.2, 2), (169, -.08, 2.0, 4),
                 (208, .66, .5, 0), (251, .06, 2.6, 3), (306, .52, 1.9, 1)]
    for i, (turned, lean, way, tone) in enumerate(sprinkles):
        a = math.radians(turned)
        size = thick + .032
        out, z = ring + size * math.sin(lean) * .98, .160 + .88 * size * math.cos(lean)
        c = np.array([math.cos(a) * out, math.sin(a) * out, z])
        along, across = np.array([-math.sin(a), math.cos(a), 0]), np.array(
            [math.cos(a) * math.cos(lean), math.sin(a) * math.cos(lean), -.88 * math.sin(lean)])
        end = (along * math.cos(way) + across * math.sin(way)) * .062
        parts.append(Part(lambda p, c=c, end=end, i=i: rolled(p, c - end, c + end, .042, .006 * (-1) ** i),
                          lambda p, n, tone=tone: np.broadcast_to(np.array(tones[tone]), p.shape).copy(),
                          130, cells=27, **around(c, .122)))
    return parts


def berry(p, centre, size):
    """A strawberry: broad shoulders below the leaves, a soft point, small seeds."""
    q = (p - np.asarray(centre)) / size
    lean = q.copy()
    z = q[..., 2]
    lean[..., :2] = q[..., :2] / np.maximum(.55, 1 - .33 * np.clip(-z + .15, 0, 1.2))[..., None]
    return ellipsoid(lean, (0, 0, 0), np.array([.80, .80, 1.0])) * size * .8


def leaves(parts, at, size):
    for i in range(5):
        a = i * 2 * math.pi / 5 + .94
        way = np.array([math.cos(a), math.sin(a), 0])
        c = np.asarray(at) + way * size * .44

        def leaf(p, c=c, a=a):
            q = turn(p - c, math.degrees(a))
            q[..., 2] += .55 * np.maximum(q[..., 0], 0) ** 2 / size
            return ellipsoid(q, (0, 0, 0), np.array([size * .58, size * .22, size * .10]))
        parts.append(Part(leaf, lambda p, n: mix((.38, .56, .20), (.56, .73, .32), step(-.2, .9, n[..., 2])), 60,
                          cells=26, **around(c, size * .75)))


def cake():
    corners = np.array([[-.50, -.20], [.36, -.37], [.36, .37]])

    def outline(p, grow=0):
        """A slice cut from a round cake: two straight sides and the rounded rim."""
        d = np.full(p.shape[:-1], -9.)
        for i, j in ((0, 1), (2, 0)):
            e = corners[j] - corners[i]
            m = np.array([e[1], -e[0]]) / np.linalg.norm(e)
            d = smax(d, (p[..., :2] - corners[i]) @ m, .03)
        tip = np.linalg.norm(p[..., :2] - corners[0], axis=-1) - .93
        return smax(d, tip, .05) - grow

    def layer(low, high, grow, r):
        return lambda p: slab(outline(p, grow), p[..., 2], low, high, r) + .0025 * grain(p, 5)

    def sponge(p, n):
        c = mix((1, .84, .47), (.95, .70, .33), .5 + .5 * grain(p, 9))
        return mix(c, (.83, .50, .20), .55 * (1 - step(.0, .035, np.minimum(p[..., 2], np.abs(p[..., 2] - .32)))))

    def cream(p, n):
        return mix((1, .93, .85), (1, .975, .93), step(-.1, .8, n[..., 2]))

    def icing(p):
        top = slab(outline(p, .012), p[..., 2], .395, .480, .032)
        # The rim of the whole cake is coated down to the plate.
        rim = np.abs(np.linalg.norm(p[..., :2] - corners[0], axis=-1) - .925) - .018
        coat = smax(smax(rim, outline(p, .014), .012), np.abs(p[..., 2] - .23) - .23, .02)
        return smin(top, coat, .03) + .003 * grain(p, 3)

    parts = [Part(layer(.0, .115, 0, .014), sponge, 460), Part(layer(.110, .325, -.010, .016), cream, 460),
             Part(layer(.320, .400, 0, .014), sponge, 420), Part(icing, cream, 950, cells=100)]
    along = (corners[1] - corners[0]) / np.linalg.norm(corners[1] - corners[0])
    out = np.array([along[1], -along[0]])
    for s in (.225, .490, .755):
        c = np.append(corners[0] + along * s - out * .012, .216)

        def half(p, c=c):
            q = p - c
            r = np.stack([q[..., :2] @ along, q[..., :2] @ out, q[..., 2]], -1)
            r[..., 0] /= np.maximum(.45, 1 - .9 * np.clip(r[..., 2] / .100, -.2, 1) * .55)
            return ellipsoid(r, (0, 0, 0), np.array([.108, .034, .088]))

        def half_paint(p, n, c=c):
            q = p - c
            d = np.hypot((q[..., :2] @ along) / .108, q[..., 2] / .088)
            return mix((1, .74, .69), (.92, .24, .23), step(.22, .62, d))
        parts.append(Part(half, half_paint, 260, cells=40, **around(c, .15)))
    dollops = [(-.275, -.130, .088), (.250, .060, .105)]
    for x, y, r in dollops:
        c = np.array([x, y, .48])

        def dollop(p, c=c, r=r):
            q = p - c
            a = np.arctan2(q[..., 1], q[..., 0]) + 5 * q[..., 2] / r * .5
            out = np.hypot(q[..., 0], q[..., 1]) / (1 + .09 * np.sin(6 * a))
            ring = np.stack([out, 0 * out, q[..., 2]], -1)
            d = ellipsoid(ring, (0, 0, .30 * r), np.array([r, 1, .52 * r]))
            return smin(d, ellipsoid(ring, (0, 0, .78 * r), np.array([.56 * r, 1, .56 * r])), .3 * r) * .8
        parts.append(Part(dollop, cream, 260, cells=46, low=c - [.15, .15, .03], high=c + [.15, .15, .20]))
    c, size = np.array([-.010, -.010, .600]), .205
    seeds = []
    for ring_, height, count in ((.735, .30, 9), (.735, -.08, 9), (.585, -.44, 7)):
        for i in range(count):
            a = 2 * math.pi * (i + .3 + .5 * (height < 0) * (height > -.3)) / count
            seeds.append(c + size * np.array([ring_ * math.cos(a), ring_ * math.sin(a), height]))

    def red(p):
        d = berry(p, c, size)
        for s in seeds:
            d = smax(d, .012 - np.linalg.norm(p - s, axis=-1), .010)
        return d

    def red_paint(p, n):
        k = mix((.88, .20, .19), (1, .40, .34), step(-.3, .9, n @ np.array([-.4, -.3, .86])))
        k = mix(k, (1, .72, .62), .5 * step(.55, .95, (p[..., 2] - c[2]) / size))
        near = np.min([np.linalg.norm(p - s, axis=-1) for s in seeds], axis=0)
        return mix(k, (1, .86, .50), .9 * (1 - step(.012, .024, near)))
    parts.append(Part(red, red_paint, 1300, cells=92, **around(c, .24)))
    leaves(parts, c + [0, 0, size * .97], .170)
    return parts


def pudding():
    def lathe(p, points, r):
        q = np.stack([np.hypot(p[..., 0], p[..., 1]), p[..., 2]], -1)
        return np.min([capsule(q, a, b, r) for a, b in zip(points, points[1:])], axis=0)

    def plate(p):
        return lathe(p, [(0, .026), (.29, .026), (.345, .038), (.378, .066)], .023) - .002 * grain(p, 2)

    def custard(p, grow=0):
        z = p[..., 2]
        r = np.hypot(p[..., 0], p[..., 1])
        side = (r - (.318 - .195 * (z - .05))) * .97 - .005 * grain(p, 3)
        return slab(side - grow, z, .045 - grow, .485 + grow, .050)

    def edge(p):
        a = np.arctan2(p[..., 1], p[..., 0])
        return .345 + .046 * np.sin(6 * a + .3) + .026 * np.sin(4 * a + 1.5)

    def caramel(p):
        return smax(custard(p, .024), edge(p) - p[..., 2], .040)

    def cream(p):
        q = p - np.array([.01, .01, .498])
        a = np.arctan2(q[..., 1], q[..., 0])
        r = np.hypot(q[..., 0], q[..., 1]) / (1 + .10 * np.sin(5 * a))
        return smin(ellipsoid(np.stack([r, 0 * r, q[..., 2]], -1), (0, 0, .018), np.array([.150, 1, .052])),
                    ellipsoid(np.stack([r, 0 * r, q[..., 2]], -1), (0, 0, .055), np.array([.098, 1, .050])), .02) * .8

    def white(p, n):
        r = np.hypot(p[..., 0], p[..., 1])
        return mix((1, .985, .94), (.93, .74, .55), .8 * step(.376, .396, r))

    def egg(p, n):
        return mix((1, .85, .46), (1, .92, .60), step(.06, .24, p[..., 2]))

    def brown(p, n):
        c = mix((.54, .22, .07), (.72, .36, .13), step(-.2, .95, n[..., 2]))
        return mix(c, (.95, .66, .36), .5 * step(.86, .99, n @ np.array([-.45, -.25, .857])))

    def cherry(p, n):
        c = mix((.80, .13, .17), (.97, .31, .30), step(-.3, .9, n @ np.array([-.4, -.3, .866])))
        return mix(c, (1, .82, .78), .85 * step(.955, .99, n @ np.array([-.42, -.36, .83])))

    c = np.array([.01, .02, .615])

    def fruit(p):
        d = ellipsoid(p, c, np.array([.106, .102, .096])) + .004 * grain(p, 4)
        return smax(d, -ellipsoid(p, c + [.01, 0, .108], np.array([.052, .052, .036])), .045)

    parts = [Part(plate, white, 1100, cells=110), Part(lambda p: custard(p), egg, 1100),
             Part(caramel, brown, 1500, cells=110),
             Part(cream, lambda p, n: mix((1, .93, .85), (1, .975, .93), step(-.1, .8, n[..., 2])), 520, cells=64,
                  low=(-.2, -.2, .45), high=(.2, .2, .61)),
             Part(fruit, cherry, 380, cells=38, **around(c, .13))]
    curve = [c + v for v in ([.01, 0, .066], [.018, 0, .094], [.042, .0, .118], [.090, 0, .130])]
    parts.append(Part(lambda p: np.min([capsule(p, a, b, .018) for a, b in zip(curve, curve[1:])], axis=0),
                      lambda p, n: mix((.44, .42, .16), (.60, .55, .24), step(.65, .76, p[..., 2])), 170, cells=40,
                      low=c + [-.05, -.05, .04], high=c + [.15, .05, .22]))
    return parts


def cookie():
    chips = [(-.24, .17, .102), (.08, .28, .074), (.30, .07, .094), (.00, -.01, .086), (-.32, -.12, .068), (.18, -.25, .102),
             (-.13, -.30, .080)]

    def rim(p):
        a = np.arctan2(p[..., 1], p[..., 0])
        return np.hypot(p[..., 0], p[..., 1]) - .462 - .017 * np.sin(10 * a + .6) - .010 * np.sin(7 * a + 2)

    def height(x, y):
        return .128 + .030 * (1 - (x * x + y * y) / .21)

    def crack(p):
        a, r = np.arctan2(p[..., 1], p[..., 0]), np.hypot(p[..., 0], p[..., 1])
        lines = [np.abs(np.sin((a - b) / 2)) * 2 * r + .3 * np.maximum(lo - r, 0) + .3 * np.maximum(r - hi, 0) +
                 .010 * np.sin(38 * r + b) for b, lo, hi in ((1.05, .13, .40), (2.95, .14, .40), (5.65, .16, .40))]
        return np.min(lines, axis=0)

    def dough(p):
        z = p[..., 2] - .030 * (1 - (p[..., 0] ** 2 + p[..., 1] ** 2) / .21) * step(.04, .10, p[..., 2])
        d = slab(rim(p), z, 0, .128, .048) - .008 * grain(p, 3.2)
        return d + .020 * np.exp(-(crack(p) / .013) ** 2) * step(.08, .12, p[..., 2])

    def dough_paint(p, n):
        r = np.hypot(p[..., 0], p[..., 1])
        c = mix((1, .82, .47), (.93, .63, .28), step(.24, .46, r + .04 * grain(p, 3)))
        c = mix(c, (.80, .46, .17), .6 * (1 - step(.0, .06, p[..., 2])))
        return mix(c, (.74, .41, .15), .75 * (1 - step(.006, .024, np.abs(crack(p)))) * step(.08, .12, p[..., 2]))

    parts = [Part(dough, dough_paint, 2900, high=(.6, .6, .25), cells=128)]
    for i, (x, y, r) in enumerate(chips):
        c = np.array([x, y, height(x, y) + .004])

        def chip(p, c=c, r=r, i=i):
            q = turn(p - c, i * 47)
            return ellipsoid(q, (0, 0, 0), np.array([r, r * .86, r * .50])) + .007 * grain(p, 5)
        parts.append(Part(chip, lambda p, n: mix(CHOCOLATE, (.56, .32, .20), step(.55, .98, n @ np.array([-.4, .2, .894]))),
                          240, cells=32, **around(c, .13)))
    return parts


MENU = {'Loaf': loaf, 'MilkRoll': cheese, 'Crescent': croissant, 'Melon': melon, 'Baguette': baguette, 'Donut': donut,
        'BerryTart': cake, 'Pudding': pudding, 'Cookie': cookie}
# The crescent keeps the wider footprint it always had on the tray. The pudding is tall for its plate.
WIDER = {'Crescent': .395, 'Baguette': .375, 'Pudding': .308}


def surface(part):
    size = part.high - part.low
    n = np.maximum(8, np.round(size / size.max() * part.cells)).astype(int)
    axes = [np.linspace(part.low[i], part.high[i], n[i]) for i in range(3)]
    points = np.stack(np.meshgrid(*axes, indexing='ij'), -1)
    points, faces, *_ = marching_cubes(part.field(points), 0, spacing=[a[1] - a[0] for a in axes],
                                       gradient_direction='ascent')
    a, b, c = (points[faces[:, i]] for i in range(3))
    if np.einsum('ij,ij->i', a, np.cross(b, c)).sum() < 0:
        faces = faces[:, ::-1]
    return points + part.low, faces


def shade(points, normals, parts):
    """How much of the light around a point its own loaf takes away."""
    dark = np.zeros(len(points))
    for far, weight in ((.022, .34), (.055, .33), (.115, .33)):
        near = np.min([p.field(points + normals * far) for p in parts], axis=0)
        near = np.minimum(near, points[:, 2] + normals[:, 2] * far + .01)
        dark += weight * np.clip(1 - near / far, 0, 1)
    return dark


def sculpt(name, parts):
    pieces = []
    for part in parts:
        points, faces = surface(part)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(points.tolist(), [], faces.tolist())
        piece = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(piece)
        if len(faces) > part.triangles:
            reduce = piece.modifiers.new('Reduce', 'DECIMATE')
            reduce.ratio = part.triangles / len(faces)
            reduce.use_collapse_triangulate = True
            graph = bpy.context.evaluated_depsgraph_get()
            mesh = bpy.data.meshes.new_from_object(piece.evaluated_get(graph))
            piece.modifiers.clear()
            piece.data = mesh
        mesh.shade_smooth()
        count = len(mesh.vertices)
        points, normals = np.empty(count * 3), np.empty(count * 3)
        mesh.vertices.foreach_get('co', points)
        mesh.vertex_normals.foreach_get('vector', normals)
        points, normals = points.reshape(-1, 3), normals.reshape(-1, 3)
        dark = shade(points, normals, parts)[:, None] * np.array([.40, .54, .62])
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
    loaf_ = pieces[0]
    loaf_.name = loaf_.data.name = name
    points = np.empty(len(loaf_.data.vertices) * 3)
    loaf_.data.vertices.foreach_get('co', points)
    points = points.reshape(-1, 3)
    low, high = points.min(0), points.max(0)
    points -= [(low[0] + high[0]) / 2, (low[1] + high[1]) / 2, low[2]]
    points *= WIDER.get(name, WIDTH) / (high - low)[:2].max()
    loaf_.data.vertices.foreach_set('co', points.ravel())
    loaf_.data.update()
    return loaf_


def main(target, only=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=target)
    for name in MENU:
        old = bpy.data.objects.get(name)
        if old:
            old.data.name = old.name = 'old'
            bpy.data.objects.remove(old)
    for name, parts in MENU.items():
        if only and name not in only:
            continue
        piece = sculpt(name, parts())
        piece.data.calc_loop_triangles()
        print(f'{name}: {len(piece.data.loop_triangles)} triangles, ' + ' x '.join(f'{d:.3f}' for d in piece.dimensions))
    return target


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[3:] or None)
    out = sys.argv[2] if len(sys.argv) > 2 else sys.argv[1]
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_yup=True, export_animations=False,
                              export_vertex_color='ACTIVE', export_all_vertex_colors=False)
