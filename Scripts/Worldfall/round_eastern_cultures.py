"""在东人四版的文化衣冠和关节上，按人体轮廓重做衣身、四肢及面颊。"""
import hashlib
import json
import subprocess
import sys

import numpy as np

from build_eastern_cultures import LIMIT, OUT as BASE, PRODUCTION, ROOT, Part, unit


OUT = BASE.parent / "native-round-v6"
SOURCE = "1da00bd357f2cf0d07f23cf49044958fb5a5ae33978dd1a2a612f9e8e2eeec3e"


def profile(part, color, rows, sides):
    """横截面包住关节，用相邻两圈的切线与圆周切线计算曲面法线。"""
    start = len(part.xyz)
    part.rings(color, rows, sides, True, np.pi/sides)
    grid = part.xyz[start:].reshape(-1, sides, 3)
    tangent = np.roll(grid, -1, axis=1)-np.roll(grid, 1, axis=1)
    vertical = np.gradient(grid, axis=0)
    part.normals[start:] = unit(np.cross(tangent, vertical).reshape(-1, 3))


def smooth_surface(part, mask):
    """仅缝合所选曲面上的法线，保留旁边的翻边、袖口和衣甲硬边。"""
    faces = part.faces[mask]
    xyz, ix = np.unique(part.xyz[faces.ravel()], axis=0, return_inverse=True)
    ix = ix.ravel().reshape(-1, 3)
    a, b, c = xyz[ix].transpose(1, 0, 2)
    normals = unit(np.cross(b-a, c-a))
    acc = np.zeros_like(xyz)
    for k in range(3):
        np.add.at(acc, ix[:, k], normals)
    part.faces[mask] = ix+len(part.xyz)
    part.xyz = np.vstack((part.xyz, xyz))
    part.normals = np.vstack((part.normals, unit(acc)))


def body(torso, skirt, female, level):
    """肩线向颈部收拢，胸腰有过渡。衣摆保留开衩、折痕和文化饰条。"""
    cloth = torso.colors[0]
    torso.keep(np.arange(len(torso.colors)) >= (188, 116, 32)[level])
    shoulder = .129 if female else .145
    waist = .105 if female else .123
    rows = [(0, 0, .595, waist, .084), (0, 0, .642, waist*.926, .079),
            (0, -.001, .70, shoulder*.9, .087), (0, -.003, .755, shoulder, .094),
            (0, 0, .792, shoulder*1.015, .09), (0, 0, .811, shoulder*.939, .081),
            (0, 0, .831, .081, .06), (0, 0, .844, .042, .041)]
    selected = (range(8), (0, 1, 3, 4, 6, 7), (0, 3, 5, 7))[level]
    profile(torso, cloth, [rows[i] for i in selected], (12, 10, 6)[level])
    panel = (176, 84, 16)[level]
    ids = np.unique(skirt.faces[:(318, 176, 68)[level]])
    x, y, z = skirt.xyz[ids].T
    t = (.608-z)/(.608-z.min())
    drape = np.sin(t*np.pi)
    x *= 1-.097*drape-.038*t
    y *= 1-.04*drape
    z += .012*t**3*np.cos(2*np.arctan2(y, x))
    skirt.xyz[ids] = np.column_stack([x, y, z])
    smooth_surface(skirt, np.arange(len(skirt.faces)) < panel)


def sleeves(upper, lower, sign, female, level):
    """肩峰为圆弧，肘部上下交叠，袖身向手腕渐放，原掌心及袖口不移动。"""
    color = upper.colors[0]
    upper.keep(np.arange(len(upper.colors)) >= (92, 44, 12)[level])
    rows = [(.173, .584, .035, .038), (.168, .618, .043, .046), (.151, .718, .047, .051),
            (.134, .773, .056, .057), (.128, .804, .053, .051), (.122, .822, .038, .038),
            (.118, .828, .018, .019)]
    selected = (range(7), (0, 1, 3, 4, 6), (0, 3, 4, 6))[level]
    profile(upper, color, [(sign*x, 0, z, w*(.923 if female else 1), d)
                          for i in selected for x, z, w, d in [rows[i]]], (9, 7, 5)[level])
    ids = np.unique(lower.faces[:(140, 76, 28)[level]])
    x, y, z = lower.xyz[ids].T
    elbow = np.clip((z-.48)/.12, 0, 1)
    factor = 1+.055*elbow-.092*np.sin(np.pi*elbow)
    center = sign*(.17+(.61-z)*.244)
    lower.xyz[ids, 0] = center+(x-center)*factor
    lower.xyz[ids, 1] *= factor
    smooth_surface(lower, np.arange(len(lower.faces)) < (48, 16, 8)[level])


def legs(thigh, calf, sign, female, level):
    """膝部连接大腿和小腿，鞋面从脚趾过渡到脚背，鞋底保持接地。"""
    x = sign*.06
    thigh.keep(thigh.colors < 0)
    calf.keep(calf.colors < 0)
    rows = [(.139, .041, .044), (.185, .046, .05), (.32, .054, .061), (.43, .05, .06)]
    profile(thigh, 5, [(x, 0, z, w*(.9 if female else 1), d)
                       for z, w, d in (rows if level == 0 else rows[::2]+rows[-1:])], (7, 6, 4)[level])
    n = (8, 6, 4)[level]
    profile(calf, 5, [(x, .003, .036, .031, .034), (x, .006, .103, .041, .044),
                      (x, 0, .167, .04, .044)], n)
    profile(calf, 6, [(x, -.02, 0, .039, .072), (x, -.021, .024, .041, .073),
                      (x, -.016, .041, .039, .062), (x, 0, .065, .032, .036)], n)
    if not level:
        calf.band(7, x, -.02, .002, .042, .075, .009, 8)


def jaw(head, female):
    """调整下颌、下巴和两颊，保留五官及发际线所在位置。"""
    z = head.xyz[:, 2]
    rows = (.885, .908, .946, .971, 1.007, 1.054, 1.085)
    skin = (head.colors == 0) & np.isin(z[head.faces], rows).all(axis=1)
    ids = np.unique(head.faces[skin])
    x, y, z = head.xyz[ids].T
    x *= np.interp(z, rows, (.77, .90 if female else .885, .958, 1, 1, 1, 1))
    y -= np.interp(z, rows, (.014, .004, 0, 0, 0, 0, 0))
    z += np.interp(z, rows, (-.005, -.002, 0, 0, 0, 0, 0))
    head.xyz[ids] = np.column_stack([x, y, z])
    smooth_surface(head, skin)


def fitted_bodice(chest, level, tang):
    """唐装及朝鲜女装的高腰带按胸廓截面包裹，交领贴身穿入腰带下方。"""
    chest.keep(chest.colors == 3)
    # 交领在腰带上缘止住，避免整条衣襟从紧贴胸廓的腰带中穿出。
    for side in (-1, 1):
        cloth = 51 if tang else 57
        line = [(.748, .095), (.779, .093), (.809, .084), (.828, .065), (.845, .043)]
        rows = [(side*(.039-(.845-z)*.64 if tang else .032), -d-(.003 if side < 0 else 0),
                 z, .012, .007) for z, d in line]
        chest.rings(cloth, rows, 4, True)
        if not tang or side == 1:
            chest.rings(51, [(side*(.065 if tang else .026), -.073, .617, .012, .007),
                             (side*(.046 if tang else .026), -.081, .653, .012, .007),
                             (side*.026, -.087, .693, .012, .007)], 4, True)
    if tang and not level:
        chest.band(4, .014, -.096, .772, .003, .003, .033, shift=-.021, back=.009)
    rows = [(0, -.001, .687, .118, .095), (0, -.001, .703, .122, .097),
            (0, -.002, .74, .132, .102), (0, -.002, .756, .134, .102)]
    profile(chest, 52, rows if level < 2 else rows[::3], (12, 10, 6)[level])
    chest.band(53, 0, -.102, .706, .023, .006, .03, 8)


def trousers(parts, female, level):
    """短上衣下的裤裆逐渐收拢，两条独立的裤管上端藏入骨盆内。"""
    hip = parts[0]
    hip.keep(hip.colors != 5)
    w = .107 if female else .118
    rows = [(0, 0, .387, .035, .025), (0, 0, .404, .085, .057),
            (0, 0, .434, w*.962, .073), (0, 0, .483, w, .082),
            (0, 0, .602, w*.96, .079)]
    profile(hip, 5, rows, (12, 10, 8)[level])
    for part, sign in ((parts[12], -1), (parts[14], 1)):
        part.keep(part.colors < 0)
        rows = [(.06, .139, .041, .044), (.06, .185, .046, .05), (.06, .305, .053, .06),
                (.058, .394, .056, .063), (.055, .435, .055, .062), (.051, .474, .042, .045)]
        selected = (range(6), (0, 2, 3, 4, 5), (0, 2, 3, 5))[level]
        profile(part, 5, [(sign*x, 0, z, w*(.92 if female else 1), d)
                          for i in selected for x, z, w, d in [rows[i]]], (8, 7, 6)[level])


def waist_plates(skirt, level):
    """腰甲向前收拢，外侧边缘与臂甲留出活动间距。"""
    if level == 2:
        return
    ids = np.unique(skirt.faces[(318, 176)[level]:])
    x, y, z = skirt.xyz[ids].T
    offset = np.maximum(.0, .56-z)
    skirt.xyz[ids, 0] = x*.62
    skirt.xyz[ids, 1] = y-.029-.036*offset
    skirt.normals[ids, 0] /= .62
    skirt.normals[ids] = unit(skirt.normals[ids])
    assert np.abs(skirt.xyz[ids, 0]).max() < .13


def shape(m, level):
    """每种外观沿用自己的关节、衣甲、颜色和头饰。"""
    female = "_fem" in m["Name"]
    parts = [Part(p) for p in m["Parts"]]
    body(parts[2], parts[1], female, level)
    jaw(parts[3], female)
    for side, sign in ((0, -1), (2, 1)):
        sleeves(parts[8+side], parts[9+side], sign, female, level)
        legs(parts[12+side], parts[13+side], sign, female, level)
    edited = [1, 2, 3, *range(8, 16)]
    if m["Name"].startswith(("person_cultiway_eastern_human_tang_fem", "person_cultiway_eastern_human_chaoxian_fem")):
        fitted_bodice(parts[2], level, "_tang" in m["Name"])
    if "_modern" in m["Name"]:
        trousers(parts, female, level)
        edited.append(0)
    if "_warrior" in m["Name"]:
        waist_plates(parts[1], level)
    for i in edited:
        parts[i].finish()
    v = np.vstack([np.array(p["Pos"]).reshape(-1, 3) for p in m["Parts"]])
    m["Min"] = dict(zip("XYZ", v.min(0).tolist()))
    m["Max"] = dict(zip("XYZ", v.max(0).tolist()))
    count = sum(len(p["Slot"]) for p in m["Parts"])
    assert m["Min"]["Z"] == 0 and count <= LIMIT[level], (m["Name"], count)
    return count


def main():
    """仅写本地候选，源文件须为上一版正式资源。"""
    OUT.mkdir(parents=True, exist_ok=True)
    path = BASE.parent / "native-round-v5/models.production-source.json"
    if path.exists():
        raw = path.read_bytes()
    else:
        # 已发布的版本不能再次套用变形，以首版十文化资源快照重建。
        raw = subprocess.check_output(["git", "show", "c5ce6418:" + PRODUCTION.relative_to(ROOT).as_posix()],
                                      cwd=ROOT)
    assert hashlib.sha256(raw).hexdigest() == SOURCE, "请指定第四版冻结源文件"
    doc = json.loads(raw)
    driver = "--driver" in sys.argv
    if driver:
        doc["Models"] = doc["Models"][:3]
    counts = {m["Name"]: shape(m, i % 3) for i, m in enumerate(doc["Models"])}
    target = OUT / ("driver.json" if driver else "models.candidate.json")
    target.write_text(json.dumps(doc, separators=(",", ":")), encoding="utf8")
    if not driver:
        (OUT / "validation.json").write_text(json.dumps(counts, indent=2), encoding="utf8")
    print([max(list(counts.values())[i::3]) for i in range(3)])


if __name__ == "__main__":
    main()

