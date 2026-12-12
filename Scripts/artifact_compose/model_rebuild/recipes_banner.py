"""横展令旗和垂挂魂幡。纹饰、包边与实际悬挂点用同一布面采样。"""

from itertools import pairwise
from math import cos, pi, sin, tau

from .builder import ModelBuilder
from .drapery import braid, sash
from .motifs import diamond_rune, jewel, small_bell


def _standard(u, v):
    depth = 0.241 * sin(u * 7.2 + v * 1.32) * u**0.64 + 0.055 * sin(u * 15 - v) * u
    height = 0.56 - 1.286 * v + 0.128 * sin(u * 7.42 - v * 0.85) * u**0.55 - 0.086 * u
    tip = 0.125 * cos(4 * pi * v) - 0.073 * sin(pi * v)
    return (0.054 + 1.824 * u + tip * u**4, height, depth)


def _streamer(u, v):
    # 横梁下悬。两道尾部随深度卷向不同方向，幡身中间有明显的燕尾缺口。
    slit = 0.69 * max(0, 1 - abs(u - 0.5) * 2.55) ** 1.5
    width = 1.246 - 0.18 * v + 0.165 * sin(pi * v)
    x = 0.74 + (u - 0.5) * width + 0.152 * v * v + 0.122 * sin(7 * v) * v
    y = 0.518 - 1.86 * v + slit * v**3 + 0.075 * sin(3 * pi * u) * v
    return x, y, (0.135 * sin(10 * u + 3 * v) + 0.10 * sin(8 * v)) * v**0.65


def banner_anchor(variant):
    vertical = variant in ("swallow_tail_pennon", "spirit_script_streamer")
    surface = _streamer if vertical else _standard
    return {
        "attach": (0, 0.56, 0),
        "focus": surface(0.5, 0.353) if vertical else surface(0.39, 0.48),
        "tail": surface(0.934, 0.967),
    }


def _embroidery(mesh, surface, vertical, variant):
    # 绣纹先在摊平的布料上画，再细分投到风褶，正反两面都能看见。
    def stitch(path, width, channel="trim"):
        for sign in (1, -1):
            points = []
            for a, b in pairwise(path):
                for j in range(3):
                    x, y = [m + (n - m) * j / 3 for m, n in zip(a, b)]
                    u, v = (0.5 + x / 1.24, 0.353 - y / 1.86) if vertical else (0.39 + x / 1.824, 0.48 - y / 1.286)
                    px, py, pz = surface(u, v)
                    points.append((px, py, pz + 0.032 * sign))
            x, y = path[-1]
            u, v = (0.5 + x / 1.24, 0.353 - y / 1.86) if vertical else (0.39 + x / 1.824, 0.48 - y / 1.286)
            px, py, pz = surface(u, v)
            points.append((px, py, pz + 0.032 * sign))
            braid(mesh, "embroidery", points, width, channel, "silk")

    if vertical:
        # 双面垂绣与尾角符纹，揭示两条分叉的垂边。
        for u in (0.07, 0.93):
            for dz in (-0.026, 0.026):
                path = [surface(u, i / 19) for i in range(1, 19)]
                braid(mesh, "silver_piping", [(x, y, z + dz) for x, y, z in path], 0.038, "edge", "polished_metal")
                x, y, z = surface(0.21 if u < 0.5 else 0.79, 0.759)
                diamond_rune(mesh, "ward", (x, y, z + dz), 0.084, material="gem", surface="emissive")
    if variant == "swallow_tail_pennon":
        for side in (-1, 1):

            def horn(path, width, channel="edge", s=side):
                stitch([(s * x * 1.148, y * 1.09) for x, y in path], width * 1.223, channel)

            horn(((0.11, 0.193), (0.273, 0.272), (0.349, 0.432), (0.341, 0.225), (0.26, 0.13)), 0.061)
            horn(
                (
                    (0, 0.187),
                    (0.137, 0.209),
                    (0.288, 0.109),
                    (0.253, -0.066),
                    (0.157, -0.156),
                    (0.11, -0.282),
                    (0.0, -0.3),
                ),
                0.071,
            )
            horn(((0.044, 0.016), (0.213, 0.07), (0.154, -0.025), (0.077, -0.031)), 0.064, "gem")
            horn(((0.305, 0.033), (0.406, 0.087), (0.35, -0.087), (0.25, -0.128)), 0.044)
            horn(((0.095, -0.129), (0.102, -0.241)), 0.047, "edge")
            horn(((0.146, -0.292), (0.24, -0.454), (0.193, -0.667)), 0.036, "ridge")
        stitch(((0, 0.165), (-0.046, 0.072), (0, 0.03), (0.046, 0.072), (0, 0.165)), 0.027, "gem")
    elif variant == "spirit_script_streamer":
        stitch(((0, 0.437), (0, -0.49)), 0.055, "edge")
        for d in (0.31, 0.04, -0.222):
            stitch(((-0.266, d + 0.084), (-0.172, d), (0.176, d), (0.267, d + 0.084)), 0.047)
            stitch(((-0.134, d), (-0.172, d - 0.123), (-0.24, d - 0.152)), 0.042, "gem")
            stitch(((0.134, d), (0.172, d - 0.123), (0.24, d - 0.152)), 0.042, "gem")
    else:
        for r, w, c in ((0.335, 0.032, "ridge"), (0.20, 0.064, "trim")):
            stitch([(r * cos(tau * i / 20), r * sin(tau * i / 20)) for i in range(21)], w, c)
        count = 8 if variant == "river_banner" else 4
        stitch(
            [
                (
                    (0.143 if i % 2 == 0 else 0.056) * cos(pi * i / count),
                    (0.143 if i % 2 == 0 else 0.056) * sin(pi * i / count),
                )
                for i in range(count * 2 + 1)
            ],
            0.043,
            "gem",
        )
        for side in (-1, 1):
            for j in range(3):
                y = 0.2 - j * 0.152
                stitch(
                    [
                        (side * x, v)
                        for x, v in (
                            (0.255, y - 0.12),
                            (0.441, y - 0.034),
                            (0.513, y + 0.074),
                            (0.57 if side < 0 else 0.77 - j * 0.064, y + 0.084),
                        )
                    ],
                    0.041 if j else 0.071,
                    "edge" if j else "trim",
                )
        if variant == "river_banner":
            stitch(((0.456, -0.302), (0.62, -0.35), (0.754, -0.276), (0.66, -0.211), (0.606, -0.256)), 0.035)


def banner_cloth(variant):
    mesh = ModelBuilder()
    vertical = variant in ("swallow_tail_pennon", "spirit_script_streamer")
    surface = _streamer if vertical else _standard
    u = [0, 0.027, 0.049] + [i / 16 for i in range(1, 16)] + [0.95, 0.974, 1]
    v = [0, 0.032, 0.064] + [i / 12 for i in range(1, 12)] + [0.936, 0.968, 1]
    for i, (a, b) in enumerate(pairwise(u)):
        for j, (c, d) in enumerate(pairwise(v)):
            edge = min(i, j, len(u) - 2 - i, len(v) - 2 - j)
            channel = "cloth"
            if edge == 0:
                channel = "trim"
            elif edge == 1:
                channel = "right"
            elif (i == 2 or i == len(u) - 4) and j % 2 == 0:
                channel = "ridge"
            mesh.face("silk", channel, "silk", (surface(a, c), surface(b, c), surface(b, d), surface(a, d)))
    _embroidery(mesh, surface, vertical, variant)
    if vertical:
        mesh.lathe("crossbeam", "ridge", "polished_metal", ((0.07, 0.45), (0.067, 0.65)), 8)
        mesh.box("beam", "metal", "aged_metal", (1.644, 0.081, 0.087), (0.71, 0.577, 0))
        for x in (0.175, 0.471, 0.971, 1.306):
            mesh.box("loops", "trim", "silk", (0.104, 0.166, 0.117), (x, 0.538, 0))
        jewel(mesh, "beam_end", (1.545, 0.577, 0), 0.091)
        for i, x in enumerate((0.087, 1.457)):
            side = 2 * i - 1
            sash(
                mesh,
                "flanking_silk",
                [
                    (x, 0.533, 0, 0.052, 0),
                    (x + 0.108 * side, 0.29, 0.048, 0.066, 0.047),
                    (x + 0.188 * side, -0.175, 0.135, 0.074, -0.048),
                    (x + 0.107 * side, -0.49, 0.176, 0.066, -0.04),
                    (x + 0.127 * side, -0.839, 0.224, 0.036, 0.045),
                    (x + 0.29 * side, -1.129, 0.215, 0.004, 0),
                ],
                "charm",
                "fold",
            )
    else:
        for y in (0.46, -0.073, -0.639):
            mesh.box("loop", "rim", "polished_metal", (0.228, 0.09, 0.237), (0.031, y, 0))
        for j in range(6):
            x, y, z = surface(0.11 + j * 0.129, 0.98)
            sash(
                mesh,
                "fringe",
                [
                    (x, y, z, 0.052, 0),
                    (x + 0.056, y - 0.118, z + 0.035, 0.054, -0.02),
                    (x + 0.156, y - 0.202, z + 0.098, 0.004, 0.011),
                ],
                "trim",
                "charm",
            )
        for i in range(2):
            braid(
                mesh,
                "pennant",
                [
                    (0.023, 0.643, 0.006),
                    (0.416, 0.842 - i * 0.089, -0.097),
                    (0.947, 0.757 - i * 0.118, -0.193),
                    (1.371, 0.905 - i * 0.134, -0.03),
                    (1.923 - i * 0.24, 0.801 - i * 0.17, 0.144),
                ],
                0.075 if i == 0 else 0.026,
                "charm" if i == 0 else "edge",
                "silk",
            )
    x, y, z = banner_anchor(variant)["tail"]
    mesh.ring("eyelet", "edge", "polished_metal", (0.078, 0.078), (0.041, 0.041), 0.072, 10, (x, y, z))
    return mesh


def banner_tassel(variant):
    mesh = ModelBuilder()
    mesh.ring("knot", "ridge", "polished_metal", (0.061, 0.083), (0.032, 0.049), 0.056, 10, (0, 0.143, 0))
    jewel(mesh, "bead", (0, 0.055, 0.012), 0.062)
    if variant == "jade_tablet":
        mesh.beveled_box("jade", "main", "jade", (0.17, 0.295, 0.046), 0.027, (0, -0.107, 0))
        diamond_rune(mesh, "glyph", (0, -0.111, 0.043), 0.064)
    else:
        for side in (-1, 1):
            if variant == "twin_silk":
                sash(
                    mesh,
                    "streamer",
                    [
                        (0, 0.074, 0, 0.026, 0),
                        (0.052 * side, -0.094, 0.066, 0.046, 0.028),
                        (0.179 + 0.104 * side, -0.298, 0.111, 0.045, -0.03),
                        (0.239 + 0.155 * side, -0.451 + 0.063 * side, 0.084, 0.005, 0.017),
                    ],
                    "charm",
                    "trim",
                )
            else:
                braid(mesh, "rope", [(0, 0.074, 0), (side * 0.112, -0.117, 0)], 0.029, "wrap", "silk")
                small_bell(mesh, "bell", (side * 0.119, -0.162, 0), 0.213)
    return mesh
