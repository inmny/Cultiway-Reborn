"""沿衣料和幡布的曲面生成褶面、滚边、刺绣与有自由端的带子。"""

import math
from itertools import pairwise


def strip(mesh, name, material, surface, rows):
    for (a, b), (c, d) in pairwise(rows):
        mesh.face(name, material, surface, (a, b, d, c))


def braid(mesh, name, path, width, material="trim", surface="polished_metal"):
    """沿三维折线缝上一条窄边，始终朝向衣料的正面。"""
    rows = []
    for i, (x, y, z) in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        half = width * 0.5 / max(0.00001, math.hypot(dx, dy))
        rows.append(((x - dy * half, y + dx * half, z), (x + dy * half, y - dx * half, z)))
    strip(mesh, name, material, surface, rows)


def sash(mesh, name, sections, base="cloth", shadow="fold"):
    """用中心、半宽及扭转量描述披帛。三条纵向棱线共用同一个弯曲截面。"""
    rows = []
    for x, y, z, w, twist in sections:
        rows.append(
            (
                (x - w, y, z - twist),
                (x - 0.73 * w, y, z - 0.73 * twist + 0.005),
                (x + 0.22 * w, y - 0.012, z + 0.034),
                (x + w, y, z + twist),
            )
        )
    for i, material in enumerate(("trim", base, shadow)):
        strip(mesh, name, material, "silk", [(row[i], row[i + 1]) for row in rows])


def brocade(mesh, name, path, color="edge", width=0.024):
    """在弯曲的布料上绣出有暗衬的轮廓。"""
    braid(mesh, name + "_ground", path, width * 1.85, "right", "silk")
    braid(mesh, name, [(x, y, z + 0.008 if z >= 0 else z - 0.008) for x, y, z in path], width, color, "silk")
