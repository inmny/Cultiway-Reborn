"""直接用正式原术、名册与画稿回执标注力从哪里发出，不按标题或元素猜用途。"""
from collections import Counter
from functools import lru_cache
from pathlib import Path
import csv,json,sys
import reel
p=reel.p

fronts={'Thrust':'贴身实触','Line':'贯穿一线','Thread':'牵住一人','Ripple':'波锋外推',
        'Inward':'波锋内收','Ground':'连通地表','Well':'内圈截击'}
poses={'Wear':'附身护持','Aid':'按受术者落笔','Exchange':'实物交割','Trace':'随身法移位','Grip':'执持与发力',
      'Detail':'受力细节','Opening':'起手与离手','Slipstream':'已走过的路线','Soil':'实际地块',
      'Boundary':'有效边界','Nodes':'已接通的节点','Pieces':'在场部件','Delivery':'实际送达处',
      'Rim':'受阻后的轮廓','Relief':'贴地截面','Native':'法体自身','Prior':'六脉原式','Beat':'逐拍取样'}
shape={'ArtFlight':'离体飞行','BeatShape':'逐拍发力','PlacedArt':'定点落阵','Errand':'实物与场地操作',
       'Circle':'施于自身或受术者','ScreenShape':'立屏','MirrorShape':'立镜','JumpShape':'起落移位','StepShape':'步法',
       'AreaShape':'按地块生效','FieldOperation':'阵务作用','FireballShape':'火球','LanceShape':'长锥',
       'SpiritBladeV4':'飞剑','BasinShape':'收拢落区','PounceShape':'影圈','EbbShape':'水圈'}
# 原有独立法体按实机登记的形体种类归类。同名的细分法体只说共同的发力部位。
def describe(body):
    if not body:return ''
    abbr=body.split(chr(96))[0].removesuffix('Shape').removesuffix('V4')
    return shape.get(body) or instruments.get(abbr) or '独立法体'
instruments={}
for group in """
立屏截击 WaterVeil Wall
破土而起 Spike Flake Ridge
高处坠击 Bough Hail Star Meteor
落点鸣震 Mine Bell
潮头推进 Wave Tide Ripple
削切植株 Prune Branch
落点改地 Sheet Tile Lava Shore Slope
贴地洗净 Wash
消融寒意 Thaw
软鞭抽打 Lash
触身缝合 Stitch
刃锋切过 Blade Edge Sickle
光路照射 Ray Beam Light
冰霜贴地 Frost Fold
凝露压足 Dew
踏入触发 Trap
火电触发 Spark
拉线截停 Thread
落雨施治 Rain
触身渡力 Mana Pearl
落足饱腹 Nourish
足底涌泉 Spring
顺风送力 Wind
铆接修补 Rivet Mend
冰面凝结 Ice
电锋游走 Bolt Bent
催生原株 Berries Sprout
抛物初触 Snow Rock Awl
影附其身 Fade Shadow
薄带触及 Ribbon
旋风卷动 Spiral
悬灯护持 Lantern
斜影惑心 Daze
脚下解缚 Gait BrushStep LooseBough Loosen
触身净毒 Cleanse
楔入实物 Wedge
裂地起焰 Crack
波环掠地 Ring
触身护持 Shelter
逐人追及 Wisp Erode
烟珠藏形 Smoke
沉钉压足 Nail
声抵唤醒 Chime Rouse
照身散咒 Uncurse
修缮原屋 Timber Rinse
触身除弱 Vigor
明光照影 Gleam
贴地拖慢 Mud
落地散毒 Pouch
泉涌熄火 Quench
解开封缄 Unseal
擦地破甲 Grit
拂肩祛疫 Blight
影锋贴地 Shade
空中拨动 Feather
挑焰击空 Flare
翻鳞截箭 Scale
弧面收势 Crescent
扇面展开 Fan SandFan
托足止退 Steady
掌力压出 Palm
木笼合围 Cage
雷意振奋 Might
斜切浪头 Skim
水势拍击 Slap
归途生电 Current
旋砂钻入 Spindle
毒矢飞行 Dart
贴地滚动 Stone Cobble
两侧钳合 Jaws
槌锋撞击 Mallet Hammer
护体承伤 Guard
云风压落 Cloud
叩击引雷 Knock
肘前折焰 Elbow
丝线拆护 Ward
棱光迸发 Prism
触地弹起 Seed Coal
雷光唤醒 Wake
碎砾落下 Roof
水幕落下 Fall
空中缓降 Brake Sail
交锋合击 Cross
四向合拢 Crystal
双股岔行 Fork
飞叶送达 Leaf
逐人跳雷 Link
三焰同吐 Breath
剪影相交 Shears
枝尖生长 Thorn
举矛击空 Spear
弯枝蓄力 Twig
牵引同伴 Guide
借水跃岸 FishLeap
回旋护身 OrbitPlate
针锋回折 RicochetNeedle
旋刃往返 ReturningDisc
羽翼横扫 WingSweep
转向扫光 SweepRay
金针穿行 MetalNeedles
散瓦纷落 TileScatter
离体分裂 SplittingProjectile
水珠离掌 Orb
雾沿侵入 Mist
叶片聚拢 GatheringLeaves
定点冲天 Pillar
钩住牵回 Hook
浪面下压 Press
天雷落下 Lightning
灵气内汇 Intake
多路汇流 Confluence
法域停钟 Dial
唤回战死者 Return
渊心牵引 Vortex
火卷推进 Fire
制住受术者 Control
落点接引 Ritual
齐射追敌 HomingVolley
牵藤出力 Vine
护体藏形 Veil
定点冰封 Lock
石化护身 Skin
""".strip().splitlines():
    label,*classes=group.split()
    instruments.update(dict.fromkeys(classes,label))

@lru_cache(1)
def actual():
    a=p.out/'bindings'/'shapes.json'
    return json.loads(a.read_text())if a.is_file()else {}

def name(tag,parts=None):
    data=parts or {}
    return fronts.get(data.get('front'))or describe(tag)

@lru_cache(1)
def former():return p.reference()["originals"]

def establish(key,row):
    registry=actual()
    if not registry:return
    native=row['group']=='战技'
    if native:
        assert key in registry['gripped'],key
        row['motion']='持械实招'
        return
    parts=registry['identities'][key]
    old=former()[key].get('body')
    row['motion']=name(parts['kind'],parts)
    if old=='ArtFlight' and parts['kind']=='BeatShape':row['former']='离体飞行'
    seat=parts['attachment']
    if seat not in ('Prior','Native')and poses[seat]!=row['motion']:row['focus']=poses[seat]

def proof():
    import folio_book as book
    parts=actual()
    assert parts,'尚未读取本版装配记录'
    raw=parts['identities']
    fresh=[t['motion']for t in raw.values()if t['attachment']!='Prior']
    assert len(raw)==861 and len(fresh)==len(set(fresh))==796
    arms=parts['gripped']
    assert len(arms)==len(set(arms.values()))==67
    registry=parts['skins']
    assert len(registry)==508
    assert len(set(row['motion']for row in registry.values()if row['step']==0))==134
    assert len(set(row['motion']for row in registry.values()if row['step']>0))==81
    for course,volume in p.catalog()['volumes'].items():
        for item in volume['forms']:
            if 'id' in item:
                binding=registry[item['id']]
                assert binding['route']==course and binding['step']==(0 if item['extra']else item['level']),item
    records,keys=book.contents()
    assert len(records)==len(keys)==1454
    data=[]
    for row in records.values():
        if row['group'] not in ('原术','战技'):continue
        key=row['base']
        old=former()[key].get('body')
        before=describe(old)or row['motion']
        course=row['school']
        cards=[v for v in records.values()if v.get('parent')==row['key']or v!=row and v.get('base')==key]
        more=[v['title']for v in records.values()if any(s['key']==key for s in v.get('steps',()))]
        data.append([book.cover[row['section']],book.schools[course],row['title'],row['group'],row['use'],
          before,row['motion'],row.get('focus',''),row['note'],'、'.join(row['traits']),'、'.join(v['title']for v in cards),
          '、'.join(more),key])
    assert len(data)==928
    print('原术与战技',len(data),'由通用离体改为',Counter(row[6]for row in data if row[5]=='离体飞行'and row[6]!=row[5]))
    root=reel.delivery/'复验'
    root.mkdir(parents=True,exist_ok=True)
    with (root/'原术发力与接法.csv').open('w',newline='',encoding='utf-8-sig')as f:
        table=csv.writer(f)
        table.writerow(['篇','门路','名称','类别','入口','本轮改动前','现在的发力方式','观察部位','用法','可编词条','由此起手的谱','由哪些成品接出','编号'])
        table.writerows(data)
if __name__=='__main__':proof()
