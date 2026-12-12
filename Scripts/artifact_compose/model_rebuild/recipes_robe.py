"""交领法衣。躯干、空袖、披帛和裙摆共同使用肩、腰与衣缘截面。"""

from __future__ import annotations

from itertools import pairwise
from math import cos, pi, sin, tau

from .builder import ModelBuilder
from .drapery import braid, brocade, sash
from .motifs import diamond_rune, jewel, star_rune


def build_robe(module: str, variant: str) -> ModelBuilder | None:
    factory = _FACTORIES.get(module)
    return factory(variant) if factory else None


def _gown_point(variant, index, section):
    y, w, d, fold = section
    a = tau * index / 24
    wave = cos(8 * a + 0.7 * y)
    flare = max(0, -y)
    r = 1 + fold * wave
    side = sin(a)
    train = 0.11 * flare * flare * cos(a)
    if variant == "crane_split":
        train += 0.17 * flare * max(0, cos(a)) ** 12
    elif variant == "star_veil":
        train -= 0.072 * flare * cos(6 * a)
    return (w * r * side + 0.04 * flare**2, y + train + flare * 0.036 * wave, d * r * cos(a) - 0.084 * flare)


def _crest(mesh, variant):
    # 后肩的弧形云肩。底端贴到后腰，背纹沿衣脊延伸。
    for side in (-1, 1):
        sash(
            mesh,
            "cape",
            [
                (side * x, y, z, w, side * t)
                for x, y, z, w, t in (
                    (0.136, 0.856, -0.128, 0.116, 0.078),
                    (0.195, 0.698, -0.224, 0.204, 0.096),
                    (0.204, 0.466, -0.221, 0.158, 0.084),
                    (0.163, 0.272, -0.218, 0.122, 0.069),
                    (0.092, 0.087, -0.20, 0.088, 0.048),
                    (0, -0.077, -0.195, 0.007, 0),
                )
            ],
        )
        brocade(
            mesh,
            "pinion",
            [
                (side * x, y, z)
                for x, y, z in ((0.041, 0.33, -0.263), (0.248, 0.449, -0.273), (0.312, 0.636, -0.23))
            ],
        )
    mesh.ring("roundel", "ridge", "polished_metal", (0.178, 0.178), (0.15, 0.15), 0.045, 16, (0, 0.548, -0.271))
    mesh.disc("roundel_ground", "right", "silk", 0.153, 0.153, 0.032, 16, (0, 0.548, -0.262))
    if variant == "star_veil":
        star_rune(mesh, "north_star", (0, 0.548, -0.306), 0.133, points=6)
    else:
        mesh.ribbon(
            "crane_wings",
            "edge",
            "silk",
            ((-0.124, 0.569), (-0.088, 0.597), (0, 0.526), (0.088, 0.597), (0.124, 0.569)),
            0.034,
            0.025,
            (0, 0, -0.304),
        )
        mesh.ribbon(
            "crane_neck",
            "gem",
            "jade",
            ((-0.046, 0.444), (0.03, 0.577), (0.016, 0.632), (-0.037, 0.608)),
            0.026,
            0.028,
            (0, 0, -0.317),
        )


def robe_body(variant: str) -> ModelBuilder:
    mesh = ModelBuilder()
    # 中空领口接圆肩，腰下放量并分出有明暗面的纵褶。
    sections = [
        (0.86, 0.154, 0.137, 0),
        (0.82, 0.246, 0.178, 0),
        (0.698, 0.409, 0.193, 0.025),
        (0.514, 0.368, 0.225, 0.038),
        (0.186, 0.264, 0.181, 0.044),
        (0.019, 0.226, 0.151, 0.04),
        (-0.16, 0.265, 0.188, 0.068),
        (-0.48, 0.384, 0.254, 0.085),
        (-0.804, 0.532, 0.314, 0.103),
        (-0.975, 0.585, 0.362, 0.11),
        (-1.034, 0.6, 0.362, 0.11),
    ]
    for j, (a, b) in enumerate(pairwise(sections)):
        for i in range(24):
            channel = "trim" if j == 9 else "cloth"
            if j >= 5 and i % 3 == 1:
                channel = "left" if variant != "crane_split" else "fold"
            mesh.face(
                "skirt" if j > 4 else "bodice",
                channel,
                "silk",
                [_gown_point(variant, k, s) for k, s in ((i, a), (i + 1, a), (i + 1, b), (i, b))],
            )
    mesh.lathe("neck_lining", "right", "silk", ((0.151, 0.857), (0.12, 0.67), (0.064, 0.46)), 12, cap_bottom=False)
    for side in (-1, 1):
        # 前裾错叠，边线向两侧展开，露出里层裙褶。
        sweep = 0.09 if variant == "crane_split" else 0.025
        sections = [
            (side * x + shift, y, z, w, side * t)
            for x, shift, y, z, w, t in (
                (0.113, 0, 0.035, 0.173, 0.113, -0.045),
                (0.146, 0.018, -0.18, 0.198, 0.135, -0.054),
                (0.238, 0.023, -0.52, 0.245, 0.161, -0.095),
                (0.348 + sweep, 0.05, -0.784, 0.24, 0.151, -0.113),
                (0.493 + sweep, 0.061, -0.94, 0.182, 0.106, -0.124),
                (0.543 + sweep, 0.069, -1.065, 0.108, 0.013, -0.02),
            )
        ]
        sash(mesh, "overlap", sections, "fold" if variant == "star_veil" else "cloth", "left")
        brocade(mesh, "skirt_piping", [(x - side * w * 0.68, y, z + 0.061) for x, y, z, w, t in sections])
    if variant == "star_veil":
        for j in range(6):
            star_rune(
                mesh, "dipper", (0.084 * sin(j * 1.2), -0.178 - 0.127 * j, 0.218 + 0.022 * j), 0.042, points=4
            )
    if variant == "crane_split":
        for side in (-1, 1):
            sash(
                mesh,
                "long_tail",
                [
                    (side * x, y, z, w, t)
                    for x, y, z, w, t in (
                        (0.228, 0.094, 0.112, 0.048, 0),
                        (0.277, -0.147, 0.144, 0.052, 0.038),
                        (0.435, -0.526, 0.168, 0.076, 0.018),
                        (0.623, -0.823, 0.147, 0.068, -0.033),
                        (0.72, -0.912, 0.211, 0.043, 0.032),
                        (0.817, -0.884, 0.262, 0.002, 0),
                    )
                ],
                "trim",
                "fold",
            )
    _crest(mesh, variant)
    return mesh


def robe_collar(variant: str) -> ModelBuilder:
    mesh = ModelBuilder()
    high = variant == "high_cloud"
    mesh.lathe(
        "standing_collar",
        "right",
        "silk",
        ((0.195, 0.039), (0.172, 0.211 if high else 0.156), (0.139, 0.192 if high else 0.144), (0.126, 0.042)),
        16,
        cap_top=False,
        cap_bottom=False,
        offset=(0, 0, -0.088),
    )
    mesh.torus("collar_braid", "trim", "silk", 0.16, 0.017, 16, 4, (0, 0.21 if high else 0.153, -0.088))
    for side in (1, -1):
        # 交叠的两片领子延伸至腰带下，交点留出真实前后层次。
        offset = 0.032 if side == -1 else 0
        sections = [
            (side * x, y, z + offset, w, side * twist)
            for x, y, z, w, twist in (
                (0.152, 0.126, -0.076, 0.051, -0.08),
                (0.19, 0.018, 0.061, 0.079, -0.058),
                (0.156, -0.103, 0.126, 0.081, -0.028),
                (0.041, -0.307, 0.166, 0.069, -0.006),
                (-0.122, -0.543, 0.129, 0.054, 0.019),
                (-0.193, -0.837, 0.064, 0.019, 0.001),
            )
        ]
        sash(mesh, "crossed_lapel", sections, "trim" if high else "right", "fold")
        braid(
            mesh,
            "inner_piping",
            [(x - side * w * 0.73, y, z + 0.042) for x, y, z, w, _ in sections],
            0.022,
            "edge",
        )
        if variant in ("crane_stole", "feather_mantle"):
            for i in range(4):
                x = 0.24 + 0.057 * i
                sash(
                    mesh,
                    "shoulder_feather",
                    [
                        (side * x, 0.063 - i * 0.018, 0.043, 0.037, 0),
                        (side * (x + 0.036), -0.056 - i * 0.024, 0.118, 0.077, 0.021),
                        (side * (x + 0.106), -0.165 - i * 0.067, 0.143, 0.049, 0.032),
                        (side * (x + 0.165), -0.288 - i * 0.082, 0.128, 0.006, 0),
                    ],
                    "trim" if i % 2 else "fold",
                    "cloth",
                )
        if variant == "crane_stole":
            sash(
                mesh,
                "silk_scarf",
                [
                    (side * x, y, z, w, t)
                    for x, y, z, w, t in (
                        (0.226, 0.056, 0.004, 0.075, 0.007),
                        (0.355, -0.22, 0.158, 0.09, 0.036),
                        (0.38, -0.48, 0.171, 0.055, -0.033),
                        (0.33, -0.713, 0.173, 0.04, -0.024),
                        (0.461, -0.91, 0.214, 0.047, 0.036),
                        (0.702, -1.035, 0.197, 0.007, 0),
                    )
                ],
                "fold",
                "trim",
            )
    jewel(mesh, "clasp", (0.018, -0.371, 0.223), 0.06, material="gem")
    return mesh


def robe_sleeves(variant: str) -> ModelBuilder:
    mesh = ModelBuilder()
    width, run = {"flowing_pair": (0.448, 1.046), "feather_pair": (0.368, 1.005), "narrow_pair": (0.197, 0.959)}[
        variant
    ]
    # 沿斜垂的上臂到外翻袖口放样，袖口转向前方。袖筒内壁与滚边闭合。
    for side in (-1, 1):

        def ring(t, scale=1, hand=side):
            size = (0.169 + (width - 0.169) * t**1.53) * scale
            deep = (0.157 + 0.049 * t) * scale
            points = []
            for i in range(16):
                a = tau * i / 16
                vertical = cos(a) * size
                forward = deep * sin(a) * (1 + 0.08 * cos(4 * a))
                x = 0.251 + (run - 0.251) * t + 0.172 * vertical - 0.55 * t * forward
                y = 0.186 - 0.55 * t - 0.86 * (size / scale - 0.169) + vertical + 0.036 * sin(t * pi)
                z = 0.022 + 0.194 * t * t + forward
                points.append((hand * x, y, z))
            return points + [points[0]]

        rows = [ring(t) for t in (0, 0.198, 0.456, 0.68, 0.806, 0.847, 0.928, 0.954, 1)] + [
            ring(1, 0.842),
            ring(0.74, 0.72),
            ring(0.412, 0.684),
        ]
        for j, (a, b) in enumerate(pairwise(rows)):
            for i in range(16):
                channel = "left" if i in (1, 6, 9, 14) else "cloth"
                if j in (4, 7):
                    channel = "trim"
                if j == 5:
                    channel = "right"
                if j == 8:
                    channel = "edge"
                if j > 8:
                    channel = "right"
                mesh.face("cuff" if j > 3 else "sleeve", channel, "silk", (a[i], a[i + 1], b[i + 1], b[i]))
        mesh.face("lining", "right", "silk", rows[-1][:-1])
        for index in (2, 5):
            path = [ring(t)[index] for t in (0.145, 0.35, 0.55, 0.68, 0.795)]
            braid(mesh, "embroidered_fold", [(x, y, z + 0.024) for x, y, z in path], 0.019, "fold", "silk")
        if variant == "feather_pair":
            for i in range(4):
                x, y, z = ring(0.32 + i * 0.12)[3]
                sash(
                    mesh,
                    "plume",
                    [
                        (x, y + 0.12, z + 0.047, 0.024, 0),
                        (x - side * 0.037, y - 0.01, z + 0.094, 0.077, 0.015),
                        (x + side * 0.036, y - 0.154, z + 0.082, 0.051, 0.021),
                        (x + side * 0.141, y - 0.207, z + 0.076, 0.004, 0.012),
                    ],
                    "trim",
                    "fold",
                )
        if variant == "flowing_pair":
            x, y, z = ring(0.565)[4]
            brocade(
                mesh,
                "cuff_cloud",
                [
                    (x + side * u, y + v, z + 0.05)
                    for u, v in (
                        (-0.146, -0.132),
                        (-0.057, -0.121),
                        (0.034, -0.055),
                        (0.078, 0.041),
                        (0.013, 0.091),
                        (-0.051, 0.044),
                        (-0.008, -0.008),
                    )
                ],
                width=0.027,
            )
        if variant != "narrow_pair":
            x, y, z = ring(0.7)[4]
            diamond_rune(mesh, "cuff_inlay", (x, y, z + 0.021), 0.074, material="ridge", surface="jade")
            for i in range(3 if variant == "feather_pair" else 1):
                x, y, z = ring(0.92 - i * 0.107)[7]
                sash(
                    mesh,
                    "cuff_streamer",
                    [
                        (x, y, z, 0.036, 0),
                        (x + side * 0.083, y - 0.134, z + 0.034, 0.053, 0.038),
                        (x + side * (0.171 - i * 0.059), y - 0.237 - i * 0.062, z + 0.094, 0.004, 0.012),
                    ],
                    "trim",
                    "fold",
                )
    return mesh


def robe_belt(variant: str) -> ModelBuilder:
    mesh = ModelBuilder()
    for y, h, material in ((0, 0.132, "right"), (0.064, 0.025, "ridge"), (-0.064, 0.025, "trim")):
        mesh.frustum("waistband", material, "silk", (0.29, 0.233), (0.285, 0.231), h, 16, (0, y, -0.142))
    for side in (-1, 1):
        mesh.beveled_box(
            "clasp", "ridge", "polished_metal", (0.133, 0.102, 0.055), 0.012, (side * 0.139, 0, 0.079)
        )
    if variant == "ring_belt":
        mesh.ring("jade_ring", "edge", "jade", (0.106, 0.106), (0.057, 0.057), 0.059, 12, (0, 0, 0.14))
    else:
        mesh.extrude(
            "buckle",
            "edge",
            "polished_metal",
            ((0, 0.117), (0.133, 0), (0, -0.109), (-0.133, 0)),
            0.067,
            (0, 0, 0.115),
        )
        jewel(mesh, "belt_stone", (0, 0, 0.157), 0.067)
    for side in (-1, 1):
        end = 0.74 if variant == "cloud_knot" else 0.505
        sash(
            mesh,
            "ribbon",
            [
                (side * 0.09, -0.025, 0.108, 0.041, 0.01),
                (side * 0.138, -0.179, 0.129, 0.053, -0.01),
                (side * 0.102, -0.322, 0.154, 0.048, 0.027),
                (side * 0.199, -end, 0.179, 0.021, 0.01),
            ],
            "charm",
            "trim",
        )
    return mesh


def robe_hem(variant: str) -> ModelBuilder:
    mesh = ModelBuilder()
    if variant == "wave_border":
        for side in (-1, 1):
            brocade(
                mesh,
                "tide",
                [
                    (side * x, y, z)
                    for x, y, z in (
                        (0.03, 0.156, 0.291),
                        (0.137, 0.073, 0.273),
                        (0.219, 0.158, 0.251),
                        (0.382, 0.064, 0.216),
                        (0.504, 0.127, 0.128),
                    )
                ],
                width=0.027,
            )
    else:
        count = 3 if variant == "talisman_fringe" else 2
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.265
            sash(
                mesh,
                "hem_drop",
                [
                    (x, 0.275, 0.195, 0.072, 0),
                    (x, 0.14, 0.237, 0.073, 0.031),
                    (x * 1.22, -0.123, 0.23, 0.062, -0.021),
                    (x * 1.26, -0.205, 0.196, 0.004, 0),
                ],
                "fold",
                "cloth",
            )
            diamond_rune(mesh, "pendant", (x * 1.15, 0.022, 0.276), 0.049)
    return mesh


def robe_panel(variant: str) -> ModelBuilder:
    # 一体款也由同一版型缝制，保持原领口在局部 y=.78。
    wide = variant == "wide_blue"
    mesh = ModelBuilder()
    for name, part, height, depth in (
        ("body", robe_body("cloud_fall" if wide else "crane_split"), -0.14, 0),
        ("sleeve", robe_sleeves("flowing_pair" if wide else "narrow_pair"), 0.36, -0.02),
        ("neck", robe_collar("high_cloud" if wide else "crossed_jade"), 0.7, 0.088),
        ("belt", robe_belt("cloud_knot" if wide else "ring_belt"), -0.16, 0.142),
        ("hem", robe_hem("wave_border" if wide else "split_ribbons"), -1.05, 0.04),
    ):
        mesh.extend(part, offset=(0, height, depth), prefix=name + "_")
    return mesh


_FACTORIES = {
    "robe_body3d": robe_body,
    "robe_collar3d": robe_collar,
    "robe_sleeves3d": robe_sleeves,
    "robe_belt3d": robe_belt,
    "robe_hem3d": robe_hem,
    "robe_panel3d": robe_panel,
}
