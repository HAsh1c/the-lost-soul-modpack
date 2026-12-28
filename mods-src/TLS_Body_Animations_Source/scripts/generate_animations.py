#!/usr/bin/env python3
"""
Generates every player animation of TLS Body Animations.

    python scripts/generate_animations.py            build + validate
    python scripts/generate_animations.py --check    validate only, write nothing

Output:
    src/main/resources/assets/tls_body_animations/player_animations/*.json   (PlayerAnimator 2.0.4)
    src/main/resources/tls_body_animations/manifest.json                     (timings, sounds, props, layers)

Medical and survival actions are built twice: the normal variant and a "<name>_fp" one with the same
timing, choreographed for the first-person camera (hands higher and further away, torso held back).
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rig import Anim, BONES, EASE, app, inv_app, key_text, mat, mirror, norm, sub, wrap  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_ANIM = os.path.join(ROOT, 'src/main/resources/assets/tls_body_animations/player_animations')
OUT_MANIFEST = os.path.join(ROOT, 'src/main/resources/tls_body_animations/manifest.json')

UPPER = ('head', 'torso', 'rightArm', 'leftArm', 'rightItem', 'leftItem')
FULL = UPPER + ('rightLeg', 'leftLeg', 'body')
BODY_ONLY = ('head', 'torso', 'rightArm', 'leftArm', 'rightLeg', 'leftLeg', 'body')
TAU = 2 * math.pi


def split(drop):
    """Leg angle at which a rigid 12 px leg reaches the floor after losing `drop` px of height."""
    return math.degrees(math.acos(max(-1.0, min(1.0, (12.0 - drop) / 12.0))))


def breath(period, tp=0.8, lift=0.25, phase=0.0):
    def f(t):
        s = math.sin(TAU * (t / float(period) + phase))
        return {'tp': tp * s, 'rs': (0, -lift * s, 0), 'ls': (0, -lift * s, 0), 'hp': -tp * 0.5 * s}
    return f


def tremor(ticks, amp, harmonics=(7, 11, 17)):
    """Uneven tremor that still closes on a loop of `ticks`."""
    a, b, c = harmonics

    def f(t):
        w = TAU * t / float(ticks)
        n1 = math.sin(a * w) + 0.6 * math.sin(b * w + 1.3) + 0.35 * math.sin(c * w + 2.1)
        n2 = math.sin(b * w + 0.4) + 0.6 * math.sin(a * w + 2.2) + 0.35 * math.sin(c * w)
        return n1 * amp / 1.95, n2 * amp / 1.95
    return f


def merge(*fs):
    def f(t):
        out = {}
        for g in fs:
            for k, v in g(t).items():
                if k in out:
                    out[k] = tuple(x + y for x, y in zip(out[k], v)) if isinstance(v, tuple) else out[k] + v
                else:
                    out[k] = v
        return out
    return f


def action(name, ticks, fp, bones=UPPER, **meta):
    return Anim(name + ('_fp' if fp else ''), ticks, fp=fp, bones=bones, layer='action', **meta)


# =====================================================================================
# Module A - medicine
# =====================================================================================
def suture_arm(fp):
    a = action('med_suture_arm_left', 114, fp, prop_r='suture_kit', slow=0.35, cam=46)
    hold = ('m', (0.4, 5.4, -10.4)) if fp else ('t', (0.2, 6.8, -9.4))
    o = -26 if fp else -12                       # needle side: fp keeps the hand below the lens
    t0 = dict(tp=5, pz=0.6) if fp else dict(tp=11)
    a.key(0, lh=('m', (6.2, 11.6, -2.5)), rh=('m', (-6.2, 11.6, -2.5)), look=('la', (7, 0, 2)))
    # anticipation: the wounded arm is pulled in, the needle comes up
    a.key(9, 'oc', lh=hold, rh=('la', (9.4, -62, 7.6)), ty=5, tr=-2, hr=-4, lr=-8, **t0)
    t = 9
    for i in range(3):
        u = 9.8 - i * 0.9
        base = dict(t0)
        a.key(t + 6, 'ios', rh=('la', (u, o - 20, 5.4)), tp=t0['tp'] + 1.5, ty=4, ri=(0, 0, 0), hp=0, hr=-3)
        # puncture: short hard push, shoulders and head jerk from pain
        a.key(t + 9, 'ic', rh=('la', (u, o - 10, 3.7)), tp=t0['tp'] + 3, ri=(-14, 0, 10),
              rs=(0, -0.2, 0), ls=(0, -0.1, 0))
        a.key(t + 11, 'oc', rh=('la', (u, o - 8, 3.9)), tp=t0['tp'] - 1, ls=(0, -1.1, 0.5), rs=(0, -0.9, 0.2),
              hp=-7, hr=5 if i % 2 else -8)
        a.sound(t + 9, 'suture_pierce', 0.45, 1.15 + 0.05 * i)
        if i != 1:
            a.sound(t + 11, 'pain_gasp', 0.5, 0.95 + 0.05 * i)
        # thread is drawn out to the side, elbow leads
        a.key(t + 19, 'ioc', rh=('m', (-7.4, 2.2, -8.8) if fp else (-7.8, 1.6, -8.6)), tp=t0['tp'] + 0.5, ty=-5,
              ls=(0, -0.3, 0), rs=(-0.4, -0.6, 0.6), hp=-2, hr=-2, ri=(10, -18, -22))
        a.sound(t + 13, 'thread_pull', 0.4, 1.0 + 0.06 * i)
        # tension, with a small overshoot
        a.key(t + 23, 'ob', rh=('m', (-8.4, 2.0, -8.2) if fp else (-8.8, 1.2, -7.8)), ty=-7, rs=(-0.8, -0.7, 0.9), hp=0)
        # knot: quick loop over the wound
        a.key(t + 27, 'ios', rh=('la', (u + 0.4, o + 26, 5.2)), ty=2, rs=(0, -0.2, 0), ri=(0, 20, 14), tp=t0['tp'] + 2)
        a.key(t + 30, 'ob', rh=('la', (u, o - 30, 5.8)), ty=0, ri=(0, -8, -6))
        a.sound(t + 29, 'thread_knot', 0.35, 1.2)
        t += 30
    a.key(105, 'oq', rh=('m', (-6.5, 8.5, -7)), lh=('m', (4.5, 8.5, -7.5)), tp=4, ty=0, hp=-6, hr=0, lr=0,
          rs=(0, 0.3, 0), ls=(0, 0.3, 0))          # exhale, shoulders sink
    a.sound(103, 'exhale', 0.45, 0.95)
    a.key(114, 'ios', rh=('m', (-6.2, 11.6, -2.5)), lh=('m', (6.2, 11.6, -2.5)), tp=0, pz=0, tr=0, hp=0,
          rs=(0, 0, 0), ls=(0, 0, 0))
    a.overlay = breath(28, 0.7, 0.2)
    return a


def kneel(drop, front, fp=False, lean=0):
    """Rigid-leg lunge: front foot planted ahead, the other leg folded behind as a support."""
    s = split(drop)
    f, b = (-s, (0, 0)), (s, (0, 0))
    left, right = (f, b) if front == 'l' else (b, f)
    return dict(drop=drop, ll=(left[0], -4, -3), rl=(right[0], 4, 3))


STAND = dict(drop=0.0, rl=(0, 0, 0), ll=(0, 0, 0))
REST_HANDS = dict(rh=('m', (-6.2, 11.6, -2.5)), lh=('m', (6.2, 11.6, -2.5)))


def leg_pose(fp):
    """Wounded LEFT leg forward. In first person the leg is raised more so the wound is in frame."""
    if fp:
        return dict(drop=3.0, ll=(-74, -3, -4), rl=(split(3.0), 4, 3), tp=10, pz=1.6)
    return dict(kneel(5.6, 'l'), tp=36, pz=-1.0)


def suture_leg(fp):
    a = action('med_suture_leg', 124, fp, FULL, prop_r='suture_kit', slow=0.85, cam=64, limb='leg')
    k = leg_pose(fp)
    tp = k['tp']
    a.key(0, look=('ll', (8, 0, 2)), **REST_HANDS, **STAND)
    a.key(5, 'oq', tp=-3, drop=0.4, rs=(0, -0.4, 0), ls=(0, -0.4, 0))                 # anticipation: weight back
    a.key(16, 'ioc', lh=('ll', (7.5, 60, 5.0)), rh=('ll', (8.6, -50, 7.6)), rs=(0, 0, 0), ls=(0, 0, 0), **k)
    a.sound(14, 'cloth_rustle', 0.5, 0.9)
    a.key(23, 'ob', lh=('ll', (7.6, 28, 4.4)), tp=tp + 2, hr=3)                        # pinch the wound edges
    t = 23
    for i in range(3):
        u = 9.0 - i * 0.9
        a.key(t + 6, 'ios', rh=('ll', (u, -24, 5.6)), tp=tp + 2, ri=(0, 0, 0), hp=0, hr=2)
        a.key(t + 9, 'ic', rh=('ll', (u, -12, 4.0)), tp=tp + 4, ri=(-14, 0, 10))
        a.key(t + 11, 'oc', rh=('ll', (u, -10, 4.2)), tp=tp - 1, rs=(0, -0.9, 0.3), ls=(0, -1.0, 0.3), hp=-9,
              hr=-7 if i % 2 else 7)
        a.sound(t + 9, 'suture_pierce', 0.45, 1.1 + 0.05 * i)
        if i != 1:
            a.sound(t + 11, 'pain_gasp', 0.55, 0.9 + 0.05 * i)
        a.key(t + 18, 'ioc', rh=('m', (-7.0, 8.2, -10.0) if fp else (-7.6, 9.4, -12.0)), ty=-7, tp=tp - 1, hp=-2, hr=0,
              rs=(-0.4, -0.5, 0.4), ls=(0, -0.2, 0), ri=(8, -18, -24))
        a.sound(t + 12, 'thread_pull', 0.4, 0.95 + 0.06 * i)
        a.key(t + 22, 'ob', rh=('m', (-8.0, 7.8, -9.4) if fp else (-8.6, 8.8, -11.4)), ty=-9)
        a.key(t + 27, 'ios', rh=('ll', (u, 18, 6.6)), ty=0, tp=tp + 2, rs=(0, 0, 0), ri=(0, 16, 12))
        a.sound(t + 26, 'thread_knot', 0.35, 1.15)
        t += 27
    a.key(110, 'oq', rh=('ll', (8.5, -40, 6.0)), hp=-14, tp=tp - 6, rs=(0, 0.4, 0), ls=(0, 0.4, 0))   # breathe out
    a.sound(107, 'exhale', 0.5, 0.9)
    a.key(118, 'ioc', tp=6, hp=0, pz=0, **dict(REST_HANDS, drop=0.8, ll=(-14, 0, 0), rl=(12, 0, 0)))
    a.key(124, 'ob', tp=0, rs=(0, 0, 0), ls=(0, 0, 0), hr=0, ty=0, **STAND)
    a.overlay = breath(26, 0.8, 0.22)
    return a


def suture_torso(fp):
    a = action('med_suture_torso', 112, fp, prop_r='suture_kit', slow=0.45, cam=56)
    y = 5.6 if fp else 8.8
    z = -9.2 if fp else -6.4
    tp = 9 if fp else 23
    pz = 1.4 if fp else 0
    a.key(0, look=('t', (1.0, y + 1, z + 2)), **REST_HANDS)
    a.key(10, 'oc', tp=tp, pz=pz, ty=3, lh=('t', (3.4, y - 0.6, z)), rh=('t', (-5.6, y - 2.4, z - 1.4)),
          rr=14, lr=-16, rs=(-0.6, -0.5, 0), ls=(0.6, -0.5, 0))          # hunched, elbows out
    a.sound(6, 'cloth_rustle', 0.45, 1.0)
    t = 10
    for i in range(3):
        x = 1.6 - i * 1.0
        a.key(t + 6, 'ios', rh=('t', (x - 2.2, y - 0.6, z - 0.8)), lh=('t', (3.0 - i * 0.6, y + 0.3, z + 0.3)),
              tp=tp + 1, hp=0, hr=0, ri=(0, 0, 0))
        a.key(t + 9, 'ic', rh=('t', (x - 1.2, y + 0.2, z + 1.2)), tp=tp + 3, ri=(-16, 0, 8))
        a.key(t + 11, 'oc', tp=tp + 6, hp=-12, hr=-6 if i % 2 else 6, rs=(-0.6, -1.4, 0.3), ls=(0.6, -1.4, 0.3))
        a.sound(t + 9, 'suture_pierce', 0.45, 1.05 + 0.05 * i)
        a.sound(t + 11, 'pain_gasp', 0.55, 0.88 + 0.05 * i)
        a.key(t + 19, 'ioc', rh=('t', (-7.6, y - 3.4, z - 0.4)), tp=tp - 1, ty=-6, hp=-2, hr=0,
              rs=(-0.9, -0.8, 0.5), ls=(0.6, -0.5, 0), ri=(8, -16, -22))
        a.sound(t + 13, 'thread_pull', 0.4, 0.98 + 0.05 * i)
        a.key(t + 23, 'ob', rh=('t', (-8.6, y - 3.8, z + 0.2)), ty=-8)
        a.key(t + 29, 'ios', rh=('t', (x - 1.8, y - 0.8, z - 0.6)), ty=2, tp=tp + 1, rs=(-0.6, -0.5, 0), ri=(0, 14, 10))
        a.sound(t + 28, 'thread_knot', 0.35, 1.2)
        t += 29
    a.key(103, 'oq', tp=max(3, tp - 14), hp=-10, rh=('t', (-3.4, y + 0.8, z + 0.6)), lh=('t', (3.4, y + 0.8, z + 0.6)),
          rs=(0, 0.4, 0), ls=(0, 0.4, 0), rr=6, lr=-6)
    a.sound(100, 'exhale', 0.5, 0.9)
    a.key(112, 'ios', tp=0, pz=0, ty=0, hp=0, rr=0, lr=0, rs=(0, 0, 0), ls=(0, 0, 0), **REST_HANDS)
    # broken breathing: a long pull in and two short ones
    a.overlay = lambda t: {'tp': 1.1 * math.sin(TAU * t / 22) + 0.6 * math.sin(TAU * t / 9 + 1),
                           'rs': (0, -0.3 * math.sin(TAU * t / 22), 0), 'ls': (0, -0.3 * math.sin(TAU * t / 22), 0)}
    return a


def wrap_keys(a, t0, turns, per, pos, extra, sound='bandage_wrap'):
    """Circular winding: pos(angle_deg, turn_fraction) -> channel dict. Tension pulse once per turn."""
    n = 6
    for i in range(turns):
        for j in range(1, n + 1):
            k = (i * n + j) / float(turns * n)
            ang = 360.0 * j / n
            ch = dict(pos(ang, k))
            pull = max(0.0, math.sin(math.radians(ang)))     # strongest while the hand moves outwards
            for c, v in extra(pull, k).items():
                ch[c] = v
            a.key(t0 + i * per + int(round(per * j / float(n))), 'lin', **ch)
        a.sound(t0 + i * per + per // 3, sound, 0.5, 0.92 + 0.07 * i)
    return t0 + turns * per


def bandage_arm(fp):
    a = action('med_bandage_arm_left', 88, fp, prop_r='tactical_bandage', slow=0.25, cam=46)
    hold = ('m', (0.6, 5.4, -10.4)) if fp else ('t', (0.6, 6.6, -9.6))
    tp = 5 if fp else 10
    a.key(0, look=('la', (7, 0, 2)), **REST_HANDS)
    a.key(8, 'oc', lh=hold, rh=('la', (10.2, -50, 6.4)), tp=tp, pz=0.6 if fp else 0, ty=4, lr=-6, hr=-3)
    a.sound(5, 'bandage_tear', 0.45, 1.05)
    a.key(12, 'ios', rh=('la', (10.2, -14, 4.6)), tp=tp + 1)

    def pos(ang, k):
        # the roll goes over the forearm, down the outside, under it and back up; radius breathes
        s, c = math.sin(math.radians(ang)), math.cos(math.radians(ang))
        return dict(rh=('la', (10.2 - 2.6 * k, -14 - 42 * (1 - c) - 24 * s, 4.6 + 0.8 * (1 - c) + 0.7 * max(0, s))),
                    ri=(18 * s, 0, -26 * s))

    def ex(p, k):
        return dict(ty=4 - 6 * p, tp=tp + 1 - 1.5 * p, rs=(-0.6 * p, -0.5 * p, 0.7 * p), ls=(0, -0.3 * p, -0.4 * p),
                    hr=-3 + 3 * p)
    end = wrap_keys(a, 12, 4, 13, pos, ex)
    a.key(end + 4, 'oc', rh=('m', (-7.6, 3.0, -8.6) if fp else (-8.0, 2.8, -8.2)), ty=-5, rs=(-0.8, -0.6, 0.6))   # final pull
    a.sound(end + 2, 'strap_tighten', 0.45, 1.15)
    a.key(end + 9, 'ios', rh=('la', (8.0, -40, 4.4)), ty=3, rs=(0, 0, 0), hp=3)             # tuck the end in
    a.key(end + 12, 'ob', rh=('la', (7.6, -30, 3.8)), tp=tp + 2, ls=(0, -0.4, 0))
    a.sound(end + 11, 'cloth_rustle', 0.4, 1.2)
    a.key(88, 'ios', tp=0, pz=0, ty=0, hp=0, hr=0, lr=0, ls=(0, 0, 0), ri=(0, 0, 0), **REST_HANDS)
    a.overlay = breath(30, 0.6, 0.18)
    return a


def bandage_leg(fp):
    a = action('med_bandage_leg', 98, fp, FULL, prop_r='tactical_bandage', slow=0.85, cam=64, limb='leg')
    k = leg_pose(fp)
    tp = k['tp']
    a.key(0, look=('ll', (8, 0, 2)), **REST_HANDS, **STAND)
    a.key(5, 'oq', tp=-3, drop=0.4, rs=(0, -0.3, 0), ls=(0, -0.3, 0))
    a.key(15, 'ioc', rh=('ll', (9.4, -30, 6.0)), lh=('ll', (6.6, 55, 5.4)), rs=(0, 0, 0), ls=(0, 0, 0), **k)
    a.sound(12, 'bandage_tear', 0.45, 0.95)

    def pos(ang, q):
        # hands work in antiphase and pass the roll to each other above and below the leg
        c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        u = 9.4 - 3.2 * q
        return dict(rh=('ll', (u, -48 + 34 * c, 5.6 + 1.3 * max(0, s))),
                    lh=('ll', (u - 0.6, 48 + 34 * c, 5.6 + 1.3 * max(0, -s))), ri=(14 * s, 0, -20 * s))

    def ex(p, q):
        return dict(ty=-6 * p + 2, tp=tp + 2 - 3 * p, rs=(-0.4 * p, -0.6 * p, 0.5 * p), hr=4 * p - 2, bx=0.25 * p)
    end = wrap_keys(a, 15, 4, 14, pos, ex)
    a.key(end + 5, 'ios', rh=('m', (-7.4, 8.6, -10.2) if fp else (-7.8, 9.8, -12.2)), ty=-7, rs=(-0.6, -0.6, 0.4))
    a.sound(end + 2, 'strap_tighten', 0.5, 1.0)
    a.key(end + 10, 'ioq', rh=('ll', (6.6, -22, 4.6)), lh=('ll', (6.4, 40, 4.8)), ty=0, tp=tp + 4, rs=(0, 0, 0), hr=0, bx=0)
    a.sound(end + 8, 'cloth_rustle', 0.4, 1.1)
    a.key(end + 13, 'ios', tp=tp - 3, hp=-6)
    a.key(92, 'ioc', tp=5, hp=0, pz=0, **dict(REST_HANDS, drop=0.8, ll=(-12, 0, 0), rl=(11, 0, 0)))
    a.key(98, 'ob', tp=0, ty=0, ri=(0, 0, 0), **STAND)
    a.overlay = breath(28, 0.7, 0.2)
    return a


def bandage_torso(fp):
    a = action('med_bandage_torso', 92, fp, prop_r='tactical_bandage', slow=0.4, cam=44, view_min=0.6)
    y = 5.0 if fp else 7.2
    out = 8.6 if fp else 6.6
    tp = 5 if fp else 8
    a.key(0, look=('t', (0, y + 2, -6)), **REST_HANDS)
    a.key(9, 'oc', rh=('t', (-1.5, y, -out)), lh=('t', (2.6, y + 0.6, -out)), tp=tp, pz=0.8 if fp else 0, rr=10, lr=-10)
    a.sound(6, 'bandage_tear', 0.45, 1.0)

    def pos(ang, k):
        # front -> right flank -> behind the back (other hand takes over) -> left flank -> front
        w = math.radians(ang)
        yy = y - 1.2 + 2.6 * k
        rf = 0.5 - 0.5 * math.cos(w)                 # 0 at the front, 1 behind the back
        rx, rz = -1.5 - 6.7 * math.sin(math.pi * min(1, rf * 1.02) / 1.35), -out + (3.4 if fp else out + 1.6) * rf
        lx, lz = 1.8 + 6.4 * math.sin(math.pi * min(1, rf * 1.02) / 1.35), -out + (3.4 if fp else out + 1.6) * rf
        return dict(rh=('t', (rx, yy, rz)), lh=('t', (lx, yy + 0.5, lz)))

    def ex(p, k):
        return dict(tp=tp - 4 * p, rs=(-0.6 * p, -0.7 * p, 0.8 * p), ls=(0.6 * p, -0.7 * p, 0.8 * p), hp=-3 * p)
    n, per = 3, 20
    for i in range(n):
        for j in range(1, 9):
            ang, k = 45.0 * j, (i * 8 + j) / float(n * 8)
            p = max(0.0, -math.cos(math.radians(ang)))
            ch = dict(pos(ang, k), **ex(p, k))
            ch['ty'] = 13 * math.sin(math.radians(ang)) * (1 if i % 2 == 0 else -1)      # trunk turns with the roll
            a.key(9 + i * per + int(round(per * j / 8.0)), 'lin', **ch)
        a.sound(9 + i * per + 7, 'bandage_wrap', 0.5, 0.9 + 0.06 * i)
    a.key(74, 'oc', rh=('t', (-6.4, y + 0.6, -out + 1.4)), lh=('t', (3.6, y + 1.2, -out + 1.2)), ty=-5, tp=tp + 2)
    a.sound(72, 'strap_tighten', 0.5, 1.0)
    a.key(80, 'ob', rh=('t', (0.2, y + 1.4, -out + 1.6)), ty=0, tp=tp + 3, hp=3)
    a.sound(79, 'cloth_rustle', 0.4, 1.1)
    a.key(92, 'ios', tp=0, pz=0, hp=0, rr=0, lr=0, rs=(0, 0, 0), ls=(0, 0, 0), **REST_HANDS)
    a.overlay = breath(26, 0.8, 0.22)
    return a


def bandage_head(fp):
    a = action('med_bandage_head', 88, fp, prop_r='tactical_bandage', slow=0.3, cam=4, view_min=0.45)
    # first person: hands circle wide around the camera and stay in front of the ears
    r = 9.6 if fp else 7.4
    y = -2.2 if fp else -5.4
    amax = 66.0 if fp else 118.0
    a.key(0, hp=0, **REST_HANDS)

    def at(side, ang):
        w = math.radians(ang)
        return ('m' if fp else 'h', (side * (r * math.sin(w) + 0.6), y, -r * math.cos(w)))
    a.key(10, 'oc', rh=at(-1, 18), lh=at(1, 14), hp=9, tp=3, rr=12, lr=-12, rs=(0, -0.8, 0), ls=(0, -0.8, 0))
    a.sound(7, 'bandage_tear', 0.4, 1.1)
    n, per = 3, 18
    for i in range(n):
        for j in range(1, 7):
            w = TAU * j / 6
            f = 0.5 - 0.5 * math.cos(w)
            s = math.sin(w)
            a.key(10 + i * per + 3 * j, 'lin', rh=at(-1, 18 + (amax - 18) * f), lh=at(1, 14 + (amax - 14) * f),
                  hy=7 * s * (1 if i % 2 == 0 else -1), hr=4 * s, hp=9 + 5 * f, tp=3 + 2 * f,
                  rs=(0, -0.8 - 0.8 * f, 0.6 * f), ls=(0, -0.8 - 0.8 * f, 0.6 * f))
        a.sound(10 + i * per + 6, 'bandage_wrap', 0.45, 1.0 + 0.06 * i)
    a.key(69, 'oc', rh=at(-1, 62), lh=at(1, 30), hr=-6, hy=4)
    a.sound(67, 'strap_tighten', 0.4, 1.2)
    a.key(75, 'ob', rh=at(-1, 40), lh=at(1, 34), hr=0, hy=0, hp=6)
    a.key(88, 'ios', hp=0, tp=0, rr=0, lr=0, rs=(0, 0, 0), ls=(0, 0, 0), **REST_HANDS)
    a.overlay = breath(28, 0.6, 0.18)
    return a


def windlass(a, t0, turns, hand, extra):
    """Twisting the windlass: every half turn costs visible effort."""
    t = t0
    for i in range(turns):
        e = (i + 1) / float(turns)
        a.key(t + 3, 'oq', **dict(hand(90), **extra(0.35 + 0.4 * e)))
        a.key(t + 6, 'ic', **dict(hand(180), **extra(0.6 + 0.4 * e)))
        a.key(t + 8, 'ios', **dict(hand(290), **extra(0.3 * e)))
        a.sound(t + 5, 'ratchet', 0.5, 0.85 + 0.08 * i)
        t += 8
    return t


def tourniquet_arm(fp):
    a = action('med_tourniquet_arm', 74, fp, prop_r='tourniquet', slow=0.35, cam=46)
    hold = ('m', (2.2, 6.0, -10.4)) if fp else ('t', (2.6, 7.4, -9.4))
    tp = 4 if fp else 7
    a.key(0, look=('la', (4, 0, 2)), **REST_HANDS)
    a.key(6, 'oc', lh=hold, rh=('la', (10.4, -40, 5.6)), tp=tp, ty=6)
    a.key(12, 'ic', rh=('la', (7.0, -46, 4.8)), tp=tp + 2, ty=9, hr=-4)                    # slip it over the arm
    a.sound(11, 'strap_slide', 0.5, 1.1)
    a.key(16, 'os', rh=('la', (6.8, -30, 4.6)))
    a.key(21, 'oc', rh=('m', (-7.6, 3.0, -8.4)), ty=-9, tp=tp - 2, rs=(-1.0, -0.8, 0.8), ls=(0, -0.6, -0.4), hr=6)   # yank
    a.sound(18, 'strap_tighten', 0.65, 0.95)
    a.key(24, 'ob', rh=('m', (-8.6, 2.8, -7.8)), ty=-11)
    a.key(30, 'ios', rh=('la', (6.8, -44, 5.0)), ty=5, tp=tp + 2, rs=(0, 0, 0), ls=(0, 0, 0), hr=-3)

    def hand(ang):
        w = math.radians(ang)
        return dict(rh=('la', (6.8 + 1.3 * math.sin(w), -44 + 15 * math.cos(w), 5.0 - 0.4 * math.sin(w))),
                    ri=(0, wrap(-ang), 0))

    def ex(e):
        return dict(tp=tp + 2 + 5 * e, rs=(0, -1.5 * e, 0.3 * e), ls=(0, -1.6 * e, 0), hr=-3 - 9 * e, hp=6 * e, ty=5 - 4 * e)
    end = windlass(a, 30, 3, hand, ex)
    a.sound(end - 6, 'pain_gasp', 0.6, 0.85)
    a.key(end + 4, 'ob', rh=('la', (7.6, -30, 4.4)), ri=(0, 0, 0), **ex(0.15))               # lock the rod in its clip
    a.sound(end + 3, 'buckle', 0.55, 1.2)
    a.key(end + 9, 'oq', rh=('la', (8.0, -44, 6.0)), tp=tp - 1, hr=0, hp=-6, rs=(0, 0.4, 0), ls=(0, 0.4, 0))
    a.sound(end + 7, 'exhale', 0.45, 0.95)
    a.key(74, 'ios', tp=0, ty=0, hp=0, rs=(0, 0, 0), ls=(0, 0, 0), **REST_HANDS)
    return a


def tourniquet_leg(fp):
    a = action('med_tourniquet_leg', 86, fp, FULL, prop_r='tourniquet', slow=0.85, cam=64, limb='leg')
    k = leg_pose(fp)
    tp = k['tp']
    a.key(0, look=('ll', (6, 0, 2)), **REST_HANDS, **STAND)
    a.key(4, 'oq', tp=-3, drop=0.4)
    a.key(12, 'ioc', rh=('ll', (9.6, -24, 5.6)), lh=('ll', (9.0, 34, 5.6)), **k)
    a.key(18, 'ic', rh=('ll', (6.2, -34, 5.0)), lh=('ll', (6.0, 44, 5.0)), tp=tp + 3)      # pulled up the thigh
    a.sound(16, 'strap_slide', 0.55, 0.95)
    a.key(23, 'oc', rh=('m', (-7.8, 7.4, -9.4) if fp else (-8.2, 8.6, -11.4)), ty=-9, tp=tp - 5, rs=(-0.8, -0.9, 0.6), hr=5, bx=-0.4)
    a.sound(20, 'strap_tighten', 0.7, 0.85)
    a.key(26, 'ob', rh=('m', (-8.8, 7.0, -8.8) if fp else (-9.2, 8.0, -10.8)), ty=-11)
    a.key(33, 'ios', rh=('ll', (6.4, -16, 5.4)), lh=('ll', (5.4, 50, 5.0)), ty=2, tp=tp + 2, rs=(0, 0, 0), hr=0, bx=0)

    def hand(ang):
        w = math.radians(ang)
        return dict(rh=('ll', (6.4 + 1.3 * math.sin(w), -14 + 13 * math.cos(w), 5.4 - 0.5 * math.sin(w))), ri=(0, wrap(-ang), 0))

    def ex(e):
        return dict(tp=tp + 2 + 5 * e, rs=(0, -1.4 * e, 0.3 * e), ls=(0, -1.2 * e, 0.2 * e), hr=-8 * e, hp=4 * e,
                    drop=k['drop'] + 0.35 * e)
    end = windlass(a, 33, 3, hand, ex)
    a.sound(end - 6, 'pain_gasp', 0.65, 0.8)
    a.key(end + 4, 'ob', rh=('ll', (7.0, 6, 4.8)), ri=(0, 0, 0), **ex(0.1))
    a.sound(end + 3, 'buckle', 0.6, 1.1)
    a.key(end + 10, 'oq', hp=-10, tp=tp - 5, rs=(0, 0.4, 0), ls=(0, 0.4, 0), hr=0, drop=k['drop'])
    a.sound(end + 8, 'exhale', 0.5, 0.9)
    a.key(80, 'ioc', tp=6, hp=0, pz=0, **dict(REST_HANDS, drop=0.8, ll=(-13, 0, 0), rl=(11, 0, 0)))
    a.key(86, 'ob', tp=0, ty=0, rs=(0, 0, 0), ls=(0, 0, 0), **STAND)
    return a


def inject_thigh(fp):
    a = action('med_inject_thigh', 54, fp, prop_r='autoinjector', slow=0.3, cam=52)
    chest_r = ('m', (-1.8, 3.6, -10.4)) if fp else ('t', (-1.6, 6.0, -8.6))
    chest_l = ('m', (1.2, 3.0, -10.2)) if fp else ('t', (1.4, 5.6, -8.4))
    # outer front of the right thigh; legs stay free, so the target sits in torso space
    thigh = ('m', (-4.6, 11.2, -8.6)) if fp else ('m', (-3.4, 14.0, -6.2))
    ready = ('m', (-6.4, 8.0, -9.2)) if fp else ('m', (-6.6, 8.6, -8.2))
    tp = 5 if fp else 13
    a.key(0, look=('m', (-2, 8, -8)), **REST_HANDS)
    a.key(7, 'oc', rh=chest_r, lh=chest_l, tp=3, look=('m', (0, 6, -9)))
    a.key(10, 'ios', lh=('m', (0.4, 3.0, -10.4)) if fp else ('t', (0.8, 5.6, -8.6)))
    a.key(13, 'ic', lh=('m', (6.4, 1.6, -9.0)) if fp else ('t', (6.4, 4.0, -7.6)), ty=4, hr=3)      # cap off
    a.sound(12, 'cap_pop', 0.5, 1.5)
    a.key(19, 'ios', rh=ready, lh=('m', (6.4, 9.0, -5.0)), tp=2, ty=-3, hr=0, rs=(0, -0.8, 0.4), ri=(-60, 0, 0),
          look=('m', (-3, 13, -6)))                                                                  # wind-up
    a.key(22, 'ic', rh=thigh, tp=tp, ty=-6, rs=(0, 0.6, 0), hr=-5, hp=4, ri=(-88, 0, 0))             # jab
    a.sound(22, 'injector_click', 0.75, 1.25)
    a.sound(23, 'injector_hiss', 0.3, 1.7)
    a.key(24, 'oc', tp=tp + 3, rs=(0, -0.6, 0), ls=(0, -1.2, 0), hp=-5, hr=-9)
    a.sound(24, 'pain_gasp', 0.5, 1.0)
    a.key(46 - 4, 'ios', tp=tp + 1, rs=(0, -0.2, 0), ls=(0, -0.6, 0), hp=2, hr=-4)                   # hold ~1 s
    a.key(45, 'oc', rh=ready, tp=tp - 5, rs=(0, 0, 0), ls=(0, 0.4, 0), hp=-4, hr=0, ty=-1)
    a.sound(46, 'exhale', 0.5, 0.95)
    a.key(54, 'ios', tp=0, ty=0, hp=0, rs=(0, 0, 0), ls=(0, 0, 0), ri=(0, 0, 0), **REST_HANDS)
    s = tremor(54, 1.0)
    a.overlay = lambda t: ({'rs': (0, 0.12 * s(t)[0], 0.1 * s(t)[1]), 'hr': 0.7 * s(t)[1]} if 24 <= t <= 42 else {})
    return a


def inject_arm(fp):
    a = action('med_inject_arm', 54, fp, prop_r='autoinjector', slow=0.25, cam=36)
    chest_r = ('m', (-1.8, 3.4, -10.4)) if fp else ('t', (-1.6, 5.6, -8.6))
    chest_l = ('m', (1.2, 2.8, -10.2)) if fp else ('t', (1.4, 5.2, -8.4))
    spot = ('la', (7.6, -64, 5.6)) if fp else ('la', (4.6, -72, 6.2))                           # left deltoid, inner-front side
    ready = ('m', (-3.6, 1.6, -9.8)) if fp else ('m', (-3.4, 2.0, -9.6))
    arm = ('m', (3.4, 6.4, -9.8)) if fp else ('m', (5.6, 10.8, -5.4))
    a.key(0, look=('m', (0, 8, -8)), **REST_HANDS)
    a.key(7, 'oc', rh=chest_r, lh=chest_l, tp=3, look=('m', (0, 5, -9)))
    a.key(10, 'ios', lh=('m', (0.4, 2.8, -10.4)) if fp else ('t', (0.8, 5.2, -8.6)))
    a.key(13, 'ic', lh=('m', (6.4, 2.4, -9.0)) if fp else ('t', (6.4, 4.0, -7.6)), ty=4, hr=3)
    a.sound(12, 'cap_pop', 0.5, 1.5)
    a.key(18, 'ios', rh=ready, lh=arm, ty=-9, hr=4, look=('la', (4, 0, 2)), ls=(-0.4, -0.5, -0.8), ri=(0, 0, 0))
    a.key(22, 'ioq', rh=spot, ty=-13, tp=5, rs=(0.8, 0, -0.8), hr=-3, ri=(-8, 0, 0))
    a.sound(22, 'injector_click', 0.75, 1.3)
    a.sound(23, 'injector_hiss', 0.3, 1.7)
    a.key(24, 'oc', ls=(-0.4, -1.5, -0.4), hr=-9, hp=-5, tp=7)
    a.sound(24, 'pain_gasp', 0.5, 1.05)
    a.key(42, 'ios', ls=(-0.4, -0.8, -0.6), hr=-4, hp=0, tp=5)
    a.key(46, 'ios', rh=ready, ls=(0, 0.3, 0), rs=(0, 0.2, 0), hr=0, hp=-4, ty=-3, tp=1)
    a.sound(46, 'exhale', 0.5, 1.0)
    a.key(54, 'ios', tp=0, ty=0, hp=0, rs=(0, 0, 0), ls=(0, 0, 0), ri=(0, 0, 0), **REST_HANDS)
    return a


def splint_leg(fp):
    a = action('med_splint_leg', 112, fp, FULL, prop_r='medical_splint', slow=0.9, cam=64, limb='leg')
    k = leg_pose(fp)
    tp = k['tp']
    a.key(0, look=('ll', (8, 0, 2)), **REST_HANDS, **STAND)
    a.key(5, 'oq', tp=-3, drop=0.4)
    a.key(16, 'ioc', rh=('ll', (9.4, -56, 6.0)), lh=('ll', (6.0, 56, 5.2)), **k)
    a.key(24, 'ios', lh=('ll', (9.0, 50, 4.6)), rh=('ll', (6.0, -50, 5.0)), tp=tp + 3)       # feel the limb
    a.key(33, 'ioq', ll=(k['ll'][0], 2, 1), tp=tp - 2, lh=('ll', (9.6, 50, 4.8)), rs=(0, -1.0, 0.4), ls=(0, -1.2, 0.4), hp=-8, hr=8)
    a.sound(29, 'splint_creak', 0.5, 0.8)
    a.sound(31, 'pain_gasp', 0.7, 0.78)                                                       # careful alignment hurts
    a.key(38, 'oq', rs=(0, 0, 0), ls=(0, 0, 0), hp=0, hr=0, tp=tp + 1)
    a.key(46, 'ob', rh=('ll', (7.6, -58, 4.6)), lh=('ll', (7.0, 58, 4.8)), tp=tp + 3)          # splint against the leg
    a.sound(45, 'splint_place', 0.5, 0.9)
    t = 46
    for i, u in enumerate((9.6, 6.0)):
        a.key(t + 5, 'ios', rh=('ll', (u, 6, 5.2)), lh=('ll', (u - 0.8, 40, 5.0)), ty=3, tp=tp + 2)
        a.key(t + 11, 'ios', rh=('ll', (u, -78, 5.4)), ty=0)
        a.sound(t + 8, 'strap_slide', 0.45, 1.0 + 0.1 * i)
        a.key(t + 16, 'ios', rh=('m', (-7.4, 8.4, -10.0) if fp else (-8.0, 9.4, -11.8)), ty=-8, tp=tp - 3, rs=(-0.6, -0.8, 0.5), hr=4)
        a.sound(t + 14, 'strap_tighten', 0.6, 0.9 + 0.08 * i)
        a.key(t + 19, 'ob', rh=('m', (-8.2, 8.0, -9.4) if fp else (-8.8, 9.0, -11.2)), ty=-10)
        a.key(t + 24, 'ioq', rh=('ll', (u, -14, 4.8)), ty=1, tp=tp + 2, rs=(0, 0, 0), hr=0)
        a.sound(t + 23, 'buckle', 0.5, 1.05 + 0.1 * i)
        t += 24
    a.key(100, 'oq', hp=-10, tp=tp - 5, rs=(0, 0.4, 0), ls=(0, 0.4, 0))
    a.sound(97, 'exhale', 0.5, 0.88)
    a.key(107, 'ioc', tp=6, hp=0, pz=0, ty=0, **dict(REST_HANDS, drop=0.8, ll=(-13, 0, 0), rl=(11, 0, 0)))
    a.key(112, 'ob', tp=0, rs=(0, 0, 0), ls=(0, 0, 0), **STAND)
    a.overlay = breath(28, 0.7, 0.2)
    return a


def splint_arm(fp):
    a = action('med_splint_arm', 98, fp, prop_r='medical_splint', slow=0.35, cam=46)
    hold = ('m', (0.8, 5.8, -10.4)) if fp else ('t', (0.8, 7.0, -9.4))
    tp = 5 if fp else 10
    a.key(0, look=('la', (6, 0, 2)), **REST_HANDS)
    a.key(9, 'oc', lh=hold, rh=('la', (9.0, -48, 6.4)), tp=tp, pz=0.6 if fp else 0, ty=3, lr=-6)
    a.key(17, 'ioq', lh=(hold[0], (hold[1][0] - 0.8, hold[1][1] - 0.6, hold[1][2] - 0.6)), rh=('la', (9.6, -34, 4.6)),
          ls=(0, -1.3, 0.3), rs=(0, -0.7, 0), hp=-7, hr=-8, tp=tp - 2)
    a.sound(14, 'splint_creak', 0.45, 0.95)
    a.sound(16, 'pain_gasp', 0.65, 0.85)
    a.key(23, 'oq', ls=(0, -0.2, 0), rs=(0, 0, 0), hp=0, hr=-2, tp=tp + 1)
    a.key(30, 'ob', rh=('la', (8.6, -52, 4.4)), tp=tp + 2)
    a.sound(29, 'splint_place', 0.45, 1.05)
    t = 30
    for i, u in enumerate((9.8, 7.4)):
        a.key(t + 5, 'ios', rh=('la', (u, -22, 4.8)), ty=4)
        a.key(t + 10, 'ios', rh=('la', (u, -84, 5.2)), ty=2)
        a.sound(t + 7, 'strap_slide', 0.45, 1.1 + 0.1 * i)
        a.key(t + 15, 'oc', rh=('m', (-7.6, 3.0, -8.6) if fp else (-8.0, 2.4, -8.4)), ty=-7, tp=tp - 2, rs=(-0.9, -0.7, 0.7), ls=(0, -0.7, -0.2), hr=3)
        a.sound(t + 13, 'strap_tighten', 0.6, 1.0 + 0.08 * i)
        a.key(t + 18, 'ob', rh=('m', (-8.4, 2.8, -8.0) if fp else (-8.8, 2.0, -7.6)), ty=-9)
        a.key(t + 24, 'ob', rh=('la', (u, -38, 4.5)), ty=2, tp=tp + 1, rs=(0, 0, 0), ls=(0, -0.2, 0), hr=-2)
        a.sound(t + 23, 'buckle', 0.5, 1.2 + 0.1 * i)
        t += 24
    a.key(87, 'oq', hp=-7, tp=tp - 4, rh=('la', (8.4, -44, 6.0)), rs=(0, 0.3, 0), ls=(0, 0.3, 0), hr=0)
    a.sound(84, 'exhale', 0.45, 0.95)
    a.key(98, 'ios', tp=0, pz=0, ty=0, hp=0, lr=0, rs=(0, 0, 0), ls=(0, 0, 0), **REST_HANDS)
    a.overlay = breath(30, 0.6, 0.18)
    return a


# =====================================================================================
# Module B - movement and body state (layer 850)
# =====================================================================================
def state(name, ticks, bones=BODY_ONLY, loop=True, **meta):
    return Anim(name, ticks, loop=loop, bones=bones, layer='state', **meta)


def limp_left():
    """Antalgic gait. The wounded left leg takes a short, late step; the pelvis drops onto it."""
    a = state('move_limp_left', 26, ref_speed=0.13)
    a.key(0, rl=(-25, 0, 0), ll=(15, -3, -2), drop=0.5, tp=7, ty=5, tr=2, ra=(16, 0, 6), la=(-20, 0, -8), hp=-2)
    a.key(4, 'os', rl=(-10, 0, 0), ll=(20, -4, -3), drop=0.1, tp=6, tr=4, ra=(10, 0, 10), la=(-16, 0, -9))      # long, safe stance
    a.key(10, 'ios', rl=(12, 0, 0), ll=(13, -6, -4), llift=0.2, drop=0.2, tp=9, ty=0, tr=5, ra=(-2, 0, 15), la=(-12, 0, -9))
    a.key(14, 'iq', rl=(24, 0, 0), ll=(-9, -5, -3), llift=0.5, drop=0.8, tp=12, ty=-4, tr=1, ra=(-12, 0, 22), la=(-14, 0, -10))
    a.key(17, 'oc', rl=(26, 0, 0), ll=(-12, -3, -2), llift=0, drop=2.0, tp=14, ty=-5, tr=-7, ra=(-16, 0, 31), la=(-20, 0, -5),
          hp=3, rs=(-0.4, -0.6, 0))                                                                             # pelvis drops
    a.key(21, 'ios', rl=(4, 0, 0), rlift=1.5, ll=(3, -3, -2), drop=1.6, tp=12, ty=0, tr=-6, ra=(-6, 0, 26), la=(-22, 0, -5), hp=1)
    a.close_loop('oq')
    a.meta['steps'] = [4, 17]
    return a


def limp_both():
    a = state('move_limp_both', 32, ref_speed=0.10)
    a.key(0, rl=(-14, 3, 2), ll=(10, -3, -2), drop=1.9, tp=17, ty=4, tr=5, ra=(-8, 0, 20), la=(-10, 0, -14), hp=-6)
    a.key(8, 'ios', rl=(0, 3, 2), ll=(5, -4, -3), llift=0.4, drop=1.0, tp=15, ty=0, tr=2, ra=(-6, 0, 24), la=(-14, 0, -20))
    a.key(16, 'oq', rl=(10, 3, 2), ll=(-14, -3, -2), llift=0, drop=2.1, tp=18, ty=-4, tr=-6, ra=(-10, 0, 16), la=(-8, 0, -22), hp=-5)
    a.key(24, 'ios', rl=(5, 4, 3), rlift=0.4, ll=(0, -3, -2), drop=1.1, tp=15, ty=0, tr=-2, ra=(-14, 0, 20), la=(-6, 0, -26))
    a.close_loop('oq')
    return a


HOLD_SIDE = ('t', (0.6, 8.6, -5.4))


def idle_wounded_torso():
    a = state('idle_wounded_torso', 72, bones=('head', 'torso', 'rightArm', 'leftArm'))
    a.key(0, tp=14, ty=-4, tr=5, lh=HOLD_SIDE, ra=(-6, 0, 5), hp=-6, hr=-3, lr=-10)
    a.key(16, 'ios', tp=11, rs=(0, -0.7, 0), ls=(0, -0.7, 0), hp=-3)
    a.key(24, 'oq', tp=16, rs=(0, 0.2, 0), ls=(0, 0.2, 0), hp=-8)
    a.key(33, 'ios', tp=12.5, rs=(0, -0.5, 0), ls=(0, -0.5, 0), tr=6)
    a.key(39, 'oq', tp=17, rs=(0, 0.3, 0), ls=(0, 0.2, 0), hr=-6)
    a.key(56, 'ios', tp=10.5, rs=(0, -0.9, 0), ls=(0, -0.9, 0), hp=-2, tr=4)
    a.close_loop('ioq')
    return a


def move_wounded_torso():
    a = state('move_wounded_torso', 24, bones=('head', 'torso', 'rightArm', 'leftArm'), ref_speed=0.17)
    a.key(0, tp=17, ty=5, tr=6, lh=HOLD_SIDE, ra=(14, 0, 7), hp=-8, lr=-10)
    a.key(6, 'ios', tp=20, ty=0, tr=3, ra=(-2, 0, 9), rs=(0, 0.3, 0), ls=(0, 0.4, 0))
    a.key(12, 'ios', tp=17, ty=-6, tr=6, ra=(-20, 0, 7), rs=(0, -0.3, 0), ls=(0, -0.3, 0))
    a.key(18, 'ios', tp=21, ty=0, tr=9, ra=(-4, 0, 9), rs=(0, 0.3, 0), ls=(0, 0.5, 0), hp=-10)
    a.close_loop()
    return a


def exhausted_idle():
    a = state('move_exhausted_idle', 30, bones=('head', 'torso', 'rightArm', 'leftArm'))
    a.key(0, tp=13, ra=(-9, 0, 5), la=(-9, 0, -5), hp=2)
    a.key(12, 'ios', tp=4, rs=(-0.3, -1.5, 0.3), ls=(0.3, -1.5, 0.3), hp=-7, ra=(-5, 0, 8), la=(-5, 0, -8))   # inhale
    a.key(16, 'os', tp=4.6, hp=-6)
    a.key(24, 'ioq', tp=14, rs=(0, 0.5, 0), ls=(0, 0.5, 0), hp=4, ra=(-11, 0, 4), la=(-11, 0, -4))             # heavy exhale
    a.close_loop()
    return a


def exhausted_run():
    a = state('move_exhausted_run', 20, bones=('head', 'torso', 'rightArm', 'leftArm'), ref_speed=0.26)
    a.key(0, tp=16, ty=7, tr=3, ra=(26, 0, 9), la=(-32, 0, -9), hp=-6)
    a.key(5, 'ios', tp=21, ty=0, tr=0, ra=(-2, 0, 12), la=(-4, 0, -12), rs=(0, 0.6, 0), ls=(0, 0.6, 0), hp=-10)
    a.key(10, 'ios', tp=16, ty=-7, tr=-3, ra=(-32, 0, 9), la=(26, 0, -9), rs=(0, -0.8, 0), ls=(0, -0.8, 0), hp=-5)
    a.key(15, 'ios', tp=21, ty=0, tr=0, ra=(-4, 0, 12), la=(-2, 0, -12), rs=(0, 0.6, 0), ls=(0, 0.6, 0), hp=-10)
    a.close_loop()
    return a


def sprint_start():
    a = state('move_sprint_start', 12, bones=('head', 'torso', 'rightArm', 'leftArm', 'body'), loop=False)
    a.key(0, ra=(0, 0, 0), la=(0, 0, 0))
    a.key(2, 'oq', tp=-4, drop=0.7, ra=(-8, 0, 4), la=(8, 0, -4), hp=2)
    a.key(6, 'oc', tp=17, bp=5, drop=1.1, ra=(24, 0, 9), la=(-30, 0, -7), ty=7, hp=-12)
    a.key(9, 'ios', tp=10, bp=2, drop=0.4, ra=(-10, 0, 6), la=(10, 0, -6), ty=-4, hp=-7)
    a.key(12, 'ios', tp=0, bp=0, drop=0, ra=(0, 0, 0), la=(0, 0, 0), ty=0, hp=0)
    return a


def sprint_stop():
    a = state('move_sprint_stop', 18, loop=False)
    a.key(0, ra=(0, 0, 0), la=(0, 0, 0), rl=(-8, 0, 0), ll=(8, 0, 0))
    a.key(4, 'oc', tp=-11, bp=-4, drop=1.7, rl=(-33, 0, 2), ll=(17, 0, -2), ra=(-30, 0, 16), la=(-24, 0, -18), hp=7)   # brace step
    a.key(9, 'ioq', tp=12, bp=2, drop=1.2, rl=(-25, 0, 2), ll=(10, 0, -2), ra=(16, 0, 10), la=(14, 0, -10), hp=-6)      # torso catches up
    a.key(13, 'ios', tp=-2, bp=0, drop=0.3, rl=(-9, 0, 0), ll=(4, 0, 0), ra=(-5, 0, 4), la=(-5, 0, -4), hp=1)
    a.key(18, 'ios', tp=0, drop=0, rl=(0, 0, 0), ll=(0, 0, 0), ra=(0, 0, 0), la=(0, 0, 0), hp=0)
    a.sound(4, 'boot_scrape', 0.35, 0.9)
    return a


SNEAK = 2.13                    # vanilla lowers a sneaking player by 0.125 block


def crouch_idle():
    a = state('move_tactical_crouch_idle', 80)
    d = 1.7
    s = split(SNEAK + d)
    a.key(0, base_drop=SNEAK, drop=d, ll=(-s, -8, -4), rl=(s * 0.92, 10, 5), tp=21, ty=-9, tr=0, pz=-0.6,
          ra=(-24, -10, 4), la=(-30, 14, -4), hp=-2)
    a.key(20, 'ios', tp=19, rs=(0, -0.4, 0), ls=(0, -0.4, 0), drop=d - 0.15)
    a.key(40, 'ios', tp=22, ty=-7, rs=(0, 0.1, 0), ls=(0, 0.1, 0), px=0.5, tr=1.5, drop=d + 0.1)         # weight moves over
    a.key(60, 'ios', tp=19.5, rs=(0, -0.4, 0), ls=(0, -0.4, 0), ty=-8, drop=d - 0.1)
    a.close_loop()
    return a


def crouch_walk():
    a = state('move_tactical_crouch_walk', 28, ref_speed=0.065)
    d = 1.5
    s = split(SNEAK + d)
    a.key(0, base_drop=SNEAK, drop=d, rl=(-s, 5, 3), ll=(s * 0.9, -5, -3), tp=23, ty=7, tr=2, pz=-0.8, ra=(-18, -8, 4), la=(-34, 12, -4))
    a.key(7, 'ios', rl=(-s * 0.35, 5, 3), ll=(8, -5, -3), llift=1.7, drop=d - 0.5, tp=21, ty=0, tr=4, px=-0.7, ra=(-24, -8, 5), la=(-28, 12, -5))
    a.key(14, 'ios', rl=(s * 0.9, 5, 3), ll=(-s, -5, -3), llift=0, drop=d, tp=23, ty=-7, tr=-2, px=0, ra=(-34, -12, 4), la=(-18, 8, -4))
    a.key(21, 'ios', rl=(8, 5, 3), rlift=1.7, ll=(-s * 0.35, -5, -3), drop=d - 0.5, tp=21, ty=0, tr=-4, px=0.7, ra=(-28, -12, 5), la=(-24, 8, -5))
    a.close_loop()
    return a


# =====================================================================================
# Module C - survival
# =====================================================================================
def drink(fp):
    a = action('action_drink_canteen', 44, fp, slow=0.0, cam=0)
    a.key(0, rh=('m', (-6.2, 11.4, -3)), hp=4)
    if fp:      # the bottle stays below and ahead of the lens and tilts towards it
        up = ('m', (-2.6, 0.9, -10.6))
        a.key(9, 'oc', rh=up, tp=-1, ri=(0, 0, 0))
        g = [('m', (-2.4, 0.2, -10.2)), ('m', (-2.5, 0.6, -10.5))]
        tilt, back = 52, 36
    else:
        up = ('h', (-1.2, 0.0, -8.4))
        a.key(4, 'oq', rh=('m', (-6.6, 10.0, -5.0)), hp=8, tp=2)
        a.key(11, 'oc', rh=up, hp=2, tp=0, rr=8, ri=(0, 0, 0))
        g = [('h', (-1.0, -0.7, -7.4)), ('h', (-1.0, -0.4, -7.7))]
        tilt, back = 58, 44
    t = 16
    a.key(t, 'ios', rh=g[1], hp=-16, tp=-3, ri=(back, 0, 0), rs=(0, -0.6, 0))
    for i in range(3):                                      # swallow rhythm
        a.key(t + 3, 'oq', rh=g[0], hp=-21 - 2 * i, tp=-4 - i * 0.6, ri=(tilt + 5 * i, 0, 0), rs=(0, -0.9, 0))
        a.key(t + 6, 'ios', rh=g[1], hp=-18 - 2 * i, ri=(back + 5 * i, 0, 0), rs=(0, -0.6, 0))
        a.sound(t + 2, 'sip', 0.45, 0.92 + 0.05 * i)
        t += 6
    a.key(38, 'ios', rh=('m', (-3.6, 3.6, -9.6)) if fp else ('m', (-4.6, 5.2, -9.4)), hp=3, tp=3, ri=(0, 0, 0), rs=(0, 0.2, 0))
    a.key(44, 'ios', rh=('m', (-6.2, 11.4, -3)), hp=0, tp=0, rr=0, rs=(0, 0, 0))
    a.bones = ('head', 'torso', 'rightArm', 'rightItem')
    return a


def eat(fp):
    a = action('action_eat_ration', 44, fp, slow=0.0, cam=0)
    a.key(0, rh=('m', (-6.2, 11.4, -3)), hp=5)
    low = ('m', (-2.6, 2.4, -10.6)) if fp else ('m', (-2.4, 3.0, -10.2))
    bite = ('m', (-1.9, 0.4, -9.6)) if fp else ('h', (-0.9, -0.2, -7.2))
    a.key(7, 'oc', rh=low, hp=14, tp=2, ri=(10, 0, 0))
    t = 7
    for i in range(3):
        a.key(t + 4, 'ioq', rh=bite, hp=6, tp=5, ri=(34, 0, 0), rs=(0, -0.7, 0))                 # head meets the hand
        a.key(t + 6, 'oc', rh=(bite[0], (bite[1][0] - 0.8, bite[1][1] + 0.8, bite[1][2] - 0.9)), hp=-3, hr=6 if i % 2 else -5, tp=3, ri=(24, 0, 10))  # tear off
        a.sound(t + 4, 'bite', 0.45, 0.9 + 0.08 * i)
        a.key(t + 10, 'ios', rh=low, hp=9 + i, hr=0, tp=2, ri=(10, 0, 0), rs=(0, 0, 0))          # chew
        t += 10
    a.key(44, 'ios', rh=('m', (-6.2, 11.4, -3)), hp=0, tp=0, ri=(0, 0, 0))
    chew = 1.4
    a.overlay = lambda t: {'hp': chew * math.sin(TAU * t / 5.0) if 8 < t < 40 else 0.0}
    a.bones = ('head', 'torso', 'rightArm', 'rightItem')
    return a


def radio(fp):
    a = Anim('action_radio_talk' + ('_fp' if fp else ''), 80, loop=True, fp=fp,
             bones=('head', 'torso', 'rightArm', 'rightItem'), layer='action', slow=0.0, cam=0)
    p = ('m', (1.2, 0.5, -10.8)) if fp else ('m', (2.6, 2.4, -7.6))
    q = (p[0], (p[1][0] + 0.2, p[1][1] - 0.5, p[1][2] + 0.1))
    a.key(0, rh=p, hp=12, hy=-20, hr=7, tp=3, ty=-6, rs=(0.4, -0.6, -0.4), ri=(0, 25, 0))
    a.key(14, 'ios', rh=q, hp=9, hy=-16, hr=6, tp=2)
    a.key(24, 'ios', rh=p, hp=14, hy=-22, hr=9)
    a.key(42, 'ios', rh=q, hp=10, hy=-12, hr=5, ty=-3, tp=4)
    a.key(58, 'ios', rh=p, hp=13, hy=-21, hr=8, ty=-6, tp=2)
    a.close_loop()
    a.overlay = lambda t: {'rs': (0, -0.2 * math.sin(TAU * t / 40), 0), 'tp': 0.6 * math.sin(TAU * t / 40)}
    a.sound(0, 'radio_click', 0.35, 1.4)
    return a


def terminal(fp):
    a = Anim('action_terminal_use' + ('_fp' if fp else ''), 90, loop=True, fp=fp, bones=UPPER, layer='action', slow=0.0, cam=26)
    base = ('m', (2.4, 3.6, -10.4)) if fp else ('t', (2.6, 6.0, -9.0))
    r0 = (-2.2, 3.4, -10.6) if fp else (-2.0, 5.4, -9.4)
    f = base[0]
    a.key(0, lh=base, rh=(f, r0), look=('m', (0, 6, -11)), tp=6, hr=2)
    taps = ((12, (0.8, -0.6, 0)), (26, (0.2, 0.7, 0)), (38, (1.6, -0.2, 0)), (60, (-0.2, -0.9, 0)), (74, (1.1, 0.5, 0)))
    for t, d in taps:                                       # hover, tap, release
        r = tuple(r0[i] + d[i] for i in range(3))
        a.key(t - 3, 'ios', rh=(f, (r[0], r[1] - 0.7, r[2] - 0.8)), hy=d[0] * 2)
        a.key(t, 'ic', rh=(f, r), rs=(0, 0.1, 0))
        a.key(t + 3, 'oc', rh=(f, (r[0], r[1] - 0.6, r[2] - 0.6)), rs=(0, 0, 0))
    a.close_loop()
    a.overlay = lambda t: {'tp': 0.7 * math.sin(TAU * t / 45), 'rs': (0, -0.2 * math.sin(TAU * t / 45), 0),
                           'ls': (0, -0.2 * math.sin(TAU * t / 45), 0)}
    return a


def loot(fp):
    a = Anim('action_loot_container' + ('_fp' if fp else ''), 110, loop=True, fp=fp, bones=FULL, layer='action', slow=0.0, cam=40,
             limb='leg')
    k = dict(kneel(3.0 if fp else 4.6, 'l'), tp=12 if fp else 30, pz=1.6 if fp else -0.5)
    tp = k['tp']
    y, z = (7.0, -10.8) if fp else (9.6, -13.2)
    a.key(0, rh=('m', (-3.6, y, z)), lh=('m', (3.4, y + 0.8, z + 0.8)), hp=24, **k)
    # alternating rummaging, with a look around now and then
    seq = [(9, (-1.2, 1.4, -0.6), (3.8, 0.2, 1.0), 5), (17, (-4.6, 0.2, 0.6), (2.0, 1.9, -0.4), -4),
           (26, (-2.4, 1.8, -0.2), (4.6, 0.6, 0.4), 4), (34, (-4.4, -0.6, 1.4), (1.2, 1.6, 0.0), -5)]
    for t, r, l, w in seq:
        a.key(t, 'ios', rh=('m', (r[0], y + r[1], z + r[2])), lh=('m', (l[0], y + l[1], z + l[2])), ty=w, tp=tp + 1.5 * (1 if w > 0 else -1),
              hy=-w * 1.4, hp=24)
        a.sound(t - 2, 'loot_rustle', 0.25, 0.95 + 0.04 * w)
    a.key(44, 'ioc', hp=-4, hy=38, tp=tp - 7, ty=6)                                            # head up, check left
    a.key(52, 'ios', hy=33, hp=-2)
    a.key(61, 'ioc', hy=-34, hp=-3, ty=-5)                                                     # and right
    a.key(68, 'ios', hy=-30)
    for t, r, l, w in [(77, (-1.6, 1.2, -0.4), (3.4, 0.6, 0.6), 4), (86, (-4.2, 0.4, 0.4), (1.6, 2.0, -0.2), -5),
                       (96, (-2.2, 1.6, 0.0), (4.2, 0.4, 0.8), 5)]:
        a.key(t, 'ios', rh=('m', (r[0], y + r[1], z + r[2])), lh=('m', (l[0], y + l[1], z + l[2])), ty=w, tp=tp + 1, hy=-w * 1.4, hp=25)
        a.sound(t - 2, 'loot_rustle', 0.25, 1.0 + 0.03 * w)
    a.close_loop()
    a.overlay = lambda t: {'tp': 0.8 * math.sin(TAU * t / 27.5), 'rs': (0, -0.25 * math.sin(TAU * t / 27.5), 0),
                           'ls': (0, -0.25 * math.sin(TAU * t / 27.5), 0)}
    return a


# =====================================================================================
# Impact layer (1450): additive on top of whatever the body is doing
# =====================================================================================
def impact(name, ticks, bones=BODY_ONLY, **meta):
    return Anim(name, ticks, bones=bones, layer='impact', **meta)


ZERO_ARMS = dict(ra=(0, 0, 0), la=(0, 0, 0))
NO_LEGS = ('head', 'torso', 'rightArm', 'leftArm', 'body')


def pickup():
    a = impact('action_pickup_low', 14, NO_LEGS)
    a.key(0, **ZERO_ARMS)
    a.key(5, 'oq', tp=24, drop=1.0, hp=14, ty=-9, ra=(-42, 0, 5), la=(12, 0, -7), rs=(0, 0.9, -0.6))
    a.key(7, 'os', ra=(-50, 6, 2), tp=26)
    a.key(11, 'ios', tp=5, drop=0.2, hp=3, ty=2, ra=(-22, 8, 2), la=(3, 0, -2), rs=(0, -0.2, 0))
    a.key(14, 'ios', tp=0, drop=0, hp=0, ty=0, rs=(0, 0, 0), **ZERO_ARMS)
    return a


def hit(name, peak, over, ticks=8, bones=NO_LEGS):
    a = impact(name, ticks, bones)
    legs = dict(rl=(0, 0, 0), ll=(0, 0, 0)) if 'rightLeg' in bones else {}
    zero = {c: 0.0 for c in ('tp', 'ty', 'tr', 'hp', 'hy', 'hr', 'bp', 'by', 'br', 'drop', 'bx', 'bz')}
    zero.update(ZERO_ARMS, rs=(0, 0, 0), ls=(0, 0, 0), **legs)
    a.key(0, **zero)
    a.key(2, 'oc', **peak)                 # the hit lands within 0.1 s
    a.key(5, 'ioq', **dict(zero, **over))  # overshoot to the other side
    a.key(ticks, 'ios', **zero)
    return a


def hits():
    return [
        hit('hit_head', dict(hp=-26, hy=13, hr=13, tp=-9, bp=-3, ra=(-18, 0, 8), la=(-14, 0, -8), rs=(0, -1, 0), ls=(0, -1, 0)),
            dict(hp=9, hr=-4, tp=4), 8),
        hit('hit_torso', dict(tp=19, ty=7, hp=-15, drop=1.0, bz=0.9, bp=-4, ra=(-24, 0, 12), la=(-30, 0, -10), rs=(0, -0.6, -0.8), ls=(0, -0.6, -0.8)),
            dict(tp=-4, hp=4, drop=0.2), 8),
        hit('hit_left_arm', dict(ty=19, tr=-6, hy=-13, hr=-7, la=(30, 0, -30), ls=(0.6, -0.8, 1.5), ra=(-10, 0, 5), by=5),
            dict(ty=-5, la=(-14, 0, -4), tr=2), 7),
        hit('hit_right_arm', dict(ty=-19, tr=6, hy=13, hr=7, ra=(30, 0, 30), rs=(-0.6, -0.8, 1.5), la=(-10, 0, -5), by=-5),
            dict(ty=5, ra=(-14, 0, 4), tr=-2), 7),
        hit('hit_legs', dict(drop=2.1, tp=15, hp=-8, tr=4, br=2, ra=(-14, 0, 17), la=(-14, 0, -17), rl=(-31, 0, 0), ll=(22, 0, 0)),
            dict(drop=0.5, tp=-2, rl=(-8, 0, 0), ll=(6, 0, 0)), 8, BODY_ONLY),
    ]


def hard_landing():
    a = impact('move_hard_landing', 32, FULL, slow=0.7, limb='leg')
    s, d = split(6.4), split(4.0)
    a.key(0, ra=(-18, 0, 24), la=(-18, 0, -24), hp=6, **STAND)
    a.key(3, 'ic', drop=6.4, ll=(-s, -6, -5), rl=(s, 6, 5), tp=44, pz=-1.5, hp=-6, ra=(-52, 0, 6), la=(-30, 0, -26))     # shock absorbed
    a.sound(1, 'landing_thud', 0.8, 0.8)
    a.key(5, 'oc', drop=7.0, ll=(-split(7.0), -6, -5), rl=(split(7.0), 6, 5), tp=50, hp=4, ra=(-64, 0, 4), la=(-22, 0, -34), rs=(0, 1.8, -0.8))   # hand on the ground
    a.sound(5, 'pain_gasp', 0.6, 0.75)
    a.key(12, 'ios', drop=6.5, tp=46, hp=10, rs=(0, 1.2, -0.6), hr=5)
    a.key(20, 'ioc', drop=4.0, ll=(-d, -4, -3), rl=(d, 4, 3), tp=29, hp=-8, hr=0, ra=(-34, 0, 5), la=(-26, 12, -4), rs=(0, 0, 0), pz=-0.6)
    a.sound(19, 'exhale', 0.5, 0.82)
    a.key(27, 'ioq', drop=0.9, ll=(-20, 0, 0), rl=(18, 0, 0), tp=9, hp=-4, pz=0, ra=(-10, 0, 5), la=(-10, 0, -5))
    a.key(32, 'ios', tp=0, hp=0, **dict(STAND, **ZERO_ARMS))
    return a


def pain_tremor():
    a = Anim('state_pain_tremor', 60, loop=True, bones=('head', 'torso', 'rightArm', 'leftArm'), layer='tremor')
    a.key(0, **ZERO_ARMS)
    a.close_loop()
    f, g, h = tremor(60, 1.0, (13, 17, 23)), tremor(60, 1.0, (11, 19, 27)), tremor(60, 1.0, (9, 14, 21))

    def o(t):
        burst = 0.55 + 0.45 * math.sin(TAU * t / 60.0) ** 2          # uneven: waves of shaking
        (a1, a2), (b1, b2), (c1, c2) = f(t), g(t), h(t)
        return {'ra': (2.6 * a1 * burst, 1.0 * a2 * burst, 1.7 * b1 * burst), 'la': (2.6 * b2 * burst, 1.0 * c1 * burst, 1.7 * a2 * burst),
                'hp': 1.1 * c2 * burst, 'hy': 1.2 * c1 * burst, 'tp': 0.7 * b1 * burst}
    a.overlay = o
    return a


def shock_collapse():
    a = state('state_shock_collapse', 90)
    k = kneel(5.2, 'l')
    a.key(0, tp=38, pz=-0.8, ty=-4, tr=4, lh=('t', (0.8, 8.4, -5.6)), rh=('ll', (9.0, -14, 4.8)), hp=16, hr=-5, lr=-10, **k)
    a.key(20, 'ios', tp=33, rs=(0, -0.9, 0), ls=(0, -0.9, 0), hp=8)
    a.key(31, 'oq', tp=41, rs=(0, 0.4, 0), ls=(0, 0.3, 0), hp=22, drop=5.5)
    a.key(47, 'ios', tp=35, rs=(0, -0.7, 0), ls=(0, -0.7, 0), tr=7, hp=10, hr=6)
    a.key(56, 'oq', tp=42, rs=(0, 0.4, 0), ls=(0, 0.4, 0), hp=21, drop=5.4)
    a.key(74, 'ios', tp=34, rs=(0, -1.0, 0), ls=(0, -1.0, 0), tr=2, hp=8, hr=-2, drop=5.0)
    a.close_loop('ioq')
    f = tremor(90, 1.0, (21, 26, 34))
    a.overlay = lambda t: {'hy': 1.5 * f(t)[0], 'hr': 1.1 * f(t)[1], 'rs': (0.1 * f(t)[1], 0.16 * f(t)[0], 0), 'tp': 0.8 * f(t)[1]}
    return a


# =====================================================================================
def build():
    out = []

    def both(fn, sided=False):
        for fp in (False, True):
            a = fn(fp)
            out.append(a)
            if sided:
                out.append(mirror(a, a.name.replace('_left', '_right')))

    both(suture_arm, True)
    both(suture_leg)
    both(suture_torso)
    both(bandage_arm, True)
    for fn in (bandage_leg, bandage_torso, bandage_head, tourniquet_arm, tourniquet_leg, inject_thigh, inject_arm, splint_leg, splint_arm):
        both(fn)
    left = limp_left()
    out += [left, mirror(left, 'move_limp_right'), limp_both(), idle_wounded_torso(), move_wounded_torso(), exhausted_idle(),
            exhausted_run(), sprint_start(), sprint_stop(), crouch_idle(), crouch_walk()]
    for fn in (drink, eat, radio, terminal, loot):
        both(fn)
    out += [pickup()] + hits() + [pain_tremor(), shock_collapse(), hard_landing()]
    return out


# =====================================================================================
# Validation
# =====================================================================================
LIMITS = {'head': ((-60, 80), (-80, 80), (-30, 30)), 'torso': ((-25, 60), (-35, 35), (-20, 20)),
          'rightArm': ((-180, 75), (-150, 150), (-60, 60)), 'leftArm': ((-180, 75), (-150, 150), (-60, 60)),
          'rightLeg': ((-90, 75), (-20, 20), (-20, 20)), 'leftLeg': ((-90, 75), (-20, 20), (-20, 20)),
          'body': ((-15, 15), (-15, 15), (-10, 10)), 'rightItem': ((-180, 180),) * 3, 'leftItem': ((-180, 180),) * 3}
EYE_Y = 24.016 - 1.62 * 16 / 0.9375          # camera height in model px
FPM_BACK = 0.25 * 16 / 0.9375                # First-Person Model moves the body back by 0.25 block
MIN_CAMERA = 4.2                             # px between the lens and a hand (4.2 px = 0.25 block)


def view(point, cam_z, pitch):
    """Camera space: (right, down, forward) for a camera looking down by `pitch`."""
    v = sub(point, (0, EYE_Y, cam_z))
    p = math.radians(pitch)
    return (-v[0], v[1] * math.cos(p) + v[2] * math.sin(p), v[1] * math.sin(p) - v[2] * math.cos(p))


def validate(a, doc):
    err, warn = [], []
    n = a.name
    anim = doc['animations'][n]
    ticks = a.ticks
    for bone, tracks in anim['bones'].items():
        if bone not in BONES:
            err.append('%s: unknown bone %s' % (n, bone))
        for tr, keys in tracks.items():
            seen = -1
            for k, v in keys.items():
                import struct
                f32 = lambda x: struct.unpack('f', struct.pack('f', x))[0]
                t = int(f32(f32(float(k)) * 20.0))
                if t <= seen:
                    err.append('%s/%s: key order at %s' % (n, bone, k))
                seen = t
                if v['easing'] not in EASE:
                    err.append('%s: unknown easing %s' % (n, v['easing']))
                if any(x != x or abs(x) == float('inf') for x in v['vector']):
                    err.append('%s/%s: NaN' % (n, bone))
            if seen > ticks:
                err.append('%s/%s: key after the end' % (n, bone))
    for t, fr in a.frames.items():
        for bone in a.bones:
            for i, (lo, hi) in enumerate(LIMITS[bone]):
                v = wrap(fr[bone]['rot'][i])
                raised = bone.endswith('Arm') and i == 0 and v > 165          # arm lifted past vertical
                if not (lo - 0.01 <= v <= hi + 0.01 or raised):
                    err.append('%s/%s t=%d axis %d: %.1f outside %s' % (n, bone, t, i, v, (lo, hi)))
            if t and not bone.endswith('Item'):
                p = a.frames[t - 1][bone]
                # total rotation between two ticks, independent of the Euler representation
                m0, m1 = mat(*p['rot']), mat(*fr[bone]['rot'])
                tr = sum(m0[i][j] * m1[i][j] for i in range(3) for j in range(3))
                step = math.degrees(math.acos(max(-1, min(1, (tr - 1) / 2))))
                if step > (62 if a.meta.get('layer') == 'impact' else 48):
                    err.append('%s/%s t=%d: jump of %.0f deg in one tick' % (n, bone, t, step))
                if max(abs(p['rot'][i] - fr[bone]['rot'][i]) for i in range(3)) > 100:
                    err.append('%s/%s t=%d: Euler flip' % (n, bone, t))
        # hands must not sink into the torso or the head
        for side, g in fr.grip.items():
            if ('rightArm' if side == 'r' else 'leftArm') not in a.bones:
                continue
            v = inv_app(fr.Rt, sub(g, fr.neck))
            if abs(v[0]) < 3.6 and 0.4 < v[1] < 11.6 and abs(v[2]) < 1.8:
                err.append('%s t=%d: %s hand inside the torso' % (n, t, side))
            h = inv_app(fr.Rh, sub(g, fr.neck))
            if abs(h[0]) < 3.6 and -7.6 < h[1] < -0.4 and abs(h[2]) < 3.6:
                err.append('%s t=%d: %s hand inside the head' % (n, t, side))
    if a.loop:
        for bone in a.bones:
            for ch in ('rot', 'pos'):
                d = max(abs(a.frames[0][bone][ch][i] - a.frames[ticks][bone][ch][i]) for i in range(3))
                if d > 0.05:
                    err.append('%s/%s: loop seam %.2f' % (n, bone, d))
    if a.worst_err > 2.5:
        err.append('%s: hand misses its target by %.1f px' % (n, a.worst_err))
    elif a.worst_err > 1.2:
        warn.append('%s: hand target %.1f px out of reach' % (n, a.worst_err))
    stats = {}
    if a.fp:
        near, seen, total = 1e9, 0, 0
        for t, fr in a.frames.items():
            mid = 0.14 * ticks < t < 0.86 * ticks or a.loop
            for cam_z in (0.0, -FPM_BACK):                   # plain PlayerAnimator view and FPM view
                if mid:
                    w = [view(g, cam_z, a.meta.get('cam', 0)) for g in fr.grip.values()]
                    vis = [c for c in w if c[2] > 0 and abs(math.degrees(math.atan2(c[1], c[2]))) < 40
                           and abs(math.degrees(math.atan2(c[0], c[2]))) < 52]
                    total += 1
                    seen += bool(vis)
                for g in fr.grip.values():
                    near = min(near, norm(sub(g, (0, EYE_Y, cam_z))))
            if fr.neck[2] < -2.6:
                err.append('%s t=%d: torso leans into the camera (neck z %.1f)' % (n, t, fr.neck[2]))
        stats = {'camera_px': round(near, 1), 'in_view': round(seen / float(total), 2)}
        if near < MIN_CAMERA:
            err.append('%s: hand %.1f px from the camera' % (n, near))
        if stats['in_view'] < a.meta.get('view_min', 0.7):
            err.append('%s: hands are in view only %.0f%% of the time' % (n, 100 * stats['in_view']))
    return err, warn, stats


MOD_ADDITIVE = {'state': ['head'], 'tremor': list(BONES), 'impact': list(BONES), 'action': []}


def manifest(anims):
    out = {}
    fp = {a.name[:-3] for a in anims if a.fp}
    for a in anims:
        if a.fp:
            continue
        m = a.meta
        e = {'ticks': a.ticks, 'loop': a.loop, 'layer': m['layer'], 'fp': a.name in fp, 'cam_pitch': m.get('cam', 0),
             'slow': m.get('slow', 0.0), 'full_body': 'rightLeg' in a.bones,
             'additive': [b for b in MOD_ADDITIVE[m['layer']] if b in a.bones], 'sounds': a.sounds}
        if a.name in ('move_hard_landing',):
            e['additive'] = []
        if a.name in ('move_sprint_start', 'move_sprint_stop', 'move_exhausted_idle', 'move_exhausted_run'):
            e['additive'] = [b for b in ('head', 'torso', 'rightArm', 'leftArm', 'body') if b in a.bones]
        if a.name == 'move_exhausted_run':
            e['additive'] = ['head', 'torso', 'body']
        for k in ('prop_r', 'prop_l', 'ref_speed'):
            if m.get(k):
                e[k] = m[k]
        out[a.name] = e
    return {'version': 1, 'animations': out}


def main():
    check = '--check' in sys.argv
    anims = build()
    names = [a.name for a in anims]
    assert len(names) == len(set(names)), 'duplicate names'
    errors, docs = [], {}
    print('%-32s %5s %5s %6s %6s  %s' % ('animation', 'ticks', 'keys', 'eased', 'miss', 'first person'))
    for a in anims:
        doc = a.bake()
        e, w, s = validate(a, doc)
        errors += e
        eased = sum(1 for _, k in a.export_keys if k != 'linear')
        print('%-32s %5d %5d %5d%% %5.1f  %s' % (a.name, a.ticks, len(a.export_keys), 100 * eased / len(a.export_keys), a.worst_err,
                                               ', '.join('%s=%s' % i for i in s.items())))
        for line in w:
            print('   warn: ' + line)
        docs[a.name] = doc
    if errors:
        print('\n%d ERRORS' % len(errors))
        by = {}
        for e in errors:
            by.setdefault(e.split(' t=')[0], []).append(e)
        for k, v in by.items():
            print('  %s%s' % (v[0], '   (+%d more)' % (len(v) - 1) if len(v) > 1 else ''))
        if '--force' not in sys.argv:
            return 1
    if not check:
        os.makedirs(OUT_ANIM, exist_ok=True)
        os.makedirs(os.path.dirname(OUT_MANIFEST), exist_ok=True)
        for f in os.listdir(OUT_ANIM):
            if f.endswith('.json') and f[:-5] not in docs:
                os.remove(os.path.join(OUT_ANIM, f))
        for n, d in docs.items():
            text = json.dumps(d, separators=(',', ':'))
            json.loads(text)
            with open(os.path.join(OUT_ANIM, n + '.json'), 'w', encoding='utf-8', newline='\n') as fh:
                fh.write(text)
        with open(OUT_MANIFEST, 'w', encoding='utf-8', newline='\n') as fh:
            json.dump(manifest(anims), fh, indent=1)
    print('\n%d files (%d animations + %d first-person variants), %d errors' % (
        len(anims), sum(not a.fp for a in anims), sum(a.fp for a in anims), len(errors)))
    return 1 if errors else 0


if __name__ == '__main__':
    sys.exit(main())
