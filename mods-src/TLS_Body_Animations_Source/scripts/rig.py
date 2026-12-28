"""
Player rig used by generate_animations.py (pure stdlib, no numpy).

Coordinates are Minecraft *model space*, in pixels (1/16 block):
    +x = player's left, +y = DOWN, -z = forward (where the face looks).
Bone rotations are ModelPart rotations: R = Rz(roll) * Ry(yaw) * Rx(pitch), degrees.

Facts taken from player-animation-lib 2.0.4 (decompiled), which this rig relies on:
  * the easing stored on a keyframe drives the segment that LEAVES that keyframe;
  * a key time is read as (int)(float(key) * 20f), so "0.15"-style keys may truncate to the
    previous tick -> key_text() emits a text that survives float32 truncation;
  * "torso" rotates only the torso cuboid around the neck: arms and head do NOT follow it.
    A real spine bend therefore needs matching head / arm pivots, which solve() computes;
  * limb bends need bendy-lib. It is not part of the modpack, so limbs are rigid and hands are
    placed with shoulder IK instead of elbow bends.
"""
import math
import struct

REACH_LOCAL = {'r': (-1.0, 10.0, -2.0), 'l': (1.0, 10.0, -2.0)}  # item grip, arm-local
REACH = math.sqrt(1 + 100 + 4)
LEG = 12.0
BONES = ('head', 'torso', 'rightArm', 'leftArm', 'rightLeg', 'leftLeg', 'body', 'rightItem', 'leftItem')


# ---------------------------------------------------------------- math
def _f32(x):
    return struct.unpack('f', struct.pack('f', x))[0]


def key_text(tick):
    """Shortest time text that PlayerAnimator parses back to exactly `tick`."""
    for add in (0.0, 0.001, 0.002, 0.005, 0.01):
        text = ('%.3f' % (tick / 20.0 + add)).rstrip('0')
        if text.endswith('.'):
            text += '0'
        if int(_f32(_f32(float(text)) * 20.0)) == tick:
            return text
    raise ValueError('no float32-safe key for tick %d' % tick)


def length_value(ticks):
    """animation_length for which ceil(length * 20f) == ticks."""
    for sub in (0.0, 0.001, 0.002, 0.005):
        v = round(ticks / 20.0 - sub, 3)
        if math.ceil(_f32(_f32(v) * 20.0)) == ticks:
            return v
    raise ValueError(ticks)


def mat(p, y, r):
    p, y, r = math.radians(p), math.radians(y), math.radians(r)
    cp, sp, cy, sy, cr, sr = math.cos(p), math.sin(p), math.cos(y), math.sin(y), math.cos(r), math.sin(r)
    return ((cr * cy, cr * sy * sp - sr * cp, cr * sy * cp + sr * sp),
            (sr * cy, sr * sy * sp + cr * cp, sr * sy * cp - cr * sp),
            (-sy, cy * sp, cy * cp))


def app(m, v):
    return tuple(m[i][0] * v[0] + m[i][1] * v[1] + m[i][2] * v[2] for i in range(3))


def inv_app(m, v):
    return tuple(m[0][i] * v[0] + m[1][i] * v[1] + m[2][i] * v[2] for i in range(3))


def add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def mul(a, s):
    return (a[0] * s, a[1] * s, a[2] * s)


def norm(a):
    return math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2)


def clamp(v, lo, hi):
    return max(lo, min(hi, v))


def wrap(a):
    return (a + 180.0) % 360.0 - 180.0


# ---------------------------------------------------------------- easing (same maths as PAL Easing)
def _sine(n):
    return 1 - math.cos(n * math.pi / 2)


def _back(t):
    return t * t * (2.70158 * t - 1.70158)


def _io(f):
    return lambda t: f(t * 2) / 2 if t < 0.5 else 1 - f((1 - t) * 2) / 2


def _out(f):
    return lambda t: 1 - f(1 - t)


EASE = {
    'linear': lambda t: t,
    'easeInSine': _sine, 'easeOutSine': _out(_sine), 'easeInOutSine': _io(_sine),
    'easeInQuad': lambda t: t * t, 'easeOutQuad': _out(lambda t: t * t), 'easeInOutQuad': _io(lambda t: t * t),
    'easeInCubic': lambda t: t ** 3, 'easeOutCubic': _out(lambda t: t ** 3), 'easeInOutCubic': _io(lambda t: t ** 3),
    'easeOutBack': _out(_back), 'easeInBack': _back,
}
SHORT = {'lin': 'linear', 'is': 'easeInSine', 'os': 'easeOutSine', 'ios': 'easeInOutSine', 'iq': 'easeInQuad',
         'oq': 'easeOutQuad', 'ioq': 'easeInOutQuad', 'ic': 'easeInCubic', 'oc': 'easeOutCubic',
         'ioc': 'easeInOutCubic', 'ob': 'easeOutBack', 'ib': 'easeInBack'}

# ---------------------------------------------------------------- pose
DEFAULT = dict(
    drop=0.0,                 # pelvis height loss, px (body bone)
    bx=0.0, bz=0.0,           # body bone shift
    bp=0.0, by=0.0, br=0.0,   # whole-body rotation (pivot 0.7 block)
    px=0.0, pz=0.0,           # pelvis shift inside the model
    tp=0.0, ty=0.0, tr=0.0,   # spine bend about the pelvis
    look=None, hp=0.0, hy=0.0, hr=0.0,   # head: look-at target + offsets (or plain angles)
    rh=None, lh=None,         # hand targets: (frame, (a, b, c)), see hand_point()
    ra=None, la=None,         # plain arm angles instead of a hand target
    rr=0.0, lr=0.0,           # arm twist
    rs=(0.0, 0.0, 0.0), ls=(0.0, 0.0, 0.0),  # shoulder offset in torso frame
    rl=None, ll=None,         # leg angles (pitch, yaw, roll)
    rlift=0.0, llift=0.0,     # foot clearance
    ri=(0.0, 0.0, 0.0), li=(0.0, 0.0, 0.0),  # prop rotation inside the hand
    base_drop=0.0,            # height already lost by vanilla (sneak render offset)
)
LIMB_AXIS_X = {'ra': -1.0, 'la': 1.0, 'rl': 0.0, 'll': 0.0}


class Solved(dict):
    """bone -> {'rot': (p, y, r), 'pos': (jx, jy, jz)} plus debug data."""


def hand_point(state, frame, v):
    """World position of a hand target.
    'm'  : model space x, y, z
    't'  : torso space x, y (from the neck down), z
    'h'  : head space
    'la' / 'ra' / 'll' / 'rl' : cylinder around that limb: (distance from joint, angle, radius);
           angle 0 = the limb's front face (up, when the limb is raised forward), +90 = its +x side.
    """
    if frame == 'm':
        return v
    if frame == 't':
        return add(state['neck'], app(state['Rt'], v))
    if frame == 'h':
        return add(state['neck'], app(state['Rh'], v))
    origin, rot = state[frame]
    a = math.radians(v[1])
    return add(origin, app(rot, (LIMB_AXIS_X[frame] + v[2] * math.sin(a), v[0], -v[2] * math.cos(a))))


def euler(m):
    """Inverse of mat()."""
    return (math.degrees(math.atan2(m[2][1], m[2][2])), math.degrees(math.asin(clamp(-m[2][0], -1, 1))),
            math.degrees(math.atan2(m[1][0], m[0][0])))


def matmul(a, b):
    return tuple(tuple(sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)) for i in range(3))


def axis_rot(axis, c, s):
    x, y, z = axis
    t = 1 - c
    return ((c + x * x * t, x * y * t - z * s, x * z * t + y * s),
            (y * x * t + z * s, c + y * y * t, y * z * t - x * s),
            (z * x * t - y * s, z * y * t + x * s, c + z * z * t))


FORWARD = mat(-90, 0, 0)


def solve_arm(side, shoulder, target, twist, max_out):
    """Rigid-arm IK. The arm swings by the shortest arc from "straight forward", so the only
    singular direction is straight back; the shoulder slides to absorb reach that an elbow would."""
    d = sub(target, shoulder)
    dist = max(norm(d), 1e-6)
    slack = clamp(dist - REACH, -3.6, max_out)
    u = mul(d, 1.0 / dist)
    shoulder = add(shoulder, mul(u, slack))
    g = mul(app(FORWARD, REACH_LOCAL[side]), 1.0 / REACH)
    ax = (g[1] * u[2] - g[2] * u[1], g[2] * u[0] - g[0] * u[2], g[0] * u[1] - g[1] * u[0])
    sn, cs = norm(ax), g[0] * u[0] + g[1] * u[1] + g[2] * u[2]
    swing = axis_rot(mul(ax, 1.0 / sn), cs, sn) if sn > 1e-6 else ((1, 0, 0), (0, 1, 0), (0, 0, 1))
    tw = math.radians(twist)
    m = matmul(axis_rot(u, math.cos(tw), math.sin(tw)), matmul(swing, FORWARD))
    grip = add(shoulder, app(m, REACH_LOCAL[side]))
    return euler(m), shoulder, norm(sub(grip, target)), grip

def solve(pose, fp=False):
    q = pose
    out = Solved()
    pelvis = (q['px'], 12.0, q['pz'])
    rt = mat(q['tp'], q['ty'], q['tr'])
    neck = add(pelvis, app(rt, (0, -12, 0)))
    st = {'neck': neck, 'Rt': rt, 'Rh': mat(0, 0, 0)}
    out['torso'] = {'rot': (q['tp'], q['ty'], q['tr']), 'pos': (neck[0], -neck[1], neck[2])}

    # legs first: hands may be attached to them
    for side, key, lift, x in (('rightLeg', 'rl', 'rlift', -1.9), ('leftLeg', 'll', 'llift', 1.9)):
        ang = q[key]
        if ang is None:
            continue
        m = mat(*ang)
        hip = [pelvis[0] + x, 12.0, pelvis[2] + 0.1]
        floor = 24.0 - q['drop'] - q['base_drop']
        foot = hip[1] + app(m, (0, LEG, 0))[1]
        hip[1] += min(0.0, floor - foot) - q[lift]     # never push a foot through the floor
        st['rl' if key == 'rl' else 'll'] = (tuple(hip), m)
        out[side] = {'rot': tuple(ang), 'pos': (hip[0] - x, -(hip[1] - 12.0), hip[2] - 0.1)}

    shoulders = {
        'r': add(pelvis, app(rt, add((-5, -10, 0), q['rs']))),
        'l': add(pelvis, app(rt, add((5, -10, 0), q['ls']))),
    }
    out.err, out.grip = 0.0, {}
    order = ('l', 'r')
    if q['lh'] is not None and any(f == 'ra' for f, _ in _targets(q['lh'])):
        order = ('r', 'l')

    def head():
        hp, hy = 0.0, 0.0
        if q['look'] is not None:
            tgt = _mix(st, q['look'])
            d = sub(tgt, add(neck, (0, -4, -2)))
            n = max(norm(d), 1e-6)
            hp = clamp(math.degrees(math.asin(clamp(d[1] / n, -1, 1))), -40, 62)
            k = clamp((math.hypot(d[0], d[2]) - 1.0) / 6.0, 0, 1)      # looking straight down: no yaw
            hy = clamp(math.degrees(math.atan2(-d[0], max(0.5, -d[2]))), -60, 60) * k * k * (3 - 2 * k)
        rot = (hp + q['hp'], hy + q['hy'], q['hr'])
        st['Rh'] = mat(*rot)
        out['head'] = {'rot': rot, 'pos': (neck[0], -neck[1], neck[2])}

    def arm(side):
        bone, hk, ak, tw, x = (('rightArm', 'rh', 'ra', 'rr', -5.0) if side == 'r'
                               else ('leftArm', 'lh', 'la', 'lr', 5.0))
        s = shoulders[side]
        if q[hk] is not None:
            rot, s, err, grip = solve_arm(side, s, _mix(st, q[hk]), q[tw], 5.0 if fp else 3.4)
            out.err = max(out.err, err)
        elif q[ak] is not None:
            rot = tuple(q[ak])
            grip = add(s, app(mat(*rot), REACH_LOCAL[side]))
        else:
            return
        out.grip[side] = grip
        st['ra' if side == 'r' else 'la'] = (s, mat(*rot))
        out[bone] = {'rot': rot, 'pos': (s[0] - x, -(s[1] - 2.0), s[2])}

    needs_head = [q[k] is not None and any(f == 'h' for f, _ in _targets(q[k])) for k in ('rh', 'lh')]
    looks_at_arm = q['look'] is not None and any(f in ('la', 'ra') for f, _ in _targets(q['look']))
    if any(needs_head) or not looks_at_arm:
        head()
        for s in order:
            arm(s)
    else:
        for s in order:
            arm(s)
        head()

    out['body'] = {'rot': (q['bp'], q['by'], q['br']), 'pos': (q['bx'], -q['drop'], q['bz'])}
    out['rightItem'] = {'rot': q['ri'], 'pos': (0, 0, 0)}
    out['leftItem'] = {'rot': q['li'], 'pos': (0, 0, 0)}
    out.neck, out.Rt, out.Rh, out.drop = neck, rt, st['Rh'], q['drop']
    return out


def _targets(v):
    return [v] if isinstance(v[0], str) else [v[1], v[2]]


def _mix(st, v):
    if isinstance(v[0], str):
        return hand_point(st, v[0], v[1])
    k, a, b = v          # blend between two different frames
    pa, pb = hand_point(st, *a), hand_point(st, *b)
    return tuple(pa[i] + (pb[i] - pa[i]) * k for i in range(3))


def lerp_value(a, b, k):
    if a is None or b is None:
        return a
    if isinstance(a, (int, float)):
        return a + (b - a) * k
    if isinstance(a[0], str):
        if a[0] == b[0]:
            return (a[0], tuple(a[1][i] + (b[1][i] - a[1][i]) * k for i in range(3)))
        return (k, a, b)
    return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))


# ---------------------------------------------------------------- timeline
class Anim:
    def __init__(self, name, ticks, loop=False, fp=False, bones=None, **meta):
        self.name, self.ticks, self.loop, self.fp = name, ticks, loop, fp
        self.bones = bones or ('head', 'torso', 'rightArm', 'leftArm', 'rightItem', 'leftItem')
        self.keys = []          # (tick, pose, ease that arrives here)
        self.overlay = None     # fn(tick) -> {channel: delta}
        self.sounds, self.meta = [], meta
        self.worst_err = 0.0

    def key(self, tick, ease='ios', **changes):
        pose = dict(self.keys[-1][1]) if self.keys else dict(DEFAULT)
        for k in changes:
            if k not in DEFAULT:
                raise KeyError(k)
        pose.update(changes)
        if self.keys and tick <= self.keys[-1][0]:
            raise ValueError('%s: key %d is not after %d' % (self.name, tick, self.keys[-1][0]))
        self.keys.append((tick, pose, SHORT.get(ease, ease)))
        return self

    def close_loop(self, ease='ios'):
        """Repeat the first pose at the loop point (evaluated only, never exported twice)."""
        self.keys.append((self.ticks, dict(self.keys[0][1]), SHORT.get(ease, ease)))
        return self

    def sound(self, tick, name, volume=0.6, pitch=1.0):
        self.sounds.append([tick, name, volume, pitch])
        return self

    def pose_at(self, t):
        ks = self.keys
        i = 0
        while i + 1 < len(ks) and ks[i + 1][0] <= t:
            i += 1
        if i + 1 >= len(ks):
            pose = dict(ks[i][1])
        else:
            a, b = ks[i], ks[i + 1]
            k = EASE[b[2]]((t - a[0]) / float(b[0] - a[0]))
            pose = {c: lerp_value(a[1][c], b[1][c], k) for c in DEFAULT}
        if self.overlay:
            for c, d in self.overlay(t).items():
                v = pose[c]
                if v is None:
                    continue
                if isinstance(v, (int, float)):
                    pose[c] = v + d
                elif isinstance(v[0], str):
                    pose[c] = (v[0], add(v[1], d))
                elif len(v) == 3 and not isinstance(v[1], tuple):
                    pose[c] = add(v, d)
        return pose

    def frame(self, t):
        s = solve(self.pose_at(t), self.fp)
        self.worst_err = max(self.worst_err, s.err)
        return s

    # ------------------------------------------------------------ export
    def bake(self):
        frames = {t: self.frame(t) for t in range(0, self.ticks + 1)}
        for b in self.bones:                       # keep angles continuous
            prev = None
            for t in range(0, self.ticks + 1):
                r = frames[t][b]['rot']
                if prev is not None:
                    r = tuple(prev[i] + wrap(r[i] - prev[i]) for i in range(3))
                    frames[t][b] = {'rot': r, 'pos': frames[t][b]['pos']}
                prev = r
        rot_tol, pos_tol = (1.2, 0.2) if self.overlay else (3.0, 0.5)
        out = []                                   # (tick, easing that leaves this key)
        ks = self.keys
        for i in range(len(ks) - 1):
            a, b, ease = ks[i][0], ks[i + 1][0], ks[i + 1][2]
            f = EASE[ease]
            sparse = True
            for t in range(a + 1, b):
                k = f((t - a) / float(b - a))
                for bone in self.bones:
                    for ch, tol in (('rot', rot_tol), ('pos', pos_tol)):
                        va, vb, vt = frames[a][bone][ch], frames[b][bone][ch], frames[t][bone][ch]
                        if any(abs(va[j] + (vb[j] - va[j]) * k - vt[j]) > tol for j in range(3)):
                            sparse = False
                            break
                    if not sparse:
                        break
                if not sparse:
                    break
            if sparse:
                out.append((a, ease))
            else:                                  # curved hand path: sample the eased curve itself
                step = 1 if b - a <= 6 else 2
                out.extend((t, 'linear') for t in range(a, b, step))
        if not self.loop:
            out.append((ks[-1][0], 'easeInOutSine'))
        self.frames, self.export_keys = frames, out
        bones = {}
        for b in self.bones:
            rot, pos = {}, {}
            for t, e in out:
                fr = frames[t][b]
                rot[key_text(t)] = {'vector': [round(v, 2) + 0.0 for v in fr['rot']], 'easing': e}
                pos[key_text(t)] = {'vector': [round(v, 3) + 0.0 for v in fr['pos']], 'easing': e}
            bones[b] = {'rotation': _squash(rot)}
            if not b.endswith('Item'):
                bones[b]['position'] = _squash(pos)
        body = {'animation_length': length_value(self.ticks)}
        if self.loop:
            body['loop'] = True
        body['bones'] = bones
        return {'format_version': '1.8.0', 'animations': {self.name: body}}


def _squash(track):
    """Drop keys that repeat both neighbours (constant stretches)."""
    keys = list(track)
    keep = {}
    for i, k in enumerate(keys):
        if 0 < i < len(keys) - 1:
            v = track[k]['vector']
            if v == track[keys[i - 1]]['vector'] and v == track[keys[i + 1]]['vector']:
                continue
        keep[k] = track[k]
    if len(keep) == 2 and len({tuple(v['vector']) for v in keep.values()}) == 1:
        first = next(iter(keep))
        return {first: keep[first]}
    return keep


# ---------------------------------------------------------------- mirroring
_SWAP = {'rh': 'lh', 'ra': 'la', 'rr': 'lr', 'rs': 'ls', 'rl': 'll', 'rlift': 'llift', 'ri': 'li'}
_SWAP.update({v: k for k, v in list(_SWAP.items())})
_NEG = {'bx', 'by', 'br', 'px', 'ty', 'tr', 'hy', 'hr'}


def _mir(c, v):
    if v is None:
        return None
    if c in _NEG or c in ('rr', 'lr'):
        return -v
    if isinstance(v, (int, float)):
        return v
    if isinstance(v[0], str):
        f, p = v
        nf = {'ra': 'la', 'la': 'ra', 'rl': 'll', 'll': 'rl'}.get(f, f)
        return (nf, (p[0], -p[1], p[2]) if nf in LIMB_AXIS_X else (-p[0], p[1], p[2]))
    if c in ('rs', 'ls'):
        return (-v[0], v[1], v[2])
    return (v[0], -v[1], -v[2])


def mirror(a, name):
    m = Anim(name, a.ticks, a.loop, a.fp,
             tuple(b.replace('right', '#').replace('left', 'right').replace('#', 'left') for b in a.bones), **a.meta)
    m.keys = [(t, {_SWAP.get(c, c): _mir(c, v) for c, v in p.items()}, e) for t, p, e in a.keys]
    if a.overlay:
        src = a.overlay
        m.overlay = lambda t: {_SWAP.get(c, c): _mir(c, d) if c not in ('rh', 'lh') else (-d[0], d[1], d[2])
                               for c, d in src(t).items()}
    m.sounds = [list(s) for s in a.sounds]
    for k in ('prop_r', 'prop_l'):
        m.meta.pop(k, None)
    if a.meta.get('prop_r'):
        m.meta['prop_l'] = a.meta['prop_r']
    if a.meta.get('prop_l'):
        m.meta['prop_r'] = a.meta['prop_l']
    return m
