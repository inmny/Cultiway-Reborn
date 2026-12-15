// 配招只从运行时导出的资格里抽取。阵位数沿用第一拍加窗口内各拍的规则。
export const layouts = ['环身', '双翼', '螺旋', '穹顶', '列阵', '光轮', '漏斗', '弧月'];
export const paths = {
  '': '直达',
  1: '绕侧',
  2: '俯冲',
  '1,2': '绕侧再俯冲',
  '2,1': '俯冲再折向',
  '1,3': '侧击折返',
  '2,3': '俯冲折返',
  '1,2,3': '绕侧 · 俯冲 · 回收',
};
export const hosts = { artifact_release: 'artifact', device_release: 'device', companion_release: 'companion', dharma_release: 'dharma' };
export const companyNames = { artifact: '本命飞剑', device: '随行傀儡', companion: '契约灵兽', dharma: '战斗法相', ally: '同门' };
export const sources = {
  artifact_release: '浮器',
  companion_release: '借兽',
  device_release: '借傀',
  dharma_release: '分念',
  remote_release: '天云',
  array_release: '法阵',
  gate_release: '虚门',
  vein_release: '地脉',
  core_release: '丹心',
  avatar_release: '法相',
};
export const events = {
  Damage: '实伤',
  Ground: '触地',
  Released: '出手',
  Arrived: '抵达',
  Travelled: '途中',
  Expired: '消散',
  Blocked: '受阻',
  Intercepted: '拦截',
  Obstacle: '碰墙',
  StatusApplied: '施加状态',
  Split: '分裂',
  Healed: '回血',
  Pulled: '牵引',
  Braked: '减速',
  WaterReached: '入水',
  Extinguished: '熄火',
  Ignited: '点燃',
  StatusCleared: '解除状态',
  TileChanged: '改地',
  TileBatch: '地表实变',
  ResourceRestored: '回灵',
  ResourceDrained: '抽取',
  Reflected: '反弹',
};
export const elements = {
  fire: '火',
  metal: '金',
  ice: '冰',
  water: '水',
  wood: '木',
  earth: '土',
  lightning: '雷',
  wind: '风',
  yin: '阴',
  yang: '阳',
  poison: '毒',
  time: '时间',
  space: '空间',
  chaos: '混沌',
};
export const cadences = {
  Tempo: '速起',
  Fan: '扇形',
  Line: '横列',
  Column: '纵列',
  BentLine: '折线',
  Pulse: '分拍',
  Route: '连步',
  GroundEven: '平铺',
  GroundScatter: '散落',
  Ring: '环发',
};
export const flying = (spell) => spell.groupMode === 'NativeFlight' || ['Flight', 'Directed'].includes(spell.delivery);
export const routable = (spell) => flying(spell) && spell.groupMode !== 'NativeFlight';
export const maxGroups = (spell) => Math.floor(36 / spell.count);
export const lastDelay = (spell) => (spell.count - 1) * (spell.gap || 0);
export function prepareTime(spell, design) {
  const source = design.Affixes.some(k => sources[k]);
  return Math.max(spell.windup || 0, 150 + design.Swarm.Shift, flying(spell) ? 460 : 0, source ? 640 : 0);
}
export function releases(spell, swarm) {
  const times = [];
  for (let group = 0; group < slots(swarm); group++) {
    const start = Math.floor(group / swarm.Wave) * swarm.Spacing;
    for (let i = 0; i < spell.count; i++) times.push(start + i * (spell.gap || 0));
  }
  return times.sort((a, b) => a - b);
}
export const slots = (swarm) => 1 + Math.floor(swarm.Window / swarm.Beat);
export const newSeed = () => crypto.getRandomValues(new Uint32Array(1))[0] >>> 1;
export function random(seed) {
  let x = seed >>> 0;
  return (n) => {
    x = (x + 0x6d2b79f5) | 0;
    let t = Math.imul(x ^ (x >>> 15), x | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return Math.floor((((t ^ (t >>> 14)) >>> 0) / 4294967296) * n);
  };
}
export function choices(data) {
  const all = data.spells;
  const book = new Map(all.map((s) => [s.id, s]));
  const combat = all.filter((s) => s.combat);
  const step = all.filter((s) => s.step);
  const attack = combat.filter((s) => s.events.includes('Damage') && s.range >= 1);
  const group = attack.filter((s) => s.group);
  const sourcesFor = (s) => s.traits.filter((key) => sources[key]);
  function nextFor(s, on) {
    const ids = data.follow[on];
    const pool = ids ? ids.map((id) => book.get(id)) : all.filter((v) => v.pointFollow);
    return pool.filter((v) => v && v.id !== s.id);
  }
  function triggers(s, companions = []) {
    const options = [...new Set([...s.events, ...companions.flatMap(id => book.get(id).events), 'Released', 'Expired'])];
    if ([s, ...companions.map(id => book.get(id))].some(v => flying(v) || v.step || v.delivery === 'Surface')) options.push('Travelled');
    return options.filter((key) => events[key] && nextFor(s, key).length);
  }
  return { all, book, combat, step, attack, group, sourcesFor, nextFor, triggers };
}
export function swarmFor(spell, realm, rng) {
  const high = realm >= 3;
  const ground = !flying(spell);
  const Beat = (high ? 78 : 116) + rng(32);
  const budget = ((high ? 1300 : 670) + rng(high ? 410 : 285)) * (ground ? 0.66 : 1) * (realm === 4 ? 1.23 : 1);
  const Window = Math.max(Beat, Math.min((maxGroups(spell) - 1) * Beat, Math.round(budget / Math.sqrt(spell.count))));
  const count = 1 + Math.floor(Window / Beat);
  const mode = rng(4);
  const path = Object.keys(paths);
  return {
    From: rng(8),
    To: rng(8),
    Beat,
    Window,
    Extent: (high ? 15 : 10) + rng(8),
    Shift: 380 + rng(500),
    Wave: mode === 0 ? count : mode === 1 ? 1 : 2 + rng(Math.max(1, Math.floor(count * 0.55))),
    Spacing: 85 + rng(125),
    Distribute: !!rng(2),
    Path: !routable(spell) ? [] : path[rng(path.length)].split(',').filter(Boolean).map(Number),
  };
}
// 记住上次切换前的精确数值，避免反复四舍五入或上限裁剪改变原计划。
const priorScale = new WeakMap();
function scaleOf(card) {
  const { Extent, Beat, Window, Wave, Spacing } = card.design.Swarm;
  return { size: card.size, values: { Extent, Beat, Window, Wave, Spacing } };
}
export function setRealm(side, realm, book) {
  if (side.realm === realm) return;
  const priorRealm = side.realm;
  const high = realm > priorRealm;
  side.realm = realm;
  for (const card of side.cards) {
    const swarm = card.design.Swarm;
    if (!swarm || card.locked) continue;
    const before = scaleOf(card);
    const saved = priorScale.get(card);
    if (saved && saved.realm === realm && JSON.stringify(before) === saved.after) {
      card.size = saved.before.size;
      Object.assign(swarm, saved.before.values);
      priorScale.delete(card);
      continue;
    }
    const spell = book.get(card.design.Basis);
    const together = swarm.Wave >= slots(swarm);
    const factor = Math.pow(1.35, realm - priorRealm);
    swarm.Extent = Math.max(4, Math.min(40, Math.round(swarm.Extent * factor)));
    swarm.Beat = Math.max(50, Math.min(600, Math.round(swarm.Beat * (high ? 0.75 : 4 / 3))));
    swarm.Window = Math.max(swarm.Beat, Math.min(3600, (maxGroups(spell) - 1) * swarm.Beat, Math.round(swarm.Window * factor)));
    swarm.Window = Math.max(swarm.Window, swarm.Beat * (card.design.Companions?.length || 0));
    swarm.Wave = together ? slots(swarm) : Math.min(slots(swarm), swarm.Wave);
    swarm.Spacing = Math.min(
      swarm.Spacing,
      Math.floor((6000 - lastDelay(spell)) / Math.max(1, Math.floor((slots(swarm) - 1) / swarm.Wave))),
    );
    priorScale.set(card, { realm: priorRealm, before, after: JSON.stringify(scaleOf(card)) });
  }
}
export function rollCard(pool, spell, realm, rng, company = []) {
  const pick = (list) => list[rng(list.length)];
  const design = { Rules: 3, Basis: spell.id, Affixes: [] };
  const card = { design, size: 100 };
  const sources = pool.sourcesFor(spell).filter(key => !hosts[key] || company.includes(hosts[key]));
  if (spell.group) {
    design.Swarm = swarmFor(spell, realm, rng);

    if (spell.join && rng(3) === 0) {
      const swarm = design.Swarm;
      const partners = pool.attack.filter((v) => v.join && !v.aimCheck && v.id !== spell.id &&
        (Math.floor(slots(swarm) / 2) * v.count + Math.ceil(slots(swarm) / 2) * spell.count <= 96));
      if (partners.length) design.Companions = [pick(partners).id];
      const other = pool.book.get(design.Companions?.[0]);
      if (spell.guide || other?.guide) {
        swarm.Path = [];
        swarm.Bond = 1 + rng(4);
        swarm.Returns = 1 + rng(realm >= 3 ? 2 : 1);
        swarm.Distribute = swarm.Bond === 3;
        if (swarm.Bond === 3 && spell.traits.includes('intercept_before_release')) design.Affixes.push('intercept_before_release');
      }
      if (other) {
        const common = sources.filter(key => other.traits.includes(key));
        if (common.length && rng(2)) design.Affixes.push(pick(common));
        design.Affixes.sort();
      }
    } else if (sources.length && rng(4)) design.Affixes.push(pick(sources));
  } else {
    const patterns = spell.layout.filter((item) => cadences[item.kind]);
    if (patterns.length && rng(2)) design.Cadence = pick(patterns).value;
    else if (sources.length && rng(2)) design.Affixes.push(pick(sources));
  }
  if (design.Swarm) {
    const swarm = design.Swarm;
    const roster = [spell, ...(design.Companions || []).map(id => pool.book.get(id))];
    const tail = Math.max(...roster.map(m => lastDelay(m) + prepareTime(m, design) - prepareTime(spell, design)));
    const batches = Math.floor((slots(swarm) - 1) / swarm.Wave);
    if (batches) swarm.Spacing = Math.min(swarm.Spacing, Math.floor((6000 - tail) / batches));
  }
  const scaling = spell.traits.filter(k => (k === 'gather_force' || (k === 'gather_force_deep' && realm >= 3) || k.startsWith('scale_')) &&
    (k !== 'scale_divide' || !(design.Swarm?.Bond || design.Swarm?.Returns || design.Swarm?.Path.includes(3))) &&
    (design.Companions || []).every(id => pool.book.get(id).traits.includes(k)));
  if (scaling.length && design.Affixes.length < (design.Cadence ? 1 : 2) && rng(3) !== 0) {
    design.Affixes.push(pick(scaling));
    design.Affixes.sort();
  }
  const hooks = pool
    .triggers(spell, design.Companions)
    .filter((e) => ['Damage', 'Ground', 'Released', 'Arrived', 'StatusApplied'].includes(e));
  const branches = realm >= 3 && rng(3) === 0 ? 2 : 1;
  for (let i = 0; i < branches && hooks.length; i++) {
    const On = hooks.splice(rng(hooks.length), 1)[0];
    const viable = pool
      .nextFor(spell, On)
      .filter(
        (v) =>
          !v.close &&
          !v.step &&
          !v.motion &&
          v.pointFollow &&
          (v.events.includes('Damage') || v.events.includes('StatusApplied')) &&
          v.role !== 'Support',
      );
    if (!viable.length) continue;
    const Spell = pick(viable).id;
    const Limit = design.Swarm ? 1 + rng(realm >= 3 ? 4 : 2) : 1;
    const stage = { On, Spell, Limit, Delay: 80 * rng(5) };
    if (design.Swarm && !design.Companions && pool.book.get(Spell).gatherTarget &&
        ['Damage', 'Ground', 'Arrived'].includes(On) && rng(4) === 0) {
      stage.Gather = 2 + rng(Math.min(5, slots(design.Swarm) - 1));
      stage.Limit = 1;
    }
    (design.Stages ??= []).push(stage);
  }
  return card;
}
export function generate(pool, seed, previous, focus = {}) {
  // 两边各自取随机数，单独调整一方的槽位和锁定状态不会改掉另一方。
  function side(name, realm) {
    const current = previous?.[name];
    const rng = random(name === 'left' ? seed : seed ^ 0x9e3779b9);
    const pick = (list) => list[rng(list.length)];
    const cards = [];
    const used = new Set(current?.cards.filter((c) => c.locked).map((c) => c.design.Basis));
    const length = current?.cards.length ?? 4;
    const mode = focus.side === name ? focus.mode : 'mixed';
    const groups = [
      pool.group,
      pool.attack.filter((s) => s.close),
      pool.combat.filter((s) => s.group && !flying(s)),
    ];
    for (let i = 0; i < length; i++) {
      const old = current?.cards[i];
      if (old?.locked) {
        cards.push(structuredClone(old));
        continue;
      }
      let candidates = pool.attack;
      if (mode === 'same') candidates = [focus.spell];
      else if (mode === 'group') candidates = pool.group;
      else if (mode === 'near') candidates = groups[1];
      else if (groups.length && (i === 0 || rng(4)))
        candidates = groups.splice(i === 0 ? 0 : rng(groups.length), 1)[0];
      const unused = candidates.filter((s) => !used.has(s.id));
      const spell = pick(unused.length ? unused : candidates.length ? candidates : pool.attack);
      used.add(spell.id);
      cards.push(rollCard(pool, spell, realm, rng, name === 'left' ? previous?.company : []));
    }
    // 打散未锁定的招式，避免学习次序总是从同一种投送开始。
    const free = cards.map((card, i) => i).filter((i) => !cards[i].locked);
    for (let i = free.length - 1; i > 0; i--) {
      const a = free[i],
        b = free[rng(i + 1)];
      [cards[a], cards[b]] = [cards[b], cards[a]];
    }
    const moves = [...pool.step];
    const steps = Array.from(
      { length: Math.min(realm + 1, moves.length) },
      () => moves.splice(rng(moves.length), 1)[0].id,
    );
    return { realm, cards, steps };
  }
  const { opponents = 1, distance = 7, seconds = 12, zoom = 9 } = previous ?? {};
  return {
    version: 1,
    seed,
    company: [...(previous?.company || [])],
    opponents,
    landscape: previous?.landscape ?? 0,
    impact: previous?.impact ?? 2,
    distance,
    seconds,
    zoom,
    left: side('left', previous?.company?.includes('dharma') ? 4 : previous?.left?.realm ?? 3),
    right: side('right', previous?.right?.realm ?? 2),
  };
}
