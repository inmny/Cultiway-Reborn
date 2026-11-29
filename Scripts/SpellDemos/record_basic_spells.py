#!/usr/bin/env python3
"""录制基础法术，更新原版循环预览和同场命中对照。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import mkdtemp

from record_rice_field_arts import DEV, FIXTURE, PROJECT, SCRIPTS, collect
from video_gallery import render_gallery


OUTPUT = PROJECT / "artifacts/pixelfx/基础法术"


def publish(capture, output):
    """保留通过和未通过的实机片段。"""
    reports = collect(capture, output)
    entries = []
    for check in sorted(output.glob("*/check.json")):
        key = check.parent.name
        result = json.loads(check.read_text(encoding="utf-8"))
        records = f'<a href="{key}/check.json">作用检查</a>'
        media = []
        if (check.parent / "battle.mp4").is_file():
            media.append(dict(type="video", label="原版实机", src=f"{key}/battle.mp4"))
            records += f' · <a href="{key}/record.json">游戏内导出记录</a>'
        if result.get("error"):
            records += f'<p>{escape(result["error"])}</p>'
        detail = "待复验"
        if "damage" in result:
            if key == "spring-heal":
                detail = f'回春恢复 {result["recovered"]} 点生命'
            elif key.startswith("spirit-guard"):
                detail = f'吸收 {result["absorbed"]:g} 点伤害，实际扣血 {result["damage"]}'
            elif key == "wind-step":
                detail = f'人物实走 {result["travelled"]:g} 格，拦路时拒绝施放'
            elif key == "douse-mist":
                detail = f'熄灭 {result["extinguished"]} 格原版火，范围外的火仍在'
            elif key == "lightning-link":
                detail = f'首击扣血 {result["damage"]}，跳闪扣血 {result["jumpDamage"]}'
            elif key == "stone-wall" and result["passed"]:
                detail = "墙面挡路，两侧可绕行，撤去后恢复通行"
            elif key == "frost-ground" and result["passed"]:
                detail = "圈内减速，范围外照常，霜退后恢复步速"
            elif key == "sprout-pulse":
                detail = f'推进 {result["sprouted"]} 株麦苗的原版生长'
            elif key == "undertow":
                detail = f'圈内人物被拉动 {result["pulled"]:.2f} 格'
            elif key == "cleanse-poison" and result["passed"]:
                detail = "清除真实中毒，无毒时拒绝施放"
            elif key == "kindle-spark" and result["passed"]:
                detail = "点着选中的原版草地，水面拒绝施放"
            elif key == "tailwind" and result["passed"]:
                detail = "只提升本人的步速，能再次出手时加速仍在，到期恢复"
            elif key.startswith("gust-palm") and result["passed"]:
                detail = f'沿出掌方向推动 {result["pushed"]:.2f} 格，双方生命不变'
            elif key == "venom-dart" and result["passed"]:
                detail = "毒矢命中后施毒一次，状态按时到期"
            elif key == "venom-dart-blocked" and result["passed"]:
                detail = "墙格截下毒矢，挡后的目标未扣血也未中毒"
            elif key == "healing-rain" and result["passed"]:
                detail = f'圈内友方恢复 {result["recovered"]} 点生命，圈内敌方和圈外友方不变'
            elif key == "returning-disc" and result["passed"]:
                detail = "去程和回程各击中沿途敌人，重合处只扣血一次"
            elif key == "armor-fade" and result["passed"]:
                detail = "只降低敌方目标护甲，未扣血，状态到期后恢复"
            elif key == "wood-wisp-moving" and result["passed"]:
                detail = "跟随移动目标修正飞行方向，接触后扣血一次"
            elif key == "crawling-bolt-blocked" and result["passed"]:
                detail = "雷线抵达墙格后收束，墙后目标未扣血"
            elif key == "stone-skin" and result["passed"]:
                detail = "护甲增加 8 点，收势可续施法，到期恢复"
            elif key == "ice-lock" and result["passed"]:
                detail = "敌方目标短暂冻结，到时自动恢复行动"
            elif key == "ice-lock-resisted" and result["passed"]:
                detail = "高战力目标触及后抵抗冻结"
            elif key == "sand-spray-blocked" and result["passed"]:
                detail = "沙幕碰壁，墙后目标未扣血"
            elif key == "spirit-pearl" and result["passed"]:
                detail = f'友方修士实际恢复 {result["restoredSpirit"]:g} 灵力，满灵力时拒绝施放'
            elif key == "stone-hop" and result["passed"]:
                detail = f'跳出 {result["travelled"]:g} 格并落地，隔水时拒绝施放'
            elif key == "chaos-splinters" and result["passed"]:
                detail = "三道碎晶命中各自目标，路径重合处只扣血一次"
            elif key == "chaos-splinters-blocked" and result["passed"]:
                detail = "母晶遇墙后收束，墙后目标未扣血"
            elif key == "shadow-siphon" and result["passed"]:
                detail = f'敌方实际扣血 {result["damage"]}，回影到手恢复 {result["recovered"]} 点生命'
            elif key == "shadow-siphon-ward" and result["passed"]:
                detail = "护身罡挡下伤害，施术者没有回血"
            elif key == "water-veil" and result["passed"]:
                detail = "第一支原版箭被挡，退幕后第二支穿过原位，人物仍可通行"
            elif key.startswith("vine-tether") and result["passed"]:
                detail = f'点选目标被拉近 {result["pulled"]:.2f} 格，未扣血'
            elif key == "thunder-might" and result["passed"]:
                detail = "普攻伤害倍率提高 0.15，攻速和护甲照常，到期恢复"
            elif key.startswith("quench-ally") and result["passed"]:
                detail = "清除本次确实存在的燃烧，原有中毒仍在"
            elif key == "spark-mine" and result["passed"]:
                detail = "到点放电一次，两名圈内敌人同拍受伤"
            elif key == "spark-mine-empty" and result["passed"]:
                detail = "空圈照常到点放电，未伤到圈外人物"
            elif key == "thaw-aid" and result["passed"]:
                detail = "清除真实冻结，原有衰弱仍在"
            elif key == "thaw-aid-expire" and result["passed"]:
                detail = "冻结在暖息抵达前到期，记录空收"
            elif key == "updraft" and result["passed"]:
                detail = f'目标升高 {result["hopHeight"]:.2f} 格，原地落下，生命未变'
            elif key == "void-step" and result["passed"]:
                detail = f'一拍移到 {result["travelled"]:g} 格外的合法落点，隔墙拒绝施放'
            elif key == "sweep-ray" and result["passed"]:
                detail = "光刃依次扫过三名敌人，各结算一次"
            elif key == "sweep-ray-blocked" and result["passed"]:
                detail = "墙挡中线，侧翼仍分别命中"
            elif key == "wind-spiral-moving" and result["passed"]:
                detail = "以生效当拍的真实脚点为圆心结算，起手圈外的目标进入作用范围"
            elif key == "hail-fall" and result["passed"]:
                detail = "整簇冰雹触地同拍结算，两名圈内敌人各受伤一次"
            elif key == "wood-stitch" and result["passed"]:
                detail = f'叶丝抵达受伤友方，实际恢复 {result["recovered"]} 点生命'
            elif key == "wood-stitch-separates" and result["passed"]:
                detail = "友方在途中离开范围，叶丝散去，未产生治疗"
            elif key == "thunder-palm" and result["passed"]:
                detail = f'点选敌人只受一次雷伤，扣血 {result["damage"]}，另一名近敌无伤'
            elif key == "thunder-palm-dodges" and result["passed"]:
                detail = "敌人在出掌前退开，未触碰或扣血"
            elif key == "fissure-ridge" and result["passed"]:
                detail = "三段土脊由近到远抬起，沿线三人各受伤一次"
            elif key == "fissure-ridge-blocked" and result["passed"]:
                detail = "土脊与尘屑止于墙前，墙后敌人无伤"
            elif key.startswith("clay-guard") and result["passed"]:
                detail = f'陶面真实吸收 {result["absorbed"]:g} 点伤害，退场后不再吸收'
            elif key == "water-lash" and result["passed"]:
                detail = f'鞭梢只触及指定敌人一次，扣血 {result["damage"]}'
            elif key == "water-lash-blocked" and result["passed"]:
                detail = "水鞭止在墙近面，墙后目标无伤"
            elif key == "mud-snare" and result["passed"]:
                detail = "指定敌人短暂减速，未受伤，到期恢复步速"
            elif key == "mud-snare-blocked" and result["passed"]:
                detail = "泥块在墙前散开，墙后敌人未减速"
            elif key == "ember-sickle" and result["passed"]:
                detail = f'弯火接触时扣血 {result["damage"]}，人物与地表均未起火'
            elif key == "ember-sickle-blocked" and result["passed"]:
                detail = "弯火在真实墙面断开，墙后目标无伤"
            elif key == "grapple-step" and result["passed"]:
                detail = f'沿绷紧的金索走出 {result["travelled"]:g} 格，到点松索并恢复控制'
            elif key == "grapple-step-interrupted" and result["passed"]:
                detail = "行进途中出现铁墙，人物止步，金索收回并归还控制"
            elif key == "cross-blades" and result["passed"]:
                detail = f'双刃相交处的敌人只结算一次，扣血 {result["damage"]}'
            elif key == "cross-blades-blocked" and result["passed"]:
                detail = "两道短刃分别停在墙面，墙后目标无伤"
            elif key == "falling-bough" and result["passed"]:
                detail = "树枝实落时两名圈内敌人同拍各受伤一次"
            elif key == "falling-bough-empty" and result["passed"]:
                detail = "枝条空落，圈外人物无伤，画面正常收尽"
            elif key == "bark-shelter" and result["passed"]:
                detail = "只给指定友方增加 6 点护甲，到期恢复，已有护甲祝福时拒绝施放"
            elif key == "ground-shade" and result["passed"]:
                detail = f'越过离地人物，只击中第一个贴地敌人，扣血 {result["damage"]}'
            elif key == "ground-shade-blocked" and result["passed"]:
                detail = "暗面停在真实墙面，墙后人物无伤"
            elif key == "spirit-erode" and result["passed"]:
                detail = f'指定敌人实际损失 {result["erodedSpirit"]:g} 点灵力，未扣血'
            elif key == "spirit-erode-blocked" and result["passed"]:
                detail = "暗粒在墙前散开，敌人未失去灵力和生命"
            elif key == "loosen-wind" and result["passed"]:
                detail = "清掉指定友方的减速，原有衰弱仍在"
            elif key == "loosen-wind-expire" and result["passed"]:
                detail = "减速在气流抵达前到期，脚边只留下空收"
            elif key == "rebuff-tide" and result["passed"]:
                detail = "一拍推开两个浪头里的敌人，范围外人物未移动，均无伤"
            elif key == "rebuff-tide-blocked" and result["passed"]:
                detail = "墙边目标按实况提早停步，邻侧畅通的一人照常推开"
            elif key == "sky-spear" and result["passed"]:
                detail = f'确认实际接触时目标仍离地，扣血 {result["damage"]}，地面人物无伤'
            elif key == "sky-spear-landed" and result["passed"]:
                detail = "目标在风矛抵达前落地，风矛掠空"
            elif key == "dampen-ray" and result["passed"]:
                detail = "指定敌人普攻伤害倍率短暂降低 0.2，到期恢复，未扣血"
            elif key == "dampen-ray-blocked" and result["passed"]:
                detail = "光签停在墙面，墙后敌人未受到衰弱"
            elif key == "thunder-stomp" and result["passed"]:
                detail = f'跃过 {result["travelled"]:g} 格后才落脚放电，近敌扣血 {result["damage"]}'
            elif key == "thunder-stomp-interrupted" and result["passed"]:
                detail = "腾空途中遇墙，在墙前交还控制，未放电伤人"
            elif key == "shatter-frost" and result["passed"]:
                detail = "冰面压碎后扫中扇内两人，各结算一次，未冻结或推开"
            elif key == "shatter-frost-empty" and result["passed"]:
                detail = "碎冰照常散开，两侧避开的敌人无伤"
            elif key == "ricochet-needle" and result["passed"]:
                detail = f'针从真实墙面折回，只触一个目标，扣血 {result["damage"]}'
            elif key == "ricochet-needle-miss" and result["passed"]:
                detail = "针反弹后掠空，墙后敌人无伤"
            elif key == "forked-flame" and result["passed"]:
                detail = "两束火各中一人，中线留有无伤的空隙"
            elif key == "forked-flame-blocked" and result["passed"]:
                detail = "一侧火束止于墙面，另一侧继续并命中"
            elif key == "thorn-pierce" and result["passed"]:
                detail = "同一直线前两人各中一次，第三人无伤"
            elif key == "thorn-pierce-blocked" and result["passed"]:
                detail = "枝尖命中墙前目标，遇墙收住，墙后的人无伤"
            elif key == "mend-armor" and result["passed"]:
                detail = "实际解除破甲，原有衰弱依然生效"
            elif key == "mend-armor-expire" and result["passed"]:
                detail = "破甲先到期，钢片在真实脚边空收"
            elif key.startswith("nourish-dew") and result["passed"]:
                detail = f'指定友方实际补充 {result["nourished"]:g} 点营养，生命值无变化'
            elif key == "clean-earth" and result["passed"]:
                detail = "只清所点地格的焦黑层，读档后仍干净，邻格保持焦黑"
            elif key == "clean-earth-rekindles" and result["passed"]:
                detail = "地块在收土时复燃，招式空收并保留焦黑"
            elif key == "channel-ripple" and result["passed"]:
                detail = "沿连续浅水传播，只伤到第一个触足的敌人，旱地起手拒绝施放"
            elif key == "channel-ripple-bank" and result["passed"]:
                detail = "涟漪遇原版旱地停在水侧，岸后敌人无伤"
            elif key == "orbit-plate" and result["passed"]:
                detail = "钢片先后扫过身旁两人，各结算一次，外侧目标无伤"
            elif key == "orbit-plate-blocked" and result["passed"]:
                detail = "钢片在真实墙面止住，未扫到两侧人物"
            elif key == "lob-stone" and result["passed"]:
                detail = f'岩块越过头顶高度，落弧只伤前排 {result["damage"]} 点，后排无伤'
            elif key == "lob-stone-empty" and result["passed"]:
                detail = "岩块在瞄点触地碎开，侧边人物无伤"
            elif key == "lob-stone-blocked" and result["passed"]:
                detail = "岩块在实际墙面上空碎开，墙后无伤"
            elif key == "ember-snare" and result["passed"]:
                detail = f'人物原版行走踩入炭斑，在脚点翻焰扣血 {result["damage"]}，无继续燃烧'
            elif key == "ember-snare-empty" and result["passed"]:
                detail = "无人踩入，炭斑到时回暗，周围无伤"
            elif key == "prism-burst" and result["passed"]:
                detail = "两支光各伤一人，两支之间的敌人无伤"
            elif key == "prism-burst-blocked" and result["passed"]:
                detail = "一支光在铁墙处截断，另一支照常击中敌人"
            elif key == "back-blade" and result["passed"]:
                detail = f'反手刃只伤到背后一人，实扣 {result["damage"]}，面前敌人无伤'
            elif key == "back-blade-blocked" and result["passed"]:
                detail = "反手刃从背后的铁墙断开，墙外无伤"
            elif key == "bough-cage" and result["passed"]:
                detail = "木棱合拢后束缚一人 0.9 世界秒，随后恢复行动，生命不变"
            elif key == "bough-cage-blocked" and result["passed"]:
                detail = "铁墙截断作用，木棱空合，另一边未受束缚"
            elif key == "frost-footing" and result["passed"]:
                detail = "脚下单格可供原版人物走过，邻格仍是浅水。冰面到期复水"
            elif key == "frost-footing-deepens" and result["passed"]:
                detail = "目标地格先变成深水，寒纹空收，深水与邻格保持原状"
            elif key == "wake-spark" and result["passed"]:
                detail = "电光触脚后解除原版昏眩，原有衰弱和生命值照旧"
            elif key == "wake-spark-expire" and result["passed"]:
                detail = "原版昏眩先到期，电光空落，衰弱照常保留"
            elif key == "downdraft" and result["passed"]:
                detail = f'压中的人物在 {result["draftLandedAt"]:.2f} 秒落地，对照在 {result["draftControlLandedAt"]:.2f} 秒。生命值和水平落点无变化'
            elif key == "downdraft-landed" and result["passed"]:
                detail = "目标先落地，风面空收，无伤害和追加推力"
            elif key == "reveal-gleam" and result["passed"]:
                detail = "扫光解除圈内两人的隐匿，圈外隐匿、原有衰弱和生命值照旧"
            elif key == "reveal-gleam-blocked" and result["passed"]:
                detail = "铁墙截住扫光，墙后范围内的敌人保持隐匿"
            elif key == "venom-pouch" and result["passed"]:
                detail = "浓滴触地时给两人各挂一次毒，溅及当拍无伤，圈外无毒"
            elif key == "venom-pouch-blocked" and result["passed"]:
                detail = "浓滴贴铁墙碎开，墙前与墙后均未中毒"
            elif key == "stone-wedge" and result["passed"]:
                detail = f'石楔真抵建筑外沿，敌方原版木屋实扣 {-result["buildingChange"]} 点，人物无伤'
            elif key == "stone-wedge-screened" and result["passed"]:
                detail = "起楔中途被真实铁墙隔断，敌方房屋和人物无伤"
            elif key == "mend-timber" and result["passed"]:
                detail = f'木楔触及原版屋面，木屋实际修回 {result["buildingChange"]} 点'
            elif key == "mend-timber-full" and result["passed"]:
                detail = "木屋在木楔抵达前先修满，法术空收"
            elif key == "stamina-spring" and result["passed"]:
                detail = f'泉水触脚，实补 {result["restoredStamina"]:g} 点原版体力，生命和营养无变化'
            elif key == "stamina-spring-filled" and result["passed"]:
                detail = "友方体力先回满，脚边的泉水空收"
            elif key == "veil-self" and result["passed"]:
                detail = f'人物隐匿中走了 {result["walkedInVeil"]:.2f} 格，到期恢复显示和被敌人选中的能力'
            elif key == "veil-self-revealed" and result["passed"]:
                detail = "敌方释放照影，人物提前解除隐匿并在当时的位置回现"
            elif key == "inward-crystal" and result["passed"]:
                detail = "四片晶向中心压拢，两条路径各伤一人，缝里的敌人无伤"
            elif key == "inward-crystal-blocked" and result["passed"]:
                detail = "一片在真正墙面碎开，另一支照常命中，三片抵达中心"
            elif key == "thunder-knock" and result["passed"]:
                detail = "雷面只让前排暂停施法 0.4 世界秒，生命、脚位和后排行动照旧"
            elif key == "thunder-knock-blocked" and result["passed"]:
                detail = "侧开的雷面在铁墙止住，墙后人物可继续施法"
            elif key == "wave-stride" and result["passed"]:
                detail = f'人物贴水跨过浅水，实际移动 {result["travelled"]:.2f} 格，到干岸后恢复控制'
            elif key == "wave-stride-interrupted" and result["passed"]:
                detail = "滑入浅水后前方出现铁墙，人物退到原岸并恢复控制"
            elif key == "tile-scatter" and result["passed"]:
                detail = "三片陶瓦错时触地，两个受术者分别在首拍和第三拍受伤，重叠处只结算一次"
            elif key == "tile-scatter-blocked" and result["passed"]:
                detail = "三片陶瓦先后在铁墙面碎开，墙后人物无伤"
            elif key == "guide-branch" and result["passed"]:
                detail = f'把指定友方实际拉近 {result["pulled"]:.2f} 格，收枝时人物已恢复控制'
            elif key == "guide-branch-blocked" and result["passed"]:
                detail = f'只拉近 {result["pulled"]:.2f} 格便停在铁墙前，人物恢复控制'
            elif key == "wash-circle" and result["passed"]:
                detail = "浅潮解除圈内两名友方的毒，原有衰弱和生命值照旧"
            elif key == "wash-circle-blocked" and result["passed"]:
                detail = "只清到墙前的友方，墙后、圈外和圈内敌方仍有毒"
            elif key == "snowball" and result["passed"]:
                detail = "实触前排并使其减速，到期恢复，前后两人均未扣血"
            elif key == "snowball-blocked" and result["passed"]:
                detail = "雪团在铁墙面压碎，墙后两人照常移动"
            elif key == "sear-thread" and result["passed"]:
                detail = "只给前排挂上燃烧，接触当拍无伤，地面不起火"
            elif key == "sear-thread-blocked" and result["passed"]:
                detail = "近白热头在铁墙迎击面碎暗，墙后没有燃烧"
            elif key == "sear-thread-existing" and result["passed"]:
                detail = "前排已有的燃烧继续按原时长递减，热头接触没有刷新它"
            elif key == "unseal-voice" and result["passed"]:
                detail = "光纹在人物头侧解除禁言，原版施法恢复，原有衰弱保留"
            elif key == "unseal-voice-expire" and result["passed"]:
                detail = "禁言先到期，光纹在人物身边空收"
            elif key == "unseal-voice-native" and result["passed"]:
                detail = "成功解除原版沉默，人物在原地恢复施法"
            elif key == "wind-retreat" and result["passed"]:
                detail = f'人物保持朝向，沿干地反向移动 {result["travelled"]:.2f} 格'
            elif key == "wind-retreat-interrupted" and result["passed"]:
                detail = "人物后退遇墙，在墙前站稳并立即恢复控制"
            elif key == "sand-meteor" and result["passed"]:
                detail = f'斜坠后冲砂只伤贴地敌人 {result["damage"]} 点，圈内离地人物无伤'
            elif key == "sand-meteor-blocked" and result["passed"]:
                detail = "斜坠在铁墙迎面碎开，墙后和地面人物无伤"
            elif key == "feather-brake" and result["passed"]:
                detail = f'友方仍向下落，{result["featherLandedAt"]:.2f} 秒着地，对照在 {result["featherControlLandedAt"]:.2f} 秒着地，水平速度照旧'
            elif key == "feather-brake-landed" and result["passed"]:
                detail = "友方先着地，羽片空收，没有追加受力"
            elif key == "break-screen" and result["passed"]:
                detail = f'首发扣去屏障 {result["absorbed"]:g} 点容量，次发耗去余下 {result["secondAbsorbed"]:g} 点，地面人物无伤'
            elif key == "break-screen-empty" and result["passed"]:
                detail = "上方没有屏障，劲力在空中收尽，地面人物无伤"
            elif key == "dawn-line" and result["passed"]:
                detail = "光带经过满血友方与敌人，只给首名受伤友方实补 8 点生命"
            elif key == "dawn-line-blocked" and result["passed"]:
                detail = "光带从铁墙迎面收住，墙后两名受伤友方生命值保持原值"
            elif key == "flow-silver" and result["passed"]:
                detail = f'银带贴地滑行，只伤第一名敌人 {result["damage"]} 点，后排无伤'
            elif key == "flow-silver-water" and result["passed"]:
                detail = "银带在浅水岸边压折，水后人物无伤"
            elif key == "flow-silver-blocked" and result["passed"]:
                detail = "迎面铁墙截住银带，碎屑弹回干地"
            elif key == "geyser-lift" and result["passed"]:
                detail = f'涌水把最近敌人托起 {result["geyserHigh"]:.2f} 格，人物原地落下，旁人无伤'
            elif key == "geyser-lift-empty" and result["passed"]:
                detail = "圈内无人，水柱从点选处空涌，无人物受力"
            elif key == "curved-twig" and result["passed"]:
                detail = f'木芽沿弯路触敌，实扣 {result["damage"]} 点，直线和后排人物无伤'
            elif key == "curved-twig-blocked" and result["passed"]:
                detail = "木芽在侧边铁墙处折断，墙后人物无伤"
            elif key == "bouncing-seed" and result["passed"]:
                detail = f'种籽从干地弹起，第二段才碰敌并实扣 {result["damage"]} 点，前段经过者和后排无伤'
            elif key == "bouncing-seed-water" and result["passed"]:
                detail = "第一段落入浅水，种籽没有弹起，四周无伤"
            elif key == "bouncing-seed-blocked" and result["passed"]:
                detail = "种籽弹起后撞铁墙，在真正触面散开，墙后无伤"
            elif key == "flame-elbow" and result["passed"]:
                detail = f'火舌在真正折点转弯后实扣 {result["damage"]} 点，直线和内角人物无伤'
            elif key == "flame-elbow-blocked" and result["passed"]:
                detail = "火舌转弯后在铁墙迎面散掉，墙后人物无伤"
            elif key == "smother-tile" and result["passed"]:
                detail = "只灭所点格的真火，焦痕和原地表保留，邻格继续烧"
            elif key == "smother-tile-gone" and result["passed"]:
                detail = "所点格的明火先熄灭，土面空收，邻格仍烧"
            elif key == "heavy-nail" and result["passed"]:
                detail = f'铁钉在最近脚点磕下，实际扣敌人 {result["drainedStamina"]:.0f} 点体力，生命和位置不变'
            elif key == "heavy-nail-low" and result["passed"]:
                detail = "敌人只剩三点体力，沉钉扣到零，生命值不变"
            elif key == "heavy-nail-blocked" and result["passed"]:
                detail = "施放后升起铁墙，铁钉在墙面空收，墙后人物的体力不变"
            elif key == "moon-crescent" and result["passed"]:
                detail = f'伏月合亮一次，弯中目标扣血 {result["damage"]} 点，侧翼也命中，中心的人物无伤'
            elif key == "moon-crescent-blocked" and result["passed"]:
                detail = "铁墙截住弯中一段，露出的侧翼仍命中，中心及墙后人物无伤"
            elif key == "ice-screen" and result["passed"]:
                detail = "冰屏挡下两枚原版箭后碎开，第三枚穿过，人物通路不受阻"
            elif key == "ice-screen-expire" and result["passed"]:
                detail = "冰屏没有碰到来袭而自然消融，之后射来的原版箭通过"
            elif key == "dune-fan" and result["passed"]:
                detail = f'砂扇铺开一次，中央和翼内各伤一名敌人，离地 {result["duneAirAtStrike"]:.2f} 格的人物无伤'
            elif key == "dune-fan-blocked" and result["passed"]:
                detail = "两处铁墙各截住自己正后的砂浪，中间留空的一路仍命中"
            elif key == "split-frost" and result["passed"]:
                detail = "冰叶半途裂开，各片只伤自己遇到的第一个敌人，后排无伤"
            elif key == "split-frost-before-blocked" and result["passed"]:
                detail = "铁墙在裂开之前截住整片冰叶，未产生裂片"
            elif key == "split-frost-side-blocked" and result["passed"]:
                detail = "左裂片撞上铁墙，右裂片仍正常触敌"
            elif key == "reed-spark" and result["passed"]:
                detail = "点选树挂上原版燃烧，接触当拍地表、旁株和人物无伤"
            elif key == "reed-spark-blocked" and result["passed"]:
                detail = "途中升起的铁墙截住火籽，墙后植物保持未点燃"
            elif key == "thaw-tile" and result["passed"]:
                detail = "暖光触到格心才化开所选冻土，原地草皮露出，邻格仍结冻"
            elif key == "thaw-tile-gone" and result["passed"]:
                detail = "冻土提前化开，暖光在途中空收，邻格仍结冻"
            elif key == "shore-ring" and result["passed"]:
                detail = "水环向外翻开，前后两次触足各伤一人，干心和离地人物无伤"
            elif key == "shore-ring-blocked" and result["passed"]:
                detail = "水浪撞到铁墙，墙后无伤，另一侧按原轨迹触足"
            elif key == "fish-leap" and result["passed"]:
                detail = f'从浅水短跃到沙岸 {result["travelled"]:.2f} 格，落脚后归还控制'
            elif key == "fish-leap-interrupted" and result["passed"]:
                detail = "起跳后岸前出现铁墙，人物在安全浅水收住并恢复原版泳姿"
            elif key == "chill-lava" and result["passed"]:
                detail = "水团触熔面时，目标岩浆真退一级，邻格保持各自原级"
            elif key == "chill-lava-crust" and result["passed"]:
                detail = "最低级岩浆按原版规则凝为一格丘地"
            elif key == "chill-lava-gone" and result["passed"]:
                detail = "熔面在水团抵达前已凝固，水团在途中空收"
            elif key == "wing-sweep" and result["passed"]:
                detail = f'风翼各推一次，正中敌人横移 {result["wingPush"]:.2f} 格，空心与离地人物无伤无位移'
            elif key == "wing-sweep-blocked" and result["passed"]:
                detail = f'正中敌人横移 {result["wingPush"]:.2f} 格后被铁墙接住，墙后人物未受推'
            elif key == "rising-prism" and result["passed"]:
                detail = f'冰棱沿上升弧命中离地敌人，实扣 {result["damage"]} 点，下方人物无伤'
            elif key == "rising-prism-ground" and result["passed"]:
                detail = "冰棱越过接地人物，在实际点选处掠空散开"
            elif key == "rising-prism-blocked" and result["passed"]:
                detail = "冰棱沿上升弧撞到铁墙，碎在真实离地触点，墙后人物无伤"
            elif key == "flame-ring" and result["passed"]:
                detail = "固定焰环向上翻起一拍，两边各命中一次，中心不受伤，火势随即收尽"
            elif key == "flame-ring-blocked" and result["passed"]:
                detail = "铁墙截住东侧翻起的火唇，东侧敌人无伤，西侧仍命中"
            elif key == "verdant-balm" and result["passed"]:
                detail = f'叶尖碰到原版活树，真实恢复 {result["plantRestored"]:.0f} 点生命，旁株不变'
            elif key == "verdant-balm-replaced" and result["passed"]:
                detail = "原树中途被换走，叶尖空收，新树保持原来的三点生命"
            elif key == "wall-spark" and result["passed"]:
                detail = f'雷头触铁墙迎面，墙前最近敌人扣血 {result["damage"]} 点，其他人物及铁墙不变'
            elif key == "wall-spark-blocked" and result["passed"]:
                detail = "另一面墙截住来雷，目标铁墙没有出力，附近人物无伤"
            elif key == "return-mirror" and result["passed"]:
                detail = "九点强度的实发火球折返一次，镜面在真实触点闪亮并立即收镜"
            elif key == "return-mirror-empty" and result["passed"]:
                detail = "空场镜片自然收拢，原地没有反射闪光"
            elif key == "sand-spindle" and result["passed"]:
                detail = f'砂螺贴地旋飞，只伤第一名接地敌人 {result["damage"]} 点，后排和离地人物无伤'
            elif key == "sand-spindle-blocked" and result["passed"]:
                detail = "砂锥在原版铁墙迎击面裂开，墙面和墙后人物保持原状"
            elif key in {"side-shade-step", "side-shade-step-south"} and result["passed"]:
                detail = f'保持原朝向贴地侧移 {result["travelled"]:.2f} 格，落脚即归还控制'
            elif key == "side-shade-step-interrupted" and result["passed"]:
                detail = "途中升起铁墙，人物止在实际墙边，同一拍归还控制"
            elif key == "warm-lantern" and result["passed"]:
                detail = f'灯芯翻亮，解除一份虚弱，攻击从 {result["lanternWeakenedAttack"]:.1f} 回到 {result["lanternNormalAttack"]:.1f}，原破甲保留'
            elif key == "warm-lantern-expire" and result["passed"]:
                detail = "目标已自然恢复，灯片在人物身边空收，原有破甲保留"
            elif key == "frost-soil" and result["passed"]:
                detail = "原版草皮只在所点一格结出冻层，邻格和原本的土与草保持原样"
            elif key == "frost-soil-bare" and result["passed"]:
                detail = "普通裸土显出自己的原版冻层，八个邻格没有结霜"
            elif key == "frost-soil-first" and result["passed"]:
                detail = "目标在吹到前已冻住，冰息在途中散开，邻格没有结霜"
            elif key == "water-press" and result["passed"]:
                detail = f'水楔落地，只推近处一名敌人 {result["pushed"]:.2f} 格，另一人未受力'
            elif key == "water-press-blocked" and result["passed"]:
                detail = f'水楔推人 {result["pushed"]:.2f} 格，在铁墙前归还控制'
            elif key == "water-press-empty" and result["passed"]:
                detail = "范围内无人，水楔在所点处空拍，人物无位移"
            elif key == "pillar-flake" and result["passed"]:
                detail = f'斜岩从真实格心撑起，实扣接地目标 {result["damage"]} 点，圈外及离地人物无伤'
            elif key == "pillar-flake-interrupted" and result["passed"]:
                detail = "预告期间升起铁墙，斜岩中止，目标格和附近人物保持原样"
            elif key == "twin-leaf" and result["passed"]:
                detail = f'两枚隔 0.20 秒出手，各伤前敌一次，共实扣 {result["damage"]} 点，后排无伤'
            elif key == "twin-leaf-blocked" and result["passed"]:
                detail = "两枚各自行进并撞在同一真实墙面，墙后人物无伤"
            elif key == "twin-leaf-uncover" and result["passed"]:
                detail = "第一枚撞墙，拆墙后第二枚越过原挡点并命中"
            elif key == "clear-blight" and result["passed"]:
                detail = "肩前绿叶翻开，原版瘟疫清除，人物生命、普通体力和已存在的破甲保留"
            elif key == "clear-blight-gone" and result["passed"]:
                detail = "瘟疫在到肩前已解除，绿叶途中空收，原有破甲保留"
            elif key == "dawn-chime" and result["passed"]:
                detail = "风羽触及后结束原版睡眠，另一名友人继续睡，原有禁言保留"
            elif key == "dawn-chime-awake" and result["passed"]:
                detail = "友人在风羽到达前已醒，羽片途中散开，没有再叫醒其他人"
            elif key == "flare-crack" and result["passed"]:
                detail = f'横向细火缝翻开一次，两端各命中一人，主目标实扣 {result["damage"]} 点，带外无伤'
            elif key == "flare-crack-blocked" and result["passed"]:
                detail = f'预告中升起铁墙，火缝在墙边停住，另一端照常实扣 {result["damage"]} 点'
            elif key == "rinse-timber" and result["passed"]:
                detail = "水片碰到原版木屋外缘，屋火熄灭，建筑原有耐久和旁边的地火保留"
            elif key == "rinse-timber-out" and result["passed"]:
                detail = "原版屋火先熄，水片途中散开，屋身没有发生变化"
            elif key == "hanging-blade" and result["passed"]:
                detail = f'铁剑沿固定短线落地，实扣 {result["damage"]} 点，刃线外和离地的人物无伤'
            elif key == "hanging-blade-roof" and result["passed"]:
                detail = "铁剑先碰到真实墙顶，挡面以下的人物没有受伤"
            elif key == "hanging-blade-blocked" and result["passed"]:
                detail = "坠落中升起铁墙，铁剑在当时的位置相碰，没有跳上墙顶或传出地面伤害"
            elif key == "loose-bough" and result["passed"]:
                detail = "薄叶擦过友人脚边，解除选中的一份束缚，原有破甲保留"
            elif key == "loose-bough-expire" and result["passed"]:
                detail = "束缚先自然到期，薄叶触脚后空收，原有破甲保留"
            elif key == "foam-tide" and result["passed"]:
                detail = f'原版浅水聚成一层白浪，压过沙岸，先碰到的接地人物实扣 {result["damage"]} 点'
            elif key == "foam-tide-blocked" and result["passed"]:
                detail = "浪头离手后升起铁墙，水沫在真实墙面收住，岸上两人无伤"
            elif key == "foam-tide-empty" and result["passed"]:
                detail = "浅水浪压到干岸后自然散开，岸外人物无伤"
            elif key == "loam-press" and result["passed"]:
                detail = "泥片在点中格的中心合拢，只把这一格原版裸砂变成裸土，周围八格仍是砂"
            elif key == "loam-press-flooded" and result["passed"]:
                detail = "选中的砂格先积水，泥片提早散开，周围八格保持原样"
            elif key == "copper-rivet" and result["passed"]:
                detail = "铆钉碰到所点的原版铁墙，耐久从 6 补到 9，旁边的铁墙仍是 5"
            elif key == "copper-rivet-cap" and result["passed"]:
                detail = "铁墙耐久从 9 补满到 10，旁边的铁墙仍是 5"
            elif key == "copper-rivet-filled" and result["passed"]:
                detail = "铁墙在铆钉到达前已修满，铆钉途中散去，原版墙材质和旁边的耐久保留"
            elif key == "return-current" and result["passed"]:
                detail = f'暗线去程穿过两人，亮锋只在折返时命中较远的一人，实扣 {result["damage"]} 点'
            elif key == "return-current-blocked" and result["passed"]:
                detail = "电线折返后升起铁墙，亮锋碰到墙背停下，墙另一侧的人物无伤"
            elif key == "return-current-empty" and result["passed"]:
                detail = "亮锋退回原来的脚点空收，线外人物无伤"
            elif key == "smoke-pearl" and result["passed"]:
                detail = "烟珠在脚边裂开，友人短暂躲开原版敌人的攻击判定，到期后恢复，旁人全程可见"
            elif key == "smoke-pearl-covered" and result["passed"]:
                detail = "友人在烟珠飞来时先隐匿，烟珠空收，已有隐匿仍有效"
            elif key == "fan-ember" and result["passed"]:
                detail = f'短火扇贴地翻开，内侧两人各受一次火伤，主目标实扣 {result["damage"]} 点'
            elif key == "fan-ember-blocked" and result["passed"]:
                detail = f'铁墙挡住一翼，墙后人物无伤，另一翼实扣 {result["damage"]} 点'
            elif key == "frost-fold" and result["passed"]:
                detail = "霜面碰到第一个接地人物，短暂降低他的速度，到期后恢复，后排未减速"
            elif key == "frost-fold-blocked" and result["passed"]:
                detail = "霜面碰到铁墙后沿墙碎开，墙后的两人速度保持原样"
            elif key == "bark-scale" and result["passed"]:
                detail = "真箭碰到斜木鳞后被挡下，木鳞从触点开裂，第二支沿同一路线穿过"
            elif key == "bark-scale-empty" and result["passed"]:
                detail = "木鳞到时自行翻回，之后的原版箭可以穿过原位置"
            elif key == "shadow-shears" and result["passed"]:
                detail = "两道暗色卷边在敌人脚下合拢，只解除一份疾行，速度回到原值，破甲保留"
            elif key == "shadow-shears-blocked" and result["passed"]:
                detail = "铁墙挡住影剪，墙后的疾行和破甲都保持"
            elif key == "shadow-shears-expired" and result["passed"]:
                detail = "疾行先自然结束，影剪在途中合上，破甲保留"
            elif key == "nudge-feather" and result["passed"]:
                detail = f'风翎碰到离地人物，水平速度增加 {result["nudgeHorizontal"]:.2f} 格/秒，竖向速度与落地时点相同'
            elif key == "nudge-feather-landed" and result["passed"]:
                detail = "敌人先落地，风翎在原脚位散开，人物无伤"
            elif key == "ripen-berries" and result["passed"]:
                detail = "嫩枝触到原版果灌木，恢复这一株的可采果实，生命与旁边空株保持原样"
            elif key == "ripen-berries-first" and result["passed"]:
                detail = "灌木先结果，嫩枝途中收住，保留原株的果实"
            elif key == "swim-slap" and result["passed"]:
                detail = f'短浪碰到原版泳姿的身侧，实推 {result["pushed"]:.2f} 格，另一名泳者留在原处'
            elif key == "swim-slap-bank" and result["passed"]:
                detail = f'短浪实推 {result["pushed"]:.2f} 格，在沙岸前保留泳姿并归还控制'
            elif key == "restore-gait" and result["passed"]:
                detail = "淡金折带在脚跟合拢，原版旧伤解除，步速恢复，生命、体力和破甲保留"
            elif key == "restore-gait-healed" and result["passed"]:
                detail = "友人的旧伤先愈，折带途中散开，原有破甲保留"
            elif key == "rolling-cobble" and result["passed"]:
                detail = f'岩块沿干地翻滚，只推首人 {result["pushed"]:.2f} 格，后排留在原地'
            elif key == "rolling-cobble-blocked" and result["passed"]:
                detail = "滚砾在铁墙面碎落，墙后的两人留在原地"
            elif key == "fray-ward" and result["passed"]:
                detail = "暗线触身，解除一份护身，护甲恢复到原值，生命和原版禁言保留"
            elif key == "fray-ward-blocked" and result["passed"]:
                detail = "暗线碰到铁墙后从挡面收散，墙后的护身和原版禁言仍有效"
            elif key == "fray-ward-expired" and result["passed"]:
                detail = "护身先自然散掉，暗线在途中收断，原版禁言保留"
            elif key == "dropped-bell" and result["passed"]:
                detail = "铜铎落地时，只让最近一名接地人物短暂昏眩，旁人和生命无变化"
            elif key == "dropped-bell-blocked" and result["passed"]:
                detail = "铜铎先碰到真实铁墙，未产生地面回响，也没有让墙后人物昏眩"
            elif key == "branch-snap" and result["passed"]:
                detail = f'灵枝从原版树根弹出，只伤首人 {result["damage"]} 点，原树和后排保持原样'
            elif key == "branch-snap-replaced" and result["passed"]:
                detail = "施放途中同格换树，灵枝随着原株收去，新树没有受伤"
            elif key == "ice-mallet" and result["passed"]:
                detail = f'带厚度的冰槌在真实身侧开裂，只伤首人 {result["damage"]} 点，后排无伤'
            elif key == "ice-mallet-blocked" and result["passed"]:
                detail = "冰槌在原版铁墙近侧裂开，墙后人物和墙的耐久保持原值"
            elif key == "lateral-bolt" and result["passed"]:
                detail = f'离地雷弧只在实际身位碰到首人，实扣 {result["damage"]} 点，后排无伤'
            elif key == "lateral-bolt-blocked" and result["passed"]:
                detail = "横向雷弧在原版铁墙的实际挡面断开，墙后人物无伤"
            elif key == "fume-pod" and result["passed"]:
                detail = "首人踏入时开壳，触地当拍无伤，只施加一份中毒，紧随进入的第二人未中毒"
            elif key == "fume-pod-empty" and result["passed"]:
                detail = "一秒内无人踏入，蛰雾自行合壳"
            elif key == "fume-pod-covered" and result["passed"]:
                detail = "点选格被原版铁墙覆盖时提前空收，附近人物无伤"
            elif key == "hopping-coal" and result["passed"]:
                detail = f'炭块走完短拱线才落地，只伤最近的接地敌人 {result["damage"]} 点，沿途人物无伤'
            elif key == "hopping-coal-blocked" and result["passed"]:
                detail = "飞行中立起原版铁墙，炭块在当时的实际高度碰壁碎开，墙后无伤"
            elif key == "hopping-coal-water" and result["passed"]:
                detail = "目标格先变成浅水，炭块在实际水面熄灭，附近人物无伤"
            elif key in {"mana-dew", "mana-dew-cap"} and result["passed"]:
                detail = f'露珠触身后补回 {result["manaDewObservedGain"]} 点原版法力，体力和原有禁言保留'
            elif key == "mana-dew-filled" and result["passed"]:
                detail = "友人在露珠触身前先补满法力，露珠途中空收"
            elif key in {"gleam-mend", "gleam-mend-cap"} and result["passed"]:
                detail = f'萤翼触身后恢复 {result["recovered"]} 点生命，原有破甲保留'
            elif key == "gleam-mend-filled" and result["passed"]:
                detail = "友人在萤翼到来前先痊愈，萤光在飞行中收掉"
            elif key == "fold-sail" and result["passed"]:
                detail = f'横速减到对照人物的 {result["sailRatio"]:.0%}，竖向速度和原版落地时点一致，生效时扣 4 点灵力'
            elif key == "fold-sail-landed" and result["passed"]:
                detail = "玩家先落地，帆片在真实落点收拢，未消耗灵力"
            elif key == "dusk-lull" and result["passed"]:
                detail = f'影布触身只给一人施加 {result["duskNativeDuration"]:.2f} 秒原版睡眠，随后自然醒来，无人扣血'
            elif key == "dusk-lull-blocked" and result["passed"]:
                detail = "铁墙在送影途中立起，影布碰墙收回，目标保持清醒"
            elif key == "dusk-lull-asleep" and result["passed"]:
                detail = "目标在影布到达前自行睡下，原定 0.30 秒睡眠自然结束"
            elif key == "leaf-cover" and result["passed"]:
                detail = "叶片在点选格触地，只给这一格裸低土铺上原版草皮，围绕的八格保持裸土"
            elif key == "leaf-cover-road" and result["passed"]:
                detail = "目标格先铺上原版道路，叶卷在触地前收住，道路保持原样"
            elif key in {"scour-grit", "scour-grit-air"} and result["passed"]:
                detail = f'砂束只降低首名接地敌人 {result["gritArmorLoss"]:.2f} 点护甲，结束后恢复，后排无伤'
                if key == "scour-grit-air":
                    detail += f'，越过高度为 {result["gritAirAtContact"]:.2f} 格的离地前排'
            elif key == "scour-grit-blocked" and result["passed"]:
                detail = "砂束在真实铁墙表面散开，原版墙体无伤，两名敌人均未破甲"
            elif key == "steady-step" and result["passed"]:
                detail = f'风片在真实脚点止滑，受术者滑移 {result["steadyDistance"]:.2f} 格，对照滑移 {result["steadyControlDistance"]:.2f} 格'
            elif key == "steady-step-ended" and result["passed"]:
                detail = "受术者先自然结束横滑，风片空收，未消耗灵力"
            elif key == "heavy-dew" and result["passed"]:
                detail = f'露团触地后只让最近的接地敌人削弱 2.2 秒，实读伤害倍率下降 {result["dewAttackLoss"]:.2f}，随后恢复'
            elif key == "heavy-dew-blocked" and result["passed"]:
                detail = "露团在实际高度碰上原版铁墙，墙和墙后人物无伤，未触发落地削弱"
            elif key == "heavy-dew-empty" and result["passed"]:
                detail = "圈内只有离地人物，露团在原点选处落空，无人削弱"
            elif key == "rock-palm" and result["passed"]:
                detail = f'岩掌外缘在真实高度先碰到侧前敌人，只实扣这一人 {result["damage"]} 点生命'
            elif key == "rock-palm-blocked" and result["passed"]:
                detail = "原版铁墙先碰到掌缘，碎角从墙面散开，墙和墙后人物无伤"
            elif key == "rock-palm-empty" and result["passed"]:
                detail = "岩掌朝斜下方推出，在末端低落散开，无人扣血"
            elif key == "grain-breath" and result["passed"]:
                detail = f'叶风接触原版麦穗，只将这一株向前推进一阶段，现为第 {result["grainLevel"]} 阶段，旁边麦株与田土不变'
            elif key == "grain-breath-harvested" and result["passed"]:
                detail = "原麦株在途中收割并重栽，叶风空收，新苗没有获得生长"
            elif key == "grain-breath-ripe" and result["passed"]:
                detail = "原麦株在风到之前先成熟，叶风空收，保留既有成熟状态"
            elif key == "frost-awl" and result["passed"]:
                detail = f'冰锥斜落时在真实高度碰到首人，只实扣这一人 {result["damage"]} 点，无人冻结'
            elif key == "frost-awl-blocked" and result["passed"]:
                detail = "冰锥撞上原版铁墙近面即碎，墙体和人物无伤"
            elif key == "frost-awl-ground" and result["passed"]:
                detail = "冰锥从斜向落在点选处，接地散碎，无人受伤"
            elif key == "frost-awl-friendly" and result["passed"]:
                detail = "冰锥遇到首位友人即碎，友人和后排敌人都无伤"
            elif key in {"copper-hook", "copper-hook-air"} and result["passed"]:
                detail = f'只将首名接地敌人拉近 {result["hookDistance"]:.2f} 格，后排留在原处，无人受伤'
                if key == "copper-hook-air":
                    detail += f'，从离地 {result["hookAirAtContact"]:.2f} 格的前人下方掠过'
            elif key == "copper-hook-blocked" and result["passed"]:
                detail = "铜钩甩出后原版铁墙立起，钩尖从真墙近面收回，无人被拉动"
            elif key == "copper-hook-bank" and result["passed"]:
                detail = f'铜钩越水入手，到岸沿只拉动 {result["hookDistance"]:.2f} 格，人物留在陆地'
            elif key == "cross-fall" and result["passed"]:
                detail = f'水幕横着下拍，接地同拍只扣最近敌人 {result["damage"]} 点生命，旁人无伤'
            elif key == "cross-fall-blocked" and result["passed"]:
                detail = "水幕先撞到原版铁墙的真实顶面，沿墙顶散开，墙和人物无伤"
            elif key == "cross-fall-empty" and result["passed"]:
                detail = "下拍时水幕内只有离地人物，落地水沫未造成伤害"
            elif key == "bent-volt" and result["passed"]:
                detail = f'电头沿实际折路碰到侧前敌人，实扣 {result["damage"]} 点，站在直线和后段的人无伤'
            elif key == "bent-volt-blocked" and result["passed"]:
                detail = "电头在中段真实铁墙近面止住，墙体和人物无伤"
            elif key == "bent-volt-empty" and result["passed"]:
                detail = "电头走完三折后在点选处退去，站在直线上的人物无伤"
            elif key == "rouse-stance" and result["passed"]:
                detail = f'贴耳后于 {result["rouseClearedAt"]:.2f} 秒解除原版昏眩，随后站直，生命和原有资源不变'
            elif key == "rouse-stance-recovered" and result["passed"]:
                detail = "昏眩先按原定时点自然结束，薄片在途中空收"
            elif key == "rouse-stance-frozen" and result["passed"]:
                detail = "贴耳后解除原版昏眩，已有冰冻仍照原时点继续限制行动"
            elif key == "sand-jaws" and result["passed"]:
                detail = f'两扇砂板错时合拢，只给先被内沿碰到的敌人实扣 {result["damage"]} 点，旁人原地无伤'
            elif key == "sand-jaws-blocked" and result["passed"]:
                detail = "一扇撞到真铁墙的边缘即退，另一扇照常到槽，墙和人物无伤"
            elif key == "sand-jaws-empty" and result["passed"]:
                detail = "两扇砂板先后到槽再散开，附近人物无伤"
            elif key == "wind-prune" and result["passed"]:
                detail = f'风刃从真实树冠边缘切入，只削点中的原树 {result["prunedHealth"]} 点生命，邻树与人物无伤'
            elif key == "wind-prune-blocked" and result["passed"]:
                detail = "风刃在途中碰到原版铁墙近面，墙、树和人物保持原状"
            elif key == "wind-prune-replaced" and result["passed"]:
                detail = "原树在风刃飞行中被替换，风刃空收，新树满血"
            elif key == "flare-lift" and result["passed"]:
                detail = f'火舌碰到离地 {result["flareHighAtHit"]:.2f} 格的首名敌人，实扣 {result["damage"]} 点，后排无伤'
            elif key == "flare-lift-blocked" and result["passed"]:
                detail = "原版铁墙在实际高度截住火尖，墙和人物无伤"
            elif key == "flare-lift-ground" and result["passed"]:
                detail = f'火舌从接地人物和最高只跳到 {result["flareLowPeak"]:.2f} 格的人物上方掠过，无人扣血或被点燃'
            elif key == "flare-lift-water" and result["passed"]:
                detail = "火根在升焰前变成浅水，蓄势中止，人物无伤"
            elif key == "dry-shore" and result["passed"]:
                detail = "热根贴着原版水面入水，浅水格只升一次变为裸沙，八个邻格保持原样"
            elif key == "dry-shore-occupied" and result["passed"]:
                detail = "人物先进入目标浅水格，热气收住，岸线保持原样"
            elif key == "sea-skim" and result["passed"]:
                detail = f'水梭贴原版浅水游姿碰到首人，实扣 {result["damage"]} 点，离地、岸上和后排无伤'
            elif key == "sea-skim-bank" and result["passed"]:
                detail = "浅水水梭在真实沙岸边散开，岸上和岸后的泳者无伤"
            elif key == "sea-skim-blocked" and result["passed"]:
                detail = "水梭在原版铁墙的近面破开，墙体及墙后泳者无伤"
            elif key == "sea-skim-depth" and result["passed"]:
                detail = "浅水通路被更深的水格截断，水梭在实际深浅交界收住，旁人无伤"
            elif key == "unbind-vigor" and result["passed"]:
                detail = "折条碰到真实胸肩后解除原有虚弱，读到伤害属性恢复，原版禁言保留"
            elif key == "unbind-vigor-expired" and result["passed"]:
                detail = "受理时的虚弱先自然结束，折条空收，后来独立施加的虚弱保留"
            elif key == "brush-step" and result["passed"]:
                detail = f'风片从脚侧解掉原版减速，步速从 {result["brushSlowSpeed"]:.2f} 恢复到 {result["brushRestoredSpeed"]:.2f}，共用减速依然在'
            elif key == "brush-step-expired" and result["passed"]:
                detail = "原版减速先自然到期，风片空收，目标原有共用减速维持"
            elif key == "brush-step-replaced" and result["passed"]:
                detail = "途中换成独立的新原版减速，风片空收，新实例保留"
            elif key == "daze-shade" and result["passed"]:
                detail = f'影带触到首人后只施加 {result["dazeStatusDuration"]:.2f} 秒原版迷乱，旁人与受力保持原样'
            elif key == "daze-shade-blocked" and result["passed"]:
                detail = "原版铁墙在送带时立起，影带从实际墙边折回，目标保持清醒"
            elif key == "daze-shade-earlier" and result["passed"]:
                detail = "目标先有原版迷乱，影带空收，原状态按原时点结束"
            elif key == "roof-pebble" and result["passed"]:
                detail = f'砾石碰到原版屋面后只扣目标木屋 {result["roofLost"]} 点生命，邻屋与人物无伤'
            elif key == "roof-pebble-blocked" and result["passed"]:
                detail = "真铁墙在实际高度拦住砾石，墙、住宅和人物都无伤"
            elif key == "roof-pebble-replaced" and result["passed"]:
                detail = "原屋在砾石离手后被替换，砾石空收，新屋保持原血量"
            elif key == "plane-slope" and result["passed"]:
                detail = "岩削在原版山脊实际高度接触，只将点中的山格降为丘地，八个邻格保持原样"
            elif key == "plane-slope-lowered" and result["passed"]:
                detail = "目标山格先被原版降地变成丘地，岩削当场取消，未再降低地势"
            elif key == "clear-corruption" and result["passed"]:
                detail = "光片触地后只将点中格的原版腐化表层还为草皮，底土、邻格和人物保持原样"
            elif key == "clear-corruption-covered" and result["passed"]:
                detail = "目标先被铺成原版道路，光片空收，道路保持原样"
            elif key == "ice-lance":
                detail = f'首个目标扣血 {result["damage"]}，后方扣血 {result["safeDamage"]}'
            else:
                detail = f'范围内扣血 {result["damage"]}，范围外扣血 {result["safeDamage"]}'
        entries.append(dict(
            key=key, name=result["name"], summary="", group="", groupName="",
            search=result["name"], media=media, detail=detail, records=records,
            status="结算通过" if result["passed"] else "结算待复验",
        ))
    (output / "index.html").write_text(
        render_gallery("基础法术 · 原版实机", entries, '<a href="../index.html">录像总览</a>',
                       preferred="water-surge", statuses={"结算通过": "结算通过", "结算待复验": "结算待复验"}),
        encoding="utf-8")
    print(output / "index.html", flush=True)
    return bool(reports) and all(report["passed"] for report in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", default="all", help="指定基础法术的录像编号")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--capture", type=Path, help="发布已有游戏导出")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    capture = args.capture
    run = None
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-basic-spells-"))
        capture = run / "capture"
        source = (SCRIPTS / "record_basic_spells.script").read_text(encoding="utf-8")
        source = source.replace("// __FILM_CELEBRATIONS__", (SCRIPTS / "film_celebrations.script").read_text())
        source = source.replace("// __RECORD_SERIES_TAKE__", (SCRIPTS / "record_spell_series_take.script").read_text())
        for key, value in {"CASE": args.case, "FIXTURE": FIXTURE, "OUTPUT": capture}.items():
            source = source.replace(f'"__{key}__"', json.dumps(str(value), ensure_ascii=False))
        script = run / "record.script"
        script.write_text(source, encoding="utf-8")
        print(capture, flush=True)
        timeout = 1200 if args.case == "all" else max(150, 60 + 25 * len(args.case.split(",")))
        result = subprocess.run([sys.executable, str(DEV), "run", str(script), "--timeout", str(timeout)], cwd=PROJECT)
        if result.returncode and not capture.is_dir():
            raise SystemExit(result.returncode)
    passed = publish(capture, output)
    if passed and run is not None:
        shutil.rmtree(run)
    if not passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
