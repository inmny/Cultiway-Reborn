#!/usr/bin/env python3
"""将四代基础术实录及结算核对更新到已有总览页。"""

import argparse
from html import escape
from itertools import chain
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
from tempfile import mkdtemp

from record_rice_field_arts import DEV, FIXTURE
from video_gallery import media_source, render_gallery


PROJECT = Path(__file__).resolve().parents[2]
GALLERY = PROJECT / "artifacts/pixelfx/skill-v4"
HISTORIC = {"lightning": "../落雷/basic/battle.mp4", "ember-star": "../烬星/ember/battle.mp4"}
NAMES = {
    "poison_pool": ("毒沼", "地面范围", "独立施放的毒区，定期给覆盖内的敌人上毒。"),
    "lightning_lane": ("雷脉", "地面范围", "沿长带逐段放电，遇墙收住，湿面上的伤害更高。"),
    "frost_bank": ("霜滩", "地面范围", "霜面逐渐扩大，踩入有效地面的敌人减速。"),
    "spring_well": ("春泉", "地面范围", "在圆形地面区域内分拍治疗友方。"),
    "spring_ring": ("环泉", "地面范围", "沿空心环分拍治疗，中心留空。"),
    "ember_trail": ("余焰", "地面范围", "小片余焰分拍灼伤留在里面的敌人。"),
    "mud_pool": ("泥沼", "地面范围", "进入泥地的敌人受到短时减速。"),
    "earth_spike": ("岩突", "地面范围", "预警后在锁定点破土，当拍在圈内的敌人结算土伤。"),
    "falling_bough": ("坠枝", "飞行与落地", "沿旧斜线翻落，实际接地时伤及落区内贴地的敌人。"),
    "water_surge": ("涌潮", "地面范围", "原来的贴地浪头向前推出，扫到脚点才结算水伤。"),
    "hail_fall": ("雹落", "飞行与落地", "保留原来错时坠落的雹粒，整簇落地后一起结算圈内贴地敌人。"),
    "spark_mine": ("鸣珠", "地面范围", "离地电珠聚拢，放电时只伤圈内贴地敌人。"),
    "wind_prune": ("裁枝", "地面与物件", "风片先碰到点选的原树枝冠才剪枝，遇到挡面则收刀。"),
    "douse_mist": ("息火", "地面与物件", "水幕击地熄灭真实地表火，灭火的位置才冒蒸汽。"),
    "clean_earth": ("净壤", "地面与物件", "只清除到达的那一格已有焦黑，清掉后才翻见新土。"),
    "smother_tile": ("压熄", "地面与物件", "土盖只压灭到达的那一格地火，保留已有焦黑。"),
    "loam_press": ("培土", "地面与物件", "两片土先后合缝，把触及的一格裸砂变成裸低土。"),
    "leaf_cover": ("铺叶", "地面与物件", "原来的三片卷叶展开，只在实际接触的裸土格铺草。"),
    "clear_corruption": ("洗蚀", "地面与物件", "原浅光从手边推入腐化地表，触及的那一格才恢复草皮。"),
    "thaw_tile": ("融冰", "地面与物件", "原暖光在掌前聚起，解冻实际碰到的一格，保留底地和表层。"),
    "water_lash": ("水鞭", "飞行与落地", "收带后从脚边甩鞭，只有梢尖触到指定敌人才结算水伤。"),
    "wood_stitch": ("缝春", "治疗与辅助", "原来两折叶丝送到指定伤者脚边，确认恢复生命后才开瓣。"),
    "wind_cut": ("风切", "飞行与落地", "原三段折刃从肩前推开，扫到敌人会扣血，锋线继续前进。"),
    "dampen_ray": ("折锋", "牵引与控制", "短签确实触及点选敌人才施加衰弱，短暂降低普攻伤害倍率。"),
    "frost_soil": ("结霜", "地面与物件", "原冰息在嘴边合成，触地冻结一格合适的原版泥土。"),
    "chill_lava": ("淬岩", "地面与物件", "原水团低飞触及熔面，只冷却本次实际接触的一格。"),
    "heavy_dew": ("沉露", "飞行与落地", "露团低飞、压下，触地后只衰弱圈内最近的贴地敌人。"),
    "ember_snare": ("伏烬", "贴地陷阱", "炭床伏在干地，等第一个脚点踏进来才翻焰，造成一次火伤。"),
    "fume_pod": ("蛰雾", "贴地陷阱", "暗壳等敌人实际踏进触发圈，翻开后施以中毒。"),
    "kindle_spark": ("引火", "地形与救险", "从身边送出一枚短跳火星，只尝试点燃飞到的那一格。"),
    "dry_shore": ("烘滩", "地形与救险", "沿岸边送热气，只把满足条件并且无人的一格浅水变成裸沙。"),
    "plane_slope": ("削坡", "地形与救险", "岩削斜向碰到实际山边，只把一格裸山降成丘地。"),
    "frost_ground": ("霜地", "地面范围", "霜纹铺开后，只让圈内实际贴地的敌人减速，脚霜随减速退去。"),
    "sear_thread": ("烙线", "飞行与落地", "贴地热丝遇到第一个敌人时收住，实际触身后给对方挂上短时燃烧。"),
    "healing_rain": ("润雨", "治疗与辅助", "短雨落在地面，给圈内缺血的友人恢复生命，脚边亮点对应实际回血。"),
    "mana_dew": ("润息", "治疗与辅助", "水滴实际触身后，为所选友人补法力。"),
    "nourish_dew": ("谷露", "治疗与辅助", "凝露到达所选友人的脚边，实补缺失的营养。"),
    "stamina_spring": ("饮泉", "治疗与辅助", "从所选友人脚边聚水，实际触脚后补充体力。"),
    "grain_breath": ("催穗", "地面与物件", "叶风抵达选定的麦株后，把它的生长推进一个阶段。"),
    "reed_spark": ("芦火", "地面与物件", "火籽低飞，碰到挡墙会停，抵达选定的活植被后才尝试点燃。"),
    "copper_rivet": ("补铆", "地面与物件", "铆钉送进点中的受损铁墙，回读实际补回的耐久。"),
    "frost_footing": ("渡冰", "地形与救险", "只在一格浅水上结出可走的薄冰，片刻后复水。"),
    "lateral_bolt": ("横弧", "飞行与落地", "雷头沿身前同一高度前行，打到第一个真正挡路的敌人。"),
    "frost_fold": ("霜折", "地面范围", "霜面翻平后贴地滑行，只让首名脚点真正碰到薄面的敌人减速。"),
    "ripen_berries": ("催实", "地面与物件", "卷叶抵达选定的成熟灌木，在其果实已经采空时催出可采的新果。"),
    "snowball": ("雪球", "飞行与落地", "雪球沿短弧飞行，碰到第一个表面或敌人时碎开。触敌会减速。"),
    "lob_stone": ("飞岩", "飞行与落地", "厚岩沿抛物线飞出，在实际触点碎开。直接触敌时造成一次土伤。"),
    "armor_fade": ("蚀甲", "牵引与控制", "从选中敌人脚边折起薄影，实际施加破甲后，亮纹跟随敌人直到破甲结束。"),
    "dusk_lull": ("暮眠", "牵引与控制", "影布贴身聚起，掠向选中的一名清醒敌人，使其短暂入睡。"),
    "snuff_gleam": ("断辉", "牵引与控制", "掌边送出双折薄影，触及指定敌人上身才结束原有法术增益。"),
    "spirit_pearl": ("明珠", "治疗与辅助", "金珠循短弧飞到指定友方修士身边，实际接触后补回灵力。"),
    "star_drop": ("碎星", "飞行与落地", "地面先出现落点预告，紫星加速坠地，只在触地当拍对圈内低处敌人造成混沌伤害。"),
    "sprout_pulse": ("催芽", "地面与物件", "给点选范围内的原版麦苗补一段生长时间。确实生长的麦根旁才翻出嫩叶。"),
    "wind_spiral": ("旋风", "地面范围", "短风卷贴着自己脚边聚起，收紧时伤及圈内与自己接近同一高度的敌人。"),
    "warm_lantern": ("温灯", "治疗与辅助", "薄灯送到点选友方身前，托稳后解除一份仍有效的虚弱。"),
    "mend_armor": ("补甲", "治疗与辅助", "两片窄钢从脚边低飞，合到点选友方脚边后解除有效破甲。"),
    "thaw_aid": ("暖息", "治疗与辅助", "掌前火芯沿低弧送到点选友方脚边，实际解除冻结才画裂冰和余汽。"),
    "daze_shade": ("晃影", "牵引与控制", "紫影带从脚侧掠向指定敌人，第一次实际触身时施加短暂迷乱，墙和屏障能截住影带。"),
    "restore_gait": ("续步", "治疗与辅助", "两片金色折带在一名友人的脚跟合拢，移除旧伤并恢复步速。"),
    "cleanse_poison": ("涤毒", "治疗与辅助", "两道青色折边扣到友方身上，实际解除中毒后才画出剥离的毒片。"),
    "break_screen": ("破幕", "防护与拦截", "钢楔落向点选位置，真实撞到敌方屏障才扣除屏障强度。"),
    "flare_crack": ("火裂", "地面范围", "暗缝沿点选处横向翻开，伤及缝内贴地站立的敌人，实地和屏障会截断两端。"),
    "pillar_flake": ("起砾", "地面范围", "从干地格心翻起一片斜岩，只在撑足的那一拍伤及近处贴地的敌人，之后碎落。"),
    "shore_ring": ("环潮", "地面范围", "水环压到干地后再向外推开。水沿实际扫到敌人的脚才造成水伤，中心留空。"),
    "bark_shelter": ("荫护", "治疗与辅助", "叶梭碰到友方身体后挂上短时护甲。到期时，原来的两块带叶树皮分开落下。"),
    "wood_wisp": ("木萤", "点选与飞行", "木萤沿短弯轨迹略微追向锁定的敌人，一路留下卷叶，实际碰到才造成木伤。"),
    "smoke_pearl": ("烟珠", "治疗与辅助", "低飞的烟珠真正碰到友方才施加隐匿，从友方脚边裂成两扇短烟。"),
    "heavy_nail": ("沉钉", "点选与飞行", "短铁钉斜磕近处敌人的脚前，实际碰到才扣最多 8 点体力。"),
    "spirit_erode": ("蚀灵", "点选与飞行", "暗粒聚拢后直飞，真正碰到点选修士才扣最多 4 点灵力。"),
    "veil_self": ("藏影", "治疗与辅助", "施术者身形化为碎影并短暂隐匿，原版人物在隐匿解除后从实际所在处回现。"),
    "vine_snap": ("伏藤", "地面范围", "脚边先亮起长条预警，藤蔓甩直到位时扫伤条带内的低位敌人，然后回卷。"),
    "ice_lock": ("冰封", "牵引与控制", "霜纹先在敌人脚边合拢，实际冻结后长出冰棱，冻结解除时冰棱碎落。"),
    "hanging_blade": ("悬剑", "地面范围", "先显出短刃影，铁剑下坠。碰到干地时，伤及落刃窄线内的地面敌人。"),
    "stone_skin": ("石肤", "治疗与辅助", "碎石从脚边升到身体两侧，确认扣合时让施术者获得短时间的护甲。"),
    "dropped_bell": ("落铎", "牵引与控制", "铜铎沿短弧落下。被干地接住时，回响震晕落点附近最近的一名敌人。"),
    "dawn_chime": ("晓声", "治疗与辅助", "从身侧送出声羽，羽尖实际抵达熟睡友人的身边后把他叫醒。"),
    "uncurse_touch": ("散咒", "治疗与辅助", "暖色折片在友方胸前合拢，结束施放时确认的那份诅咒，随后两片折边退开。"),
    "mend_timber": ("缮木", "地面与物件", "木楔在旧屋原来的墙面嵌合，修回自家木屋最多 30 点耐久。"),
    "rinse_timber": ("洗梁", "地面与物件", "掌中聚水，泼向实有的屋檐。房屋正在燃烧时，扑灭火焰并沿瓦边流下。"),
    "unbind_vigor": ("展劲", "治疗与辅助", "暖火折条贴住实际胸肩，摘下目标原先持有的一份虚弱，再翻开散尽。"),
    "wash_circle": ("返潮", "治疗与辅助", "浅潮从选点往外铺，水头实际经过低位友方的脚下才清毒，墙会挡水。"),
    "reveal_gleam": ("照影", "牵引与控制", "薄照灯沿圆面扫过一趟，被亮带实际照到的敌方解除隐匿，墙会挡光。"),
    "mud_snare": ("黏泥", "牵引与控制", "低抛的泥团贴到敌人脚下后减速。移动会拉动泥丝，离地或走远会扯断。"),
    "venom_pouch": ("毒囊", "飞行与落地", "浓滴落到实际地面时溅开，只给附近有通路且贴地的敌人上毒。"),
    "quench_ally": ("凉泉", "治疗与辅助", "短泉从掌前送往友方脚边，真的扑灭人物燃烧后，才从接触处蒸出水汽。"),
    "unseal_voice": ("解缄", "治疗与辅助", "两片阳纹在友方脸侧咬合，解除当前仍在阻止施法的禁言，再翻开纹片。"),
    "scour_grit": ("磨砂", "点选与飞行", "低送的砂束被墙和挡面截断，只让第一个实际碰到的接地敌人破甲。"),
    "clear_blight": ("净疫", "治疗与辅助", "白绿叶从友方背肩翻到肩前，真正触到后移除人物原有的瘟疫特征。"),
    "ground_shade": ("伏影", "点选与飞行", "短暗片从脚边贴地滑行，到最先碰到的敌人或挡面时收住。触敌时造成阴伤。"),
    "nudge_feather": ("拨翎", "牵引与控制", "风翎只拨动仍在原版腾空过程中的敌人，接触时增加水平速度，竖直速度照常。"),
    "flare_lift": ("挑焰", "地面范围", "干地上的火根挑起一道火舌，只在上升途中接触到实际离地的敌人时造成火伤。"),
    "bark_scale": ("木鳞", "防护与拦截", "脚边干地斜撑起一片木鳞。普通箭矢撞上鳞面时被截住，木鳞沿撞点裂开。"),
    "shadow_pounce": ("蚀影", "地面范围", "四片薄影翻起，在同一拍向影心合拢，对实际圆区里的敌人结算阴伤。"),
    "moon_crescent": ("伏月", "地面范围", "伏月合亮时，只伤到冷月弯带上的接地目标。墙和敌方屏障能截断弯带。"),
    "sunbeam": ("曦光", "地面范围", "曦光先在地面标出照射条带，再在施术者的肩部高度闪通一次。身体碰到这道光才吃到阳伤。"),
    "fan_ember": ("扇焰", "地面范围", "掌前火扇沿地面摊开，到头只结算一次火伤。实墙和水岸会截断火路。"),
    "sand_spray": ("扬砂", "地面范围", "五片砂层从脚前张开，当砂扇到头时对扇内无遮挡的敌人结算土伤。"),
    "steady_step": ("扶稳", "牵引与控制", "两片风翎跟着友军实际横滑的脚点收拢。确实截住这一段推力才消耗灵力。"),
    "rouse_stance": ("挺身", "治疗与辅助", "一片金折送到友军实际耳侧，发出轻响，解除施放时查到的那次昏眩。"),
    "branch_snap": ("折枝", "近身攻击", "借用活树的根位抽出三节木枝，在第一处实触停下。抽到接地敌人时造成一次木伤。"),
    "stone_wedge": ("石楔", "地形与建筑", "从敌方建筑旁的实地顶出石楔。楔口碰到建筑占地的外沿时，实际损伤建筑。"),
    "gust_palm": ("排空掌", "牵引与控制", "正前方一掌把扇内无遮挡的敌人推开。墙、火地或敌方屏障能截住实际推距。"),
    "bough_cage": ("木笼", "牵引与控制", "木梁在点选敌人的原脚点合拢。敌人仍在锁区并且来路无遮挡时，短暂束住他。"),
    "undertow": ("绊流", "牵引与控制", "水圈只回抽一次，把圈内可被拉动的敌人向中心短拉。实际停点仍受地形和屏障约束。"),
    "thunder_might": ("雷励", "治疗与辅助", "雷弧在施法者身侧聚起，短暂增加 15 个百分点的普攻伤害倍率。"),
    "tailwind": ("顺风", "治疗与辅助", "暖风从脚边翻开，给施术者增加 20 个百分点的移速倍率，持续 2 秒。"),
    "channel_ripple": ("水脉", "直射与投掷", "水纹沿相连的浅水走，先碰到敌人低处的脚点便收束并结算水伤。"),
    "sea_skim": ("割沫", "直射与投掷", "从浅水送出水梭，在首次真正碰到泳敌、岸沿或挡面时收束。碰到泳敌才有水伤。"),
    "swim_slap": ("泼潮", "牵引与控制", "从岸边打出一记贴水浪，浪沿碰到浅水里的游泳目标才会推开它。"),
    "foam_tide": ("沫汐", "直射与投掷", "从浅水聚浪，越过水岸后压低。岸浪只对实际触到的第一双脚造成水伤。"),
    "return_current": ("回电", "直射与投掷", "去程只铺暗线并寻找折返点，回程的亮锋才会击中接地敌人。"),
    "sand_spindle": ("砂螺", "直射与投掷", "沙石从掌前收成低飞砂锥，碰到第一名接地敌人或实体挡面时碎开。"),
    "frost_awl": ("霜锥", "直射与投掷", "把晶锥从掌前斜送出去。它在首个实体表面碎开，碰到敌人才造成冰伤。"),
    "ice_lance": ("冰棱", "直射与投掷", "沿瞄准线短凝，再平送冰晶。棱尖或较宽的晶芯碰到第一名敌人时碎裂并结算冰伤。"),
    "venom_dart": ("毒矢", "直射与投掷", "从身前甩出短矢，碰到墙或屏障会停。击伤敌人后才尝试施加原有的持续毒伤。"),
    "ember_sickle": ("火镰", "直射与投掷", "从身前送出弯火，弧面沿途实碰的每名敌人各受一次火伤，撞到挡面会收止。"),
    "sand_meteor": ("陨砂", "直射与投掷", "干砂沿斜线加速坠落。碰到开阔实地才冲砂，墙面会截住砂团。"),
    "bent_volt": ("弯雷", "直射与投掷", "先亮出被实际挡面截短的折线路径，离手后沿同一折线逐段推进，碰到第一名敌人就收光。"),
    "loosen_wind": ("疏风", "治疗与辅助", "低风沿短弧追到友方脚边，移除仍然生效的减速。"),
    "rolling_stone": ("滚石", "直射与投掷", "从脚边滚出层岩，第一次碰到敌人或被挡面截住时碎开。只有实际碰到敌人才结算土伤。"),
    "rolling_cobble": ("滚砾", "牵引与控制", "砾石在干地往前滚，短推碰到的第一个接地敌人。"),
    "sand_jaws": ("砂铰", "地面范围", "两扇砂板错时从槽口两侧向内压。卷到脚才结算土伤，两扇都到槽口才合拢。"),
    "ice_mallet": ("冰槌", "直射与投掷", "身旁的厚冰斜立成形，再压平低推。首个挡面或接地敌人截住冰槌。"),
    "fissure_ridge": ("裂脊", "地面范围", "窄缝沿地面前进，三段土脊逐段抬起，只有站在已抬起土带上的敌人才受伤。"),
    "crawling_bolt": ("流雷", "地面范围", "折雷沿地面快速爬过八道折段，前沿经过每个敌人时各造成一次雷伤，撞上挡面即停。"),
    "brush_step": ("扫履", "治疗与辅助", "从脚边扫出低风，在友方脚侧翻边，解除该友方正在生效的原版减速。"),
    "clay_guard": ("陶盾", "防护与拦截", "三片弯陶合在施术者身前，短时间内扣掉一部分直接伤害。到期后陶片自然落地。"),
    "spirit_guard": ("护身罡", "防护与拦截", "罡面绕身升起，持续吸收一定量的伤害，容量减少时罡面逐渐变薄，击穿则从受力处碎开。"),
    "iron_hammer": ("铁槌", "地面范围", "举起冷钢重槌，落地的那一拍打中椭圆内的贴地敌人。被屏障在空中截住时提前收槌。"),
    "rock_palm": ("岩掌", "直射与投掷", "一块有八边轮廓的岩掌从脚侧凝成，沿地面直推，碰到首个敌人或挡面时停下。"),
    "thunder_palm": ("雷掌", "近身攻击", "近身收势后，掌雷沿短路径打到指定敌人身上。墙角和真实屏障能够挡住掌路。"),
    "updraft": ("升风", "牵引与控制", "在选中敌人的脚下聚风，将人短暂抬离地面。风柱随实际高度开合，落回地面才扬尘。"),
    "downdraft": ("压云", "牵引与控制", "云面在腾空敌人的脚边压拢，增加实际向下速度。提前落地或视线被墙截住时会收风。"),
    "thunder_knock": ("叩雷", "牵引与控制", "一道贴地雷面往前叩击，第一名真实碰到的贴地敌人会短暂硬直。墙面和地面边界能挡住雷面。"),
    "flame_elbow": ("折焰", "直射与投掷", "火舌先向前走，在折点压短后侧折。碰到首个敌人或挡面立即停下，走完整条折线才落火种。"),
    "fray_ward": ("乱线", "直射与投掷", "把一根短线送到指定敌人的身体，只拆掉起手时锁定的一份护身。线头被挡或原护身先消失时空收。"),
    "frost_fan": ("霜棘", "地面范围", "一排霜棘沿扇形地带向前长出，只有贴地经过实际霜锋的人受伤，扫过的地方留下拱晶。"),
    "loose_bough": ("解缚", "治疗与辅助", "薄叶沿低弧掠到友方脚边。刃尖触脚后只解除受理时选中的一份束缚。"),
    "shatter_frost": ("碎霜", "地面范围", "掌前凝出冰板，压碎后低矮的碎冰带向前，实际扫过敌人脚边时造成冰伤。"),
    "prism_burst": ("迸光", "地面范围", "亮结聚拢后沿四个方向爆开。分开的光束各自被墙面截短，只有脚点落在线内时才受伤。"),
    "bouncing_seed": ("跳籽", "远程弹体", "青籽短抛，碰到干地后压一下，再低低地向前跳。只有第二段碰到贴地的敌人才造成木伤。"),
    "rebuff_tide": ("斥潮", "地面范围", "压落的短浪只推碰到的贴地敌人。墙和不能通行的地表会截短浪唇与推距。"),
    "wake_spark": ("醒雷", "治疗与辅助", "掌前送出暖金电弧，折向另一名友方的脚点，确认解除原版昏眩后才铺开地面余电。"),
    "roof_pebble": ("檐砾", "地形与建筑", "短抛砾石按原版屋顶的实色轮廓落下。只有下降时触到所选屋面才扣建筑生命。"),
    "wind_retreat": ("风退", "人物移动", "面向点选位置，沿反方向贴地退出。风翼随真人脚点展开，干地或挡面限制实际脚路。"),
    "side_shade_step": ("斜影步", "人物移动", "保持原本脸朝向，沿选定的地图侧边滑一格。贴地折影跟着实际脚点转开。"),
    "wind_step": ("引风步", "人物移动", "真人沿检查过的干地路线向前，脚后风痕跟着已经走出的距离拉长，收步后散开。"),
    "stone_hop": ("跃岩", "人物移动", "人物实际跃起，经过地面路径检查，落脚后再扬起原有短尘。"),
    "thunder_stomp": ("踏雷", "人物移动", "真身短跳，脚落地才在身周结算雷伤。挡路会中断，空中经过不伤人。"),
    "cross_fall": ("横瀑", "地面范围", "折线水幕整体下拍，真正接地才触及折带内最近的敌人。墙顶可以提前接住整幕。"),
    "geyser_lift": ("泉涌", "地面范围", "地面水根涌出，从小圈中顶起最近的可动敌人。出水后回读真实脚高和落点。"),
    "feather_brake": ("缓羽", "治疗与辅助", "风羽在下落友方的脚下长开，实际减轻向下的速度，收势跟随当前脚点。"),
    "back_blade": ("反锋", "近身", "面朝点选，短刃向另一侧抖开。最先碰到的墙、屏障或敌人会截住刃面。"),
    "cross_blades": ("交刃", "近身", "一高一低两道薄刃交合，在同一拍检查实际刃面。同一个人两刃都碰到时仍只结算一笔。"),
    "inward_crystal": ("合晶", "地面范围", "四块晶片沿地面向中心合拢。它们各自会被墙挡住，扫到同一个脚点只结算一次。"),
    "forked_flame": ("岔火", "地面范围", "左右两舌火各自向前，角度之间留空。每支都查自己的墙和盾，路上的不同敌人可以各自受伤。"),
    "twin_leaf": ("连叶", "远程弹体", "两枚木叶分拍出手，分别扫过实际叶身。两拍都碰到同一人时可以各扣一次血。"),
    "stone_wall": ("岩垒", "防护与拦截", "土线预警后起一段岩墙。实体挡住地面行进并截住来箭，撞点飞起短促碎岩。"),
    "lightning_link": ("牵雷", "点选与飞行", "电弧从掌前接到选中的敌人。首击扣血后，才以实际伤处为起点折向附近另一人。"),
    "shadow_siphon": ("汲影", "点选与飞行", "从脚边送出暗影。目标扣血后，残影才从实际伤处折回，回到施术者时补回生命。"),
    "flame_breath": ("吐焰", "地面范围", "三条翻卷的火舌从同一喷口张开。火舌交叠处，同一个人只结算一次火伤。"),
    "shadow_shears": ("影剪", "牵引与控制", "两枚贴地影钩错开合拢。后钩触到敌人的实际脚点时，解除出手时锁定的一份疾行。"),
    "void_step": ("虚步", "人物移动", "短暂收身后核对整条地面路线，一次换到选中脚点。实体墙和危险地块会挡住路线。"),
    "metal_sweep": ("金棱横斩", "近身攻击", "实体棱刃贴近施术者转过半扇面。火星和金伤来自刃面碰到人体的位置。"),
    "thorn_pierce": ("穿枝", "地面范围", "细木芯从脚边向前伸，只有枝尖能触人。每枝最多命中两人，墙和断地会截住它。"),
    "rising_prism": ("升棱", "远程弹体", "掌边凝出三角冰棱，沿上升曲线飞行。只碰腾空人物和实物挡面，地上的人物不触发伤害。"),
    "sky_spear": ("举矛", "远程弹体", "锁定腾空目标的上身，从掌边抬矛出手。实体矛芯命中一次，掠过地上的人物。"),
    "chaos_ring": ("震环", "地面范围", "从脚下推出一圈先快后慢的前缘。只在前缘扫过接地脚点时结算。"),
    "flow_silver": ("流银", "远程弹体", "银带从脚边折开后贴地滑行。首次触足才结算金伤，硬墙和水岸会截住它。"),
    "curved_twig": ("弯枝", "远程弹体", "木芽靠近地表沿原弯路掠过。实际碰到人物、墙或挡面便收势折断。"),
    "return_mirror": ("返镜", "防护与拦截", "在身前翻起薄镜。来袭火球够弱时，真实改向并交给镜主，随后镜片合拢。"),
    "fold_sail": ("收帆", "人物移动", "原版受力滑行中收帆。确认仍在滑行时才扣灵，水平速度保留六成，垂直落势照常。"),
    "vine_tether": ("藤索", "牵引与控制", "掌边甩藤锁住地面敌人，藤尖真碰到身体才拉动。世界里的墙和断地会缩短拉距。"),
    "guide_branch": ("引枝", "牵引与控制", "枝梢搭上同国友方的身侧，沿实际可走路线拉一小段，停脚后归还身体控制。"),
    "grapple_step": ("搭索", "人物移动", "金索先钉入选中的地面，再拉紧带动人物。原版人物确实沿可走路线移动到钉点。"),
    "fish_leap": ("鱼跃", "人物移动", "人物从浅水跃向可站的干岸。水唇、水滴和湿脚印沿用原本的画法。"),
    "orbit_plate": ("回甲", "近身斩击", "从原版持物点抛出一块钢片。钢片翻面绕身，实体扫到的人各受一次金伤，随后收回。"),
    "ricochet_needle": ("回针", "飞行弹体", "沿瞄准方向发出一枚金针。实墙改变它的方向，针身碰到人物才结算金伤。"),
    "returning_disc": ("回金轮", "飞行弹体", "铜轮沿两条分开的弧线飞出和回手。每个敌人每轮最多受一次金伤。"),
    "wing_sweep": ("拂翼", "牵引与控制", "低风翼绕脚横扫，把确实碰到的接地敌人沿切线短推。墙面会缩短推距。"),
    "sweep_ray": ("转辉", "近身斩击", "低位光刃由一侧扫向另一侧。实墙会裁短当前光刃，墙外通畅的方向仍照常扫过。"),
    "metal_needles": ("金针", "飞行弹体", "三支针同拍成扇飞出，各自在碰到第一个敌人时停下。同一人每轮齐发最多受一次金伤。"),
    "tile_scatter": ("瓦雨", "地面范围", "依次向近、中、远抛出三瓦。瓦片真正触及干地才溅伤脚边，墙和水会截断地溅。"),
    "split_frost": ("分霜", "飞行弹体", "厚冰叶有通路时才在半程裂成两片。母叶和裂片各自碰到第一个敌人即停。"),
    "chaos_splinters": ("乱晶", "飞行弹体", "母晶向前飞到裂点，分成左、中、右三段穿行。整个晶体家族对同一个目标只结算一次。"),
    "water_orb": ("水弹", "飞行与落地", "抛出的水团落地溅水，触及的敌人才结算水伤。"),
    "venom_mist": ("蚀雾", "地面范围", "从阵位铺开毒雾，受到前缘接触的敌人结算毒伤。"),
    "ice_screen": ("冰屏", "防护与拦截", "沿整段实际冰面挡下弹矢，裂口从被击中的位置出现。"),
    "wave_stride": ("踏浪", "人物移动", "人物沿通过核对的路线越过浅水，浪花跟着实际脚点移动。"),
    "spring_heal": ("回春", "治疗与辅助", "单次收息后恢复自己，展叶时点跟随真实恢复。"),
    "flame_ring": ("焰环", "地面范围", "翻焰只伤实际环带上的敌人，内圈安全，墙能截住火势。"),
    "fire_pillar": ("炎柱", "地面范围", "预告后从柱脚抬升，喷发时结算实际圈内目标。"),
    "lightning": ("落雷", "地面范围", "雷力接地后结算范围里的敌人，实际拦截会消耗雷力。"),
    "dune_fan": ("砂展", "地面范围", "砂脊沿扇面推出，只在未被墙截住的分段触敌。"),
    "copper_hook": ("铜钩", "牵引与控制", "钩头掠地前行，实际扣中后才拉动人物。"),
    "ember_star": ("烬星", "地面范围", "核心蓄势、牵引，坍缩后爆发并留下短时余热。"),
    "dawn_line": ("曙线", "治疗与辅助", "光线经过友军时结算恢复，墙可以截断光线。"),
    "gleam_mend": ("萤合", "治疗与辅助", "萤光到达点选的友军时，补回实际缺失的伤势。"),
    "verdant_balm": ("养枝", "地面与物件", "从实际生效处确认原先锁定的活树，恢复它缺失的生命。"),
    "hopping_coal": ("跳炭", "飞行与落地", "火种跳到落点后结算贴地火伤。"),
    "water_press": ("压浪", "牵引与控制", "水楔落地后推动真正接触的脚点，地面有阻挡时提前停下。"),
    "wall_spark": ("击铜", "地面与物件", "雷头打在实际铁墙上，从触点放电，墙的材质保留。"),
}
def read_previous(page):
    """沿用已经发布的火球、水帘和已有实录入口。"""
    if not page.is_file():
        return {}
    text = page.read_text(encoding="utf-8")
    payload = re.search(r'<script type="application/json" id="gallery-data">(.*?)</script>', text)
    return {
        entry["key"]: {
            **entry,
            "groupName": entry["group"],
            "records": records,
        }
        for entry, records in zip(
            json.loads(payload.group(1))["entries"],
            re.findall(r'<template id="details-\d+">(.*?)</template>', text, flags=re.S),
        )
    }


def archive(case):
    """保留录到的整段画面和结果，即使本次验收失败。"""
    key = case["id"]
    name, group, summary = NAMES[key.removeprefix("v4.")]
    folder = GALLERY / key
    folder.mkdir(parents=True, exist_ok=True)
    evidence = Path(case["folder"]) if case.get("folder") else None
    (folder / "check.json").write_text(json.dumps(case, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    films = []
    records = [f'<a href="{key}/check.json">结算与收势核对</a>']
    if evidence:
        for file_name in ("battle.mp4", "record.json"):
            if (evidence / file_name).is_file():
                shutil.copyfile(evidence / file_name, folder / file_name)
        if (evidence / "battle.mp4").is_file():
            films.append(dict(label="四代固定机位实录", src=f"{key}/battle.mp4", type="video"))
        if (evidence / "record.json").is_file():
            records.append(f'<a href="{key}/record.json">实际事件</a>')
    if (folder / "before-ground-blend.mp4").is_file():
        films.append(dict(label="连片前 · 同机位", src=f"{key}/before-ground-blend.mp4", type="video"))
    original = key.removeprefix("v4.").replace("_", "-")
    reference = HISTORIC.get(original, f"../基础法术/{original}/battle.mp4")
    if (GALLERY / reference).is_file():
        films.append(dict(label="原基础术实录 · 历史机位", src=media_source(reference), type="video"))
    if case.get("error"):
        records.append(f'<p>{escape(case["error"])}</p>')
    passed = case["passed"] and bool(films) and films[0]["src"] == f"{key}/battle.mp4"
    status = "passed" if passed else "failed"
    detail = "实机通过" if passed else "实机待复验"
    return dict(key=key, name=name, detail=detail, summary=summary, group=group, groupName=group,
                media=films, status=status, search=f"{key} {name} {summary}",
                records=" · ".join(records))


def record(cases):
    """以固定机位录制选中的编号，按小批返回实机结果以便立即归档。"""
    templates = {}
    for script_name in ("verify_skill_v4_catalog.script", "verify_skill_v4_ground.script"):
        template = Path(__file__).with_name(script_name).read_text(encoding="utf-8")
        for key in re.findall(r'\(id: "(v4\.[a-z_.]+)"', template):
            templates[key] = template
    unknown = sorted(set(cases) - templates.keys())
    if unknown:
        raise SystemExit("缺少实机场景 " + "、".join(unknown))
    run = Path(mkdtemp(prefix="cultiway-v4-recordings-"))
    print(run, flush=True)
    grouped = {}
    for key in cases:
        grouped.setdefault(templates[key], []).append(key)
    for group, (template, keys) in enumerate(grouped.items()):
        for start in range(0, len(keys), 10):
            batch = keys[start:start + 10]
            script = run / f"record-{group}-{start}.script"
            report = script.with_suffix(".json")
            script.write_text(
                template.replace('"__FIXTURE__"', json.dumps(str(FIXTURE), ensure_ascii=False))
                .replace('"__CASES__"', json.dumps(",".join(batch))), encoding="utf-8",
            )
            with report.open("w", encoding="utf-8") as output:
                completed = subprocess.run([sys.executable, str(DEV), "run", str(script), "--timeout", "210"],
                                           cwd=PROJECT, stdout=output)
            if completed.returncode:
                raise SystemExit(f"实机调试未完成，见 {report}")
            result = json.loads(report.read_text(encoding="utf-8"))["result"]
            if result["Success"] and {item["id"] for item in result["Result"]} != set(batch):
                raise SystemExit(f"实机返回的编号与本次录制清单不同，见 {report}")
            yield report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path, nargs="*")
    parser.add_argument("--record", nargs="+", metavar="编号")
    args = parser.parse_args()
    if not (args.report or args.record):
        parser.error("传入实机结果，或用 --record 指定需要录制的编号")
    page = GALLERY / "index.html"
    entries = {key: value for key, value in read_previous(page).items() if key.count(".") == 1}
    recorded = record(args.record) if args.record else ()
    failed = []
    navigation = '<a href="../index.html">实机总览</a> <a href="exchange.json">火球与水帘交锋记录</a>'
    for report in chain(args.report, recorded):
        result = json.loads(report.read_text(encoding="utf-8"))["result"]
        if not result["Success"]:
            raise SystemExit(result["Error"])
        for case in result["Result"]:
            entry = archive(case)
            entries[case["id"]] = entry
            if entry["status"] != "passed":
                failed.append(case["id"])
        page.write_text(render_gallery("四代基础术", list(entries.values()), navigation,
            preferred="v4.fireball",
            notice="四代实录采用固定机位，原基础术实录保留历史机位。逐招可查实际作用和结算记录。",
            statuses={"passed": "实机通过", "failed": "待复验"}), encoding="utf-8")
    if failed:
        raise SystemExit("已保留待复验录像 " + "、".join(failed))


if __name__ == "__main__":
    main()
