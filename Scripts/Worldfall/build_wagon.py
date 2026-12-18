"""用项目的马、东人和马车原图制作开放式商队马车。Blender 后台运行，追加 -- check 用于独立回导。"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Scripts/Worldfall'))
import unit_model_tools as unit
import leaf_card_tools as view
from blender_worldfall import Asset, packed_color, vec
from compile_model_files import compile_file

ID = 'Cultiway.Wagon'
FAMILY = 'creature_cultiway_' + ID
OUT = ROOT / 'Art/Worldfall' / ID / 'cargo-v2'
MODELS = ROOT / 'Content/Worldfall/Models'
HORSE = MODELS / 'Cultiway.Horse/models.json'
PERSON = MODELS / 'Cultiway.EasternHuman/models.json'
TARGET = OUT / 'models.candidate.json'
LEVELS = ('near', 'middle', 'far')
BUDGETS = dict(zip(LEVELS, (8100, 5400, 2950)))
PALETTE = [('oak', '895938', 3), ('edge', 'b17a48', 3), ('frame', '4b2e1b', 3),
           ('iron', '888888', 10), ('steel', 'bcbcbc', 10), ('leather', '40251b', 0),
           ('brass', 'e6b65e', 10), ('seat', '743826', 7), ('madder', 'a34131', 7),
           ('indigo', '387475', 7), ('hemp', 'e6bf83', 0)]
NOTE = '沿用马匹原骨架与东人面貌。改车夫坐姿和握缰动作，四轮独立绕横轴旋转，车斗内三个货件按库存分别显示。'


def pose(part, rotation, offset, scale):
    """把原来的关节和法线一同转到坐姿。"""
    def point(v):
        return offset + (rotation @ v) * scale
    part['Pivot'] = dict(zip('XYZ', point(vec(part['Pivot']))))
    for key, transform in [('Pos', point), ('Nrm', lambda v: rotation @ v)]:
        data = part[key]
        part[key] = [c for i in range(0, len(data), 3) for c in transform(Vector(data[i:i+3]))]


OMITTED = {'robe_skirt', 'hair_short', 'hair_long', 'beard'}


def add_driver(model, person, used_slots):
    """保留东人头身和双臂，按肩、肘、膝的位置弯曲手脚。"""
    slots = {}
    for i, name in enumerate(person['SlotNames']):
        if name not in used_slots:
            continue
        slots[i] = len(model['SlotNames'])
        model['SlotNames'].append('driver_accent' if name == 'accent' else name)
        model['SlotKind'].append({'hair': 9, 'eyes': 0, 'shoes': 0, 'belt': 0}.get(name, person['SlotKind'][i]))
        for key in ('SlotColor', 'SlotFlags'):
            model[key].append(person[key][i])
    parts = model['Parts']
    wagon_index = len(parts)
    parts.append(dict(Name='wagon', Parent=-1, Pivot=dict(X=0,Y=.70,Z=.62), Pos=[], Tri=[], Nrm=[], Slot=[]))
    scale = .91
    base = Vector((0, .112, .724 - .39 * scale))
    transforms = {}
    indices = {}
    for i, part in enumerate(person['Parts']):
        name = part['Name']
        if name in OMITTED:
            continue
        r, t = Matrix.Identity(3), base
        if 'arm_' in name or 'leg_' in name:
            joint = vec(part['Pivot'])
            angle = -86 if 'upper_leg' in name else -4 if 'lower_leg' in name else -28 if 'upper_arm' in name else -93
            parent_r, parent_t = transforms[part['Parent']]
            r = Matrix.Rotation(math.radians(angle), 3, 'X')
            t = parent_t + (parent_r @ joint - r @ joint) * scale
        if name == 'head':
            neck = Vector((0,0,.852))
            r = Matrix.Rotation(math.radians(10), 3, 'X')
            t = base + (neck - r @ neck) * scale
        if name == 'face_details':
            r, t = transforms[part['Parent']]
        transforms[i] = (r, t)
        pose(part, r, t, scale)
        part['Slot'] = [slots[s] for s in part['Slot']]
        part['Name'] = 'driver' if name == 'hips' else 'driver_' + name
        part['Parent'] = wagon_index if i == 0 else indices[part['Parent']]
        indices[i] = len(parts)
        parts.append(part)


def seed():
    """使用当前正式三档网格和原图上的金棕色马毛、深色木料、银灰轮箍。"""
    doc = unit.read(HORSE)
    doc.update(Id=ID, Family=FAMILY)
    # 按族名确定三个基础男装模型，避免其他服饰、职业的排序影响结果。
    people = unit.read(PERSON)
    suffixes = ('', '_m', '_f')
    drivers = {m['Name']: m for m in people['Models']
               if m['Name'] in {people['Family'] + suffix for suffix in suffixes}}
    used_slots = {m['SlotNames'][i] for m in drivers.values()
                  for p in m['Parts'] if p['Name'] not in OMITTED for i in p['Slot']}
    for model, suffix in zip(doc['Models'], suffixes, strict=True):
        person = drivers[people['Family'] + suffix]
        model['Name'] = FAMILY + suffix
        model['Info'].update(kingdom_slots='shirt,shirt_dark', country_slots='shirt,shirt_dark',
                             cultiway_asset=ID, wagon_bed_z='0.62', wheel_radius='0.295')
        for part in model['Parts']:
            pose(part, Matrix.Identity(3), Vector((0,-.72,0)), 1.2)
        for name, color in [('horse_coat','c5792b'), ('horse_light','e79f47'), ('horse_shade','7d4206')]:
            model['SlotColor'][model['SlotNames'].index(name)] = packed_color(bytes.fromhex(color))
        add_driver(model, person, used_slots)
        for name, color, kind in PALETTE:
            model['SlotNames'].append(name)
            model['SlotColor'].append(packed_color(bytes.fromhex(color)))
            model['SlotFlags'].append(0)
            model['SlotKind'].append(kind)
    path = ROOT / 'Art/Worldfall/Seeds' / (ID + '.json')
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(doc, separators=(',', ':')), encoding='utf-8')
    asset = Asset(ID)
    for model in asset.models.values():
        for part in model['source']['Parts']:
            if part['Pos']:
                mesh = model['parts'][part['Name']].data
                for poly in mesh.polygons:
                    poly.use_smooth = True
                n = part['Nrm']
                mesh.normals_split_custom_set_from_vertices([n[i:i+3] for i in range(0,len(n),3)])
    return asset


def wheel(asset, side, y, level, detail):
    """沿横轴做有通孔的轮箍和车毂，钢面和木辐分开。"""
    name = 'wheel_' + ('f' if y < .7 else 'b') + ('l' if side < 0 else 'r')
    center = Vector((side*.515, y, .295))
    count = (20, 16, 12)[detail]
    kwargs = dict(levels=(level,), parent='wagon', pivot=center)
    def point(x, radius, i):
        a = math.tau*i/count
        return center + Vector((x, math.cos(a)*radius, math.sin(a)*radius))
    profile = [(-.041, .295), (.041, .295), (.041, .239), (-.041, .239)]
    for j, slot in enumerate(('iron', 'steel', 'frame', 'steel')):
        vertices = [point(x, radius, i) for x,radius in [profile[j],profile[(j+1)%4]] for i in range(count)]
        faces = [(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)]
        asset.surface(name,vertices,faces,slot,**kwargs)
    for i in range((5,4,3)[detail]):
        a = math.pi*i/(5,4,3)[detail]
        spoke = Vector((0,.254*math.cos(a),.254*math.sin(a)))
        asset.tube(name,center-spoke,center+spoke,.022,'edge',sides=4,**kwargs)
    asset.tube(name,center-Vector((.067,0,0)),center+Vector((.067,0,0)),.074,'frame',sides=(10,8,6)[detail],**kwargs)
    if detail < 2:
        asset.tube(name,center+Vector((side*.062,0,0)),center+Vector((side*.084,0,0)),.043,'brass',sides=8,**kwargs)


def cargo(asset):
    """货件以车斗底板为基准独立支撑，隐藏任意一个都不会让其他货物悬空。"""
    # 木箱的包铁与封条绕过箱盖，木板接缝只在近景显示。
    center = .861
    def crate(x, y, z, half, slot, levels=LEVELS):
        asset.box('cargo_1', (x, center+y, z), half, slot,
                  parent='wagon', pivot=(0,center,.62), levels=levels)
    crate(0,0,.811,(.337,.151,.191),'edge')
    crate(0,0,1.017,(.348,.159,.015),'oak')
    for side in (-1,1):
        crate(.224*side,0,.831,(.016,.162,.211),'iron')
        crate(0,side*.164,.97,(.032,.009,.044),'brass',LEVELS[:2])
        crate(0,side*.052,1.032,(.34,.003,.001),'frame',('near',))
        for x in (-.224,.224):
            crate(x,side*.165,.961,(.009,.004,.009),'steel',('near',))

    # 两只布包的截面削角，浅麻绳贴着布面绕一周。
    for name, y, width, height, color in [('cargo_2',.517,.287,.354,'madder'),
                                         ('cargo_3',1.209,.322,.445,'indigo')]:
        options = dict(parent='wagon',pivot=(0,y,.62),levels=LEVELS)
        def wrap(x, half, margin, slot, closed):
            top, bottom = .62+height+margin, .62
            d = .146+margin
            outline = [(-d+.046,bottom),(d-.046,bottom),(d,bottom+.045),(d,top-.054),
                       (d-.058,top),(-d+.058,top),(-d,top-.054),(-d,bottom+.045)]
            vertices = [(edge,y+dy,z) for edge in (x-half,x+half) for dy,z in outline]
            faces = [(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
            if closed:
                faces.extend([tuple(reversed(range(8))),tuple(range(8,16))])
            asset.surface(name,vertices,faces,slot,**options)
        wrap(0,width,0,color,True)
        for side in (-1,1):
            wrap(side*width*.59,.015,.005,'hemp',False)
            asset.box(name,(side*width*.59,y,.62+height+.008),(.024,.03,.009),
                      'hemp',parent='wagon',levels=LEVELS[:2])


def build():
    """先搭底盘和开放车斗，再装车轮、前座、车辕和皮带。"""
    OUT.mkdir(exist_ok=True, parents=True)
    asset = seed()
    def box(c,h,slot,levels=LEVELS):
        asset.box('wagon',c,h,slot,levels=levels)
    def rod(a,b,r,slot='leather',part='wagon',levels=LEVELS):
        asset.tube(part,a,b,r,slot,sides=5,levels=levels)
    box((0,.687,.582),(.445,.762,.038),'oak')
    box((0,.143,.655),(.32,.133,.035),'seat')
    box((0,-.145,.546),(.19,.074,.024),'frame')
    box((0,1.427,.726),(.442,.023,.106),'oak')
    box((0,.308,.727),(.44,.029,.107),'frame')
    box((0,1.427,.842),(.456,.033,.022),'edge')
    for i in range(-3,4):
        box((i*.113,.864,.6205),(.002,.536,.001),'frame',('near',))
    for y in (.205,1.17):
        rod((-.521,y,.295),(.521,y,.295),.055,'frame')
        box((0,y,.444),(.407,.062,.106),'frame')
    for s in (-1,1):
        for y in (.205,1.17):
            for d,level in enumerate(LEVELS):
                wheel(asset,s,y,level,d)
        box((s*.277,.688,.50),(.04,.742,.06),'frame')
        box((s*.426,.859,.727),(.023,.568,.107),'oak')
        box((s*.426,.859,.842),(.031,.595,.022),'edge')
        box((s*.447,.859,.717),(.006,.56,.008),'frame',LEVELS[:2])
        for y in (.315,.864,1.403):
            box((s*.454,y,.721),(.016,.029,.145),'frame')
            for z in (.646,.802):
                rod((s*.463,y,z),(s*.477,y,z),.012,'brass','wagon',('near',))
        rod((s*.149,-.155,.525),(s*.149,.02,.543),.024,'iron')
        rod((s*.28,.12,.493),(s*.282,-.917,.528),.032,'edge')
        rod((s*.282,-.918,.529),(s*.208,-.933,.542),.036,'iron','body')
        # 肩带、胸带和缰绳接到真实马头与手掌。
        shoulder = (s*.211,-.904,.537)
        rod(shoulder,(s*.148,-.84,.69),.029,part='body')
        rod((s*.148,-.84,.69),(0,-.838,.732),.028,part='body')
        rod(shoulder,(s*.128,-1.043,.524),.024,part='body')
        rod((s*.128,-1.043,.524),(0,-1.087,.529),.022,part='body')
        rod((s*.195,-.903,.537),(s*.237,-.903,.537),.048,'brass','body',LEVELS[:2])
        bit = (s*.081,-1.312,.762)
        rod(bit,(s*.097,-1.153,.886),.012,part='head')
        rod(bit,(s*.063,-1.338,.827),.012,part='head')
        rod((s*.063,-1.338,.827),(0,-1.338,.851),.012,part='head')
        rod(bit,(0,-1.312,.719),.011,part='head')
        rod(bit,(s*.104,-1.312,.762),.022,'brass','head',LEVELS[:2])
        hand = (s*.196,-.174,.954)
        arm = 'driver_lower_arm_L' if s < 0 else 'driver_lower_arm_R'
        asset.ellipsoid(arm,hand,(.027,.035,.031),'skin',sides=7,rings=4,levels=LEVELS[:2])
        rod(bit,(s*.226,-.671,.742),.009)
        rod((s*.226,-.671,.742),hand,.009)
    # 车夫右手上举的短鞭，弯梢朝向马背。
    rod((.196,-.155,.893),(.217,-.278,1.28),.013,'frame',levels=LEVELS[:2])
    rod((.217,-.278,1.28),(.23,-.392,1.341),.009,levels=LEVELS[:2])
    rod((.23,-.392,1.341),(.235,-.537,1.29),.007,levels=LEVELS[:2])
    cargo(asset)
    sources = [HORSE,PERSON,*sorted((ROOT/'GameResources/actors/wagon').glob('*.png'))]
    unit.finish(asset, OUT, BUDGETS, NOTE, sources=sources,
                assumptions=['侧图遮住远侧车轮，镜像补全。车夫采用东人男装，坐姿去除垂地衣摆。'])
    doc = unit.read(TARGET)
    doc['Authoring'] = 'Blender ' + bpy.app.version_string
    validation = unit.read(OUT/'validation.json')
    validation['authoring'] = doc['Authoring']
    unit.write(OUT/'validation.json', validation)
    for model in doc['Models']:
        model['Info'].update(height=str(model['Max']['Z']), length=str(round(model['Max']['Y']-model['Min']['Y'],6)))
    TARGET.write_text(json.dumps(doc,separators=(',',':')),encoding='utf-8')
    strategy = unit.read(OUT/'strategy.json')
    strategy.update(candidate_sha256=unit.digest(TARGET), method='项目东人和马三档装配，车架和挽具按原图重建')
    unit.write(OUT/'strategy.json',strategy)
    compile_file(TARGET)
    unit.write(OUT/'part-tree.json',[{k:p[k] for k in ('Name','Parent','Pivot')} for p in doc['Models'][0]['Parts']])


def check():
    """重开编辑来源，再独立回导三档，核对每个三角面、转轴和颜色。"""
    bpy.ops.wm.open_mainfile(filepath=str(OUT/'model.blend'))
    compile_file(TARGET, check=True)
    report = []
    doc = unit.read(TARGET)
    for model in doc['Models']:
        collection = bpy.data.collections[model['Name']]
        collection.hide_viewport = False
        bpy.context.view_layer.update()
        loads = [p for p in model['Parts'] if p['Name'].startswith('cargo_')]
        assert [p['Name'] for p in loads] == ['cargo_1','cargo_2','cargo_3']
        for p in loads:
            assert model['Parts'][p['Parent']]['Name'] == 'wagon'
            assert min(p['Pos'][2::3]) == .62
            assert max(abs(x) for x in p['Pos'][0::3]) < .4
            assert .34 < min(p['Pos'][1::3]) < max(p['Pos'][1::3]) < 1.39
        for p in model['Parts']:
            objects = [o for o in collection.objects if o['wf_part'] == p['Name']]
            assert objects and all((vec(o['wf_pivot'])-vec(p['Pivot'])).length < 1e-5 for o in objects)
            if p['Parent'] >= 0:
                parent = model['Parts'][p['Parent']]['Name']
                assert any(o.parent and o.parent['wf_part'] == parent for o in objects)
            if p['Name'].startswith(('wheel_', 'leg_')):
                assert abs(min(p['Pos'][2::3])) < .00001
            assert all(math.isfinite(v) for v in p['Pos']+p['Nrm'])
            assert all(abs(Vector(p['Nrm'][i:i+3]).length-1) < .00001 for i in range(0,len(p['Nrm']),3))
    for model, level in zip(doc['Models'], LEVELS):
        path = OUT / 'glbs' / (model['Name']+'.glb')
        result = view.inspect_glb(path,model)
        result.update(unit.glb_normals(path,model))
        meshes = [o for o in bpy.context.scene.objects if o.type=='MESH']
        result.update(unit.check_normals(model,meshes))
        report.append(result)
        view.setup_scene()
        scene = bpy.context.scene
        scene.render.threads = 2
        scene.cycles.samples = 3
        scene.render.resolution_percentage = 100
        view.add_area((3,-4,5),460,4)
        view.add_area((-4,2,4),235,3)
        views = [(level+'-loaded',(4,-3,2.75),3.35,640,420)]
        if level == 'near':
            views += [('front',(0,-5,.88),1.76,400,400), ('rear',(0,5,1.55),1.85,400,400),
                      ('side',(5,0,.73),3.25,720,390), ('top',(0,0,5),3.25,360,720)]
        views.append((level,(4,-3,2.75),3.35,640,420))
        for name,position,scale,width,height in views:
            if name == level:
                for obj in meshes:
                    obj.hide_render = True
                empty = dict(model, Parts=[p for p in model['Parts'] if not p['Name'].startswith('cargo_')])
                view.mesh_object(empty, 'empty')

            scene.render.resolution_x = width
            scene.render.resolution_y = height
            view.camera_at(position,(0,0,.73),scale)
            scene.render.filepath = str(OUT/(name+'.png'))
            bpy.ops.render.render(write_still=True)
    unit.write(OUT/'reopen.json', dict(sha256=unit.digest(TARGET), models=report))


if __name__ == '__main__':
    if 'check' in sys.argv:
        check()
    else:
        build()
