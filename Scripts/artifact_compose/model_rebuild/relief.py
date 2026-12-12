"""立体饰件。轮廓、棱线、接缝均保留为实际模型几何。"""

import itertools
import math

from .builder import ModelBuilder
from .motifs import diamond_rune, jewel, small_bell, star_rune


def folded_leaf(mesh, name, sections, left, right, surface, thickness=0.025):
    """以一系列左缘、脊、右缘放样。可弯折的薄片同时有背面和封边。"""
    for row, (a, b) in enumerate(itertools.pairwise(sections)):
        for column, color in enumerate((left, right)):
            points = a[column], a[column + 1], b[column + 1], b[column]
            mesh.face(name, color, surface, points)
            back = [(x, y, z - thickness) for x, y, z in reversed(points)]
            mesh.face(name + "_back", color, surface, back)
            for i, j in ((0, 1), (1, 2), (2, 3), (3, 0)):
                if (
                    (i == 0 and row == 0)
                    or (i == 2 and row == len(sections) - 2)
                    or (i == 1 and column == 1)
                    or (i == 3 and column == 0)
                ):
                    mesh.face(
                        name + "_rim", "ridge", "polished_metal", (points[i], points[j], back[3 - j], back[3 - i])
                    )


def star_blade():
    mesh = ModelBuilder()
    # 剑脊分成双锋，中段留空，玉髓由两道金桥夹持。
    for side in (-1, 1):
        halves = []
        for y, inner, outer in (
            (0, 0, 0.11),
            (0.25, 0.026, 0.26),
            (0.48, 0.10, 0.23),
            (1.52, 0.062, 0.16),
            (1.92, 0, 0.19),
            (2.25, 0, 0.14),
            (2.7, 0, 0.005),
        ):
            halves.append(
                (
                    (side * inner, y, 0.012),
                    (side * (0.58 * inner + 0.42 * outer), y, 0.089),
                    (side * outer, y, 0.005),
                )
            )
        for face in (-1, 1):
            for a, b in itertools.pairwise(halves):
                for i, channel in enumerate(("metal", "edge")):
                    mesh.face(
                        "twin_edge",
                        channel,
                        "crystal" if i == 0 else "polished_metal",
                        [(x, y, face * z) for x, y, z in (a[i], a[i + 1], b[i + 1], b[i])],
                    )
                for i in (0, 2):
                    if face > 0 and (a[i][0] or b[i][0]):
                        mesh.face(
                            "bevel",
                            "ridge",
                            "polished_metal",
                            [a[i], b[i], (*b[i][:2], -b[i][2]), (*a[i][:2], -a[i][2])],
                        )
        mesh.ribbon(
            "guard_quillon",
            "ridge",
            "polished_metal",
            ((0, 0.11), (side * 0.21, 0.24), (side * 0.31, 0.53)),
            0.044,
            0.12,
        )
    for y in (0.52, 1.44):
        mesh.extrude(
            "bridge", "ridge", "polished_metal", ((-0.17, 0), (0, 0.1), (0.17, 0), (0, -0.1)), 0.095, (0, y, 0)
        )
        jewel(mesh, "star", (0, y, 0.02), 0.084, material="gem", surface="emissive")
    mesh.box("tang", "metal", "aged_metal", (0.185, 0.15, 0.1), (0, -0.046, 0))
    return mesh


def mountain_range():
    mesh = ModelBuilder()
    mesh.beveled_box("plinth", "ridge", "polished_metal", (0.73, 0.13, 0.58), 0.05, (0, 0.05, 0))
    for i, (x, z, h, r) in enumerate(
        (
            (-0.26, -0.04, 0.58, 0.21),
            (0.26, -0.09, 0.46, 0.21),
            (0.04, -0.08, 0.89, 0.28),
            (-0.12, 0.16, 0.4, 0.19),
            (0.17, 0.16, 0.32, 0.16),
        )
    ):
        peak = ModelBuilder()
        for j in range(6):

            def slope(k, t, r=r, h=h):
                angle = k * math.tau / 6
                radius = r * (1 - t) * (1 if k % 2 else 0.8)
                return (radius * math.cos(angle) - t * t * 0.09, 0.09 + t * h, radius * math.sin(angle))

            for base, top, color in ((0, 0.68, "top" if j % 2 else "right"), (0.68, 0.98, "edge")):
                peak.face(
                    "ridge",
                    color,
                    "jade" if not base else "crystal",
                    (slope(j, base), slope(j + 1, base), slope(j + 1, top), slope(j, top)),
                )
        mesh.extend(peak, rotation=(0, i * 43, 0), offset=(x, 0, z), prefix=f"peak_{i}_")
    mesh.ribbon(
        "cloud_path",
        "edge",
        "polished_metal",
        ((-0.38, 0.18), (-0.14, 0.16), (0.08, 0.27), (0.31, 0.24)),
        0.04,
        0.05,
        (0, 0, 0.31),
    )
    return mesh


def seal_script(mesh, bottom):
    stamp = ModelBuilder()
    stamp.box("stamp", "metal", "aged_metal", (0.63, 0.54, 0.024))
    for side in (-1, 1):
        stamp.box("frame", "edge", "polished_metal", (0.61, 0.024, 0.02), (0, side * 0.25, 0.02))
        stamp.box("frame", "edge", "polished_metal", (0.024, 0.52, 0.02), (side * 0.293, 0, 0.02))
    paths = (
        (
            (-0.23, 0.18),
            (-0.05, 0.18),
            (-0.05, 0.05),
            (-0.22, 0.05),
            (-0.22, -0.18),
            (-0.05, -0.18),
            (-0.05, -0.06),
        ),
        (
            (0.03, -0.2),
            (0.03, 0.18),
            (0.22, 0.18),
            (0.22, 0.06),
            (0.12, 0.06),
            (0.12, -0.08),
            (0.22, -0.08),
            (0.22, -0.2),
        ),
    )
    for path in paths:
        stamp.ribbon("seal_script", "main", "jade", path, 0.043, 0.027, (0, 0, 0.023))
    mesh.extend(stamp, rotation=(90, 0, 0), offset=(0, bottom, 0))


def chime():
    mesh = ModelBuilder()
    mesh.lathe(
        "bronze",
        "metal",
        "aged_metal",
        (
            (0.21, 0.56),
            (0.35, 0.49),
            (0.41, 0.24),
            (0.45, -0.26),
            (0.53, -0.58),
            (0.46, -0.58),
            (0.39, -0.26),
            (0.335, 0.22),
            (0.27, 0.41),
            (0.13, 0.47),
        ),
        16,
    )
    for y, r in ((0.43, 0.367), (0.31, 0.398), (0.015, 0.435), (-0.23, 0.461), (-0.46, 0.51)):
        mesh.torus("band", "ridge", "polished_metal", r, 0.018, 16, 4, (0, y, 0))
    for i in range(8):
        panel = ModelBuilder()
        for y in (0.22, 0.10, -0.105):
            for x in (-0.08, 0.08):
                panel.ellipsoid(
                    "boss", "edge", "polished_metal", (0.048, 0.041, 0.061), 6, 2, (x, y, 0.421 - y * 0.085)
                )
        diamond_rune(panel, "inscription", (0, -0.34, 0.475), 0.085, material="main", surface="jade")
        mesh.extend(panel, rotation=(0, i * 45, 0), prefix=f"panel_{i}_")
    return mesh


def incense_lid():
    mesh = ModelBuilder()
    mesh.lathe(
        "rim",
        "rim",
        "aged_metal",
        ((0.53, -0.055), (0.61, -0.018), (0.59, 0.038), (0.49, 0.06)),
        20,
        cap_top=False,
        cap_bottom=False,
    )
    petal = ModelBuilder()
    sections = []
    for y, r, w in (
        (0.025, 0.545, 0.153),
        (0.1, 0.447, 0.078),
        (0.195, 0.328, 0.048),
        (0.305, 0.205, 0.063),
        (0.333, 0.132, 0.04),
    ):
        sections.append(((-w, y, r), (0, y + 0.022, r + 0.04), (w, y, r)))
    folded_leaf(petal, "pierced_petal", sections, "ridge", "metal", "polished_metal", 0.04)
    for i in range(10):
        mesh.extend(petal, rotation=(0, i * 36, 0), prefix=f"arch_{i}_")
    mesh.lathe(
        "finial", "ridge", "polished_metal", ((0.165, 0.3), (0.2, 0.345), (0.084, 0.382), (0.09, 0.421)), 12
    )
    jewel(mesh, "cap", (0, 0.466, 0), 0.105, material="gem")
    return mesh


def phoenix_frame():
    mesh = ModelBuilder()
    mesh.ring("rim", "metal", "aged_metal", (0.681, 0.681), (0.541, 0.541), 0.135, 32)
    mesh.ring("lip", "ridge", "polished_metal", (0.598, 0.598), (0.549, 0.549), 0.165, 32)
    for side in (-1, 1):
        for i in range(5):
            vane = ModelBuilder()
            sections = []
            for x, y, w in (
                (0.58, -0.15, 0.046),
                (0.689, -0.084, 0.095),
                (0.78, 0.04, 0.057),
                (0.81, 0.22, 0.004),
            ):
                sections.append(((side * (x - w), y, 0.024), (side * x, y, 0.106), (side * (x + w), y, 0.024)))
            folded_leaf(vane, "wing", sections, "edge", "main", "polished_metal")
            jewel(vane, "inlay", (side * 0.649, -0.085, 0.1), 0.042)
            mesh.extend(vane, rotation=(0, 0, side * (i * 24 - 43)), prefix=f"wing_{side}_{i}_")
    return mesh


def peacock_fan():
    mesh = ModelBuilder()
    for i in range(-4, 5):
        plume = ModelBuilder()
        h = 1.28 - 0.008 * i * i
        sections = []
        for t, w in ((0, 0.015), (0.48, 0.095), (0.71, 0.157), (0.84, 0.132), (0.95, 0.075), (1, 0.002)):
            x = 0.086 * t * t
            sections.append(((x - w, h * t, 0.01), (x, h * t, 0.059), (x + w, h * t, 0.01)))
        folded_leaf(plume, "plume", sections, "cloth", "fold", "silk")
        plume.ribbon(
            "quill",
            "edge",
            "polished_metal",
            ((0, 0), (0.02, h * 0.52), (0.052, h * 0.79)),
            0.019,
            0.021,
            (0, 0, 0.064),
        )
        plume.faceted_disc(
            "eye", "ridge", "polished_metal", 0.092, 0.137, 0.025, 0.018, 10, (0.055, h * 0.802, 0.073)
        )
        plume.faceted_disc("iris", "gem", "jade", 0.064, 0.09, 0.021, 0.03, 9, (0.055, h * 0.82, 0.096))
        diamond_rune(plume, "pupil", (0.055, h * 0.81, 0.133), 0.039)
        plume.ribbon(
            "spine",
            "trim",
            "polished_metal",
            ((0, 0.01), (0.022, h * 0.48), (0.061, h * 0.9)),
            0.025,
            0.029,
            (0, 0, -0.021),
        )
        mesh.extend(plume, rotation=(0, 0, i * 13), offset=(0, -0.38, 0.012 * i), prefix=f"plume_{i}_")
    return mesh


def vine_gourd():
    mesh = ModelBuilder()
    profile = (
        (0.15, 0.84),
        (0.28, 0.74),
        (0.39, 0.54),
        (0.36, 0.34),
        (0.2, 0.17),
        (0.245, 0.05),
        (0.47, -0.10),
        (0.55, -0.32),
        (0.555, -0.51),
        (0.415, -0.78),
        (0.2, -0.88),
    )
    mesh.lathe("calabash", "metal", "jade", profile, 20)
    for y, r in ((0.17, 0.20), (0.114, 0.224), (-0.79, 0.4)):
        mesh.torus("binding", "ridge", "polished_metal", r, 0.024, 20, 4, (0, y, 0))
    branch = ModelBuilder()
    for sign in (-1, 1):
        sections = []
        for r, y in profile[4:]:
            angle = sign * (0.15 + 0.46 * math.sin((0.17 - y) * math.pi))

            def point(a, dr=0, r=r, y=y):
                return (math.sin(a) * (r + dr), y, math.cos(a) * (r + dr))

            sections.append((point(angle - 0.05), point(angle, 0.047), point(angle + 0.05)))
        folded_leaf(branch, "vine", sections, "edge", "ridge", "polished_metal")
    branch.extrude(
        "bud", "gem", "crystal", ((0, 0.14), (-0.085, 0), (0, -0.14), (0.085, 0)), 0.045, (0, -0.327, 0.557)
    )
    for i in range(5):
        mesh.extend(branch, rotation=(0, i * 72, 0), prefix=f"stem_{i}_")
    return mesh


def star_orbit():
    mesh = ModelBuilder()
    for ring, (radius, angle, bank) in enumerate(((0.66, 63, 27), (0.805, -48, -27))):
        track = ModelBuilder()
        track.ring(
            "rail", "ridge", "polished_metal", (radius, radius), (radius - 0.036, radius - 0.036), 0.041, 32
        )
        for i in range(12):
            tick = ModelBuilder()
            if i % 3:
                tick.box("tick", "edge", "polished_metal", (0.024, 0.08, 0.06), (0, radius - 0.017, 0))
            else:
                jewel(tick, "star", (0, radius - 0.017, 0), 0.067, material="gem", surface="crystal")
            track.extend(tick, rotation=(0, 0, i * 30), prefix=f"node_{i}_")
        mesh.extend(track, rotation=(angle, 0, bank), prefix=f"orbit_{ring}_")
    return mesh


def crane_stole():
    mesh = ModelBuilder()
    for side in (-1, 1):
        sections = []
        for x, y, z, w in (
            (0.13, 0.202, 0, 0.092),
            (0.275, 0.122, 0.11, 0.108),
            (0.43, 0.01, 0.158, 0.136),
            (0.56, -0.285, 0.207, 0.117),
            (0.51, -0.59, 0.236, 0.09),
            (0.348, -0.82, 0.248, 0.059),
            (0.42, -0.96, 0.2, 0.003),
        ):
            sections.append(((side * (x - w), y, z), (side * x, y, z + 0.052), (side * (x + w), y, z)))
        folded_leaf(mesh, "stole", sections, "cloth", "fold", "silk")
        for j in range(3):
            feather = ModelBuilder()
            feather.extrude(
                "pinion",
                "trim" if j % 2 else "main",
                "silk",
                ((-0.068, 0.034), (0, 0.115), (0.075, 0.024), (0.014, -0.29)),
                0.046,
            )
            mesh.extend(
                feather,
                rotation=(0, 0, side * (24 + j * 16)),
                offset=(side * (0.274 + j * 0.097), 0.079 - j * 0.053, 0.211),
                prefix=f"wing_{side}_{j}_",
            )
        mesh.ribbon(
            "lapel",
            "trim",
            "polished_metal",
            ((side * 0.158, 0.17), (side * 0.115, -0.045), (-side * 0.217, -0.498)),
            0.06,
            0.034,
            (0, 0, 0.191 + 0.022 * side),
        )
    jewel(mesh, "brooch", (0, -0.208, 0.239), 0.08)
    return mesh


def river_banner():
    mesh = ModelBuilder()
    # 旗幅与金边在同一张曲面采样，三道流苏随布面拧转。
    for i in range(14):

        def vertex(k, v):
            t = k / 14
            x = t * (1.39 - (0.29 if 0.18 < abs(v) < 0.38 else 0.05) * t**6)
            y = v * (1 - 0.13 * t) + 0.105 * math.sin(t * 7) - 0.096 * t
            return x, y, 0.165 * math.sin(t * 8 + v * 1.8) * t + 0.014

        rows = (0.54, 0.485, 0.3, 0.1, 0, -0.1, -0.3, -0.485, -0.54)
        for j, (a, b) in enumerate(itertools.pairwise(rows)):
            edge = j in (0, 7)
            mesh.face(
                "trim" if edge else "silk",
                "trim" if edge else ("fold" if j in (3, 4) else "cloth"),
                "polished_metal" if edge else "silk",
                (vertex(i, a), vertex(i, b), vertex(i + 1, b), vertex(i + 1, a)),
            )
    mesh.ring(
        "solar_disc", "ridge", "polished_metal", (0.215, 0.215), (0.156, 0.156), 0.055, 16, (0.41, 0.017, 0.093)
    )
    star_rune(mesh, "sun", (0.41, 0.017, 0.12), 0.133, points=8)
    for y in (-0.412, 0.39):
        mesh.box("hoist", "rim", "polished_metal", (0.205, 0.095, 0.19), (0.018, y, 0))
    return mesh


def pagoda_roof():
    mesh = ModelBuilder()
    # 八个屋面各有下弯的檐口，出角向上挑起。
    for i in range(8):
        panel = ModelBuilder()
        for j in range(-2, 2):

            def point(u, t, dy=0):
                radius = 0.29 + 0.386 * t
                return (0.4142 * radius * u, 0.149 - 0.244 * (2 * t - t * t) + 0.136 * u * u * t * t + dy, radius)

            for row in range(3):
                a, b = row / 3, (row + 1) / 3
                panel.face(
                    "tile",
                    "metal" if j % 2 else "right",
                    "jade",
                    (point(j / 2, a), point((j + 1) / 2, a), point((j + 1) / 2, b), point(j / 2, b)),
                )
                if j != 1:
                    continue
                panel.face(
                    "hip",
                    "ridge",
                    "polished_metal",
                    (point(1, a, 0.018), point(0.89, a, 0.018), point(0.89, b, 0.018), point(1, b, 0.018)),
                )
            panel.face(
                "fascia",
                "edge",
                "polished_metal",
                (point(j / 2, 1), point((j + 1) / 2, 1), point((j + 1) / 2, 1, -0.044), point(j / 2, 1, -0.044)),
            )
        panel.box("hook", "ridge", "polished_metal", (0.024, 0.15, 0.025), (0.27, -0.04, 0.66))
        small_bell(panel, "chime", (0.27, -0.143, 0.66), 0.119)
        mesh.extend(panel, rotation=(0, 45 * i, 0), prefix=f"cornice_{i}_")
    mesh.frustum(
        "deck", "rim", "aged_metal", (0.34, 0.34), (0.316, 0.316), 0.22, 8, (0, 0.047, 0), start_angle=22.5
    )
    return mesh


def mirror_studs(mesh, depth):
    """背钮、绳孔和分区铸纹，给镜背一个能辨明正反的轮廓。"""
    mesh.ring("outer_border", "rim", "polished_metal", (0.51, 0.51), (0.474, 0.474), 0.042, 24, (0, 0, depth))
    mesh.ring(
        "cord_loop", "ridge", "polished_metal", (0.124, 0.133), (0.062, 0.067), 0.065, 12, (0, 0, depth - 0.069)
    )
    for i in range(8):
        vane = ModelBuilder()
        vane.extrude(
            "grain",
            "ridge",
            "polished_metal",
            ((-0.042, 0.342), (0, 0.28), (0.042, 0.342), (0, 0.414)),
            0.034,
            (0, 0, depth - 0.018),
        )
        for x in (-0.096, 0.096):
            vane.ellipsoid("stud", "edge", "jade", (0.03, 0.03, 0.032), 6, 3, (x, 0.41, depth - 0.019))
        mesh.extend(vane, rotation=(0, 0, 45 * i), prefix=f"arc_{i}_")


def robe_train(mesh):
    """背部两片叠褶从肩胛延伸到下摆，沿褶线收金边。"""
    for side in (-1, 1):
        strips = []
        for y, x, w, z in (
            (0.855, 0.135, 0.14, -0.038),
            (0.58, 0.18, 0.16, -0.097),
            (0.12, 0.127, 0.123, -0.125),
            (-0.32, 0.176, 0.18, -0.158),
            (-0.68, 0.23, 0.232, -0.184),
            (-0.928, 0.296, 0.194, -0.158),
        ):
            strips.append(((side * (x - w), y, z), (side * x, y - 0.028, z - 0.071), (side * (x + w), y, z)))
        folded_leaf(mesh, "train", strips, "cloth", "fold", "silk")
        mesh.ribbon(
            "yoke",
            "trim",
            "polished_metal",
            ((side * 0.306, 0.682), (side * 0.245, 0.462), (0, 0.292)),
            0.042,
            0.037,
            (0, 0, -0.185),
        )
    mesh.ring("crest", "trim", "polished_metal", (0.158, 0.158), (0.125, 0.125), 0.037, 14, (0, 0.55, -0.184))
    star_rune(mesh, "crest_light", (0, 0.55, -0.216), 0.089, points=5, material="gem", surface="jade")


def grip_socket(mesh):
    mesh.lathe(
        "throat", "ridge", "aged_metal", ((0.12, -0.125), (0.164, -0.068), (0.146, 0.075), (0.094, 0.136)), 8
    )
    for y in (-0.096, 0.095):
        mesh.torus("lip", "edge", "polished_metal", 0.138, 0.019, 10, 4, (0, y, 0))


def bell_arch():
    mesh = ModelBuilder()
    mesh.lathe("shoulder", "ridge", "polished_metal", ((0.218, -0.184), (0.243, -0.116), (0.16, -0.063)), 12)
    for side in (-1, 1):
        mesh.ribbon(
            "arch",
            "metal",
            "aged_metal",
            ((side * 0.098, -0.108), (side * 0.212, 0.055), (side * 0.183, 0.23), (0, 0.356)),
            0.091,
            0.116,
        )
        mesh.ribbon(
            "hook",
            "edge",
            "polished_metal",
            ((side * 0.16, 0.195), (side * 0.3, 0.244), (side * 0.324, 0.146)),
            0.041,
            0.06,
        )
    jewel(mesh, "keystone", (0, 0.322, 0), 0.079)
    mesh.ribbon("cord", "ridge", "polished_metal", ((0, 0.32), (0, 0.109)), 0.024, 0.039)
    diamond_rune(mesh, "arch_core", (0, 0.1, 0), 0.071)
    return mesh
