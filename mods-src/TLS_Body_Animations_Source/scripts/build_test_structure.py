#!/usr/bin/env python3
"""Writes the empty 3x3x3 template used by the game tests."""
import gzip
import os
import struct

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'src/gametest/resources/data/tls_body_animations_test/structure/empty.nbt')


def name(t, n):
    return bytes([t]) + struct.pack('>H', len(n)) + n.encode()


def ints(n, v):
    return name(9, n) + bytes([3]) + struct.pack('>i', len(v)) + b''.join(struct.pack('>i', x) for x in v)


stone = name(8, 'Name') + struct.pack('>H', 15) + b'minecraft:stone' + b'\0'
blocks = b''.join(ints('pos', (x, 0, z)) + name(3, 'state') + struct.pack('>i', 0) + b'\0' for x in range(3) for z in range(3))
root = name(10, '') + name(3, 'DataVersion') + struct.pack('>i', 3955) + ints('size', (3, 3, 3)) \
    + name(9, 'palette') + bytes([10]) + struct.pack('>i', 1) + stone + name(9, 'blocks') + bytes([10]) + struct.pack('>i', 9) + blocks \
    + name(9, 'entities') + bytes([10]) + struct.pack('>i', 0) + b'\0'
with open(OUT, 'wb') as f:
    f.write(gzip.compress(root, mtime=0))