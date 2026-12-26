"""以正式东人 v3 的十二套身体为基准，独立制作各文化衣冠。用 Python 与 numpy 运行。"""
import copy
import json
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
ASSET = "Cultiway.EasternHuman"
OUT = ROOT / "Art/Worldfall" / ASSET / "native-culture-v4"
PRODUCTION = ROOT / "Content/Worldfall/Models" / ASSET / "models.json"
# 衣长、下摆宽度、袖口宽度、领缘、内衬、织锦、甲片。取自原图色区，按游戏光照调整。
STYLE = {
    "1":        (.18, 1., 1., "ebbb55", "f1e6c6", "ac3753", "829197"),
    "chunqiu":  (.10, .91, 1.23, "e5b75e", "f4e0b1", "862a28", "72503b"),
    "tang":     (.22, 1.07, 1.18, "f4e8c9", "649f9d", "bc4039", "657683"),
    "song":     (.12, .82, .95, "f3ead3", "d79d9b", "75343d", "585869"),
    "yuan":     (.26, .82, .75, "edd391", "6dbdc2", "37648a", "939796"),
    "ming":     (.13, 1.03, 1.06, "f5edd5", "ebad47", "ab303d", "993844"),
    "qing":     (.23, .78, .78, "23253b", "6d9cc5", "b22431", "385275"),
    "modern":   (.49, .65, .61, "faf7ec", "424251", "212533", "495f42"),
    "fusang":   (.14, .81, 1.30, "eeeadf", "c59538", "982f2b", "4e4d60"),
    "chaoxian": (.18, .95, 1.14, "f4edda", "50a491", "9e3840", "327462"),
}
TRIM, LINING, BROCADE, STEEL, INK, GOLD, PEARL, RED = range(51, 59)
SKIN, HAIR, SHIRT, DARK = 0, 1, 3, 4
LIMIT = (4000, 2600, 1100)


def unit(v):
    """保留各点方向，拒绝无效法线。"""
    length = np.linalg.norm(v, axis=1, keepdims=True)
    assert np.all(length > 1e-13)
    return v / length


class Part:
    """同一关节上的三角面、着色及法线，保持原始部件序号。"""

    def __init__(self, part):
        self.p = part
        self.xyz = np.array(part["Pos"], float).reshape(-1, 3)
        self.normals = np.array(part["Nrm"], float).reshape(-1, 3)
        self.faces = np.array(part["Tri"], int).reshape(-1, 3)
        self.colors = np.array(part["Slot"], int)

    def keep(self, mask):
        self.faces, self.colors = self.faces[mask], self.colors[mask]

    def rings(self, color, rows, n, smooth=False, phase=0):
        """用自下向上的椭圆截面做实体，首末封口，方冠用四边截面。"""
        angle = np.arange(n) * (np.pi * 2 / n) + phase
        v = np.vstack([np.column_stack((x + w*np.cos(angle), y + d*np.sin(angle), np.full(n, z)))
                       for x, y, z, w, d in rows])
        faces = [(0, j+1, j) for j in range(1, n-1)]
        for i in range(0, len(v)-n, n):
            for j in range(n):
                a, b = i+j, i+(j+1) % n
                faces.extend(((a, b, b+n), (a, b+n, a+n)))
        i = len(v)-n
        faces.extend((i, i+j, i+j+1) for j in range(1, n-1))
        f = np.array(faces)
        normals = np.cross(v[f[:, 1]]-v[f[:, 0]], v[f[:, 2]]-v[f[:, 0]])
        if smooth:
            accum = np.zeros_like(v)
            for j in range(3):
                np.add.at(accum, f[:, j], normals)
            normals = unit(accum)
        else:
            v, normals = v[f.ravel()], np.repeat(unit(normals), 3, axis=0)
            f = np.arange(len(v)).reshape(-1, 3)
        self.faces = np.vstack((self.faces, f + len(self.xyz)))
        self.xyz = np.vstack((self.xyz, v))
        self.normals = np.vstack((self.normals, normals))
        self.colors = np.append(self.colors, np.full(len(f), color))

    def band(self, color, x, y, z, w, d, h, n=4, taper=1., shift=0., back=0.):
        scale = 2**.5 if n == 4 else 1
        self.rings(color, [(x, y, z, w*scale, d*scale),
                           (x+shift, y+back, z+h, w*taper*scale, d*taper*scale)], n, phase=np.pi/n)

    def finish(self):
        """仅合并位置、法线均相同的点，保留布料内外两面、硬边和原动作轴。"""
        if not len(self.faces):
            return
        values, inverse = np.unique(np.hstack((self.xyz, self.normals)).round(6), axis=0, return_inverse=True)
        used, idx = np.unique(inverse.ravel()[self.faces].ravel(), return_inverse=True)
        v, n = np.split(values[used], 2, axis=1)
        a, b, c = v[idx.ravel().reshape(-1, 3)].transpose(1, 0, 2)
        normal = np.cross(b-a, c-a)
        assert np.all(np.isfinite(v)) and np.allclose(np.linalg.norm(n, axis=1), 1, atol=.00001)
        assert self.colors.min() >= 0 and self.colors.max() < 64
        axis = np.abs(normal).argmax(axis=1)
        self.p.update(Pos=v.ravel().tolist(), Nrm=n.ravel().tolist(), Tri=idx.ravel().tolist(),
                      Axis=axis.tolist(), Slot=self.colors.tolist())


def portrait(head, face, beard, female, warrior, level, style, role):
    """保留原完整后脑和五官，按脸部位置调整下颌、眉眼和唇形。"""
    jaw = (.95 if female else 1.03) + (.03 if warrior else 0)
    vertices = np.unique(head.faces[head.colors == SKIN])
    x, y, z = head.xyz[vertices].T
    influence = np.clip((.958-z)/.05, 0, 1) * np.clip((z-.884)/.016, 0, 1)
    head.xyz[vertices, 0] *= 1+(jaw-1)*influence
    x, y, z = face.xyz.T
    eyes = (z > .997) & (z < 1.020)
    z[eyes] += (z[eyes]-(1.011 if female else 1.009)) * .33
    brows = z >= 1.020
    slope, weight = {
        "1": (.06, 1.12), "chunqiu": (.27, 1.55), "tang": (.10, 1.58), "song": (-.13, .97),
        "yuan": (.02, 1.83), "ming": (.18, 1.42), "qing": (-.18, 1.24), "modern": (.06, 1.27),
        "fusang": (.24, 1.17), "chaoxian": (-.035, 1.52)
    }[style]
    z[brows] += (abs(x[brows])-.04)*(slope+(.1 if warrior else 0))
    z[brows] += (z[brows]-(1.031 if female else 1.029))*(weight-1)
    y[brows | eyes] -= .0006
    lips = z < .955
    z[lips] += (z[lips]-.949)*.44 + abs(x[lips])*.06
    if style == "tang" and female and role != "warrior" and level < 2:
        face.band(RED, 0, -.094, 1.027, .006, .003, .012, taper=.22, back=.005)
        for s in (-1, 1):
            face.band(RED, s*.004, -.094, 1.029, .002, .002, .007, shift=s*.006, back=.003)
    if female:
        if style in ("tang", "ming", "fusang", "qing", "chaoxian"):
            face.colors[face.colors == 63] = RED
        if level < 2 and style in ("qing", "ming", "fusang"):
            for s in (-1, 1):
                head.band(HAIR, s*.079, -.043, .963 if style != "ming" else .984,
                          .004, .009, .084 if style != "ming" else .068, 6, 2.2, shift=-s*.009, back=-.013)
        return
    if level == 2 or style == "modern":
        return
    # 胡须沿用原生长短发开关独立显隐，不会连带藏掉嘴唇。
    length = {"yuan": .055, "chunqiu": .092, "song": .077, "chaoxian": .098}.get(style, .036)
    for s in (-1, 1):
        beard.band(HAIR, s*.026, -.102, .948, .005, .004, .014, 5, 1.6, shift=-s*.016, back=-.005)
    if role in ("king", "leader") or style in ("yuan", "chunqiu", "chaoxian"):
        beard.rings(HAIR, [(0, -.071, .921-length, .006, .008), (0, -.085, .904, .021, .019),
                            (0, -.092, .928, .022, .01)], 7, True)


def hair(h, style, female, role, level):
    """保留实际贴头面，按原图重做收髻、巾帽、朝冠、军盔和饰件。"""
    n = (12, 8, 6)[level]
    detailed = level != 2
    if role == "warrior":
        h.keep(h.colors != 8)
        if style == "fusang":
            for s in (-1, 1):
                h.band(GOLD, s*.02, -.109, 1.041, .016, .011, .132, taper=.22, shift=.097*s, back=.02)
            h.band(GOLD, 0, -.107, 1.032, .024, .015, .047, 6, .51)
        elif style == "modern":
            h.band(STEEL, 0, -.095, 1.036, .099, .061, .012, n)
            h.band(RED, 0, -.101, 1.047, .014, .009, .024, 6)
        elif style in ("qing", "chaoxian", "yuan"):
            h.band(INK, 0, .01, 1.039, .17, .158, .02, n, .62)
            h.band(RED if style != "yuan" else TRIM, 0, .01, 1.058, .148, .149, .081, n, .34)
            h.band(GOLD, 0, .01, 1.135, .016, .016, .04, 6, .8)
        else:
            h.band(RED, 0, .014, 1.119, .014, .025, .056, 6, 1.22, back=.067)
            if style in ("chunqiu", "ming", "song"):
                for s in (-1, 1):
                    h.band(GOLD, s*.085, -.067, 1.042, .011, .015, .064, taper=.4, shift=s*.04)
        return
    # v3 的 6 圈闭合发面在所有旧髻之前，保留它的发际线、耳后和顶面。
    scalp = np.flatnonzero(h.colors == HAIR)[:12*(24, 16, 8)[level]]
    assert len(scalp) == 12*(24, 16, 8)[level]
    h.keep((h.colors == SKIN) | np.isin(np.arange(len(h.faces)), scalp))
    noble = role in ("king", "leader")
    king = role == "king"
    metal = GOLD if king else TRIM
    if style == "modern":
        # 斜分刘海和低马尾，保留耳后完整共同发面。
        h.rings(HAIR, [(-.064, -.052, 1.032, .005, .009), (-.041, -.058, 1.063, .045, .033),
                       (-.014, -.037, 1.091, .069, .049), (0, -.004, 1.111, .038, .034)], n, True)
        h.rings(HAIR, [(.074, -.045, 1.033, .005, .007), (.054, -.05, 1.06, .028, .024),
                       (.029, -.024, 1.101, .037, .047)], n, True)
        if female:
            h.rings(HAIR, [(0, .138, .843, .015, .021), (0, .124, .975, .04, .031),
                           (0, .094, 1.059, .028, .027)], n, True)
            h.band(DARK, 0, .109, 1.015, .034, .03, .02, n)
        return
    if noble and style in ("1", "chunqiu", "fusang"):
        h.band(INK, 0, .021, 1.071, .09, .082, .078, 8, .79)
        if style == "fusang":
            h.band(INK, 0, .025, 1.132, .065, .067, .083, 6, .44, back=.017)
        else:
            h.band(INK, 0, 0, 1.14, .133, .123, .022)
            h.band(metal, 0, -.12, 1.14, .134, .005, .009)
            if king:
                for x in np.linspace(-.111, .111, 7 if detailed else 4):
                    h.band(GOLD, x, -.123, 1.052, .004, .004, .09)
        return
    if style == "yuan" or (style == "qing" and noble):
        if style == "yuan" and female and not noble:
            h.band(BROCADE, 0, .04, 1.071, .073, .076, .124, n, .53, back=.023)
            h.band(TRIM, 0, .063, 1.179, .049, .05, .023, n)
            h.band(BROCADE, -.023, .074, 1.201, .064, .044, .023, 6)
        else:
            cloth = RED if style == "qing" else PEARL if king else TRIM
            h.band(INK if style == "qing" else cloth, 0, .012, 1.051, .16, .155, .02, n, .83)
            h.band(cloth, 0, .012, 1.066, .131, .132, .076, n, .31)
            h.band(GOLD if noble else PEARL, 0, .012, 1.14, .018, .018, .031, 6)
        return
    if (not female or noble) and style in ("tang", "ming", "song", "chaoxian"):
        gat = style == "chaoxian"
        h.band(INK, 0, .007, 1.05, .185 if gat else .109, .17 if gat else .107, .015 if gat else .039, n)
        h.band(INK, 0, .019, 1.061, .091, .094, .117 if gat else .089, n, .71)
        if not gat:
            for s in (-1, 1):
                drop = {"tang": .087, "song": .021, "ming": .03}[style]
                h.band(INK, s*(.16 if style != "song" else .216), .047, 1.074-drop,
                       .03 if style != "song" else .046, .013, drop, shift=-s*(.086 if style != "song" else .123))
        if noble:
            h.band(metal, 0, -.087, 1.063, .023, .012, .028, 6)
        return
    if style == "qing":
        if female:
            h.band(INK, 0, .025, 1.088, .155, .058, .064, taper=1.16)
            for s in (-1, 1):
                h.band(GOLD, s*.142, -.03, 1.025, .008, .007, .09)
                h.band(RED, s*.105, -.037, 1.096, .035, .022, .045, 6)
        else:
            count = 9 if detailed else 5
            def lock(t):
                return .035*(1-t)**2, .088+.061*np.sin(np.pi*t*.86+.4), .619+.355*t
            for i in range(count):
                t = i/count
                rows = []
                for k in (0, .5, 1):
                    x, y, z = lock(t+k/count)
                    r = (.013+.012*t)*(.85 if k != .5 else 1.15)
                    rows.append((x+(-1)**i*.007*(k==.5), y, z, r, r))
                h.rings(HAIR, rows, 6 if detailed else 4, True)
            h.band(RED, .035, .112, .623, .017, .018, .018, 6)
        return
    if female:
        high = style == "tang"
        for s in ((-1, 1) if style == "fusang" else (0,)):
            h.rings(HAIR, [(s*.046, .053, 1.066, .036, .031), (s*.066, .063, 1.121, .06, .052),
                           (s*.059, .066, 1.201 if high else 1.16, .025, .024)], n, True)
        h.band(GOLD, 0, .046, 1.115, .142 if style == "fusang" else .10, .006, .009)
        if style == "chaoxian":
            for s in (-1, 1):
                h.band(RED, s*.033, .008, 1.094, .022, .014, .074, 6, 1.47, shift=.033*s)
        if style == "ming":
            h.band(GOLD, 0, .021, 1.09, .087, .08, .023, n, .86)
        if style == "song":
            h.band(HAIR, 0, .12, .834, .029, .018, .246, 8, 1.77, back=-.051)
        if detailed:
            for s in (-1, 1):
                h.band(RED if high or style == "chaoxian" else GOLD, s*.084, .041, 1.112, .021, .019, .032, 6, .6)
                h.band(HAIR, s*.086, -.036, .955, .005, .006, .099, 6, 2)
    elif style == "chunqiu":
        h.band(INK, 0, .028, 1.085, .05, .048, .074, 6, .75)
        h.band(GOLD, 0, .022, 1.125, .103, .007, .008)
        h.band(INK, 0, .063, 1.135, .029, .016, .062, 6, .41, back=.076)
    else:
        h.band(HAIR, 0, .035, 1.093, .038, .039, .049, 8, .7)
        h.band(HAIR, 0, -.007, 1.127, .025, .079, .031, 8)
        h.band(TRIM, 0, .034, 1.112, .037, .038, .012, 8)


def dress(parts, style, female, role, level):
    """保留掌心与各关节，分别改变下摆、袖口、领口、腰封和胸前衣片。"""
    hips, skirt, chest = parts[:3]
    hem, width, sleeve = STYLE[style][:3]
    formal = role in ("king", "leader")
    modern = style == "modern"
    warrior = role == "warrior"
    border = GOLD if role == "king" else TRIM
    if formal and not modern:
        hem = .075 if role == "king" else .125
        width *= 1.05
    elif warrior:
        hem = max(.215, hem)
    elif style == "chaoxian" and female:
        hem, width = .076, 1.18
    elif modern and female:
        hem = .323
    # 同时变换原袍的内外两层及开衩，腰线不动，沿逆转置变换校正平滑法线。
    x, y, z = skirt.xyz.T
    bottom = z.min()
    t = (.608-z)/(.608-bottom)
    sx, sy, sz = 1+(width-1)*t, 1+(width-.99)*t, (.608-hem)/(.608-bottom)
    nx, ny, nz = skirt.normals.T
    nx /= sx
    ny /= sy
    nz[:] = (nz+(nx*x*(width-1)+ny*y*(width-.99))/(.608-bottom))/sz
    skirt.normals = unit(skirt.normals)
    x *= sx
    y *= sy
    z[:] = .608-(.608-hem)*t
    for index, sign in ((9, -1), (11, 1)):
        arm = parts[index]
        ids = np.unique(arm.faces[arm.colors != SKIN])
        x, y, z = arm.xyz[ids].T
        factor = 1+(sleeve-1)*np.clip((.61-z)/.17, 0, 1)
        center = sign*(.17+(.61-z)*.244)
        arm.xyz[ids, 0] = center+(x-center)*factor
        arm.xyz[ids, 1] = y*factor
        arm.normals[ids, :2] /= factor[:, None]
        arm.normals = unit(arm.normals)
        if not warrior:
            arm.colors[arm.colors == DARK] = border
    for p in parts:
        p.colors[np.isin(p.colors, [16, 28])] = STEEL
        p.colors[np.isin(p.colors, [33, 23])] = INK
        if warrior:
            p.colors[p.colors == 10] = GOLD
    if warrior:
        if level < 2:
            for s in (-1, 1):
                chest.band(border, .115*s, -.114, .655, .006, .006, .148, shift=-.021*s)
        if style == "modern":
            chest.colors[chest.colors == GOLD] = INK
            parts[3].colors[parts[3].colors == GOLD] = STEEL
        return
    skirt.colors[skirt.colors == DARK] = LINING if style in ("tang", "yuan", "fusang") else DARK
    chest.colors[np.isin(chest.colors, [9, 10])] = border
    fabric = chest.colors == SHIRT
    if not modern and formal:
        # 帝王与领袖沿用各自原图的锦袍色，两袖及衣褶保留国家主辅色。
        cloth = GOLD if role == "king" and style in ("tang", "yuan", "ming", "qing", "fusang") else BROCADE
        if style not in ("1", "chunqiu"):
            for part in (skirt, chest):
                part.colors[part.colors == SHIRT] = cloth
    elif female and style in ("song", "yuan", "chaoxian"):
        for part in parts[8:12]:
            part.colors[part.colors == SHIRT] = LINING
    if style in ("qing", "modern", "yuan", "song", "chaoxian"):
        chest.keep(fabric)
    if modern:
        hips.keep(np.isin(hips.colors, [5, 7]))
        for s in (-1, 1):
            chest.band(LINING if formal else DARK, s*.017, -.106, .721, .013, .013,
                       .116, taper=1.6, shift=s*.042, back=.044)
        chest.band(BROCADE if formal else PEARL, 0, -.106, .608, .015, .009, .176, taper=.59)
        if formal:
            chest.band(RED if role == "king" else LINING, 0, -.115, .696, .014, .007, .106, taper=.74)
        return
    if style in ("yuan", "qing"):
        chest.band(border, 0, 0, .81, .069, .073, .05, 8, .76)
        chest.band(LINING, .046, -.106, .605, .012, .013, .175, shift=-.013)
        chest.band(LINING, .034, -.105, .775, .014, .013, .064, shift=-.05, back=.052)
        if level != 2:
            for z in (.659, .722, .768):
                chest.band(GOLD, .038, -.121, z, .03, .006, .009)
    if style in ("song", "chaoxian", "ming"):
        for s in (-1, 1):
            chest.band(border if style != "ming" else LINING, .024*s, -.106, .616, .013, .014,
                       .164, shift=.008*s)
            if style != "ming":
                chest.band(PEARL, .033*s, -.103, .778, .014, .014, .066, shift=.009*s, back=.053)
    if style in ("fusang", "chaoxian", "tang", "chunqiu") or formal:
        high = female and style in ("chaoxian", "tang") and not formal
        belt = GOLD if role == "king" else LINING if female else INK
        buckle = chest if high else hips
        z = .686 if high else .562
        buckle.band(belt, 0, 0, z, .14 if female else .153, .14 if high else .117, .07, (12, 10, 8)[level], .97)
        buckle.band(BROCADE if female else border, 0, -.139 if high else -.118, z+.015, .027, .009, .04)
        if style == "fusang":
            for s in (-1, 1):
                hips.band(LINING, s*.06, .121, .546, .044, .031, .097, shift=s*.025)
    if formal:
        chest.band(BROCADE if role == "leader" else GOLD, 0, -.12, .645, .062, .015, .116)
        chest.band(GOLD if role == "leader" else RED, 0, -.139, .658, .006, .008, .046, taper=7)
        chest.band(GOLD if role == "leader" else RED, 0, -.139, .704, .042, .008, .046, taper=1/7)
        if level != 2:
            for s in (-1, 1):
                skirt.band(border, s*.052, -.201*width, hem+.029, .018, .01, .524-hem,
                           shift=-s*.019, back=.201*width-.108)
    elif style == "chunqiu":
        skirt.band(TRIM, .062, -.18, hem+.016, .016, .008, .47, shift=-.024, back=.072)


def build(source, style, role, female, level):
    """从对应性别和职业的原网格制作三档，保留命名和所有原关节。"""
    m = copy.deepcopy(source)
    variant = ("_" + role if role else "") + ("_fem" if female else "")
    m["Name"] = FAMILY + ("" if style == "1" else "_"+style) + variant + ("", "_m", "_f")[level]
    parts = [Part(p) for p in m["Parts"]]
    if style != "1" or role in ("king", "leader"):
        colors = (*STYLE[style][3:], "272135", "e6b44b", "f9ebce", "c32f3d")
        for i, rgb in enumerate(colors, TRIM):
            m["SlotColor"][i] = int.from_bytes(bytes.fromhex(rgb+"ff"), "little")
            m["SlotKind"][i] = 10 if i in (STEEL, GOLD) else 7
        portrait(parts[3], parts[7], parts[6], female, role == "warrior", level, style, role)
        hair(parts[3], style, female, role, level)
        dress(parts, style, female, role, level)
        m["Info"].update(native_unit_variant=variant[1:] or "base", cultiway_hair_revision="4",
                         cultiway_hair_style=style+variant, cultiway_style=style)
    for p in parts:
        p.finish()
    points = np.vstack([np.array(p["Pos"]).reshape(-1, 3) for p in m["Parts"]])
    m["Min"] = dict(zip("XYZ", points.min(0).tolist()))
    m["Max"] = dict(zip("XYZ", points.max(0).tolist()))
    assert m["Min"]["Z"] == 0 and len(m["SlotNames"]) == 64
    count = sum(len(p["Slot"]) for p in m["Parts"])
    assert count <= LIMIT[level], (m["Name"], count)
    return m


FAMILY = "person_cultiway_eastern_human"


def main():
    """只写候选。优先用原始冻结文件，也可从成品中的通用基准重建。"""
    OUT.mkdir(parents=True, exist_ok=True)
    baseline = OUT / "models.production-source.json"
    document = json.loads((baseline if baseline.exists() else PRODUCTION).read_bytes())
    source = {m["Name"]: m for m in document["Models"]}
    models = []
    for style in STYLE:
        for role in ("", "warrior", "king", "leader"):
            for female in (False, True):
                for level, suffix in enumerate(("", "_m", "_f")):
                    key = FAMILY + ("_warrior" if role == "warrior" else "") + ("_fem" if female else "") + suffix
                    models.append(build(source[key], style, role, female, level))
    assert len({m["Name"] for m in models}) == 240
    document["Models"] = models
    (OUT / "models.candidate.json").write_text(json.dumps(document, separators=(",", ":")), encoding="utf8")
    totals = {m["Name"]: sum(len(p["Slot"]) for p in m["Parts"]) for m in models}
    print([max(list(totals.values())[i::3]) for i in range(3)])
    (OUT / "validation.json").write_text(json.dumps(totals, indent=2), encoding="utf8")


if __name__ == "__main__":
    main()
