#!/usr/bin/env python3
"""
Builds the medical props: Blockbench projects (.bbmodel), painted UV textures and exported item models.

    python scripts/build_props.py

Sources : blockbench_models/medical/<name>.bbmodel + <name>.png   (open in Blockbench, "Java Block/Item")
Game    : assets/tls_body_animations/models/item/<name>.json, textures/item/<name>.png

Every cube face owns its own UV island and is painted by material (woven gauze, webbing, brushed steel,
moulded polymer, foam) with edge wear, seams, printed labels and dirt. Pure stdlib.

Hand convention: -Z points out of the fist along the forearm, +Y is up when the forearm is raised.
"""
import base64
import json
import math
import os
import random
import struct
import uuid
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'blockbench_models/medical')
ASSETS = os.path.join(ROOT, 'src/main/resources/assets/tls_body_animations')
SIZE, DENSITY = 128, 4                          # texture px, texels per model unit
FACES = ('north', 'east', 'south', 'west', 'up', 'down')


# ------------------------------------------------------------------ painting
def mix(a, b, k):
    return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))


def shade(c, k):
    return tuple(max(0, min(255, v * k)) for v in c)


def grain(rng, w, h, step=3):
    """Smooth low-frequency noise in -1..1."""
    gw, gh = w // step + 2, h // step + 2
    g = [[rng.uniform(-1, 1) for _ in range(gw)] for _ in range(gh)]

    def at(x, y):
        fx, fy = x / float(step), y / float(step)
        ix, iy = int(fx), int(fy)
        tx, ty = fx - ix, fy - iy
        a = g[iy][ix] * (1 - tx) + g[iy][ix + 1] * tx
        b = g[iy + 1][ix] * (1 - tx) + g[iy + 1][ix + 1] * tx
        return a * (1 - ty) + b * ty
    return at


def m_gauze(c, x, y, w, h, n, r):
    v = 1.0 + (0.07 if (x + y) % 2 == 0 else -0.06) + (0.05 if x % 4 == 0 else 0)
    if y % 8 == 7:
        v -= 0.12                                # layer edge of the roll
    v += n * 0.08
    col = shade(c, v)
    return mix(col, (104, 78, 58), 0.22 * max(0, n - 0.35))


def m_webbing(c, x, y, w, h, n, r):
    v = 1.0 + (0.11 if (x // 2 + y) % 3 == 0 else -0.05) + n * 0.09
    if min(x, w - 1 - x, y, h - 1 - y) == 1 and (x + y) % 3 != 0 and min(w, h) > 5:
        return shade(c, 1.45)                    # stitching
    return shade(c, v)


def m_steel(c, x, y, w, h, n, r):
    v = 0.92 + 0.10 * math.sin(y * 2.1 + n * 2) + n * 0.09 + 0.16 * (1 - abs(2.0 * x / max(1, w - 1) - 1))
    if r.random() < 0.03:
        v += 0.3                                 # scratches
    col = shade(c, v)
    return mix(col, (92, 66, 48), 0.35 * max(0, n - 0.55))


def m_polymer(c, x, y, w, h, n, r):
    return shade(c, 0.97 + n * 0.07 + (0.05 if r.random() < 0.12 else 0) - 0.10 * (y / float(max(1, h - 1))))


def m_foam(c, x, y, w, h, n, r):
    v = 1.0 + n * 0.10 - (0.16 if r.random() < 0.08 else 0)
    if h > 10 and y % 11 == 5:
        v -= 0.16                                # fold creases
    return shade(c, v)


def m_glass(c, x, y, w, h, n, r):
    k = x / float(max(1, w - 1))
    return mix(shade(c, 0.85 + n * 0.05), (226, 232, 226), 0.55 if 0.18 < k < 0.36 else 0.05)


def m_plain(c, x, y, w, h, n, r):
    return shade(c, 1 + n * 0.06)


MATERIAL = {'gauze': m_gauze, 'webbing': m_webbing, 'steel': m_steel, 'polymer': m_polymer, 'foam': m_foam,
            'glass': m_glass, 'plain': m_plain}

GLYPH = {'T': ('111', '010', '010'), 'L': ('100', '100', '111'), 'S': ('011', '010', '110'), '+': ('010', '111', '010'),
         'I': ('111', '010', '111'), 'M': ('101', '111', '101'), 'E': ('111', '110', '111'), '-': ('000', '111', '000')}


def paint(tex, isl, cube, face, seed):
    x0, y0, w, h = isl
    r = random.Random(seed)
    at = grain(r, w, h)
    c, mat = cube['color'], MATERIAL[cube['mat']]
    light = {'up': 1.10, 'north': 1.0, 'south': 0.96, 'east': 0.93, 'west': 0.93, 'down': 0.76}[face]
    for y in range(h):
        for x in range(w):
            col = mat(c, x, y, w, h, at(x, y), r)
            edge = min(x, y, w - 1 - x, h - 1 - y)
            if edge == 0 and min(w, h) > 3:      # worn highlight on top/left edges, dirt on the others
                col = shade(col, 1.16 if (x == 0 or y == 0) and r.random() < 0.7 else 0.74)
            tex[(x0 + x, y0 + y)] = shade(col, light)
    d = cube.get('decal', {}).get(face)
    if d:
        d(tex, x0, y0, w, h, r)


def put(tex, x, y, c):
    if (x, y) in tex:
        tex[(x, y)] = c


def text(s, col, ox=2, oy=2):
    def f(tex, x0, y0, w, h, r):
        for i, ch in enumerate(s):
            for gy, row in enumerate(GLYPH.get(ch, GLYPH['-'])):
                for gx, on in enumerate(row):
                    if on == '1' and ox + i * 4 + gx < w - 1 and oy + gy < h - 1:
                        put(tex, x0 + ox + i * 4 + gx, y0 + oy + gy, shade(col, r.uniform(0.8, 1.0)))
    return f


def lines(col, step=2, inset=1, frac=0.8):
    def f(tex, x0, y0, w, h, r):
        for y in range(inset + 1, h - inset, step):
            for x in range(inset, int(inset + (w - 2 * inset) * r.uniform(frac * 0.6, frac))):
                if r.random() < 0.85:
                    put(tex, x0 + x, y0 + y, shade(col, r.uniform(0.85, 1.1)))
    return f


def cross(col):
    def f(tex, x0, y0, w, h, r):
        cx, cy = w // 2, h // 2
        for i in range(-3, 4):
            for j in (-1, 0):
                for a, b in ((i, j), (j, i)):
                    if 0 < cx + a < w - 1 and 0 < cy + b < h - 1:
                        put(tex, x0 + cx + a, y0 + cy + b, shade(col, r.uniform(0.75, 1.0)))
    return f


def spiral(dark):
    """End face of a rolled bandage."""
    def f(tex, x0, y0, w, h, r):
        cx, cy = (w - 1) / 2.0, (h - 1) / 2.0
        for y in range(h):
            for x in range(w):
                d = math.hypot(x - cx, y - cy)
                k = (d + math.atan2(y - cy, x - cx) / math.pi * 1.2) % 2.6
                if k < 1.0:
                    put(tex, x0 + x, y0 + y, mix(tex[(x0 + x, y0 + y)], dark, 0.55))
    return f


# ------------------------------------------------------------------ geometry
def cube(name, frm, to, mat, color, rot=None, group='body', decal=None):
    """rot = (axis, angle, origin); angles must be -45, -22.5, 0, 22.5 or 45 (vanilla model rule)."""
    if rot:
        assert rot[0] in 'xyz' and rot[1] in (-45, -22.5, 22.5, 45), name
    assert all(frm[i] < to[i] for i in range(3)), name
    assert all(-16 <= v <= 32 for v in frm + to), name
    return dict(name=name, frm=frm, to=to, mat=mat, color=color, rot=rot, group=group, decal=decal or {})


STEEL, DARK, BLACK = (142, 146, 146), (74, 78, 78), (38, 40, 40)
OLIVE, TAN, GAUZE = (78, 84, 58), (134, 118, 86), (176, 168, 146)
ORANGE, RED, WHITE = (176, 88, 38), (134, 40, 34), (196, 194, 182)


def suture_kit():
    c = []
    for s, x in ((-1, 7.05), (1, 8.35)):
        n = 'l' if s < 0 else 'r'
        a = 8.0
        c += [cube('shaft_' + n, (x, 7.6, 3.6), (x + 0.6, 8.4, 11.4), 'steel', STEEL, group='holder',
                   rot=None),
              cube('jaw_' + n, (x + (0.25 if s < 0 else -0.25), 7.65, -0.6), (x + 0.6 + (0.25 if s < 0 else -0.25), 8.35, 3.0), 'steel', shade(STEEL, 0.9), group='holder'),
              cube('ring_out_' + n, (a + s * 2.3 - 0.3, 7.65, 11.8), (a + s * 2.3 + 0.3, 8.35, 14.6), 'steel', STEEL, group='rings'),
              cube('ring_in_' + n, (a + s * 0.55 - 0.3, 7.65, 11.8), (a + s * 0.55 + 0.3, 8.35, 14.6), 'steel', STEEL, group='rings'),
              cube('ring_top_' + n, (min(a + s * 0.3, a + s * 2.6), 7.65, 11.2), (max(a + s * 0.3, a + s * 2.6), 8.35, 11.8), 'steel', STEEL, group='rings'),
              cube('ring_end_' + n, (min(a + s * 0.5, a + s * 2.4), 7.65, 14.6), (max(a + s * 0.5, a + s * 2.4), 8.35, 15.2), 'steel', STEEL, group='rings')]
    c += [cube('pivot', (6.95, 7.35, 2.7), (9.05, 8.65, 4.1), 'steel', shade(STEEL, 0.82), group='holder'),
          cube('screw', (7.55, 8.65, 3.0), (8.45, 8.95, 3.8), 'steel', DARK, group='holder'),
          cube('ratchet', (7.6, 7.75, 9.3), (8.4, 8.25, 10.1), 'steel', DARK, group='holder')]
    # curved needle held across the jaws: four chords of an arc
    nd = (188, 192, 190)
    c += [cube('needle_1', (7.86, 7.86, -1.0), (10.0, 8.14, -0.72), 'steel', nd, group='needle'),
          cube('needle_2', (10.0, 7.86, -1.0), (11.5, 8.14, -0.72), 'steel', nd, ('y', 45, (10.0, 8, -0.86)), 'needle'),
          cube('needle_3', (6.2, 7.86, -1.0), (7.9, 8.14, -0.72), 'steel', nd, ('y', -22.5, (7.9, 8, -0.86)), 'needle'),
          cube('needle_tip', (11.0, 7.9, -2.9), (11.2, 8.1, -1.9), 'steel', shade(nd, 1.1), None, 'needle')]
    th = (52, 62, 84)
    c += [cube('thread_1', (6.15, 5.4, -0.45), (6.35, 8.0, -0.25), 'plain', th, None, 'thread'),
          cube('thread_2', (6.15, 2.6, -0.45), (6.35, 5.5, -0.25), 'plain', th, ('x', 22.5, (6.25, 5.5, -0.35)), 'thread'),
          cube('thread_3', (6.15, 2.75, -1.9), (6.35, 2.95, 0.9), 'plain', th, ('x', -22.5, (6.25, 2.85, -1.4)), 'thread')]
    return c


def tactical_bandage():
    y, z = 8, 8
    end = {'east': spiral((92, 84, 66)), 'west': spiral((92, 84, 66))}
    c = [cube('roll_a', (4.6, 5.0, 6.2), (11.4, 11.0, 9.8), 'gauze', GAUZE, None, 'roll', end),
         cube('roll_b', (4.6, 6.2, 5.0), (11.4, 9.8, 11.0), 'gauze', GAUZE, None, 'roll', end),
         cube('roll_c', (4.65, 5.1, 6.4), (11.35, 10.9, 9.6), 'gauze', shade(GAUZE, 0.96), ('x', 45, (8, y, z)), 'roll', end),
         cube('roll_d', (4.65, 6.4, 5.1), (11.35, 9.6, 10.9), 'gauze', shade(GAUZE, 0.96), ('x', 45, (8, y, z)), 'roll', end),
         cube('core', (4.2, 7.1, 7.1), (11.8, 8.9, 8.9), 'polymer', (112, 104, 86), None, 'roll'),
         cube('elastic_edge_l', (4.5, 4.9, 6.3), (5.3, 11.1, 9.7), 'webbing', OLIVE, None, 'roll'),
         cube('elastic_edge_r', (10.7, 4.9, 6.3), (11.5, 11.1, 9.7), 'webbing', OLIVE, None, 'roll'),
         cube('pressure_bar', (6.2, 10.9, 6.6), (9.8, 11.6, 9.4), 'polymer', BLACK, None, 'closure', {'up': text('TLS', (150, 150, 140), 1, 3)}),
         cube('bar_lip', (6.0, 11.5, 6.4), (10.0, 11.9, 7.1), 'polymer', shade(BLACK, 1.3), None, 'closure')]
    # loose tail unwinding away from the roll
    c += [cube('tail_1', (4.9, 4.75, 3.2), (11.1, 5.05, 7.4), 'gauze', GAUZE, None, 'tail', {'up': cross(RED)}),
          cube('tail_2', (4.9, 4.75, -0.2), (11.1, 5.05, 3.3), 'gauze', shade(GAUZE, 1.03), ('x', 22.5, (8, 4.9, 3.2)), 'tail'),
          cube('tail_3', (5.0, 3.35, -2.4), (11.0, 3.6, 0.1), 'gauze', GAUZE, ('x', -22.5, (8, 3.5, 0.0)), 'tail')]
    return c


def tourniquet():
    c = []
    r, t, w = 4.3, 0.7, 2.6                      # loop radius, strap thickness, strap width
    x0, x1 = 8 - w / 2, 8 + w / 2
    half = r * math.tan(math.pi / 8) + 0.12
    col = (44, 46, 44)
    c += [cube('strap_top', (x0, 8 + r - t, 8 - half), (x1, 8 + r, 8 + half), 'webbing', col, None, 'strap'),
          cube('strap_bottom', (x0, 8 - r, 8 - half), (x1, 8 - r + t, 8 + half), 'webbing', col, None, 'strap'),
          cube('strap_front', (x0, 8 - half, 8 - r), (x1, 8 + half, 8 - r + t), 'webbing', col, None, 'strap'),
          cube('strap_back', (x0, 8 - half, 8 + r - t), (x1, 8 + half, 8 + r), 'webbing', col, None, 'strap')]
    for i, (f, g) in enumerate((((x0, 8 + r - t, 8 - half), (x1, 8 + r, 8 + half)), ((x0, 8 - r, 8 - half), (x1, 8 - r + t, 8 + half)))):
        for a in (45, -45):
            c.append(cube('strap_diag_%d%s' % (i, 'a' if a > 0 else 'b'), f, g, 'webbing', shade(col, 0.95), ('x', a, (8, 8, 8)), 'strap'))
    top = 8 + r
    c += [cube('base_plate', (x0 - 0.35, top, 5.2), (x1 + 0.35, top + 0.5, 10.8), 'polymer', (58, 60, 56), None, 'windlass'),
          cube('rod', (7.45, top + 1.0, 3.6), (8.55, top + 2.0, 12.4), 'polymer', BLACK, None, 'windlass', {'up': lines((96, 98, 94), 3, 1, 0.95)}),
          cube('rod_tip_front', (7.3, top + 0.85, 3.1), (8.7, top + 2.15, 4.0), 'polymer', shade(BLACK, 1.25), None, 'windlass'),
          cube('rod_tip_back', (7.3, top + 0.85, 12.0), (8.7, top + 2.15, 12.9), 'polymer', shade(BLACK, 1.25), None, 'windlass'),
          cube('rod_slot', (7.1, top + 0.4, 7.2), (8.9, top + 1.7, 8.8), 'webbing', shade(col, 1.2), None, 'windlass'),
          cube('clip_l', (x0 - 0.3, top + 0.5, 9.7), (x0 + 0.35, top + 2.5, 11.3), 'polymer', (62, 64, 60), None, 'clip'),
          cube('clip_r', (x1 - 0.35, top + 0.5, 9.7), (x1 + 0.3, top + 2.5, 11.3), 'polymer', (62, 64, 60), None, 'clip'),
          cube('time_label', (x0 + 0.1, top + 2.5, 9.6), (x1 - 0.1, top + 2.75, 11.4), 'plain', WHITE, None, 'clip', {'up': text('TIME', BLACK, 1, 2)}),
          cube('buckle', (x0 - 0.45, 6.6, 8 - r - 0.55), (x1 + 0.45, 9.4, 8 - r + 0.1), 'polymer', (56, 58, 54), None, 'strap'),
          cube('free_end', (x0 + 0.1, 3.0, 8 - r - 0.35), (x1 - 0.1, 7.2, 8 - r), 'webbing', (118, 40, 34), ('x', -22.5, (8, 7.2, 8 - r - 0.2)), 'strap')]
    return c


def autoinjector():
    label = {'up': text('TLS+', (60, 62, 60), 2, 2), 'east': lines((70, 72, 70), 2, 1), 'west': lines((70, 72, 70), 2, 1), 'down': cross(RED)}
    body = (92, 98, 78)
    c = [cube('body_a', (6.7, 7.05, 3.5), (9.3, 8.95, 12.5), 'polymer', body, None, 'body'),
         cube('body_b', (7.05, 6.7, 3.5), (8.95, 9.3, 12.5), 'polymer', body, None, 'body'),
         cube('body_c', (6.75, 7.1, 3.6), (9.25, 8.9, 12.4), 'polymer', shade(body, 0.95), ('z', 45, (8, 8, 8)), 'body'),
         cube('label', (6.62, 6.98, 6.4), (9.38, 9.38, 10.2), 'plain', WHITE, None, 'body', label),
         cube('window', (7.5, 9.2, 4.2), (8.5, 9.42, 6.1), 'glass', (148, 128, 70), None, 'body'),
         cube('collar', (6.4, 6.4, 2.9), (9.6, 9.6, 3.7), 'polymer', DARK, None, 'nose'),
         cube('nose', (6.9, 6.9, 1.4), (9.1, 9.1, 3.0), 'polymer', ORANGE, None, 'nose'),
         cube('nose_tip', (7.3, 7.3, 0.7), (8.7, 8.7, 1.5), 'polymer', shade(ORANGE, 0.85), None, 'nose'),
         cube('needle', (7.9, 7.9, -1.3), (8.1, 8.1, 0.8), 'steel', (190, 194, 192), None, 'nose'),
         cube('end_ring', (6.5, 6.5, 12.3), (9.5, 9.5, 12.9), 'polymer', DARK, None, 'plunger'),
         cube('plunger', (7.1, 7.1, 12.9), (8.9, 8.9, 14.0), 'polymer', RED, None, 'plunger'),
         cube('pocket_clip', (7.6, 9.45, 8.2), (8.4, 9.75, 13.2), 'steel', shade(STEEL, 0.8), None, 'plunger')]
    for i in range(3):
        c.append(cube('grip_%d' % i, (6.55, 6.55, 10.6 + i * 0.6), (9.45, 9.45, 10.85 + i * 0.6), 'polymer', shade(body, 0.7), None, 'body'))
    return c


def medical_splint():
    foam, core = (150, 84, 44), (120, 124, 124)
    c = [cube('core', (5.4, 7.75, -1.8), (10.6, 8.05, 17.8), 'steel', core, None, 'board'),
         cube('foam_top', (5.0, 8.05, -2.0), (11.0, 8.7, 18.0), 'foam', foam, None, 'board', {'up': text('TLS', (72, 42, 26), 9, 20)}),
         cube('foam_bottom', (5.0, 7.1, -2.0), (11.0, 7.75, 18.0), 'foam', (72, 78, 82), None, 'board'),
         cube('wing_l', (3.2, 7.2, -1.7), (5.1, 8.6, 17.7), 'foam', shade(foam, 0.92), ('z', 45, (5.1, 7.9, 8)), 'board'),
         cube('wing_r', (10.9, 7.2, -1.7), (12.8, 8.6, 17.7), 'foam', shade(foam, 0.92), ('z', -45, (10.9, 7.9, 8)), 'board'),
         cube('end_front', (5.2, 7.3, -2.35), (10.8, 8.5, -1.95), 'webbing', BLACK, None, 'board'),
         cube('end_back', (5.2, 7.3, 17.95), (10.8, 8.5, 18.35), 'webbing', BLACK, None, 'board')]
    for i, z in enumerate((1.6, 12.2)):
        n = str(i + 1)
        c += [cube('strap_%s_under' % n, (4.4, 6.75, z), (11.6, 7.15, z + 2.2), 'webbing', OLIVE, None, 'strap_' + n),
              cube('strap_%s_over' % n, (4.7, 8.65, z), (11.3, 9.05, z + 2.2), 'webbing', OLIVE, None, 'strap_' + n),
              cube('buckle_%s' % n, (6.6, 9.05, z - 0.2), (9.4, 9.75, z + 2.4), 'polymer', BLACK, None, 'strap_' + n),
              cube('buckle_%s_bar' % n, (7.0, 9.7, z + 0.7), (9.0, 10.0, z + 1.5), 'steel', DARK, None, 'strap_' + n),
              cube('tail_%s' % n, (9.4, 9.0, z + 0.3), (13.0, 9.3, z + 1.9), 'webbing', shade(OLIVE, 1.1), ('z', -22.5, (9.4, 9.1, z + 1)), 'strap_' + n)]
    return c


def display(hand_scale, hand_move, gui_scale, gui_rot=(28, 135, 0), gui_move=(0, 0, 0), hand_rot=(0, 0, 0)):
    """The hand transform is what the animations are choreographed for."""
    h = dict(rotation=list(hand_rot), translation=list(hand_move), scale=[hand_scale] * 3)
    fp = dict(rotation=[0, 0, 0], translation=[0, 2.2, 0.5], scale=[hand_scale * 1.05] * 3)
    return {'thirdperson_righthand': h, 'thirdperson_lefthand': h, 'firstperson_righthand': fp, 'firstperson_lefthand': fp,
            'ground': dict(rotation=[0, 0, 90], translation=[0, 2, 0], scale=[hand_scale * 0.9] * 3),
            'gui': dict(rotation=list(gui_rot), translation=list(gui_move), scale=[gui_scale] * 3),
            'fixed': dict(rotation=[-90, 0, 0], translation=[0, 0, -4], scale=[gui_scale * 0.9] * 3)}


PROPS = {
    # name: (cubes, display). hand_move pulls the grip of the tool into the palm.
    'suture_kit': (suture_kit, display(0.42, (0, 0.3, -1.7), 0.95, (38, 130, 0), (0, 0, 0))),
    'tactical_bandage': (tactical_bandage, display(0.55, (0, 0.6, -0.6), 1.15, (24, 128, 0), (0, 0.5, 0))),
    'tourniquet': (tourniquet, display(0.52, (0, -0.4, -1.2), 1.05, (22, 120, 0), (0, -0.8, 0))),
    'autoinjector': (autoinjector, display(0.42, (0, 0.2, 0.2), 1.0, (32, 128, 0), (0, 0, 0))),
    'medical_splint': (medical_splint, display(0.52, (0, 0.5, 1.5), 0.72, (34, 128, 0), (0, 0, 0))),
}


# ------------------------------------------------------------------ packing and export
def face_size(c, f):
    s = [c['to'][i] - c['frm'][i] for i in range(3)]
    a, b = {'north': (0, 1), 'south': (0, 1), 'east': (2, 1), 'west': (2, 1), 'up': (0, 2), 'down': (0, 2)}[f]
    return max(1, int(round(s[a] * DENSITY))), max(1, int(round(s[b] * DENSITY)))


def pack(cubes, density_scale=1.0):
    items = []
    for i, c in enumerate(cubes):
        for f in FACES:
            w, h = face_size(c, f)
            items.append([max(1, int(w * density_scale)), max(1, int(h * density_scale)), i, f])
    items.sort(key=lambda t: (-t[1], -t[0]))
    x = y = row = 0
    out = {}
    for w, h, i, f in items:
        if x + w > SIZE:
            x, y, row = 0, y + row + 1, 0
        if y + h > SIZE:
            return None
        out[(i, f)] = (x, y, w, h)
        x += w + 1
        row = max(row, h)
    return out


def png(tex):
    raw = bytearray()
    for y in range(SIZE):
        raw.append(0)
        for x in range(SIZE):
            c = tex.get((x, y))
            raw += bytes((0, 0, 0, 0)) if c is None else bytes((int(c[0]), int(c[1]), int(c[2]), 255))

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', SIZE, SIZE, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(bytes(raw), 9)) + chunk(b'IEND', b'')


def uid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, 'tls_body_animations/' + '/'.join(map(str, parts))))


def build(name):
    fn, disp = PROPS[name]
    cubes = fn()
    names = [c['name'] for c in cubes]
    assert len(names) == len(set(names)), name
    k, isl = 1.0, None
    while isl is None:
        isl = pack(cubes, k)
        k *= 0.94
    tex = {}
    for i, c in enumerate(cubes):
        for f in FACES:
            paint(tex, isl[(i, f)], c, f, zlib.crc32(('%s/%s/%s' % (name, c['name'], f)).encode()))
    image = png(tex)
    r4 = lambda v: round(v + 0.0, 4)
    elements, bb, groups = [], [], {}
    for i, c in enumerate(cubes):
        gf, bf = {}, {}
        for f in FACES:
            x, y, w, h = isl[(i, f)]
            gf[f] = {'uv': [r4(v * 16.0 / SIZE) for v in (x, y, x + w, y + h)], 'texture': '#0'}
            bf[f] = {'uv': [x, y, x + w, y + h], 'texture': 0}
        frm, to = [r4(v) for v in c['frm']], [r4(v) for v in c['to']]
        e = {'name': c['name'], 'from': frm, 'to': to}
        rot3, origin = [0, 0, 0], [8, 8, 8]
        if c['rot']:
            ax, ang, origin = c['rot'][0], c['rot'][1], [r4(v) for v in c['rot'][2]]
            e['rotation'] = {'angle': ang, 'axis': ax, 'origin': origin}
            rot3['xyz'.index(ax)] = ang
        e['faces'] = gf
        elements.append(e)
        u = uid(name, c['name'])
        bb.append({'name': c['name'], 'box_uv': False, 'rescale': False, 'locked': False, 'render_order': 'default', 'allow_mirror_modeling': True,
                   'from': frm, 'to': to, 'autouv': 0, 'color': len(groups) % 8, 'origin': origin, 'rotation': rot3, 'faces': bf, 'type': 'cube', 'uuid': u})
        groups.setdefault(c['group'], []).append(u)
    model = {'credit': 'Silent Bearing - TLS Body Animations', 'gui_light': 'side', 'texture_size': [SIZE, SIZE],
             'textures': {'0': 'tls_body_animations:item/' + name, 'particle': 'tls_body_animations:item/' + name},
             'elements': elements, 'display': disp}
    project = {'meta': {'format_version': '4.10', 'model_format': 'java_block', 'box_uv': False}, 'name': name, 'parent': '', 'ambientocclusion': True,
               'front_gui_light': False, 'visible_box': [1, 1, 0], 'variable_placeholders': '', 'variable_placeholder_buttons': [],
               'timeline_setups': [], 'unhandled_root_fields': {}, 'resolution': {'width': SIZE, 'height': SIZE}, 'elements': bb,
               'outliner': [{'name': g, 'origin': [8, 8, 8], 'color': 0, 'uuid': uid(name, 'group', g), 'export': True, 'isOpen': True, 'locked': False,
                             'visibility': True, 'autouv': 0, 'children': ch} for g, ch in groups.items()],
               'textures': [{'path': '', 'name': name + '.png', 'folder': 'item', 'namespace': 'tls_body_animations', 'id': '0', 'width': SIZE, 'height': SIZE,
                             'uv_width': SIZE, 'uv_height': SIZE, 'particle': True, 'render_mode': 'default', 'render_sides': 'auto', 'frame_time': 1,
                             'frame_order_type': 'loop', 'visible': True, 'internal': True, 'saved': False, 'uuid': uid(name, 'texture'),
                             'relative_path': name + '.png', 'source': 'data:image/png;base64,' + base64.b64encode(image).decode()}],
               'display': disp}
    for path, data in ((os.path.join(SRC, name + '.bbmodel'), json.dumps(project, indent=1)), (os.path.join(SRC, name + '.png'), image),
                       (os.path.join(ASSETS, 'models/item', name + '.json'), json.dumps(model, indent=1)),
                       (os.path.join(ASSETS, 'textures/item', name + '.png'), image)):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'wb') as fh:
            fh.write(data if isinstance(data, bytes) else data.encode('utf-8'))
    print('%-18s %2d cubes, %3d UV islands, %4.1f texels/unit, %d%% of the sheet painted' % (
        name, len(cubes), len(isl), DENSITY * k / 0.94, 100 * len(tex) / SIZE ** 2))


if __name__ == '__main__':
    for n in PROPS:
        build(n)
