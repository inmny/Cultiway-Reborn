// 按常用流派归类，混合用途仍可分别筛选。
const schools = [
    ['五相', /^(five_phase_|material_handoff$)/],
    ['金系', /^(sword_(?:qi|grave|curtain)|flying_sword|golden_needle|gold_shared_sword)/],
    ['木系', /^(wood_|hanging_|creeping_vine|spirit_vine|root_network|branch$|falling_timber)/],
    ['水系', /^(water_|tidal_wave)/],
    ['火系', /^(fire|flame|sky_furnace)/],
    ['土系', /^(earth_|stone_cone|rock_projectile|rock_shared_shard|falling_rock|bowing_mountain|terrain_|fracture_slab)/],
    ['冰系', /^(ice|frost_flower)/],
    ['雷系', /^(thunder_|lightning_|yao_tribulation_ground)/],
    ['风与煞风', /^(wind_|baleful_wind)/],
    ['毒系', /^poison_/], ['阴与影', /^yin_/],
    ['阳与生命', /^(yang_|solar_|life_|healing_seed|rejuvenation)/],
    ['阴阳', /^polarity_/], ['混沌', /^(chaos_|entropy_)/],
    ['空间', /^(rift_|space_|folding_ground|ritual_mirror)/],
    ['时序', /^time_/], ['魂契与传讯', /^(soul_|signal_)/], ['符箓', /^talisman_/],
    ['妖兽器官', /^(horn_|fox_breath|wing_|shell_black|tails)/],
    ['近身与兵器', /^(sword$|spear$|warhammer$|war_axe|shield$|.*_short_sword$|hand$|limb$|spirit_arm)/],
    ['生活与世界', /^(world_|utility_|purification)/],
];

const names = {
    baleful_wind_column: '煞风柱', baleful_wind_mark: '煞风侵蚀印', baleful_wind_shear: '煞风剪面',
    battle_knot: '战意结', bowing_mountain_slab: '山河叩首 · 岩板', chaos_orb_impact: '混沌球爆发',
    earth_spikes: '地刺', earth_wall: '土墙', earth_wall_strata: '岩层土墙', earth_wall_strata_motion: '抬升岩墙',
    earth_wall_strata_rubble: '土墙碎岩', entropy_field: '解构场', entropy_guard: '解构护面', entropy_wedge: '解构刃楔',
    falling_rock_impact: '落石冲击', falling_timber_impact: '落木冲击', fire_blade_bright: '明锋火刃',
    fire_blade_fork: '分焰火刃', fire_blade_hook: '弯钩火刃', flame_meteor_impact: '炎陨冲击',
    flame_meteor_impact_motion: '炎陨落地翻卷', flying_sword: '飞剑', formation_area_sphere: '球形作用区',
    fox_breath: '狐火吐息', frost_flower: '霜花葬形 · 冰瓣', guard_seal: '守护印', hanging_grip: '扣合细根',
    haste_vanes: '疾行翼片', healing_seed: '疗愈种核', horn_evilspotter: '辨邪角', horn_thunder: '雷角',
    ice_shell: '冰壳', ice_wall: '冰墙', ice_wall_clear: '结晶冰墙', icefall_impact: '冰落爆发', icefall_rain: '冰落晶雨',
    material_handoff: '余力交接 · 双楔', life_tissue_join: '护生修复 · 组织', life_wood_graft: '护生修复 · 活木', lightning_charge: '蓄雷',
    lightning_contact: '雷击接触', lightning_strike_focused: '聚束落雷', lightning_strike_impact: '落雷冲击',
    poison_mist: '毒雾', poison_pit: '凝毒坑', poison_pool: '毒潭', polarity_packet: '渡气载体',
    polarity_receiver: '两仪 · 承接端', polarity_seal: '两仪印', polarity_sender: '两仪 · 送出端',
    purification_surge: '净化涌流', purification_wave: '净化波', rejuvenation_bloom: '回春绽放',
    rejuvenation_ground: '回春地表', rift_burst: '裂口爆发', rift_opening: '归墟裂口', shell_black: '玄甲',
    solar_ray: '阳芒', solar_scale_release: '阳轮卸势', spirit_ray: '灵光', tails1: '单尾', tails3: '三尾',
    tails6: '六尾', talisman_contact_seal: '符箓接触印', talisman_folded_leaf: '折纸符',
    terrain_lowered_steps: '下沉地阶', terrain_raised_slab: '抬升地块', thunder_channel: '雷路',
    thunder_colossus: '雷神凿世 · 雷神', thunder_eruption: '雷神凿世 · 喷发层',
    thunder_impact_bed: '雷神凿世 · 落锤裂面', thunder_strata: '雷神凿世 · 岩层',
    thunder_orb_impact: '雷球爆发', time_weathering_stamp: '风化时印', utility_rain_condensate: '凝雨云',
    utility_ripe_grain: '成熟禾穗', utility_young_growth: '催生嫩芽', war_axe: '战斧',
    water_whale_spill: '水鲸落地分流', wind_vortex_dust: '龙卷尘屑', wind_vortex_lean: '偏斜龙卷',
    wind_vortex_open: '开口龙卷', wind_vortex_sweep: '龙卷扫流', wing_fierce: '猛禽翼', wing_fupeng: '扶鹏翼',
    wood_wall: '木墙', world_domain: '动态地表波面', yao_tribulation_ground: '化形天劫 · 落地雷冠',
    yin_field_basin: '玄阴盆面', yin_transfer_flow: '玄阴汲流 · 转移束', yin_transfer_wrap: '玄阴汲流 · 包裹层',
    hanging_tree: '森罗倒生 · 倒悬古树', pivot: '挂点', water_whale: '天鲸覆城 · 水鲸', sky_furnace: '天炉倾海 · 灵炉',
};

export function formLabel(id, locale) {
    const exact = names[id] ?? locale['Cultiway.Construction.Form.' + id];
    if (exact) return exact;
    const variant = /^(.*)_(\d+)$/.exec(id);
    return variant ? formLabel(variant[1], locale) + ' · 变体 ' + variant[2] : id;
}

export function formFilters(form) {
    const id = form.Id;
    const school = schools.find(([, match]) => match.test(id))?.[0] ?? '通用与灵力';
    const uses = new Set();
    const roles = form.Parts.flatMap(part => part.Roles ?? []);
    const has = pattern => roles.some(role => pattern.test(role));
    if (!form.Parts.length) uses.add('挂点与动态效果');
    if (has(/^weapon\./) || school === '近身与兵器') uses.add('身体与兵器');
    if (school === '妖兽器官') uses.add('妖兽部件');
    if (has(/^projectile\./) || /blade|flying_sword|sword_qi|needle|spear|_bolt|_ray/.test(id)) uses.add('投送与刃波');
    if (has(/^impact\.|^fracture\.|^eruption\./) || /impact|burst|thunder_eruption/.test(id)) uses.add('命中与碎裂');
    if (has(/^barrier\.|^shield\./) || /wall|aegis|curtain|entropy_guard/.test(id)) uses.add('屏障与护持');
    if (has(/^terrain\.|^ground\.|^fluid\.|^wind\.|^root\./) || /field|vortex|tidal|whale|rift|earth|pool/.test(id)) uses.add('地表与范围');
    if (/^(生活与世界|阳与生命|时序|魂契与传讯|阴阳)$/.test(school) || has(/^support\./)) uses.add('辅助与世界作用');
    if (school === '空间' || school === '符箓') uses.add('空间与符印');
    if (form.Parts.length && !uses.size) uses.add('招式主体');
    return {school, uses: [...uses]};
}

export const artifactFamilies = {
    sword: '飞剑', bell: '钟', seal: '印', banner: '幡', mirror: '镜', gourd: '葫芦',
    fan: '扇', tower: '塔', ding: '鼎', pearl: '珠', robe: '法袍',
};
