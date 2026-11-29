"""把正式配方里的词条和值转成录像总览可读的说明。"""

RESULTS = {
    "Damage": "实际扣血", "GroundContact": "确认地面接触", "Arrived": "实际抵达",
    "Healed": "实际恢复生命", "Intercepted": "实际拦截", "PullFinished": "牵引完成",
    "StatusCleared": "实际解除状态", "WaterReached": "实际触水",
    "Frozen": "实际冻结", "SpiritDrained": "实际扣除灵力",
}
RESULT_UNITS = {"Damage": "点", "Healed": "点生命", "SpiritDrained": "点灵力", "PullFinished": "格"}
SPECIAL_RESULTS = {
    "GroundContact": {
        "basic.bough_cage": "实际束缚敌人", "basic.chill_lava": "成功冷却岩浆",
        "basic.clay_guard": "陶片收势落地", "basic.clean_earth": "成功清掉焦黑",
        "basic.clear_corruption": "成功洗去腐化", "basic.copper_rivet": "实际补回墙体耐久",
        "basic.douse_mist": "实际熄灭地火", "basic.downdraft": "压中的敌人实际落地",
        "basic.dry_shore": "目标浅水成功退成裸沙", "basic.feather_brake": "受术者实际落地",
        "basic.fissure_ridge": "土脊实际抬起", "basic.flow_silver": "确认银带在墙前停下",
        "basic.fold_sail": "收帆者实际落地", "basic.frost_footing": "浅水成功结成可通行的冰面",
        "basic.frost_soil": "地格成功结霜", "basic.fume_pod": "有人实际踩中毒壳",
        "basic.geyser_lift": "托起的敌人实际落地", "basic.grain_breath": "麦穗确实生长",
        "basic.heavy_nail": "实际扣除敌人体力", "basic.kindle_spark": "目标地块确实点燃",
        "basic.leaf_cover": "草皮实际铺成", "basic.loam_press": "目标地格成功换成裸土",
        "basic.plane_slope": "地势确实削低", "basic.reed_spark": "点选的树实际起火",
        "basic.rinse_timber": "屋火实际熄灭", "basic.ripen_berries": "果灌木实际重新结果",
        "basic.rouse_stance": "成功唤醒后薄片落地", "basic.sea_skim": "水梭伤敌后拍到岸边",
        "basic.shadow_shears": "实际解除敌人的疾行", "basic.smother_tile": "目标地火实际熄灭",
        "basic.spirit_guard": "护身罡碎片落地", "basic.sprout_pulse": "麦苗实际生长",
        "basic.stone_skin": "石肤上甲后的余砾落地", "basic.thaw_tile": "目标冻土实际融开",
        "basic.thunder_might": "雷励强化实际生效", "basic.updraft": "托起的敌人实际落地",
        "basic.wall_spark": "雷头实际碰到铁墙并闪回", "basic.wing_sweep": "被风翼推动的敌人实际停下",
    },
    "Healed": {
        "basic.mana_dew": ("实际补回法力", "点法力"), "basic.mend_timber": ("实际修复木屋", "点耐久"),
        "basic.nourish_dew": ("实际补充营养", "点营养"), "basic.restore_gait": ("确认解除旧伤并恢复步速", ""),
        "basic.stamina_spring": ("实际恢复体力", "点体力"),
    },
    "WaterReached": {
        "lightning.basic": "落雷确实导入浅水", "basic.channel_ripple": "水脉沿浅水到岸",
        "basic.sea_skim": "水梭实际到达水岸", "basic.swim_slap": "泳敌确实被推动且停在合格水面",
        "basic.water_surge": "浪头实际进入浅水", "basic.water_orb": "水弹实际落到水面",
    },
    "Intercepted": {
        "basic.frost_fold": ("确实使敌人减速", "秒"), "basic.thunder_knock": ("确实中断施法", "秒"),
        "basic.spirit_guard": ("实际吸收伤害", "点"), "basic.water_veil": "实际挡住来弹",
        "basic.spirit_pearl": "明珠实际被屏障挡下", "basic.snowball": "雪球实际被挡住",
    },
}
ONE_CONTACT = {"basic.bark_scale", "basic.ice_screen", "basic.return_mirror", "basic.stone_wall", "basic.water_veil"}
TRIGGER_GROUPS = {
    "Cast": "整招取第一次符合条件的结果",
    "Target": "每个目标最多触发一次", "Slot": "每个阵位最多触发一次",
    "Cell": "每个地格最多触发一次", "Side": "两侧各最多触发一次",
}
TRIGGER_ORIGINS = {
    "AtResult": "从实际触点沿来向继续", "Reverse": "从实际触点反向发出",
    "DryBank": "从临近的合法干岸发出", "NearGround": "从触点旁的合法干地发出",
}
LAYOUTS = {
    "Line": ("纵列", "沿瞄准方向排成一列"),
    "Across": ("横列", "横过瞄准方向铺开"),
    "Arc": ("弧阵", "将阵位排成弧线"),
    "Ring": ("环阵", "围绕瞄点布置阵位"),
    "Grid": ("格阵", "把阵位铺成行列"),
    "Zigzag": ("错列", "让阵位沿途左右交错"),
}
ORDERS = {
    "Together": "同拍", "Forward": "顺次", "Reverse": "倒序",
    "Inward": "从两侧或外圈向内", "Outward": "从中央或内圈向外",
}
FOLLOWUPS = {
    "Burn": ("触地留火", "实际触地后在允许燃烧的地面留下持续火区，按火区规则伤敌。"),
    "FireTrail": ("余火带", "从实际触地点留下较长的持续火带，经过火带的敌人可受伤。"),
    "Jump": ("扣血接闪", "实际扣血后向附近另一名合适的敌人跳闪，形成额外伤害机会。"),
    "WindTrace": ("风痕齐发", "实际走完每段才留风痕。整条路线走完后风痕齐发，同一人最多受一次风痕伤害。"),
}

SCALE_SHAPES = {
    "fireball.basic": "爆炸半径和火核大小", "fireball.rain": "单枚落火的作用半径",
    "lightning.basic": "单道落雷的接地伤害范围", "ember_star": "暗核牵引与爆炸的作用形体",
    "basic.bark_scale": "木鳞实际挡箭的表面", "basic.bough_cage": "木笼的束缚区域，东西拉长与南北收窄成反比",
    "basic.break_screen": "钢楔开始下压的高度，决定它能碰到哪一层屏障",
    "basic.dune_fan": "砂浪在地面实际推进的范围", "basic.flame_ring": "焰环的实际外推距离",
    "basic.fire_pillar": "火柱实际伤人的柱脚范围", "basic.frost_ground": "霜地实际减速的范围",
    "basic.ember_snare": "伏烬的踩入触发范围", "basic.fume_pod": "蛰雾的踩入触发范围",
    "basic.geyser_lift": "泉水在落点周围选中接地敌人的范围",
    "basic.healing_rain": "能给友方回血的雨圈", "basic.douse_mist": "实际灭火的范围",
    "basic.return_mirror": "镜面能拦截投射物的实际尺寸，窄镜也会立得更快",
    "basic.returning_disc": "金轮回旋路线的横向宽度",
    "basic.reveal_gleam": "实际解除隐匿的范围", "basic.sand_spray": "实际扫掠的扇面",
    "basic.sea_skim": "水梭截中泳敌的横向宽度", "basic.shore_ring": "水环实际扫过的范围",
    "basic.stone_wall": "能挡住通行的墙段尺寸", "basic.undertow": "水流能拉动敌人的范围",
    "basic.venom_mist": "毒雾实际扫伤敌人的范围", "basic.wash_circle": "能为友方解毒的范围",
    "basic.water_orb": "落点实际溅伤敌人的范围", "basic.water_press": "能选中并推开敌人的落点范围",
    "basic.wind_retreat": "实际退步的距离", "basic.rising_prism": "冰棱实际接触敌人和墙体的横向厚度",
    "district.water_lane": "能铺水和熄火的地面宽度",
}

VISUAL_RANGE = {
    "basic.crawling_bolt": "巨相让真实雷线路径再延长到该配方路径的 1.65 倍。",
    "basic.sand_spray": "巨相把真实扫掠距离改为基础距离的 4.6 倍，并把扇角收窄到基础扇角的 0.8 倍。",
    "basic.rising_prism": "冰棱的实体和画面一起长大。真实扫掠更厚、飞得更高，也更晚到达。",
    "basic.hanging_blade": "铁剑实际落下的起始高度提高，地上的伤害仍沿原有刃线。",
    "basic.cross_fall": "水幕实际从更高处下拍，仍以接触到的挡面或地面决定生效。",
}
VISUAL_TIMING = {
    "basic.cross_blades": "双刃合锋更慢，开刃和收势节奏也会变化。",
    "basic.wind_cut": "离手后的实际飞行放慢。",
    "basic.iron_hammer": "出手和实际砸落时间推迟。",
    "basic.shore_ring": "水环的实际推进放慢。",
    "basic.inward_crystal": "实际放出晶锋与合围时间改变。",
    "basic.stone_wall": "实际起墙耗时随巨相成形时长变化。",
    "basic.fan_ember": "实际翻开火扇的时间改变。",
    "basic.flare_crack": "火缝实际翻焰的时间改变。",
    "basic.fissure_ridge": "土脊实际抬起的节奏变慢。",
    "basic.curved_twig": "木芽的实际飞行变慢。",
    "basic.mana_dew": "露珠实际触身补给的时间改变。",
    "basic.wake_spark": "电光实际触身解昏眩的时间改变。",
    "basic.rinse_timber": "水片实际飞到建筑的时间改变。",
    "basic.cleanse_poison": "叶光实际到达并解毒的时间改变。",
    "basic.ice_mallet": "冰槌实际飞行的时间改变。",
    "basic.stone_skin": "实际聚气上甲的时间改变。",
    "basic.kindle_spark": "火星飞得更高，实际点火稍晚。",
}
PRIMARY_EFFECTS = {
    "fireball.basic": ("实际范围", "主火球飞得更高更慢，爆炸更宽、伤害更高，并可伤及建筑。"),
    "fireball.rain": ("时序", "主陨飞得更久。按落地排拍时系统会提前投下主陨。"),
    "basic.fire_pillar": ("外观及时序", "在城区形态中，主位柱身更高、停留更久，仍在喷发时结算一次。"),
    "basic.return_mirror": ("命中与结算", "主位镜片的可拦截次数由一次提高到两次。"),
    "basic.spirit_guard": ("实际范围", "主位改为重点防护正面。"),
    "basic.ice_lock": ("实际作用量", "主位冻结成功后附带冰脆。"),
    "basic.swim_slap": ("实际作用量", "回卷方向相反，会把泳敌往来路推回。"),
    "basic.thaw_aid": ("附加效果", "主位成功解冻后还能治疗该名友方。"),
}
POWER_EFFECTS = {
    "basic.verdant_balm": "可恢复的植被生命", "basic.wood_stitch": "给友方的治疗量",
    "basic.healing_rain": "给友方的治疗量", "basic.gleam_mend": "给友方的治疗量",
    "basic.dawn_line": "给友方的治疗量", "basic.nourish_dew": "补充的营养量",
    "basic.mana_dew": "补充的法力量", "basic.spirit_pearl": "补充的灵力量",
    "basic.stamina_spring": "补充的体力量", "basic.stone_skin": "护甲作用量",
    "basic.spirit_guard": "护身罡吸收伤害的容量", "basic.copper_rivet": "补回的墙体耐久",
    "basic.roof_pebble": "扣除的建筑耐久", "basic.thunder_might": "普攻增益强度",
    "basic.feather_brake": "下坠减速的幅度", "basic.guide_branch": "牵引距离的上限",
    "basic.tailwind": "行走速度增益", "basic.veil_self": "隐匿时长",
    "basic.venom_pouch": "每秒毒伤", "basic.fume_pod": "每秒毒伤",
    "basic.rebuff_tide": "推开的距离", "basic.ice_lock": "冰脆状态的时长",
}
DAMAGE_POWER = {
    "channel_ripple", "chaos_ring", "earth_spike", "ember_sickle", "falling_bough", "fire_pillar",
    "fissure_ridge", "flame_breath", "flame_ring", "frost_fan", "ground_shade", "hail_fall",
    "lightning_link", "metal_sweep", "orbit_plate", "rolling_stone", "sand_spray", "sea_skim",
    "star_drop", "sunbeam", "thorn_pierce", "thunder_palm", "vine_snap", "water_lash",
    "water_surge", "wind_spiral", "wood_wisp",
}
SPECIAL_POWER = {
    "basic.chill_lava": "第一拍确实冷却后，若岩浆还可继续冷却，允许再冷却一拍。",
    "basic.cleanse_poison": "成功解毒后可额外回气。",
    "basic.clear_blight": "确实清掉第一人的瘟疫后，才可转去清另一名合格友方的瘟疫。",
    "basic.downdraft": "向下压敌的同时，可把敌人向施术者方向带回。",
    "basic.grain_breath": "同一株麦子尚可继续生长时，能催出追加的一拍。",
    "basic.heavy_nail": "实际扣除体力后可附带短暂减速。",
    "basic.loose_bough": "实际解缚后，为友方加上短时撤离加速。",
    "basic.mend_armor": "实际解除破甲后，条件满足时还能补上一份护甲。",
    "basic.quench_ally": "成功熄灭友方身上的火后还能为伤员回血。",
    "basic.reveal_gleam": "解除隐匿成功后附带减速，倍率决定减速时长。",
    "basic.ripen_berries": "成功结果时，还可给受伤的果灌木补回少量生命。",
    "basic.uncurse_touch": "成功解咒后，还能给受伤友方补命。",
    "basic.wake_spark": "成功解除昏眩后，可以额外补体力。",
    "basic.wash_circle": "成功解毒后，还能为受术者回气。",
    "basic.wind_prune": "选择树冠的高段作为实际切入位置。",
}


def recipe_affixes(recipe, recipes, names):
    """逐项解释实际配方。接招显示目标法术及后续配方自己的词条。"""
    notes = []

    def add(kind, name, text, child=None):
        note = dict(kind=kind, name=name, text=text)
        if child:
            note["child"] = child
        notes.append(note)

    spell = recipe["spell"]
    count = recipe.get("count", 1)
    primary = recipe.get("primary", [])
    visual = recipe.get("visualScale", 1)
    main_visual = recipe.get("primaryVisualScale", 1)
    growth = recipe.get("visualGrowth", 0)
    scale = recipe.get("scale", 1)
    delivery = recipe.get("delivery", "Native")
    if visual > 1 or main_visual > 1:
        range_effect = VISUAL_RANGE.get(spell, "")
        if spell == "basic.fan_ember" and scale > 1:
            range_effect = "与实际尺寸词条搭配时，巨相会进一步增加火扇的真实前伸距离。"
        special = range_effect or VISUAL_TIMING.get(spell, "")
        if spell == "basic.bark_scale" and growth and (scale != 1 or recipe.get("primaryScale", 1) != 1):
            special = "木鳞的真实挡箭面跟随增长曲线变化，最终大小由实际尺寸词条决定。"
        text = f"画面的目标倍率为 {visual:g} 倍。"
        if main_visual > 1:
            text += f"主阵位再乘 {main_visual:g}，目标为 {visual * main_visual:.5g} 倍。"
        if growth:
            text += f"配方设定的成形时间为 {growth:g} 秒。"
        text += special or "这项放大只作用于画面大小，命中边界和判定次数沿用各自的玩法规则。"
        add("外观及实际范围" if range_effect else "外观及时序" if special else "仅外观", "巨相", text)

    if scale != 1 or recipe.get("primaryScale", 1) != 1:
        main_scale = recipe.get("primaryScale", 1)
        text = f"普通阵位用 {scale:g} 倍"
        if main_scale != 1:
            text += f"，主阵位再乘 {main_scale:g}，实际用 {scale * main_scale:.5g} 倍"
        shape = SCALE_SHAPES.get(spell, "本招的实际接触边界")
        text += f"。影响{shape}，具体边界按本招形体计算。"
        if spell == "basic.branch_snap":
            text = f"折枝以 {scale:g} 倍配置" + (f"，主位用 {scale * main_scale:.5g} 倍" if main_scale != 1 else "")
            text += "。偏离 1 倍时缩短实际抽打距离，并使枝条向不同方向弯折。"
        elif spell == "basic.kindle_spark":
            text = "实际尺寸参数达到 2 倍时启用余星。第一格点燃且火还在时，可再点燃相邻一格。"
        elif spell == "basic.sand_spray" and (visual > 1 or main_visual > 1):
            text += " 巨相阵位改用自己的固定扇角和推进距离。"
        add("实际范围", "实际尺寸", text)

    if count > 1:
        layout, layout_text = LAYOUTS[recipe.get("layout", "Line")]
        if delivery == "Route":
            text = f"沿{layout}路线连续移动 {count} 段，下一段要等上一段走完。总点选距离最多为单段的 {count} 倍。"
            if recipe.get("width"):
                text += f"路线侧偏参数为 {recipe['width']:g} 格。"
            add("实际范围", "路线", text)
        else:
            text = f"配置 {count} 份法术作用。"
            if recipe.get("status") == "Extend" and not recipe.get("transfer"):
                text += "各份依次在施术者身上生效。"
            else:
                text += f"布置方式为{layout}，{layout_text}。阵位间距参数为 {recipe.get('spacing', 2):g} 格。"
                if recipe.get("width") and recipe.get("layout") in {"Arc", "Zigzag"}:
                    text += f"偏移参数为 {recipe['width']:g} 格。"
                if "acrossSpacing" in recipe:
                    text += f"横向间距为 {recipe['acrossSpacing']:g} 格。"
                if recipe.get("rings", 1) > 1:
                    text += f"阵位分成 {recipe['rings']} 圈。"
            text += "多份带来额外的作用机会，实际生效份数还取决于落点和目标。"
            add("份数与站位", "多份编排", text)
        order = recipe.get("order", "Together")
        phase = recipe.get("phase")
        anchor = {"Release": "按出手排拍", "Effect": "按预计生效排拍"}.get(phase, "按各份起手排拍")
        text = f"{ORDERS[order]}发动，{anchor}。"
        if order != "Together":
            text += f"相邻两拍的配置间隔为 {recipe.get('interval', .24):g} 秒。"
        add("时序", "排拍", text)
    if recipe.get("prelude"):
        add("时序", "整阵前兆", "正式出手前增加整组预警，提前显示阵位。")
    elif recipe.get("prelude") is False:
        add("时序", "省去整阵前兆", "不播放整组预警，各份法术仍保留自身的起手。")

    if delivery == "District":
        add("投送方式", "城区施放", "采用这招的城区执行方式，按真实落点、地面或弹道生效。")
    if "origin" in recipe:
        origins = {
            "Caster": "从施术者位置出手。", "Spread": "发端随着阵位向左右展开。",
            "Flanks": "各阵位交错使用两侧发端。", "Position": "从各个阵位本身发动。",
        }
        add("份数与站位", "发端", origins[recipe["origin"]])
    if recipe.get("front"):
        text = ("沿能连通的地面展开扇形前沿，前沿真正到达才会作用。"
                if recipe["front"] == "Sector" else "从中心沿地面逐步向外扫，前沿真正到达才会作用。")
        add("实际范围", "地面前沿", text)
    if primary:
        kind, effect = PRIMARY_EFFECTS.get(spell, ("份数与站位", "供主位专用效果和接续条件使用。"))
        if spell == "basic.fire_pillar" and delivery != "District":
            kind, effect = "份数与站位", "供主位专用效果和接续条件使用。"
        add(kind, "主阵位", f"第 {'、'.join(map(str, primary))} 位设为主位。{effect}")
    power = recipe.get("primaryPower", 1)
    if power != 1:
        if spell == "basic.water_veil":
            effect = ("成幕更早，维持更短，仍只挡一支普通箭。" if power < 2 else
                      "成幕更慢、维持更久，并提高屏障容量，可承受连射。")
        elif spell == "basic.dawn_chime":
            effect = "叫醒友方后可再解禁言。" if power < 2 else "叫醒友方后可以额外回气。"
        elif spell in SPECIAL_POWER:
            effect = SPECIAL_POWER[spell]
        elif spell in POWER_EFFECTS:
            effect = f"调整{POWER_EFFECTS[spell]}，按这招的取整和上限结算。"
        elif spell.removeprefix("basic.") in DAMAGE_POWER or spell in {"fireball.basic", "fireball.rain", "lightning.basic", "ember_star"}:
            effect = "改变交给护甲、抗性等规则结算的伤害。"
        else:
            effect = "把该倍率交给本招的实际作用，具体按这招的效果结算。"
        add("实际作用量", "主位力度", f"主位取 {power:g} 倍作用量参数。{effect}")

    if recipe.get("transfer"):
        add("选目标", "转施", "把合格友方用作受术对象或起招位置，按本招的转施规则生效。")
    if recipe.get("targetRadius") or recipe.get("selection") == "Focus":
        radius = recipe.get("targetRadius", 0) or 3
        add("选目标", "就近搜人", f"各阵位在 {radius:g} 格内找符合本招条件的人。搜人距离与命中范围分别计算。")
    if recipe.get("selection"):
        text = ("允许多个阵位选中同一人，有机会连续作用。"
                if recipe["selection"] == "Focus" else "各阵位尽量各选一人，已经分配的人不再分给别的阵位。")
        add("选目标", "集火" if recipe["selection"] == "Focus" else "分选", text)
    if recipe.get("overlap") or count > 1 and spell == "lightning.basic":
        name, text = {
            "Independent": ("独立结算", "各份法术分别判定。同一人若被不同份命中，有机会重复受到作用。"),
            "Once": ("同目标限一次", "同一目标在前面一份实际生效后，后续份数不再重复作用。"),
            "Merge": ("合为一击", "牵雷对同一个人的作用量加总，在最早一拍合成一次结算。"),
        }[recipe.get("overlap", "Independent")]
        add("命中与结算", name, text)
    if recipe.get("status") == "Extend":
        add("附加效果", "续甲", "石肤再次有效施加时延续已有护甲的时间。")
    if recipe.get("conduct"):
        add("实际范围", "浅水导通", "落雷接地后可沿连通的浅水扩展，伤到水路上的合格敌人。")
    if recipe.get("scorchOnHit"):
        add("附加效果", "扣血附灼", "炎柱实际扣血时才给受击者附加短时持续灼烧。")
    if recipe.get("followup") in FOLLOWUPS:
        name, text = FOLLOWUPS[recipe["followup"]]
        add("接招" if recipe["followup"] == "Jump" else "附加效果", name, text)

    for rule in recipe.get("triggers", []):
        child = recipes[rule["recipe"]]
        child_spell = names.get(child["spell"], child["name"])
        result = rule["result"]
        result_text = SPECIAL_RESULTS.get(result, {}).get(spell, RESULTS[result])
        unit = RESULT_UNITS.get(result)
        if isinstance(result_text, tuple):
            result_text, unit = result_text
        minimum = rule.get("minimum", 0)
        if result == "Intercepted" and spell in ONE_CONTACT and minimum <= 1:
            minimum = 0
        if minimum and unit:
            result_text += f"至少 {minimum:g} {unit}"
        elif minimum:
            result_text += f"（结果强度至少 {minimum:g}）"
        prefix = "仅主阵位" if rule.get("primaryOnly") else ""
        delay = rule.get("delay", .2)
        text = (f"{prefix}{result_text}后，" + (f"等 {delay:g} 秒" if delay else "立即") +
                f"接出「{child['name']}」。{TRIGGER_ORIGINS[rule.get('origin', 'AtResult')]}")
        if rule.get("advance"):
            text += f"，后招瞄点沿该方向偏移 {rule['advance']:g} 格"
        text += f"。{TRIGGER_GROUPS[rule.get('group', 'Cast')]}，此规则最多触发 {rule.get('limit', 1)} 次。"
        if rule.get("followFront"):
            text += "后招的每根柱子等前沿实际扫到柱脚才发动。"
        if rule.get("shareTargets"):
            text += "同一目标在各份来源之间共用接续去重。"
        if rule.get("payOnStart"):
            text += "后招起手才扣这次接续的灵力。"
        add("接招", f"接出{child_spell}", text, recipe_affixes(child, recipes, names))
    return notes
