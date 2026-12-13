"""方章、莲台和山岳印，按实际厚度分出印台、印围、印钮与阴阳文。"""

from itertools import pairwise
from math import cos, sin, tau

from .builder import ModelBuilder
from .motifs import jewel, trigram
from .relief import seal_script


def _step(mesh, name, width, depth, low, high, cut, material, surface="jade"):
    mesh.beveled_box(name, material, surface, (width, high - low, depth), cut, (0, (high + low) * 0.5, 0))


def _key_fret(mesh, width, height, depth, y):
    # 四面的回纹由同一铸带折回，角柱遮住接缝。
    for face in range(4):
        panel = ModelBuilder()
        w, d = (width, depth) if face % 2 == 0 else (depth, width)
        count = round((w - 0.144) / height)
        pitch = (w - 0.144) / count
        tile = ModelBuilder()
        tile.ribbon(
            "key",
            "ridge",
            "polished_metal",
            ((-0.49, -0.38), (-0.49, 0.38), (0.341, 0.38), (0.341, -0.094), (-0.084, -0.094), (-0.084, 0.095)),
            0.116,
            0.1,
        )
        for i in range(count):
            panel.extend(
                tile, scale=(pitch, height, 0.13), offset=(pitch * (i - (count - 1) * 0.5), y, d * 0.5 + 0.008)
            )
        mesh.extend(panel, rotation=(0, face * 90, 0), prefix=f"face_{face}_")


def seal_base(variant):
    mesh = ModelBuilder()
    lotus = variant == "lotus_plinth"
    if lotus:
        mesh.lathe(
            "foot",
            "right",
            "jade",
            ((0.651, -0.226), (0.713, -0.185), (0.674, -0.115), (0.573, 0.024), (0.582, 0.073)),
            16,
        )
        for i in range(12):
            petal = ModelBuilder()
            for side in (-1, 1):
                outline = (
                    (0, -0.182, 0.692),
                    (0.153 * side, -0.034, 0.653),
                    (0, 0.114, 0.626),
                    (0, -0.032, 0.744),
                )
                petal.face("lotus", "top" if side == 1 else "left", "jade", outline)
                petal.ribbon(
                    "tip",
                    "edge",
                    "polished_metal",
                    ((side * 0.153, -0.034), (0, 0.114)),
                    0.023,
                    0.045,
                    (0, 0, 0.648),
                )
            mesh.extend(petal, rotation=(0, i * 30, 0))
        mesh.torus("lip", "ridge", "polished_metal", 0.681, 0.026, 16, 4, (0, -0.198, 0))
    else:
        cut = 0.144 if variant == "octagonal_step" else 0.047
        _step(mesh, "platform", 1.426, 1.176, -0.225, -0.177, cut, "ridge", "polished_metal")
        _step(mesh, "jade", 1.39, 1.146, -0.18, 0.028, cut, "right")
        _key_fret(mesh, 1.39, 0.172, 1.146, -0.077)
        _step(mesh, "foot", 1.426, 1.176, 0.014, 0.076, cut, "edge", "polished_metal")
    stamp = ModelBuilder()
    seal_script(stamp, 0)
    mesh.extend(stamp, scale=(1.491 if lotus else 1.98, 1, 1.38 if lotus else 1.88), offset=(0, -0.229, 0))
    return mesh


def seal_body(variant):
    mesh = ModelBuilder()
    if variant == "round_dragon":
        mesh.lathe(
            "drum",
            "top",
            "jade",
            ((0.553, 0), (0.612, 0.055), (0.527, 0.122), (0.496, 0.365), (0.588, 0.429), (0.522, 0.486)),
            20,
        )
        for y, r in ((0.068, 0.591), (0.396, 0.556), (0.471, 0.538)):
            mesh.torus("binding", "ridge", "polished_metal", r, 0.026, 20, 4, (0, y, 0))
        for i in range(12):
            spiral = ModelBuilder()
            spiral.ribbon(
                "whorl",
                "edge",
                "polished_metal",
                ((-0.094, 0.131), (0.098, 0.298), (0.01, 0.351), (-0.058, 0.297)),
                0.034,
                0.047,
                (0, 0, 0.505),
            )
            mesh.extend(spiral, rotation=(0, i * 30, 0))
        return mesh
    tall = variant == "tall_tablet"
    w, d, h = (0.984, 0.894, 0.654) if tall else (1.25, 1.016, 0.416)
    _step(mesh, "stone", w, d, 0, h, 0.065, "top", "stone" if tall else "jade")
    for y in (0.033, h - 0.061):
        _step(mesh, "band", w + 0.073, d + 0.073, y - 0.03, y + 0.03, 0.061, "ridge", "polished_metal")
    for x in (-1, 1):
        for z in (-1, 1):
            mesh.beveled_box(
                "post",
                "metal",
                "aged_metal",
                (0.106, h, 0.106),
                0.025,
                (x * (w / 2 - 0.041), h / 2, z * (d / 2 - 0.041)),
            )
    for face in range(1, 4):
        panel = ModelBuilder()
        width, depth = (d, w) if face % 2 else (w, d)
        panel.beveled_box("stone", "left", "jade", (width - 0.236, h - 0.169, 0.019), 0.021, (0, h / 2, depth / 2))
        for side in (-1, 1):
            path = ((0, 0.0), (0.102, 0.083), (0.239, 0.079), (0.295, -0.016), (0.206, -0.055), (0.165, -0.007))
            panel.ribbon(
                "scroll",
                "edge",
                "polished_metal",
                [(side * x, y) for x, y in path],
                0.027,
                0.024,
                (0, h / 2, depth / 2 + 0.013),
            )
        jewel(panel, "stud", (0, h / 2, depth / 2 + 0.025), 0.061)
        mesh.extend(panel, rotation=(0, 90 * face, 0))
    return mesh


def mountain_range(single=False):
    # 同一条山脊由不同高度的折面构成，近山压住远山底部。
    mesh = ModelBuilder()
    peaks = (
        (-0.271, -0.076, 0.556, 0.208),
        (0.206, -0.14, 0.679, 0.196),
        (-0.049, -0.095, 0.85, 0.245),
        (-0.179, 0.095, 0.369, 0.214),
        (0.169, 0.097, 0.491, 0.178),
        (0.287, 0.037, 0.231, 0.104),
    )
    if single:
        peaks = ((0, 0, 0.818, 0.312), (-0.237, 0.004, 0.406, 0.146), (0.241, 0.064, 0.307, 0.176))
    for i, (x, z, h, r) in enumerate(peaks):
        layers = []
        for t, w, bend in (
            (0, 1, 0),
            (0.32, 0.799, 0.067),
            (0.498, 0.546, -0.034),
            (0.739, 0.416, -0.22),
            (0.821, 0.307, -0.12),
            (0.995, 0.092, -0.274),
        ):
            row = []
            for j in range(9):
                angle = j * tau / 9 + i * 0.437
                radius = r * w * (0.89 + 0.164 * cos(j * 5.83 + i * 1.24))
                row.append(
                    (
                        x + r * bend + radius * cos(angle),
                        0.037 + h * (t + 0.056 * sin(4 * angle) * sin(t * 3.14)),
                        z + radius * sin(angle),
                    )
                )
            layers.append(row + [row[0]])
        for n, (a, b) in enumerate(pairwise(layers)):
            for j in range(9):
                stone = ("left", "top", "metal", "right")[j % 4]
                mesh.face(
                    "face",
                    "edge" if n == 4 else stone,
                    "jade",
                    (a[j], a[j + 1], b[j + 1], b[j]),
                )
        mesh.face("peak", "edge", "crystal", layers[-1][:-1])
    for s in (-1, 1):
        mesh.ribbon(
            "hill_mist",
            "ridge",
            "polished_metal",
            [
                (s * x, y)
                for x, y in (
                    (-0.418, 0.121),
                    (-0.245, 0.104),
                    (-0.109, 0.186),
                    (0.043, 0.181),
                    (0.102, 0.119),
                    (0.054, 0.091),
                )
            ],
            0.035,
            0.074,
            (0, 0.045 * s, 0.294 * s),
        )
    mesh.ribbon(
        "spring",
        "water",
        "crystal",
        ((-0.023, 0.413), (-0.056, 0.261), (-0.03, 0.173), (-0.122, 0.033)),
        0.043,
        0.054,
        (0, 0, 0.155),
    )
    return mesh


def _cliff_scenery(amber):
    mesh = ModelBuilder()
    # 崖顶宽平、崖脚外放；瀑布贴着中景断崖折下，水面连接到山脚的浅潭。
    hills = (
        (-0.308, -0.16, 0.846, 0.238),
        (0.018, -0.246, 1.137, 0.253),
        (0.334, -0.156, 0.62, 0.211),
        (-0.222, 0.081, 0.465, 0.227),
        (0.169, 0.076, 0.723, 0.209),
        (0.399, 0.158, 0.284, 0.126),
    )
    for i, (x, z, h, r) in enumerate(hills):
        layers = []
        for t, spread, shear in (
            (0, 1.18, 0),
            (0.173, 1.12, 0.06),
            (0.44, 0.764, -0.07),
            (0.765, 0.66, 0.02),
            (0.823, 0.763, 0.077),
            (0.964, 0.706, 0.079),
            (1, 0.504, 0.121),
        ):
            row = []
            for j in range(10):
                angle = j * tau / 10 + i * 0.471
                radius = r * spread * (1 + 0.18 * cos(4 * angle + i))
                row.append(
                    (
                        x + r * shear + radius * cos(angle),
                        h * (t + 0.034 * sin(3 * angle) * t),
                        z + 0.92 * radius * sin(angle),
                    )
                )
            layers.append(row + [row[0]])
        for n, (a, b) in enumerate(pairwise(layers)):
            for j in range(10):
                stone = ("left", "right", "top", "metal", "top")[j % 5]
                mesh.face(
                    "crag",
                    "ridge" if n == 5 else stone,
                    "stone" if amber else "jade",
                    (a[j], a[j + 1], b[j + 1], b[j]),
                )
        mesh.face("mesa", "top", "jade", layers[-1][:-1])
    for i, (x, y, z, scale) in enumerate(
        ((-0.305, 0.807, -0.141, 0.84), (0.056, 1.076, -0.216, 1), (-0.256, 0.432, 0.078, 0.713))
    ):
        pine = ModelBuilder()
        pine.ribbon(
            "trunk", "handle", "wood", ((0, -0.055), (0.047, 0.09), (-0.035, 0.193), (0.023, 0.243)), 0.037, 0.051
        )
        for u, v, w in ((-0.094, 0.155, 0.127), (0.088, 0.181, 0.117), (-0.024, 0.241, 0.157)):
            pine.ellipsoid("needles", "right", "jade", (w, 0.033, 0.087), 8, 3, (u, v, 0))
            pine.ellipsoid("canopy", "top", "jade", (w * 0.863, 0.035, 0.071), 8, 3, (u, v + 0.027, 0))
        mesh.extend(pine, scale=(scale, scale, scale), offset=(x, y, z), prefix=f"pine_{i}_")
    for offset, width, channel in ((0, 0.122, "water"), (-0.031, 0.026, "glint"), (0.04, 0.013, "edge")):
        mesh.ribbon(
            "cascade",
            channel,
            "crystal",
            [(x + offset, y) for x, y in ((0.18, 0.713), (0.157, 0.473), (0.166, 0.197), (0.106, 0.016))],
            width,
            0.032,
            (0, 0, 0.296 + (0.021 if offset else 0)),
        )
    mesh.ellipsoid("pool", "water", "crystal", (0.373, 0.041, 0.146), 12, 3, (0.038, 0.041, 0.314))
    for x, y, z in ((-0.321, 0.301, 0.275), (0.304, 0.45, -0.006), (0.067, 0.667, -0.375)):
        mesh.ribbon(
            "cloud",
            "edge",
            "polished_metal",
            ((-0.227, 0), (-0.102, 0.031), (-0.044, 0.092), (0.055, 0.071), (0.119, 0.01), (0.248, 0)),
            0.034,
            0.06,
            (x, y, z),
        )
    return mesh


def seal_mountain(variant):
    mesh = ModelBuilder()
    mesh.extend(seal_base("octagonal_step" if variant == "amber" else "square_bevel"), offset=(0, -0.498, 0))
    _step(mesh, "foothills", 1.288, 1.025, -0.427, -0.252, 0.086, "left")
    _step(mesh, "binding", 1.32, 1.078, -0.306, -0.237, 0.053, "ridge", "polished_metal")
    mesh.extend(
        _cliff_scenery(variant == "amber"), offset=(0, -0.249, 0), scale=(-1 if variant == "amber" else 1, 0.91, 1)
    )
    return mesh


def seal_crown(variant):
    mesh = ModelBuilder()
    _step(mesh, "pedestal", 0.768, 0.612, -0.003, 0.073, 0.066, "ridge", "polished_metal")
    if variant in ("mountain_peak", "mountain_range"):
        mesh.extend(mountain_range(variant == "mountain_peak"), scale=(1, 0.921, 1), offset=(0, 0.025, 0))
        return mesh
    dragon = variant == "dragon_loop"
    if dragon:
        mesh.ring("coil", "top", "jade", (0.359, 0.307), (0.218, 0.161), 0.186, 18, (0, 0.324, -0.065))
        for i in range(8):
            a = i * 0.411
            mesh.ellipsoid(
                "mane",
                "ridge",
                "polished_metal",
                (0.046, 0.067, 0.094),
                6,
                3,
                (0.31 * cos(a), 0.358 + 0.278 * sin(a), -0.035),
            )
    else:
        mesh.ellipsoid("haunch", "top", "stone", (0.294, 0.237, 0.228), 10, 5, (0, 0.257, -0.062))
        mesh.ribbon(
            "tail",
            "ridge",
            "jade",
            ((-0.211, 0.146), (-0.425, 0.273), (-0.343, 0.469), (-0.259, 0.42)),
            0.073,
            0.078,
            (0, 0, -0.042),
        )
    head = ModelBuilder()
    head.ellipsoid("skull", "top", "jade", (0.225, 0.192, 0.154), 10, 5)
    head.ellipsoid("muzzle", "main", "jade", (0.156, 0.094, 0.124), 8, 4, (0, -0.089, 0.12))
    head.beveled_box("nose", "right", "stone", (0.124, 0.059, 0.065), 0.022, (0, -0.055, 0.228))
    for side in (-1, 1):
        x = side * 0.11
        head.extrude(
            "horn",
            "edge",
            "polished_metal",
            [
                (side * a, b)
                for a, b in ((0.094, 0.096), (0.232, 0.32 if dragon else 0.217), (0.217, 0.089), (0.148, 0.053))
            ],
            0.095,
        )
        head.ribbon(
            "brow",
            "ridge",
            "polished_metal",
            ((0.026 * side, 0.013), (side * 0.158, 0.091), (side * 0.244, 0.085)),
            0.044,
            0.092,
            (0, 0, 0.128),
        )
        jewel(head, "eye", (x, 0, 0.149), 0.042, material="core", surface="emissive")
        for i in range(3):
            head.ellipsoid(
                "whorl",
                "metal",
                "aged_metal",
                (0.071, 0.074, 0.082),
                7,
                3,
                (side * (0.191 - i * 0.022), 0.051 - i * 0.097, 0.05),
            )
        mesh.ellipsoid("paw", "top", "jade", (0.099, 0.079, 0.115), 7, 4, (side * 0.201, 0.127, 0.217))
    mesh.extend(head, offset=(0.143 if dragon else 0, 0.493 if dragon else 0.405, 0.146))
    return mesh


def seal_face(variant):
    mesh = ModelBuilder()
    if variant == "heaven_script":
        for s in (-1, 1):
            for j in range(2):
                path = (
                    (0.053, -0.054),
                    (0.197, -0.054),
                    (0.197, 0.051),
                    (0.037, 0.051),
                    (0.037, -0.014),
                    (0.125, -0.014),
                )
                mesh.ribbon(
                    "script",
                    "ridge",
                    "polished_metal",
                    [(s * x, y) for x, y in path],
                    0.023,
                    0.027,
                    (s * j * 0.224, 0.001, 0.011),
                )
    elif variant == "eight_trigrams":
        trigram(mesh, "seal_trigram", (0, 0, 0.021), 0.137, material="ridge", surface="polished_metal")
        jewel(mesh, "center", (0, 0, 0.034), 0.043)
    else:
        for side in (-1, 1):
            # 两翼顺圆身向后收，宝珠嵌于正面。
            wing = ModelBuilder()
            wing.ribbon(
                "wing",
                "ridge",
                "polished_metal",
                [(side * x, y) for x, y in ((0.031, 0.009), (0.141, 0.097), (0.263, 0.059), (0.327, 0.156))],
                0.039,
                0.058,
            )
            mesh.extend(wing, rotation=(0, side * 19, 0), offset=(0, 0, 0.021))
        mesh.ring("socket", "ridge", "polished_metal", (0.133, 0.132), (0.091, 0.086), 0.085, 12)
        jewel(mesh, "eye", (0, 0, 0.014), 0.096, material="gem", surface="jade")
    return mesh
