"""鬼族无足幽魂。用 Blender 后台运行本文件，候选只写入 Art。"""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
HERE = ROOT/'Art/Worldfall/Cultiway.Gui/native-unit-v2'
sys.path.insert(0, str(ROOT/'Scripts/Worldfall'))
from blender_worldfall import Asset, packed_color
from unit_model_tools import finish, read, write, level_of, variant_of, digest

BUDGETS = {'near':4000, 'middle':2300, 'far':1000}
DETAIL = {'near':(16,12,10,7), 'middle':(10,8,6,4), 'far':(8,6,6,3)}


class Form:
    """按原动作部件积累真实封闭网格，不把衣物交给毛发显隐。"""
    def __init__(self, model, level, female, warrior, height):
        self.model, self.level = model, level
        self.female, self.warrior, self.height = female, warrior, height
        self.data = {p['Name']:{'v':[],'f':[],'s':[],'smooth':[]} for p in model['source']['Parts']}
        self.n, self.round_n, self.limb_n, self.rings = DETAIL[level]
        self.head_bvh = None

    def add(self, part, vertices, faces, slot, smooth=True):
        target = self.data[part]
        base = len(target['v'])
        target['v'].extend(tuple(v) for v in vertices)
        for face in faces:
            target['f'].append(tuple(base+i for i in face))
            target['s'].append(self.model['source']['SlotNames'].index(slot))
            target['smooth'].append(smooth)

    def loft(self, part, sections, slot, sides=None, cap=True, smooth=True, thickness=0):
        """椭圆截面，截面为高度、横纵半径、纵向中心、正面开口半角。"""
        sides = sides or self.n
        open_arc = any(len(section)>4 and section[4]>0 for section in sections)
        count = sides+1 if open_arc else sides
        vertices=[]
        for inside in range(2 if thickness else 1):
            for section in sections:
                z, rx, ry, cy = section[:4]
                gap = section[4] if len(section)>4 else 0
                for j in range(count):
                    angle = -math.pi/2+gap+(2*math.pi-2*gap)*j/sides
                    cx=section[5] if len(section)>5 else 0
                    vertices.append((cx+max(.001,rx-thickness*inside)*math.cos(angle),
                        cy+max(.001,ry-thickness*inside)*math.sin(angle),z))
        faces=[]
        layer_size = len(sections)*count
        for inside in range(2 if thickness else 1):
            offset = inside*layer_size
            for k in range(len(sections)-1):
                for j in range(sides):
                    nxt = j+1 if open_arc else (j+1)%sides
                    face=(offset+k*count+j,offset+k*count+nxt,offset+(k+1)*count+nxt,offset+(k+1)*count+j)
                    # 帽口收尖时内外层共用镜像对角线，避免内衬穿过外层。
                    if open_arc and thickness:
                        a,b,c,d=face
                        halves=((a,b,c),(a,c,d)) if j<sides//2 else ((a,b,d),(b,c,d))
                        faces.extend(tri[::-1] if inside else tri for tri in halves)
                    else:
                        faces.append(face[::-1] if inside else face)
        smooth_faces=len(faces)
        if thickness:
            for k in (0,len(sections)-1):
                for j in range(sides):
                    nxt=j+1 if open_arc else (j+1)%sides
                    a,b=k*count+j,k*count+nxt
                    face=(a,a+layer_size,b+layer_size,b)
                    faces.append(face if k==0 else face[::-1])
            if open_arc:
                for j in (0,sides):
                    for k in range(len(sections)-1):
                        a,b=k*count+j,(k+1)*count+j
                        face=(a,b,b+layer_size,a+layer_size)
                        faces.append(face if j==0 else face[::-1])
        elif cap:
            faces.append(tuple(reversed(range(count))))
            faces.append(tuple((len(sections)-1)*count+j for j in range(count)))
        self.add(part,vertices,faces,slot,smooth)
        for i in range(len(self.data[part]['smooth'])-len(faces)+smooth_faces,len(self.data[part]['smooth'])):
            self.data[part]['smooth'][i]=False
        return vertices,faces

    def ellipsoid(self, part, center, radii, slot, sides=None, rings=None, smooth=True):
        sides, rings = sides or self.round_n, rings or self.rings
        center=Vector(center)
        vertices=[center+Vector((0,0,-radii[2]))]
        for k in range(1,rings):
            phi=-math.pi/2+math.pi*k/rings
            for j in range(sides):
                angle=2*math.pi*j/sides
                vertices.append(center+Vector((radii[0]*math.cos(phi)*math.cos(angle),
                    radii[1]*math.cos(phi)*math.sin(angle),radii[2]*math.sin(phi))))
        vertices.append(center+Vector((0,0,radii[2])))
        faces=[]
        for j in range(sides):
            faces.append((0,1+(j+1)%sides,1+j))
        for k in range(rings-2):
            for j in range(sides):
                a=1+k*sides+j; b=1+k*sides+(j+1)%sides
                faces.append((a,b,b+sides,a+sides))
        last=len(vertices)-1
        for j in range(sides):
            faces.append((last,1+(rings-2)*sides+j,1+(rings-2)*sides+(j+1)%sides))
        self.add(part,vertices,faces,slot,smooth)

    def tube(self, part, points, radii, slot, sides=None, smooth=True):
        sides=sides or self.limb_n
        vertices=[]
        for k, point in enumerate(points):
            tangent=Vector(points[min(k+1,len(points)-1)])-Vector(points[max(k-1,0)])
            tangent.normalize()
            right=tangent.cross(Vector((0,1,0))).normalized()
            forward=tangent.cross(right).normalized()
            rx,ry=radii[k] if isinstance(radii[k],tuple) else (radii[k],radii[k])
            for j in range(sides):
                angle=2*math.pi*j/sides
                vertices.append(Vector(point)+right*math.cos(angle)*rx+forward*math.sin(angle)*ry)
        faces=[]
        for k in range(len(points)-1):
            for j in range(sides):
                a=k*sides+j;b=k*sides+(j+1)%sides
                faces.append((a,b,b+sides,a+sides))
        faces.extend((tuple(reversed(range(sides))),tuple((len(points)-1)*sides+j for j in range(sides))))
        self.add(part,vertices,faces,slot,smooth)
        self.data[part]['smooth'][-2:]=[False,False]

    def ribbon(self,part,points,width,depth,slot):
        """有截面厚度的衣襟、包边与缝线。"""
        vertices=[]
        for k,point in enumerate(points):
            tangent=Vector(points[min(k+1,len(points)-1)])-Vector(points[max(k-1,0)])
            side=Vector((-tangent.z,0,tangent.x)).normalized()*width/2
            for across,behind in ((-1,-1),(1,-1),(1,1),(-1,1)):
                vertices.append(Vector(point)+side*across+Vector((0,behind*depth/2,0)))
        faces=[(3,2,1,0)]
        for k in range(len(points)-1):
            for j in range(4):
                faces.append((k*4+j,k*4+(j+1)%4,(k+1)*4+(j+1)%4,(k+1)*4+j))
        faces.append(tuple((len(points)-1)*4+j for j in range(4)))
        self.add(part,vertices,[face[::-1] for face in faces],slot,False)

    def face_patch(self, outline, slot, offset=.002):
        """每个面部点都从真实头部三角面投射，不假定头部是球面。"""
        cx=sum(p[0] for p in outline)/len(outline)
        cz=sum(p[1] for p in outline)/len(outline)
        vertices=[]
        for x,z in [(cx,cz)]+outline:
            hit,normal,_,_=self.head_bvh.ray_cast(Vector((x,-2,z)),Vector((0,1,0)))
            assert hit is not None,(x,z)
            vertices.append(hit+normal*offset)
        faces=[(0,j+1,(j+1)%len(outline)+1) for j in range(len(outline))]
        # 正面法向指向-Y。
        for i,face in enumerate(faces):
            a,b,c=(vertices[k] for k in face)
            if (b-a).cross(c-a).y>0:faces[i]=face[::-1]
        self.add('face_details',vertices,faces,slot,False)

    def head(self):
        female=self.female
        width=.94 if female else 1
        sections=[(.902,.060*width,.068,-.004),(.93,.086*width,.089,-.005),
            (.975,.108*width,.108,.0),(1.035,.117*width,.113,.004),
            (1.092,.111*width,.109,.008),(1.145,.087*width,.090,.012),(1.18,.035*width,.043,.012)]
        if self.level=='far':sections=[sections[i] for i in (0,2,3,6)]
        vertices,faces=self.loft('head',sections,'skin',sides=self.n)
        triangles=[]
        for face in faces:
            for i in range(1,len(face)-1):triangles.append((face[0],face[i],face[i+1]))
        self.head_bvh=BVHTree.FromPolygons(vertices,triangles,all_triangles=True)
        if self.level!='far':
            for sign in (-1,1):
                self.ellipsoid('head',(sign*.111*width,.005,1.022),(.017,.025,.038),'skin',sides=8 if self.level=='near' else 6,rings=4 if self.level=='near' else 3)
            self.ellipsoid('head',(0,-.110,1.013),(.018,.028,.032),'skin',sides=8 if self.level=='near' else 6,rings=4 if self.level=='near' else 3)
        else:
            self.ellipsoid('head',(0,-.109,1.012),(.016,.025,.029),'skin',sides=6,rings=3)
        for sign in (-1,1):
            x=sign*(.046 if not female else .043)
            ew=.030 if not female else .032
            self.face_patch([(x-ew,1.051),(x-ew*.48,1.070),(x+ew*.45,1.070),(x+ew,1.052),
                (x+ew*.45,1.039),(x-ew*.45,1.039)],'eyes',.0024)
            self.face_patch([(x-.010,1.043),(x+.010,1.043),(x+.010,1.066),(x-.010,1.066)],'hair',.004)
            if self.level!='far':
                self.face_patch([(x-sign*ew,1.080),(x-sign*ew*.35,1.085),(x+sign*ew,1.094),
                    (x+sign*ew,1.088),(x-sign*ew*.35,1.076)],'hair',.0024)
        self.face_patch([(-.030,.963),(-.011,.959),(.010,.959),(.030,.965),(.017,.968),(-.013,.967)],'mouth',.0025)
        # 共享完整头皮随head存在；长短发差异另挂原互斥部件。
        self.loft('head',[(1.068,.113*width,.109,.012,math.radians(70)),
            (1.13,.096*width,.098,.012,math.radians(55)),(1.178,.034*width,.043,.013,0)],
            'hair',sides=8 if self.level=='far' else self.n,thickness=.006)
        if self.level=='near':
            for sign in (-1,1):
                self.tube('hair_short',[(sign*.103,.0,.990),(sign*.108,.01,.953)], [.012,.007], 'hair', sides=6)
                self.tube('hair_long',[(sign*.107,.01,1.0),(sign*.117,.025,.92),(sign*.124,.045,.84)],
                    [(.014,.012),(.018,.014),(.008,.006)],'hair',sides=6)
        else:
            self.tube('hair_short',[(0,.10,1.02),(0,.112,.957)],[.030,.022],'hair',sides=4 if self.level=='far' else 6)
            self.tube('hair_long',[(0,.11,1.04),(0,.13,.78)],[.035,.017],'hair',sides=4 if self.level=='far' else 6)
        if not female and self.level!='far':
            self.tube('beard',[(0,-.072,.924),(0,-.074,.895)],[.023,.006],'hair',sides=6)


    def hood(self):
        """低垂的内衬与斜向后折的帽尖，帽口随头转动，肩披只随身体。"""
        dark = 'shirt_dark' if self.warrior else 'shirt'
        edge = 'shirt' if self.warrior else 'shirt_dark'
        width = (.157 if self.female else .17) + (.018 if self.warrior else 0)
        top = self.height
        # 战士帽身在后脑鼓起，平民用前窄后高的尖帽。
        h = .046 if self.warrior else 0
        sections = [
            (.832,width*.90,.142,.006,.60),
            (.955,width,.162,.000,.84),
            (1.066,width,.176,.006,.79),
            (1.150,width*.92,.173,.012,.56),
            (1.207,width*.80,.154,.020,0),
            (1.271,width*(.54+h*4),.107+h*.58,.049,0),
            (1.333,width*.35,.068,.092 if self.warrior else .080,0),
            (top,.009,.013,.151 if self.warrior else .079,0)]
        if self.level=='far':
            sections=[sections[i] for i in (0,2,3,4,5,7)]
        elif self.level=='middle':
            sections.pop(6)
        self.loft('head',sections,dark,sides=self.n,thickness=.012)
        if self.level!='far':
            for sign in (-1,1):
                points=[(sign*rx*math.sin(a),cy-ry*math.cos(a)-.004,z)
                        for z,rx,ry,cy,a in sections[:5]]
                self.tube('head',points,[.012,.012,.011,.012,.012],edge,sides=6)
        mantle = [(.742,.207,.127,.008,1.04),(.827,.195,.153,.010,.71),
                  (.894,.145,.129,.010,.54),(.925,.116,.113,.012,.59)]
        if self.level=='far':
            mantle=[mantle[0],mantle[1],mantle[-1]]
        self.loft('torso',mantle,dark,thickness=.012)

    def robe(self, waist, cloth):
        """共用闭合截面，给袍边做斜向起伏，避免分离的前袍片。"""
        n = self.n
        flare = .174 if self.female else .185
        hem = .239 if self.female else .264
        bands=[(hem,flare,.145,.047,1.),(hem+.019,flare,.145,.045,1.),
               (.356,flare*.91,.125,.014,.50),(.44,waist*1.04,.097,0,.06),
               (.48,waist,.094,0,0)]
        if self.level=='far':
            bands=[bands[0],bands[2],bands[-1]]
        vertices=[]
        for z,rx,ry,cy,fall in bands:
            for j in range(n):
                a=2*math.pi*j/n
                wave=.063*math.cos(a)+.022*math.sin(2*a)
                fold=1+.048*fall*math.cos(4*a)
                vertices.append((rx*math.sin(a)*fold,cy-ry*math.cos(a)*fold,z+fall*wave))
        for i in range(len(bands)-1):
            for j in range(n):
                a=i*n+j
                b=i*n+(j+1)%n
                slot='shirt_dark' if cloth=='shirt' else 'shirt'
                if (i!=0 or self.level=='far') and j not in (0,n-1):
                    slot=cloth
                self.data['robe_skirt']['s'].append(self.model['source']['SlotNames'].index(slot))
                self.data['robe_skirt']['f'].append((a,b,b+n,a+n))
                self.data['robe_skirt']['smooth'].append(True)
        self.data['robe_skirt']['v'].extend(vertices)
        # 封住下摆至灵尾根周围的暗面。
        self.add('robe_skirt',vertices[:n],[tuple(reversed(range(n)))],'pants',False)
        self.add('robe_skirt',vertices[-n:],[tuple(range(n))],cloth,False)
        curl=(1 if self.female else -1)*(.88 if self.warrior else 1)
        tail=[(.070,.004,.005,.196,0,curl*.126),
              (.081,.016,.020,.162,0,curl*.081),
              (.118,.037,.049,.109,0,curl*.037),
              (.178,.071,.076,.064,0,curl*.003),
              (.248,.097,.091,.028,0,-curl*.009),
              (.344,waist*.89,.09,.009,0,0),(.45,waist*.96,.090,0,0,0)]
        if self.level=='far':
            tail=[tail[i] for i in (0,2,3,5,6)]
        self.loft('robe_skirt',tail,'skin')

    def body(self):
        """沿肩腰比例收束交领与腰封，战士另加贴身分层护甲。"""
        waist=.106 if self.female else .12
        shoulder=.15 if self.female else .17
        dark='shirt_dark' if self.warrior else 'shirt'
        sections=[(.411,waist,.085,0),(.485,waist,.092,0),
                  (.66,waist*1.14,.106,0),(.788,shoulder,.108,0),
                  (.86,shoulder*.81,.09,0),(.928,.066,.062,0)]
        if self.level=='far':
            sections=[sections[i] for i in (0,3,5)]
        self.loft('torso',sections,'shirt')
        self.loft('hips',[(.407,waist,.09,0),(.492,waist*1.04,.099,0)],'belt')
        self.robe(waist,dark)
        if self.level!='far':
            self.ribbon('torso',[(-.087,-.068,.873),(-.038,-.108,.790),
                                (.023,-.111,.705),(.104,-.076,.617)],.037,.015,'shirt_dark')
            self.ribbon('torso',[(.087,-.068,.873),(.049,-.102,.805),
                                (0,-.111,.739)],.037,.015,'shirt_dark')
            self.ribbon('hips',[(0,-.102,.458),(.016,-.122,.395),(.047,-.133,.311)],.034,.012,'belt')
            self.ellipsoid('hips',(0,-.105,.456),(.032,.015,.030),'accent',sides=6,rings=3,smooth=False)
        if self.warrior:
            self.armour(waist,shoulder)

    def armour(self,waist,shoulder):
        """胸甲的环形搭片贴在身体上，前后都随躯干转动。"""
        if self.level=='far':
            self.loft('armour',[(.49,waist*1.09,.109,0),(.78,shoulder*1.05,.132,0)],'shirt_dark')
            return
        count=4 if self.level=='near' else 2
        bands=[]
        for i in range(count+1):
            t=i/count
            bands.append((.49+.286*t,waist*1.09*(1-t)+shoulder*t,.11+.025*t,0))
        self.loft('armour',bands,'shirt_dark')
        for z,rx,ry,cy in bands[1:]:
            self.loft('armour',[(z-.012,rx+.002,ry+.003,cy),
                                (z,rx+.004,ry+.004,cy)],'belt',cap=False)
        self.ellipsoid('armour',(0,-.134,.716),(.036,.014,.046),'accent',sides=4,rings=2,smooth=False)
        if self.level=='near':
            self.ellipsoid('armour',(0,-.148,.716),(.019,.009,.027),'mouth',sides=4,rings=2,smooth=False)

    def limbs(self):
        female,warrior=self.female,self.warrior
        for sign,side in ((-1,'L'),(1,'R')):
            upper='upper_arm_'+side;lower='lower_arm_'+side
            shoulder=sign*(.1316 if female else .14)
            elbow=sign*(.159800008 if female else .17)
            wrist=elbow+sign*.009
            upper_points=[(shoulder,0,.843),(elbow,0,.72),(elbow,0,.594)]
            upper_radii=[(.070,.070),(.068,.073),(.065,.068)]
            lower_points=[(elbow,0,.636),(wrist,-.005,.555),(wrist,-.012,.491)]
            lower_radii=[(.066,.069),(.076,.073),(.092,.079)]
            if female:
                upper_radii=[(x*.93,y*.95) for x,y in upper_radii]
                lower_radii=[(x*.94,y*.95) for x,y in lower_radii]
            if self.level=='far':
                upper_points=[upper_points[0],upper_points[-1]];upper_radii=[upper_radii[0],upper_radii[-1]]
                lower_points=[lower_points[0],lower_points[-1]];lower_radii=[lower_radii[0],lower_radii[-1]]
            self.tube(upper,upper_points,upper_radii,'shirt_dark' if warrior else 'shirt')
            self.tube(lower,lower_points,lower_radii,'shirt_dark' if warrior else 'shirt')
            if self.level!='far':
                self.tube(lower,[(wrist,-.012,.501),(wrist,-.012,.486)],[(.094,.081),(.095,.081)],'belt')
            self.hand(lower,sign,wrist)

    def hand(self,part,sign,x):
        width=.028 if self.female else .032
        self.ellipsoid(part,(x,-.009,.455),(width,.023,.054),'skin',
            sides=6 if self.level=='far' else 10,rings=3 if self.level=='far' else 5)
        if self.level!='far':
            for digit in range(4):
                fx=x+(digit-1.5)*width*.42
                self.tube(part,[(fx,-.014,.438),(fx,-.026,.406+abs(digit-1.3)*.004)],
                    [.009,.006],'skin',sides=5 if self.level=='middle' else 6)
            self.tube(part,[(x-sign*width*.77,-.016,.468),(x-sign*width*1.25,-.036,.441)],
                [.014,.009],'skin',sides=6)

    def commit(self):
        """保留原对象的真实父子与轴，只替换本次独立生成的几何。"""
        for part,values in self.data.items():
            obj=self.model['parts'][part]
            pivot=Vector(obj['wf_pivot'])
            mesh=bpy.data.meshes.new(obj.name+'.native-v2')
            mesh.from_pydata([Vector(v)-pivot for v in values['v']],[],values['f'])
            mesh.update()
            old=obj.data
            for material in old.materials:mesh.materials.append(material)
            obj.data=mesh
            for polygon,slot,smooth in zip(mesh.polygons,values['s'],values['smooth']):
                polygon.material_index=slot;polygon.use_smooth=smooth
            if old.users==0:bpy.data.meshes.remove(old)



def main():
    """对齐原版动作部件和现正式色槽；只生成新候选。"""
    asset=Asset('Cultiway.Gui')
    HERE.mkdir(exist_ok=True)
    source=HERE/'models.production-source.json'
    if not source.exists():
        source.write_bytes((ROOT/'Content/Worldfall/Models/Cultiway.Gui/models.json').read_bytes())
    baseline=read(source)
    tree={}
    for old in baseline['Models']:
        name=old['Name']
        model=asset.models[name]
        for key in ('SlotNames','SlotColor','SlotKind','SlotFlags','Info'):
            model['source'][key]=old[key]
        first=next(iter(model['parts'].values()))
        materials=list(first.data.materials)
        for slot in old['SlotNames'][len(materials):]:
            materials.append(bpy.data.materials.new(name+'.'+slot))
        for obj in model['parts'].values():
            obj.data.materials.clear()
            for material in materials:
                obj.data.materials.append(material)
        form=Form(model,level_of(name),'_fem' in name,'_warrior' in name,old['Max']['Z'])
        form.head()
        form.hood()
        form.body()
        form.limbs()
        form.commit()
        tree[name]=[dict(name=part['Name'],pivot=part['Pivot'],
                    parent=old['Parts'][part['Parent']]['Name'] if part['Parent']>=0 else None,
                    slots=sorted({old['SlotNames'][s] for s in form.data[part['Name']]['s']}))
                    for part in old['Parts']]
    write(HERE/'part-tree.json',dict(parts=tree,source=digest(source),revision='native-unit-v2'))
    bpy.context.view_layer.update()
    finish(asset,HERE,BUDGETS,'沿用已确认的无足人形骨架、脸型与双手，重构兜帽、披领、交领、袖口、分层甲片、腰封、斜袍和卷尾。',
           sources=[source,Path(__file__).resolve(),*sorted((ROOT/'GameResources/actors/species/civs/Cultiway.Gui').rglob('*.png'))])
    target=HERE/'models.candidate.json'
    result=read(target)
    for model,old in zip(result['Models'],baseline['Models']):
        assert all(model[k]==old[k] for k in ('Name','SlotNames','SlotColor','SlotKind','SlotFlags','Info'))
        assert model['Min']['Z']==.07 and model['Max']['Z']==old['Max']['Z']
        for part,origin in zip(model['Parts'],old['Parts']):
            assert all(part[k]==origin[k] for k in ('Name','Parent','Pivot'))
            assert len(part['Tri'])==3*len(part['Slot'])==3*len(part['Axis'])
            assert all(0<=i<len(part['Pos'])//3 for i in part['Tri'])
            if '_leg_' in part['Name']:
                assert not part['Pos']
            assert all(math.isfinite(v) for v in part['Pos'])
            assert all(abs(Vector(part['Nrm'][i:i+3]).length-1)<.00001
                       for i in range(0,len(part['Nrm']),3))
    version='Blender '+bpy.app.version_string
    result['Authoring']=version
    target.write_text(json.dumps(result,ensure_ascii=False,separators=(',',':')),encoding='utf8')
    for filename,key,value in [('validation.json','authoring',version),
                               ('strategy.json','candidate_sha256',digest(target))]:
        path=HERE/filename
        data=read(path)
        data[key]=value
        write(path,data)


if __name__=='__main__':
    main()
