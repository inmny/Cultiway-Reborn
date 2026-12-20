const $ = (id) => document.getElementById(id);
const pool = choices(state.catalog);
const video = $('movie');
const board = $('diagram');
const title = (id) => pool.book.get(id)?.name || '术式';
const realmName = (n) => ({ 2: '金丹', 3: '元婴', 4: '化神' })[n];
const landscapes = ['草原', '山林', '雪地', '河流', '山谷', '田野', '石滩', '灵地', '城镇', '山门'];
const impacts = ['安宁', '轻度', '自然', '浩劫'];
const heroRealm = (cfg) => cfg.company?.includes('dharma') ? '化神' : realmName(cfg.left.realm);
const image = (s) =>
  `<img class="icon" alt="" src="${state.icons[s.icon] || state.icons['artifact_atoms/star_silver']}">`;
const options = (items, value) =>
  Object.entries(items)
    .map(
      ([key, label]) => `<option value="${key}" ${String(value) === key ? 'selected' : ''}>${label}</option>`,
    )
    .join('');
const makeButton = (id, label, tip = '') => `<button data-action="${id}" title="${tip}">${label}</button>`;
const select = (label, id, items, value) =>
  `<label>${label}<select data-key="${id}">${options(items, value)}</select></label>`;
const integer = (label, id, min, max, value) =>
  `<label>${label}<input data-key="${id}" type="number" step="1" min="${min}" max="${max}" value="${value}"></label>`;
const note = (text) => ($('notice').textContent = text);
const modeName = (n) => ({ 1: '双人对决', 3: '三面围攻', 10: '一敌十', 100: '一敌百' })[n];
const handTitle = (cfg) => [...new Set(cfg.left.cards.map((c) => title(c.design.Basis)))].join(' · ');
// 原生多发先按组领取份额，组内保留原来的时差。
let schedules = new WeakMap();
function schedule(d) {
  if (schedules.has(d)) return schedules.get(d);
  const swarm = d.Swarm;
  const roster = [d.Basis, ...(d.Companions || [])].map(id => pool.book.get(id));
  const used = roster.map(() => 0);
  const shots = [];
  for (let i = 0; i < slots(swarm); i++) {
    let kind = 0;
    for (let k = 1; k < used.length; k++)
      if (used[k] / (d.Weights?.[k] ?? 1) < used[kind] / (d.Weights?.[kind] ?? 1)) kind = k;
    used[kind]++;
    const member = roster[kind];
    const delay = Math.max(0, prepareTime(member, d) - prepareTime(roster[0], d));
    for (let j = 0; j < member.count; j++)
      shots.push({ kind, member, time: delay + Math.floor(i / swarm.Wave) * swarm.Spacing + j * (member.gap || 0) });
  }
  shots.sort((a, b) => a.time - b.time);
  schedules.set(d, shots);
  return shots;
}
const spellCount = (card) => {
  const { Swarm: s, Cadence: c, Basis: id } = card.design;
  const count = pool.book.get(id)?.count ?? 1;
  if (s) return schedule(card.design).length;
  if (c?.Interval) return (1 + Math.floor(c.Duration / c.Interval)) * count;
  return count;
};
let rows = state.rows;
let current,
  draft,
  side = 'left',
  slot = 0,
  tab = 'forms',
  drawing = false,
  busy = false,
  dirty = false;
let log = [],
  marker = -1;
const active = () => draft[side].cards[slot];
const spell = () => pool.book.get(active().design.Basis);
const settings = () => draft[side];
const scaleNames = {
  gather_force: '聚势', gather_force_deep: '深聚势', scale_growth: '生长',
  scale_intake: '吞纳', scale_store: '蓄能', scale_divide: '分化',
};
const scaleParts = { Body: '法体与触点', Guard: '护面与耐力', Surface: '地面覆盖', Strike: '招式与余劲', Attached: '附着与效力' };
function info(card) {
  const d = card.design,
    s = d.Swarm;
  if (s) return `${d.Companions?.map(title).join("、") || layouts[s.From]} → ${layouts[s.To]}　${spellCount(card)} 份 · ${card.size}%`;
  if (d.Stages) return `接 ${d.Stages.map((e) => title(e.Spell)).join('、')}`;
  return d.Affixes.map(k => scaleNames[k] || sources[k]).filter(Boolean).join(' · ') || (d.Cadence ? '节拍编排' : '原式');
}
function waveSummary(main, swarm) {
  const count = slots(swarm);
  const groups = main.count > 1 ? `${count} 组 × ${main.count} 份　` : '';
  const together = main.count > 1 && main.gap ? '各组同拍起发' : '齐发';
  const timing = swarm.Wave >= count || !swarm.Spacing ? together : `${Math.ceil(count / swarm.Wave)} 批`;
  return groups + timing;
}
function editor() {
  const card = active(),
    d = card.design,
    s = d.Swarm,
    main = spell();
  $('seed').value = draft.seed;
  if (draft.opponents >= 10) side = 'left';
  for (const b of document.querySelectorAll('[data-side]')) {
    const own = b.dataset.side === 'left';
    b.classList.toggle('active', side === b.dataset.side);
    b.disabled = !own && draft.opponents >= 10;
    b.textContent = b.disabled
      ? `军阵 · ${draft.opponents} 人`
      : `${own ? '我方' : '对手'} · ${own ? heroRealm(draft) : realmName(draft.right.realm)}`;
  }
  for (const b of document.querySelectorAll('[data-tab]'))
    b.classList.toggle('active', b.dataset.tab === tab);
  $('hand').innerHTML =
    settings()
      .cards.map((item, i) => {
        const skill = pool.book.get(item.design.Basis);
        return `<div class="card ${slot === i ? 'selected' : ''}"><button class="choose" data-slot="${i}">${image(skill)}<strong>${skill.name}</strong><small>${info(item)}</small></button><button data-pin="${i}" class="${item.locked ? 'locked' : 'free'}" title="随机时保留这招的全部配置">${item.locked ? '已锁' : '锁定'}</button></div>`;
      })
      .join('') +
    (settings().cards.length < 6 ? '<button class="minor" data-action="add">＋ 添加主术</button>' : '');
  let html = '';
  if (tab === 'forms') {
    const forms = { native: '原式' };
    if (main.group) forms.swarm = '变阵';
    for (const layout of main.layout) if (cadences[layout.kind]) forms[layout.kind] = cadences[layout.kind];
    const currentForm = s
      ? 'swarm'
      : main.layout.find((item) => item.value.Layout === d.Cadence?.Layout)?.kind || 'native';
    html = `<div class="row"><button data-action="choose" class="grow">${image(main)}${main.name}　▾</button>${makeButton('reroll', '换编排', '保留主术并重新组合')}${makeButton('remove', '移除')}</div>`;
    html +=
      '<div class="grid">' +
      select('境界', 'realm', side === 'left' && draft.company?.includes('dharma') ? { 4: '化神' } : { 2: '金丹', 3: '元婴', 4: '化神' }, settings().realm) +
      select('投送', 'form', forms, currentForm);
    if (s) {
      html += select('起势', 'From', layouts, s.From) + select('离阵', 'To', layouts, s.To);
      html +=
        integer('凝聚间隔 / 毫秒', 'Beat', 50, 600, s.Beat) +
        integer('蓄势窗口 / 毫秒', 'Window', s.Beat, Math.min(3600, s.Beat * (maxGroups(main) - 1)), s.Window);
      html +=
        integer(main.count > 1 ? '每批放行 / 组' : '每批放行 / 份', 'Wave', 1, slots(s), Math.min(s.Wave, slots(s))) +
        integer('批间隔 / 毫秒', 'Spacing', 0, 1000, s.Spacing);
      html +=
        integer('阵势半径 / ¼ 格', 'Extent', 4, 40, s.Extent);
    }
    if (s || d.Cadence || d.Affixes.length || d.Stages?.length)
      html += integer('试验倍率 / %', 'size', 50, 300, card.size);
    html += '</div>';
    html += `<p class="hint">${scaleParts[main.extent] || '法体'}　${d.Affixes.map(k => scaleNames[k]).filter(Boolean).join(' · ') || '随境界成长'}　${s ? '额外投入按组分摊' : ''}</p>`;
    html += s
      ? `<p class="hint"><b>${spellCount(card)} 份</b>　${d.Companions ? slots(s) + ' 组' : waveSummary(main, s)}　半径 ${s.Extent / 4} 格　${s.Distribute ? '分敌' : '集火'}</p>`
      : `<p class="hint">${elements[main.element]}系　射程 ${main.range} 格　${main.formationRole || ''}　${main.close ? '实际贴身接触后产生余劲' : main.group ? '选择变阵可以改变数量、尺寸和轨迹' : '按原有法体提供兼容的编排'}</p>`;
  } else if (tab === 'links') {
    const openings = { '': '本体' };
    const chosenSource = d.Affixes.find(k => sources[k]);
    for (const id of pool.sourcesFor(main).filter(key => (!hosts[key] || side === 'left') && (d.Companions || []).every(id => pool.book.get(id).traits.includes(key))))
      if (![6, 10].includes(d.Cadence?.Layout) && (!d.Cadence || !d.Affixes.length || chosenSource)) openings[id] = sources[id];
    html =
      '<div class="grid">' + select('施法源', 'source', openings, d.Affixes.find((k) => sources[k]) || '');
    if (s && main.join) {
      const members = d.Companions ?? [];
      if ((main.guide || members.some(id => pool.book.get(id).guide)) && !s.Path.includes(3)) {
        html += select('阵内协同', 'Bond', { 0: '各自出击', 1: '并锋', 2: '游龙', 3: '合围', 4: '旋阵' }, s.Bond ?? 0);
        html += integer('归阵再发 / 轮', 'Returns', 0, 3, s.Returns ?? 0);
      }
      for (let i = 0; i < Math.min(7, slots(s) - 1, members.length + 1); i++) {
        const choices = pool.all.filter((v) => v.id !== main.id && v.join &&
          (v.id === members[i] || !members.includes(v.id)) &&
          d.Affixes.every((key) => !(sources[key] || scaleNames[key]) || v.traits.includes(key)));
        html += select(`同阵法体 ${i + 1}`, `member:${i}`,
          { '': '无', ...Object.fromEntries(choices.map((v) => [v.id, title(v.id)])) }, members[i] || '');
      }
      if (members.length) {
        const labels = { intercept_before_release: '待发拦截', pierce_on_damage: '实伤穿行', conduct_through_water: '沿水传导' };
        [d.Basis, ...members].forEach((id, i) => {
          const entry = pool.book.get(id);
          const traits = Object.fromEntries((entry.formationTraits || []).filter(t => labels[t]).map(t => [t, labels[t]]));
          html += integer(`${title(id)} · 份额`, `weight:${i}`, 1, 96, d.Weights?.[i] ?? 1);
          html += select(`${entry.count} 发 · ${entry.range} 格`, `local:${i}`, { '': '沿用整阵', ...traits }, d.MemberTraits?.[i] ?? '');
        });
      }
    }
    if (s && routable(main)) {
      const routes = Object.fromEntries(Object.entries(paths).filter(([k]) => !(s.Bond || s.Returns) || !k.includes('3')));
      html += select('飞行轨迹', 'route', routes, s.Path.join(','));
    }
    if (s && main.groupMode === 'NativeFlight')
      html += '<p class="hint">离阵后沿用原术运动</p>';
    if (s)
      html +=
        integer('换阵 / 毫秒', 'Shift', 240, 2200, s.Shift) +
        select('选敌', 'Distribute', { 1: '分敌', 0: '集火' }, +s.Distribute);
    const traits = main.traits.filter(
      (k) =>
        (s || k !== 'intercept_before_release') &&
        (!scaleNames[k] || (d.Companions || []).every(id => pool.book.get(id).traits.includes(k))) &&
        (['intercept_before_release', 'pierce_on_damage', 'conduct_through_water'].includes(k) || scaleNames[k]) &&
        (k !== 'scale_divide' || !(s?.Bond || s?.Returns || s?.Path.includes(3))),
    );
    if (traits.length && !(d.Cadence && chosenSource)) {
      const titles = {
        intercept_before_release: '待发拦截',
        pierce_on_damage: '实伤穿行',
        conduct_through_water: '沿水传导',
        ...scaleNames,
      };
      html += select(
        '附加词条',
        'trait',
        { '': '无', ...Object.fromEntries(traits.map((k) => [k, titles[k]])) },
        d.Affixes.find((k) => traits.includes(k)) || '',
      );
    }
    html += '</div><h3>真实结果接续</h3>';
    const hooks = Object.fromEntries(pool.triggers(main, d.Companions).map((k) => [k, events[k]]));
    const exclusive = d.Stages?.some((stage) => pool.book.get(stage.Spell).motion);
    for (const [i, stage] of (d.Stages || []).entries()) {
      html += `<div class="branch"><div class="row"><button data-action="child:${i}" class="grow">${image(pool.book.get(stage.Spell))}${title(stage.Spell)}　▾</button>${makeButton('cut:' + i, '移除')}</div>`;
      html +=
        '<div class="grid">' +
        select('触发条件', `On:${i}`, hooks, stage.On) +
        (d.Companions ? select('触发成员', `Member:${i}`, { '-1': '整阵',
          ...Object.fromEntries([d.Basis, ...d.Companions].flatMap((id, k) =>
            pool.triggers(pool.book.get(id)).includes(stage.On) ? [[k, title(id)]] : [])) }, stage.Member ?? -1) : '') +
        (s && ['Damage', 'Arrived', 'Ground'].includes(stage.On) && pool.book.get(stage.Spell).gatherTarget
          ? select('触点汇聚', `Gather:${i}`, { 0: '逐次接续', ...Object.fromEntries(Array.from({ length: slots(s) - 1 }, (_, j) => [j + 2, `至少 ${j + 2} 份`])) }, stage.Gather || 0) : '') +
        integer('最多响应 / 次', `Limit:${i}`, 1, exclusive || stage.Gather ? 1 : 8, stage.Limit) +
        integer('延迟 / 毫秒', `Delay:${i}`, 0, 2000, stage.Delay) +
        integer('每次追加 / 份', `Repeat:${i}`, 1, exclusive || stage.Gather ? 1 : 4, stage.Repeat ?? 1) +
        '</div></div>';
    }
    if (exclusive) html += '<p class="hint">这门后招需要独占运动，只能接一次。</p>';
    if (!exclusive && (d.Stages?.length ?? 0) < 3 && Object.keys(hooks).length)
      html += makeButton('append', '＋ 添加接续');
    html += '<p class="hint">各后招分别等主术产生对应结果，触发时仍要满足目标和灵力条件。</p>';
  } else {
    html =
      '<div class="grid">' +
      select(
        '战场',
        'opponents',
        { 1: '双人对决', 3: '三面围攻', 10: '一敌十', 100: '一敌百' },
        draft.opponents,
      ) +
      select('环境', 'landscape', landscapes, draft.landscape ?? 0) +
      select('世界影响', 'impact', impacts, draft.impact ?? 1) +
      integer('时长 / 秒', 'seconds', 5, 30, draft.seconds) +
      integer('初始间距 / 格', 'distance', 2, 14, draft.distance) +
      integer('镜头视野', 'zoom', 5, 15, draft.zoom) +
      '</div>';
    html += '<h3>我方协战</h3><div class="grid">' + Object.entries(companyNames).map(([key, name]) =>
      select(name, `company:${key}`, { 0: '不带', 1: '参战' }, +(draft.company || []).includes(key))).join('') + '</div>';
    if (draft.company?.includes('dharma')) html += '<p class="hint">战斗法相使用化神修士的真实元神八层节点。</p>';
    html += `<h3>${side === 'left' ? '我方' : '对手'}身法</h3><div class="steps">${pool.step.map((v) => `<button data-step="${v.id}" class="${settings().steps.includes(v.id) ? 'active' : ''}">${v.name}</button>`).join('')}</div><p class="hint">${draft.opponents >= 10 ? '对面为持械士兵。' : draft.opponents === 3 ? '三名对手共用对手侧配置。' : ''}镜头数值越大，可见范围越广。</p>`;
  }
  $('editor').innerHTML = html;
  $('switch').textContent = drawing ? '看实录' : '看阵位';
}
function changed(message = '已修改待演配置，开战后生成新录像。') {
  schedules = new WeakMap();
  dirty = true;
  note(message);
  editor();
  showBoard(true);
}
function pickSpell(list, choose) {
  $('dialogTitle').textContent = '选取法术';
  $('dialogBody').innerHTML =
    `<input id="search" type="search" placeholder="输入法术名、元素或编号" autocomplete="off"><div id="filters" class="switcher"></div><div id="picks"></div>`;
  const filter = {
    全部: () => true,
    变阵: (s) => s.group,
    近身: (s) => s.close,
    攻伐: (s) => s.role === 'Attack',
    控制: (s) => s.role === 'Control',
    防护: (s) => s.role === 'Guard' || s.role === 'Support',
  };
  let choice = '全部';
  function draw() {
    const text = $('search').value.trim().toLowerCase();
    $('filters').innerHTML = Object.keys(filter)
      .map((key) => `<button class="${choice === key ? 'active' : ''}">${key}</button>`)
      .join('');
    const items = list.filter(
      (v) => filter[choice](v) && (v.name + v.id + elements[v.element]).toLowerCase().includes(text),
    );
    $('picks').innerHTML =
      items
        .map(
          (v) =>
            `<button data-id="${v.id}">${image(v)}${v.name}<small>${elements[v.element]}</small></button>`,
        )
        .join('') || '没有符合条件的术式';
  }
  $('search').oninput = draw;
  $('filters').onclick = (e) => {
    if (e.target.tagName === 'BUTTON') {
      choice = e.target.textContent;
      draw();
    }
  };
  $('picks').onclick = (e) => {
    const id = e.target.closest('button')?.dataset.id;
    if (id) {
      $('dialog').close();
      choose(pool.book.get(id));
      changed();
    }
  };
  draw();
  $('dialog').showModal();
  $('search').focus();
}
function addCard(s) {
  settings().cards.push(rollCard(pool, s, settings().realm, random(newSeed())));
  slot = settings().cards.length - 1;
  tab = 'forms';
}
function nextOptions(main, on, index) {
  const stages = active().design.Stages || [];
  const current = stages[index];
  const canMove =
    (!current && !stages.length) ||
    (current && stages.length === 1 && current.Limit === 1 && (current.Repeat ?? 1) === 1);
  return pool.nextFor(main, on).filter((v) => !v.motion || canMove);
}
function action(key) {
  const card = active(),
    d = card.design,
    main = spell();
  const [button, num] = key.split(':');
  if (button === 'choose')
    return pickSpell(
      pool.combat,
      (v) => (settings().cards[slot] = rollCard(pool, v, settings().realm, random(newSeed()))),
    );
  if (button === 'add') return pickSpell(pool.combat, addCard);
  if (button === 'child')
    return pickSpell(nextOptions(main, d.Stages[num].On, num), (v) => {
      d.Stages[num].Spell = v.id;
      if (!v.gatherTarget) delete d.Stages[num].Gather;
    });
  if (button === 'append') {
    const hooks = pool.triggers(main, d.Companions);
    const On = hooks.find((k) => !(d.Stages || []).some((b) => b.On === k)) || hooks[0];
    return pickSpell(nextOptions(main, On), (v) =>
      (d.Stages ??= []).push({ Spell: v.id, On, Delay: 120, Limit: 1 }),
    );
  }
  if (button === 'cut') {
    d.Stages.splice(+num, 1);
    if (!d.Stages.length) delete d.Stages;
  } else if (button === 'remove') {
    if (settings().cards.length === 1) return note('至少保留一门主术。');
    settings().cards.splice(slot, 1);
    slot = 0;
  } else if (button === 'reroll') {
    settings().cards[slot] = rollCard(pool, main, settings().realm, random(newSeed()));
  }
  changed();
}
document.querySelector('aside').addEventListener('click', (e) => {
  const b = e.target.closest('button');
  if (!b || !draft) return;
  const k = b.dataset;
  if (k.side) {
    side = k.side;
    slot = 0;
  } else if (k.tab) tab = k.tab;
  else if (k.slot != null) {
    slot = +k.slot;
    if (tab === 'scene') tab = 'forms';
    showBoard(true);
  } else if (k.pin != null) {
    const card = settings().cards[+k.pin];
    card.locked = !card.locked;
    note(card.locked ? '随机和切换境界时会保留此招。' : '已解除锁定。');
  } else if (k.action) return action(k.action);
  else return;
  editor();
});
$('editor').onchange = (e) => {
  const input = e.target;
  if (!input.dataset.key) return;
  if (!input.checkValidity() || (!input.value && input.type === 'number')) {
    input.reportValidity();
    editor();
    return;
  }
  const [key, num] = input.dataset.key.split(':'),
    value = input.value;
  const card = active(),
    d = card.design,
    s = d.Swarm;
  if (key === 'company') {
    if (!+value && draft.left.cards.some(card => card.design.Affixes.some(k => hosts[k] === num))) {
      editor();
      return note(`已有术式借用${companyNames[num]}，请先更换施法源。`);
    }
    draft.company = (draft.company || []).filter(k => k !== num);
    if (+value) draft.company.push(num);
    if (+value && num === 'dharma') draft.left.realm = 4;
  } else if (key === 'weight' || key === 'local') {
    const values = key === 'weight' ? (d.Weights ??= Array(d.Companions.length + 1).fill(1)) :
      (d.MemberTraits ??= Array(d.Companions.length + 1).fill(''));
    values[+num] = key === 'weight' ? Math.max(1, Math.min(96, Math.round(+value))) : value;
  } else if (key === 'member') {
    const members = (d.Companions ??= []);
    if (value) members[+num] = value;
    else members.splice(+num, 1);
    if (!members.length) delete d.Companions;
    for (const [field, standard] of [['Weights', 1], ['MemberTraits', '']]) {
      if (!d[field]) continue;
      if (!members.length) delete d[field];
      else if (value) d[field][+num + 1] = standard;
      else d[field].splice(+num + 1, 1);
    }
    if (!spell().guide && !members.some(id => pool.book.get(id).guide)) {
      delete s.Bond;
      delete s.Returns;
    }
    d.Stages = d.Stages?.filter(stage => {
      if (stage.Member === +num + 1) return value && pool.triggers(pool.book.get(value)).includes(stage.On);
      if (!value && stage.Member > +num + 1) stage.Member--;
      return pool.triggers(spell(), members).includes(stage.On);
    });
    if (!d.Stages?.length) delete d.Stages;
  } else if (num != null) {
    const stage = d.Stages[num];
    stage[key] = key === 'On' ? value : +value;
    if (key === 'Gather' && +value) stage.Repeat = stage.Limit = 1;
    if (key === 'On') {
      delete stage.Gather;
      delete stage.Member;
      const list = nextOptions(spell(), value, num);
      if (!list.length) {
        stage.On = input.querySelector('option[selected]').value;
        editor();
        return note('当前触发方式需要独占运动，请先移除其他分支。');
      }
      if (!list.some((v) => v.id === stage.Spell)) stage.Spell = list[0].id;
    }
    if (key === 'Repeat') stage.Interval = 180;
  } else if (key === 'realm') setRealm(settings(), +value, pool.book);
  else if (key === 'form') {
    delete d.Cadence;
    delete d.Swarm;
    delete d.Companions;
    delete d.Weights;
    delete d.MemberTraits;
    for (const stage of d.Stages || []) delete stage.Member;
    card.size = 100;
    d.Affixes = [];
    if (value === 'swarm') {
      d.Swarm = swarmFor(spell(), settings().realm, random(newSeed()));
    } else if (value !== 'native') d.Cadence = spell().layout.find((item) => item.kind === value).value;
  } else if (key === 'size') card.size = +value;
  else if (key === 'route') s.Path = value.split(',').filter(Boolean).map(Number);
  else if (key === 'source' || key === 'trait') {
    d.Affixes = d.Affixes.filter((id) => Boolean(sources[id]) !== (key === 'source'));
    if (value) d.Affixes.push(value);
    if (hosts[value] === 'dharma') draft.left.realm = 4;
    if (hosts[value] && !(draft.company ??= []).includes(hosts[value])) draft.company.push(hosts[value]);
    d.Affixes.sort();
  } else if (['zoom', 'opponents', 'distance', 'seconds', 'landscape', 'impact'].includes(key)) {
    draft[key] = +value;
    if (draft.opponents >= 10) {
      side = 'left';
      slot = 0;
    }
  } else if (s) {
    const together = s.Wave >= slots(s);
    s[key] = key === 'Distribute' ? Boolean(+value) : +value;
    s.Window = Math.min(3600, (maxGroups(spell()) - 1) * s.Beat, Math.max(s.Beat, s.Window));
    s.Window = Math.max(s.Window, s.Beat * (d.Companions?.length || 0));
    if (key !== 'Wave') s.Wave = together ? slots(s) : Math.min(slots(s), s.Wave);
    s.Spacing = Math.min(s.Spacing, Math.floor((6000 - lastDelay(spell())) / Math.max(1, Math.floor((slots(s) - 1) / s.Wave))));
  }
  if (!d.Swarm && !d.Cadence && !d.Affixes.length && !d.Stages?.length) card.size = 100;
  if (d.Swarm?.Bond || d.Swarm?.Returns || d.Swarm?.Path.includes(3))
    d.Affixes = d.Affixes.filter(k => k !== 'scale_divide');
  for (const stage of d.Stages || []) {
    if (!d.Swarm || !pool.book.get(stage.Spell)?.gatherTarget) delete stage.Gather;
    else if (stage.Gather) stage.Gather = Math.min(stage.Gather, slots(d.Swarm));
  }
  changed();
};
// 这里仅投影阵位和分批离阵。实机中的跟踪、碰撞、人物伤害只从录像读取。
function point(layout, i, n, t) {
  const k = (i + 0.5) / n,
    side = ((i % 2 ? 1 : -1) * (Math.floor(i / 2) + 0.5)) / Math.ceil(n / 2);
  const ring = layout === 0 || layout === 5,
    angle = (ring ? k * 2 * Math.PI : i * 2.399963) + t * (ring ? 0.63 : 1);
  const x = Math.cos(angle),
    y = Math.sin(angle),
    r = Math.sqrt(k),
    columns = Math.ceil(Math.sqrt(n));
  switch (layout) {
    case 1:
      return [side, -0.25 - Math.abs(side) * 0.6, Math.abs(side) * 0.7];
    case 2:
      return [x * r, y * r, k * 0.6];
    case 3:
      return [x * r, y * r, Math.sqrt(1 - k)];
    case 4:
      return [
        (((i % columns) + 0.5) * 2) / columns - 1,
        ((Math.floor(i / columns) + 0.5) * 2) / columns - 1,
        0.2,
      ];
    case 5:
      return [x, -0.45 + y * 0.35, 0.63 + 0.58 * y];
    case 6:
      return [k * x, k * y, k];
    case 7:
      return [Math.cos(k * Math.PI), -Math.sin(k * Math.PI), 0.25];
    default:
      return [x, y, 0.12];
  }
}
const ctx = board.getContext('2d');
const previewIcons = new Map();
let previewStart = 0;
function showBoard(on) {
  if (!draft) return;
  drawing = on || !current;
  video.hidden = drawing;
  board.hidden = !drawing;
  document.querySelector('.controls').hidden = drawing;
  document.querySelector('.subtitles').hidden = drawing;
  $('switch').hidden = !current;
  $('switch').textContent = drawing ? '看实录' : '看阵位';
  if (drawing) {
    $('contactLayer').hidden = true;
    video.pause();
    previewStart = performance.now();
  } else {
    $('caption').textContent =
      `${heroRealm(current.config)} · ${landscapes[current.config.landscape ?? 0]} · ${impacts[current.config.impact ?? 1]}${current.environment ? `　改地 ${current.environment.Broken} 次 · 修复 ${current.environment.Repaired} 格` : '　实机回放'}`;
    video.play().catch(() => {});
  }
}
function paint(now) {
  requestAnimationFrame(paint);
  if (!drawing || !draft || document.hidden) return;
  const card = active(),
    d = card.design,
    s = d.Swarm,
    skill = spell(),
    n = spellCount(card);
  const shots = s ? schedule(d) : [];
  const release = s ? prepareTime(skill, d) / 1000 : 0.75;
  const duration = s ? release + shots[n - 1].time / 1000 + 1.5 + (s.Returns || 0) * 1.52 : 2.4;
  const t = ((now - previewStart) / 1000) % duration;

  const w = board.width,
    h = board.height;
  $('caption').textContent = '待演 · 阵位示意';
  ctx.fillStyle = '#0b1c22';
  ctx.fillRect(0, 0, w, h);
  const unit = s ? Math.min(33, 130 / (s.Extent / 4)) : 28;
  const cx = 315,
    cy = 244;
  ctx.strokeStyle = '#243a3e';
  ctx.lineWidth = 1;
  ctx.beginPath();
  for (let i = -18; i < 24; i++) {
    ctx.moveTo(cx + i * unit, 0);
    ctx.lineTo(cx + i * unit, h);
    ctx.moveTo(0, cy + i * unit * 0.73);
    ctx.lineTo(w, cy + i * unit * 0.73);
  }
  ctx.stroke();
  const color = side === 'left' ? '#80e9cc' : '#ffbe87';
  function mark(x, y, shade) {
    ctx.strokeStyle = shade;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(x - 11, y);
    ctx.lineTo(x, y - 11);
    ctx.lineTo(x + 11, y);
    ctx.lineTo(x, y + 11);
    ctx.closePath();
    ctx.stroke();
  }
  mark(cx, cy, color);
  mark(671, cy, '#ffaf80');
  const roster = [d.Basis, ...(d.Companions || [])].map((id) => {
    let img = previewIcons.get(id);
    if (!img) {
      img = new Image();
      img.src = state.icons[pool.book.get(id).icon] || state.icons['artifact_atoms/star_silver'];
      previewIcons.set(id, img);
    }
    return img;
  });
  ctx.imageSmoothingEnabled = false;
  const smooth = Math.min(1, Math.max(0, (t - 0.15) / (release - 0.15)));
  const mix = smooth * smooth * (3 - 2 * smooth);
  for (let i = 0; i < n; i++) {
    const member = shots[i]?.member || skill;
    const surface = member.delivery === 'Surface';
    const ground = !flying(member) && !surface;
    const returns = member.guide ? s?.Returns || 0 : 0;
    const bond = member.guide ? s?.Bond : 0;
    const a = s ? point(s.From, i, n, t) : [0, 0, 0];
    const b = s ? point(s.To, i, n, t) : a;
    const [x, y, z] = a.map((v, k) => v + (b[k] - v) * mix);
    const scale = s ? (unit * s.Extent) / 4 : 0;
    let px = (ground ? 550 : cx) + y * scale,
      py = cy - x * scale * 0.73 - (ground ? 0 : z * scale * 0.69);
    if (surface) { px = cx; py = cy + y * scale * .48; }
    const elapsed = t - release - (s ? shots[i].time / 1000 : 0);
    const cycle = Math.min(returns, Math.max(0, Math.floor(elapsed / 1.52)));
    const age = elapsed - cycle * 1.52;
    if (!s) {
      px = cx + 64;
      py = cy + (i - (n - 1) / 2) * Math.min(36, 282 / n);
    }
    if (age > 0 && !ground) {
      const u = Math.min(1, age / 0.87),
        path = routable(member) ? s?.Path || [] : [];
      const returnTrip = path.includes(3);
      const regroup = cycle < returns && age > .87;
      const f = regroup ? 1 - (age - .87) / .65 : returnTrip ? 1 - Math.abs(2 * u - 1) : u;
      const dx = 671 - px,
        dy = cy - py;
      ctx.beginPath();
      ctx.moveTo(px, py);
      for (let j = 1; j <= 14; j++) {
        let at = (f * j) / 14;
        if (bond === 2 && !regroup)
          at -= .23 * (i % s.Wave) / Math.max(1, s.Wave - 1) * Math.sin(Math.PI * at);
        let swing = 0;
        if (path.includes(1)) swing += Math.sin(Math.PI * at) * (i % 2 === 0 ? 65 : -65);
        if (path.includes(2)) swing -= Math.sin(at * Math.PI) * 80;
        const wave = Math.sin(at * Math.PI);
        const turn = (i + .5) * 2 * Math.PI / n;
        let x = px + dx * at, y = py + dy * at + swing;
        if (regroup) y += (i % 2 ? 70 : -70) * wave;
        else if (bond === 4) {
          const angle = turn + at * Math.PI * 2;
          const radius = scale * Math.min(1, at / .36, (1 - at) / .24);
          x = px + dx * Math.min(1, at / .36) + Math.cos(angle) * radius;
          y = py + dy * Math.min(1, at / .36) + Math.sin(angle) * radius * .73;
        } else if (bond === 3) {
          x += scale * wave * (Math.cos(turn) + at);
          y += scale * wave * Math.sin(turn) * .73;
        } else if (bond) {
          const merge = Math.min(1, at / .42);
          x += (cx - px) * (1 - at) * merge;
          y += ((cy - py) * (1 - at) - 34 * wave) * merge;
          if (bond === 2) y -= wave * Math.sin(2 * Math.PI * at) * scale * .68;
        }
        ctx.lineTo(x, y);
        if (j === 14) { px = x; py = y; }
      }
      ctx.strokeStyle = color + '55';
      ctx.stroke();
    }
    ctx.globalAlpha = age > 0 && cycle === returns ? Math.max(0, 1 - Math.max(age - 0.64, 0) * 3) : 0.88;
    let size = Math.round(((s ? 18 : 32) * card.size) / 100);
    const img = roster[shots[i]?.kind ?? 0];
    if (img.naturalWidth)
      ctx.drawImage(img, Math.round(px - size / 2), Math.round(py - size / 2), size, size);
    ctx.globalAlpha = 1;
  }
  ctx.fillStyle = '#f5d79b';
  ctx.font = 'bold 23px serif';
  ctx.fillText(`${skill.name}　${info(card)}`, 28, h - 53);
  ctx.fillStyle = '#aac5bd';
  ctx.font = '16px sans-serif';
  ctx.fillText(
    s
      ? `每批 ${Math.min(s.Wave, slots(s))} 组　${routable(skill) ? paths[s.Path.join(',')] : '原术'}　·　实际施放与命中请看实机回放`
      : '当前为原有术式，实际形态请看实机回放',
    28,
    h - 21,
  );
}
requestAnimationFrame(paint);
function renderShelf() {
  $('historyCount').textContent = `${rows.length} 场`;
  $('shelf').innerHTML = rows
    .map((row, i) => {
      const c = row.config;
      return `<button data-replay="${i}" class="cover ${current?.id === row.id ? 'current' : ''}"><img loading="lazy" src="${row.id}/cover.jpg" alt=""><em>${row.duration.toFixed(1)}s</em><b>${handTitle(c)}</b><small>${heroRealm(c)} · ${modeName(c.opponents)} · ${landscapes[c.landscape ?? 0]} · ${impacts[c.impact ?? 1]} · ${c.seed}</small></button>`;
    })
    .join('');
}
function loadDraft(cfg) {
  $('focus').value = 'mixed';
  draft = structuredClone(cfg);
  slot = 0;
  side = 'left';
  tab = 'forms';
  dirty = false;
  editor();
}
const contactLabels = { actor: '触人', obstacle: '碰壁', ground: '触地', blocked: '受挡',
  intercepted: '拦截', reflected: '反射', arrived: '到达' };
const effectLabels = { damage: '扣血', healed: '回血', statusapplied: '施加状态',
  statuscleared: '解除状态', interrupted: '中断' };
function eventName(event) {
  const kind = contactLabels[event.kind] || effectLabels[event.kind];
  if (kind) {
    const amount = event.amount > 0 && ['damage','healed','intercepted','blocked'].includes(event.kind)
      ? ` ${Number(event.amount.toFixed(2))}` : '';
    return `${event.left ? '我' : '敌'} · ${title(event.spell)} · ${kind}${amount}`;
  }
  const card = current.config.left.cards[event.slot];
  const swarm = card?.design.Swarm;
  const label = title(event.spell);
  if (event.kind === 'follow') return `↳ ${label}`;
  return swarm ? `${label} · ${layouts[swarm.To]} ${spellCount(card)}` : label;
}
// 录像按游戏秒重采样，诊断也沿用游戏秒。相机与触点都取当时的原版投影。
let traceFrame;
function firstAt(items, time) {
  let start = 0, end = items.length;
  while (start < end) {
    const middle = (start + end) >>> 1;
    if (items[middle].t < time) start = middle + 1;
    else end = middle;
  }
  return start;
}
function drawContacts() {
  cancelAnimationFrame(traceFrame);
  const layer = $('contactLayer');
  const sample = current?.performance;
  const showPath = $('traceEnabled').checked;
  const showFront = $('frontEnabled').checked && sample?.fronts?.length;
  layer.hidden = drawing || !(showPath || showFront) || !sample?.views?.length || !video.videoWidth;
  if (layer.hidden) return;
  const time = video.currentTime;
  const right = firstAt(sample.views, time);
  const prior = sample.views[right - 1];
  const next = sample.views[right];
  const view = !next || (prior && time - prior.t <= next.t - time) ? prior : next;
  if (layer.width !== video.videoWidth || layer.height !== video.videoHeight) {
    layer.width = video.videoWidth;
    layer.height = video.videoHeight;
  }
  const ctx = layer.getContext('2d');
  ctx.clearRect(0, 0, layer.width, layer.height);
  const scale = layer.height / (2 * view.size);
  const horizontal = view.aspect > 0 ? layer.width / (2 * view.size * view.aspect) : scale;
  const x = world => layer.width * 0.5 + (world - view.x) * horizontal;
  const y = world => layer.height * 0.5 - (world - view.y) * scale;
  ctx.lineWidth = Math.max(2, layer.height / 360);
  if (showFront) {
    const windows = sample.fronts;
    const size = Math.max(12, Math.round(layer.height / 44));
    ctx.save();
    ctx.font = `${size}px monospace`;
    const occupied = new Set();
    for (let i = firstAt(windows, time + .015) - 1; i >= 0 && windows[i].t >= time - .065; i--) {
      const { t, until, tasks, box } = windows[i];
      const left = x(box[0]), top = y(box[3]);
      const slot = `${Math.round(left / size)}-${Math.round(top / size)}`;
      if (occupied.has(slot)) continue;
      occupied.add(slot);
      const label = `${tasks} 项 · ${((until - t) * 1000).toFixed(2)} ms`;
      ctx.strokeStyle = until === t ? '#ffd386' : '#abe9ff';
      ctx.strokeRect(left, top, x(box[2]) - left, y(box[1]) - top);
      ctx.fillStyle = 'rgba(13, 28, 35, .88)';
      ctx.fillRect(left, top - size - 6, ctx.measureText(label).width + 8, size + 6);
      ctx.fillStyle = ctx.strokeStyle;
      ctx.fillText(label, left + 4, top - 5);
    }
    ctx.restore();
  }
  const paths = showPath ? sample.paths ?? [] : [];
  for (let i = firstAt(paths, time - 0.08); i < paths.length; i++) {
    const path = paths[i];
    if (path.t > time + 0.02) break;
    if (path.t + path.actual < time - 0.06) continue;
    const a = path.axis;
    ctx.strokeStyle = path.actual < path.step ? '#ff9944' : '#6bf6ec';
    ctx.beginPath();
    ctx.moveTo(x(a[0]), y(a[1]));
    ctx.lineTo(x(a[4]), y(a[5]));
    ctx.lineTo(x(a[6]), y(a[7]));
    ctx.lineTo(x(a[2]), y(a[3]));
    ctx.stroke();
    if (!path.mesh && path.radius > 0) {
      ctx.beginPath();
      ctx.ellipse(x(a[4]), y(a[5]), path.radius * horizontal, path.radius * scale, 0, 0, Math.PI * 2);
      ctx.stroke();
    }
  }
  for (const group of [sample.contacts, sample.touches ?? []]) {
    for (let i = firstAt(group, time - 0.24); i < group.length; i++) {
      const hit = group[i];
      if (hit.t > time + 0.02) break;
      ctx.beginPath();
      ctx.arc(x(hit.x), y(hit.y + hit.z), 6, 0, Math.PI * 2);
      ctx.fillStyle = '#ffdc75';
      ctx.fill();
      ctx.strokeStyle = '#3c2118';
      ctx.stroke();
    }
  }
  if (!video.paused) traceFrame = requestAnimationFrame(drawContacts);
}
$('traceEnabled').onchange = drawContacts;
$('frontEnabled').onchange = drawContacts;
for (const event of ['seeked', 'loadeddata', 'play', 'pause']) video.addEventListener(event, drawContacts);

function showMeasurements(sample) {
  $('traceOption').hidden = !sample?.views?.length;
  $('frontOption').hidden = !(sample?.views?.length && sample?.fronts?.length);
  $('contactLayer').hidden = true;
  cancelAnimationFrame(traceFrame);
  $('measurements').hidden = !sample;
  $('impacts').replaceChildren();
  if (!sample) return;
  const timings = [['sweep.mesh', '网格求交'], ['spell.advance', '法术推进'], ['spell.present', '法术绘制'],
    ['actors.capture', '采集人物'], ['predict', '预测'], ['find.contact', '查询接触'],
    ['predict.restore', '恢复前态'], ['resolve.contact', '结算接触']]
    .filter(([key]) => key in sample.stages)
    .map(([key, label]) => `${label} ${sample.stages[key]} ms/帧`);
  $('captureTimes').textContent = [
    `含录制开销 · ${sample.frames} 帧`, `P95 ${sample.p95} ms`, `超过 33.3 ms 共 ${sample.slow} 帧`,
    `GC ${sample.collections} 次`, ...timings,
  ].join('　');
  const list = $('impacts');
  const counts = sample.counts ?? {};
  const work = [
    ['front.ahead', '预测至较晚时点的组次'], ['front.reused', '复用同刻接触'], ['front.invalidate', '重查接触'],
    ['front.condition', '独立采样持续条件'], ['motion.split', '拐角细分'], ['motion.accepted', '沿用批量移动'],
    ['island.blocks', '多项接触批次'], ['island.groups', '独立求交组次'],
    ['island.separate', '可分组的扫掠'], ['island.retained', '复用求交'],
    ['island.seek', '独立定位'], ['island.quiet', '跨过空档'], ['island.covered', '沿用独立时间段'],
    ['prediction.casts', '参与预测'], ['prediction.clocks', '直接求姿态'],
    ['prediction.rewound', '局部回退'], ['prediction.reused', '复用末态'],
    ['prediction.restored', '完整恢复'], ['contact.candidates', '人物候选'],
    ['contact.sweeps', '几何扫掠'], ['contact.parallel', '并行分组'],
  ].filter(([key]) => counts[key] > 0).map(([key, label]) => `${label} ${counts[key].toLocaleString()} 次`);
  if (sample.frontStride > 1) work.push(`每 ${sample.frontStride} 组显示一组预测范围`);
  if (sample.pathStride > 1) work.push(`轴迹每 ${sample.pathStride} 条显示一条，接触和实伤完整记录`);
  $('workCounts').hidden = !work.length;
  $('workCounts').textContent = work.join('　');
  const events = [...sample.contacts, ...(sample.touches ?? [])].sort((a, b) => a.t - b.t);
  if (!events.length) list.textContent = '本场未记录到实伤或战技接触。';
  let index = 0;
  function append() {
    const end = Math.min(index + 32, events.length);
    for (; index < end; index++) {
      const hit = events[index];
      const jump = document.createElement('button');
      const outcome = hit.loss != null ? `−${hit.loss}` : (hit.force ? '接触并受力' : '接触');
      jump.textContent = `${hit.t.toFixed(2)}s　${outcome}　(${hit.x.toFixed(2)}, ${hit.y.toFixed(2)})　高 ${hit.z.toFixed(2)}`;
      if (hit.ability) jump.title = `${hit.ability} · ${hit.source} → ${hit.target} · ${hit.result}`;
      jump.onclick = () => { showBoard(false); video.currentTime = Math.max(0, hit.t - 0.16); };
      list.append(jump);
    }
    if (index < events.length) {
      const more = document.createElement('button');
      more.textContent = `继续查看剩余 ${events.length - index} 笔`;
      more.onclick = () => { more.remove(); append(); };
      list.append(more);
    }
  }
  append();
}
function view(row, restore = false) {
  if (!row) return;
  current = row;
  showMeasurements(row.performance);
  {
    const compatible = [row.config.left, row.config.right].every((team) =>
      team.cards.every(
        (card) =>
          pool.book.has(card.design.Basis) &&
          (card.design.Stages || []).every((stage) => pool.book.has(stage.Spell)),
      ),
    );
    $('reuse').disabled = !compatible;
    if (compatible && restore) loadDraft(row.config);
    else if (!draft) loadDraft(generate(pool, newSeed()));
  }
  video.defaultPlaybackRate = parseFloat($('speed').value);
  video.poster = `${row.id}/cover.jpg`;
  video.src = `${row.id}/battle.mp4`;
  $('download').href = video.src;
  $('result').hidden = false;
  const pair = rows.find(
    (other) =>
      other.config.seed === row.config.seed &&
      other.config.opponents === row.config.opponents &&
      (other.config.landscape ?? 0) === (row.config.landscape ?? 0) &&
      (other.config.impact ?? 1) === (row.config.impact ?? 1) &&
      other.config.left.realm !== row.config.left.realm &&
      other.config.distance === row.config.distance &&
      JSON.stringify(other.config.right) === JSON.stringify(row.config.right) &&
      other.config.left.cards.length === row.config.left.cards.length &&
      other.config.left.cards.every((c, i) => c.design.Basis === row.config.left.cards[i].design.Basis),
  );
  $('compare').hidden = !pair;
  if (pair) {
    $('compare').textContent = `切到${realmName(pair.config.left.realm)}`;
    $('compare').onclick = () => {
      const position = video.currentTime;
      const paused = video.paused;
      view(pair, !dirty);
      video.currentTime = Math.min(position, pair.duration - 0.1);
      if (paused) video.pause();
    };
  }

  const hero = row.timeline.filter((e) => e.left);
  const count = (kind) => hero.filter((e) => e.kind === kind).length;
  $('totals').innerHTML =
    `我方 <b>${count('order')}</b> 次出招　<b>${count('released')}</b> 次释放　<b>${count('follow')}</b> 次接续受理　<b>${count('damage')}</b> 笔实伤`;
  renderTimeline();
  showBoard(false);
  renderShelf();
  note(
    $('reuse').disabled
      ? '此局含已移出目录的法术，可继续观看实录。'
      : restore
        ? ''
        : '回放已切换。点击「载入此局」可复用它的配招。',
  );
}
$('shelf').onclick = (e) => {
  const b = e.target.closest('button');
  if (b) {
    view(rows[+b.dataset.replay], !dirty);
    if ($('player').getBoundingClientRect().top < 0) $('player').scrollIntoView({ block: 'start' });
  }
};
function renderTimeline() {
  if (!current) return;
  const mode = $('traceMode').value;
  const labels = mode === 'contacts' ? contactLabels : effectLabels;
  log = current.timeline.filter((event) => mode === 'actions'
    ? event.left && (event.kind === 'order' || event.kind === 'follow')
    : Object.hasOwn(labels, event.kind));
  marker = -1;
  const band = $('timeline');
  band.replaceChildren();
  if (!log.length) band.textContent = '这段录像没有对应记录';
  for (const [i, event] of log.entries()) {
    const button = document.createElement('button');
    button.dataset.event = i;
    button.className = event.kind;
    const stamp = document.createElement('small');
    stamp.textContent = `${event.t.toFixed(3)}s`;
    button.append(stamp, eventName(event));
    if (event.point) {
      const point = event.point.map((v) => v.toFixed(2)).join('，');
      button.title = `施放 ${event.cast} · 成员 ${event.member} · 目标 ${event.target} · 坐标 (${point})`;
    }
    band.append(button);
  }
}
$('traceMode').onchange = renderTimeline;
$('timeline').onclick = (e) => {
  const b = e.target.closest('button');
  if (!b) return;
  showBoard(false);
  const stamp = log[b.dataset.event].t;
  const inspect = $('traceMode').value !== 'actions';
  if (inspect) video.pause();
  video.currentTime = Math.max(0, inspect ? stamp : stamp - 0.24);
};
$('switch').onclick = () => showBoard(!drawing);
$('reuse').onclick = () => {
  if (current) {
    loadDraft(current.config);
    note('已载入此局，可切换境界或调整单招。');
    showBoard(true);
  }
};
function stepVideo(frames) {
  if (!current || !video.duration) return;
  showBoard(false);
  video.pause();
  // 导出文件固定为每秒三十帧，各场模拟步长可以不同。
  const frame = Math.floor(video.currentTime * 30 + 0.00001) + frames;
  video.currentTime = Math.max(0, Math.min(video.duration - 0.001, frame / 30 + 0.0001));
}
$('previousFrame').onclick = () => stepVideo(-1);
$('nextFrame').onclick = () => stepVideo(1);
$('play').onclick = video.onclick = () => (video.paused ? video.play() : video.pause());
video.onplay = () => ($('play').textContent = 'Ⅱ');
video.onpause = () => ($('play').textContent = '▶');
$('speed').onchange = () => (video.playbackRate = parseFloat($('speed').value));
$('seek').oninput = () => {
  if (video.duration) video.currentTime = (+$('seek').value * video.duration) / 1000;
};
$('full').onclick = () =>
  document.fullscreenElement ? document.exitFullscreen() : $('player').requestFullscreen();
video.ontimeupdate = () => {
  if (!current || !video.duration) return;
  const t = video.currentTime;
  $('time').textContent = t.toFixed(1) + ' / ' + video.duration.toFixed(1) + 's';
  $('seek').value = (1000 * t) / video.duration;
  for (const own of [true, false]) {
    const last = current.timeline.findLast((e) => e.left === own && e.kind === 'order' && e.t <= t);
    const card = last?.slot >= 0 ? current.config[own ? 'left' : 'right'].cards[last.slot] : null;
    const sample = last && current.timeline.findLast(e => e.kind === 'scale' && e.left === own && e.spell === last.spell && e.t >= last.t && e.t <= t);
    const formation = card?.design.Swarm ? ` · ${layouts[card.design.Swarm.To]} ${spellCount(card)} 份` : '';
    const summary = formation + (sample ? ` · 实测 ${sample.amount.toFixed(2)} 倍` : '');
    $(own ? 'ours' : 'theirs').textContent =
      last && t - last.t < 1.4 ? `${own ? '我方' : '对手'}　${title(last.spell)}${summary}` : '';
  }
  const next = log.findLastIndex((e) => e.t <= t);
  if (marker === next) return;
  marker = next;
  const band = $('timeline');
  band.querySelector('.now')?.classList.remove('now');
  const focused = band.children[next];
  if (focused) {
    focused.classList.add('now');
    band.scrollLeft = focused.offsetLeft - band.offsetWidth / 2;
  }
};
function roll(seed) {
  if (!Number.isInteger(seed) || seed < 0 || seed > 2147483647)
    return note('种子应是 0 到 2147483647 之间的整数。');
  if (!draft) return;
  const mode = $('focus').value;
  draft = generate(pool, seed, draft, { mode, side, spell: spell() });
  if (mode !== 'same') slot = 0;
  tab = 'forms';
  changed('已随机生成双方配招。阵位示意可即时查看。');
}
$('roll').onclick = () => roll(newSeed());
$('repeat').onclick = () => roll($('seed').valueAsNumber);
$('seed').onchange = () => {
  if ($('seed').checkValidity() && Number.isInteger($('seed').valueAsNumber)) {
    draft.seed = $('seed').valueAsNumber;
    dirty = true;
    note('已修改开局种子。点击「按种子配招」可重新抽取招式。');
  }
};
function modal(label, content) {
  $('dialogTitle').textContent = label;
  $('dialogBody').innerHTML = content;
  $('dialog').showModal();
}
$('close').onclick = () => $('dialog').close();
$('help').onclick = () =>
  modal(
    '演武台使用说明',
    `<p>随机配招会为双方重选主术、编排和身法。锁定主术可以保留它的完整配置。选择同一主术多次，可以同时带上不同变式，由角色临场选择。</p>
<h3>比较境界</h3><p>切换金丹、元婴或化神会改变未锁定变阵的凝聚节拍、持续时间、阵势半径和法体尺寸。数量取首份加上窗口内的完整节拍。法体尺寸同步作用于使用该参数的碰撞和绘制。实测倍率取实际出手与触点。试验倍率设为 100% 时沿用正式境界和法术投入。</p>
<h3>同阵与协战</h3><p>在词条页给各类法体分配组数、局部词条和触发成员。原生多发仍按整组投入。选择移动施法源会带上对应的器身或随行者。战斗法相需要化神，投影法相沿用当前境界。</p>
<h3>回放与接续</h3><p>选择「专修选中术」后，当前一方的未锁定槽位会随机生成同一招的不同变式。切到对手侧可以为对手专修。点击下方记录可定位到我方出手或后招受理。实际释放计入同一阵的每份法体和后招。受理后仍可能被打断。身法在「战场与身法」中调整。多人围攻共用对手配招，军阵里的士兵用原有装备。</p>
<h3>保存与再演</h3><p>种子复现配招需要相同的目录、境界、槽位和锁定条件。精确保存本次编排请导出配置。实际交锋受脚点、选招和游戏分帧影响，每次可能不同。实机端保留最近 24 场。</p>
<h3>本机启动</h3><p>在项目根目录运行 <code>python3 Scripts/BattleStudio/studio.py</code>。首次启动独立游戏约需一分钟，闲置四分钟自动回收副本。<a href="${state.address}" target="_blank" rel="noopener">打开实机端 ↗</a></p>`,
  );
$('export').onclick = () => {
  if (!draft) return;
  const json = JSON.stringify(draft, null, 2);
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([json], { type: 'application/json' }));
  link.download = `演武-${draft.seed}.json`;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 10000);
};
function importPlan(cfg) {
  const within = (n, min, max) => Number.isInteger(n) && n >= min && n <= max;
  if (
    (cfg.company && (!Array.isArray(cfg.company) || cfg.company.some(k => !Object.hasOwn(companyNames, k)))) ||
    !Number.isInteger(cfg.landscape ?? 0) || !landscapes[cfg.landscape ?? 0] ||
    !Number.isInteger(cfg.impact ?? 1) || !impacts[cfg.impact ?? 1] ||
    !within(cfg.seconds, 5, 30) ||
    !within(cfg.distance, 2, 14) ||
    !within(cfg.zoom, 5, 15) ||
    !within(cfg.seed, 0, 2147483647)
  )
    throw Error();
  if (
    cfg.version !== 1 ||
    ![1, 3, 10, 100].includes(cfg.opponents) ||
    ![cfg.seed, cfg.distance, cfg.seconds, cfg.zoom].every(Number.isInteger)
  )
    throw Error();
  for (const team of [cfg.left, cfg.right]) {
    if (
      ![2, 3, 4].includes(team.realm) ||
      !Array.isArray(team.cards) ||
      !team.cards.length ||
      team.cards.length > 6 ||
      !Array.isArray(team.steps) ||
      team.steps.length > 9 ||
      team.steps.some((id) => !pool.book.get(id)?.step)
    )
      throw Error();
    for (const card of team.cards) {
      const d = card.design,
        swarm = d.Swarm,
        main = pool.book.get(d.Basis);
      if (
        (d.Companions && (!Array.isArray(d.Companions) || !main?.join || !swarm ||
          !d.Companions.length || new Set([d.Basis, ...d.Companions]).size !== d.Companions.length + 1 || d.Companions.length > 7 || d.Companions.length >= slots(swarm) ||
          d.Companions.some((id) => !pool.book.get(id)?.join))) ||
        (d.Weights && (!d.Companions || !Array.isArray(d.Weights) || d.Weights.length !== d.Companions.length + 1 || d.Weights.some(n => !within(n, 1, 96)))) ||
        (d.MemberTraits && (!d.Companions || !Array.isArray(d.MemberTraits) || d.MemberTraits.length !== d.Companions.length + 1 ||
          d.MemberTraits.some((trait, i) => trait && !pool.book.get([d.Basis, ...d.Companions][i]).formationTraits?.includes(trait)))) ||
        !main?.combat ||
        d.Rules !== 3 ||
        !within(card.size, 50, 300) ||
        (!swarm && !d.Cadence && !d.Stages?.length && !d.Affixes?.length && card.size !== 100) ||
        !Array.isArray(d.Affixes) ||
        d.Affixes.length > (d.Cadence ? 1 : 2) ||
        (d.Affixes.includes('gather_force') && d.Affixes.includes('gather_force_deep')) ||
        (d.Affixes.includes('scale_divide') && (swarm?.Returns || swarm?.Bond || swarm?.Path.includes(3))) ||
        d.Affixes.some(t => !main.traits.includes(t) ||
          (hosts[t] && (team !== cfg.left || !cfg.company?.includes(hosts[t]))) ||
          ((sources[t] || scaleNames[t]) && d.Companions?.some(id => !pool.book.get(id).traits.includes(t))))
      )
        throw Error();
      if (
        swarm &&
        (d.Cadence ||
          !within(swarm.Bond ?? 0, 0, 4) || !within(swarm.Returns ?? 0, 0, 3) ||
          !within(swarm.From, 0, 7) ||
          !within(swarm.To, 0, 7) ||
          !within(swarm.Extent, 4, 40) ||
          !within(swarm.Shift, 240, 2200) ||
          !within(swarm.Spacing, 0, 1000) ||
          !within(swarm.Beat, 50, 600) ||
          !within(swarm.Window, swarm.Beat, 3600) ||
          !within(swarm.Wave, 1, 36) ||
          typeof swarm.Distribute !== 'boolean' ||
          !main.group ||
          !Array.isArray(swarm.Path) ||
          !swarm.Path.every((v) => within(v, 1, 3)) ||
          !Object.hasOwn(paths, swarm.Path.join(',')) ||
          !['From', 'To', 'Extent', 'Beat', 'Window', 'Wave', 'Shift', 'Spacing'].every((k) =>
            Number.isInteger(swarm[k]),
          ) ||
          swarm.Beat < 50 ||
          swarm.Wave < 1 ||
          slots(swarm) > maxGroups(main) ||
          (swarm.Path.length && !routable(main)) ||
          ((swarm.Returns || swarm.Bond) && (swarm.Path.includes(3) ||
            ![d.Basis, ...(d.Companions || [])].some(id => pool.book.get(id).guide))) ||
          schedule(d).length > 96 || schedule(d).at(-1).time > 6000)
      )
        throw Error();
      if (d.Cadence && !main.layout.some((x) => JSON.stringify(x.value) === JSON.stringify(d.Cadence)))
        throw Error();
      if (
        d.Stages &&
        (!Array.isArray(d.Stages) ||
          d.Stages.length > 3 ||
          d.Stages.some(
            (e) =>
              !within(e.Member ?? -1, -1, d.Companions ? d.Companions.length : -1) ||
              (e.Member >= 0 && !pool.triggers(pool.book.get([d.Basis, ...d.Companions][e.Member])).includes(e.On)) ||
              !pool.triggers(main, d.Companions).includes(e.On) ||
              !pool.nextFor(main, e.On).some((v) => v.id === e.Spell) ||
              (e.Gather && (!swarm || !within(e.Gather, 2, slots(swarm)) || !pool.book.get(e.Spell)?.gatherTarget ||
                !['Damage', 'Ground', 'Arrived'].includes(e.On) || e.Limit !== 1 || (e.Repeat ?? 1) !== 1)) ||
              !within(e.Delay, 0, 2000) ||
              !within(e.Limit, 1, 8) ||
              !within(e.Repeat ?? 1, 1, 4),
          ))
      )
        throw Error();
    }
  }
  loadDraft(cfg);
  changed('已导入配招，请确认后点击开始实战。');
}
$('import').onclick = () => $('upload').click();
$('upload').onchange = async (e) => {
  try {
    const f = e.target.files[0];
    if (!f || f.size > 65536) throw Error();
    importPlan(JSON.parse(await f.text()));
  } catch {
    note('无法导入，请使用本页导出的配置文件。');
  } finally {
    e.target.value = '';
  }
};
function running(on) {
  busy = on;
  $('start').disabled = on;
  $('start').textContent = on ? '实机录制中…' : state.live ? '开始实战' : '带到实机端 ↗';
}
async function poll(resume = false) {
  try {
    const status = await (await fetch('status')).json();
    if (status.busy) {
      running(true);
      note(status.message);
      setTimeout(poll, 1400);
      return;
    }
    running(false);
    if (status.ready && (!pool.all.length || !resume)) return location.reload();
    if (resume && pool.all.length) return;
    if (status.error) return note(status.error);
    if (status.id) {
      rows = await (await fetch('history')).json();
      const row = rows.find((r) => r.id === status.id);
      if (row) view(row, JSON.stringify(draft) === JSON.stringify(row.config));
    }
  } catch {
    running(false);
    note('本机服务连接中断，重新启动脚本后刷新。');
  }
}
$('start').onclick = async () => {
  if (busy || !draft) return;
  if (!$('seed').checkValidity() || !Number.isInteger($('seed').valueAsNumber))
    return note('请填写有效的数字种子。');
  if (!state.live) {
    const href = state.address + '#plan=' + encodeURIComponent(JSON.stringify(draft));
    modal(
      '到独立游戏中开战',
      `<p>本页可以随机编排、预览阵位和观看实录。运行新一局需要本机游戏和演武脚本。</p><p><code>python3 Scripts/BattleStudio/studio.py</code></p><p><a id="transfer" target="_blank" rel="noopener">打开本机演武台并带上当前配置 ↗</a></p>`,
    );
    $('transfer').href = href;
    return;
  }
  try {
    running(true);
    note('提交配招…');
    const response = await fetch('battle', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(draft),
    });
    const result = await response.json();
    if (!response.ok) {
      running(false);
      note(result.error);
      return;
    }
    poll();
  } catch {
    running(false);
    note('无法连接本机实机端。');
  }
};
$('logo').src = state.icons['artifact_atoms/sword_swarm'] || '';
$('mode').textContent = state.live ? '本机实战' : '配招与实录';
running(false);
if (pool.all.length) {
  if (rows.length) view(rows[0], true);
  else {
    loadDraft(generate(pool, newSeed()));
    $('result').hidden = true;
    showBoard(true);
  }
  if (location.hash.startsWith('#plan=')) {
    try {
      importPlan(JSON.parse(decodeURIComponent(location.hash.slice(6))));
    } catch {
      note('配置与当前目录不匹配。');
    }
  } else if (location.hash) {
    const pick = rows.find((v) => v.id === location.hash.slice(1));
    if (pick) view(pick, true);
  }
} else {
  for (const control of document.querySelectorAll(
    'aside button,aside input,aside select,#import,#export,#switch,#download',
  ))
    control.hidden = true;
  running(true);
  $('result').hidden = true;
  note('正在从独立游戏读取可用法术…');
}
if (state.live) poll(true);

// 性能对照取无录像原始帧的合并分布，和上面的录制事件各有自己的时间基准。
function benchmarkLabel(key) {
  const [scene, kind, added, people, mode, speed] = key.split('/');
  const battles = { crowd: '密集近战', 'crowd-mixed': '修士混战', 'crowd-spread': '十二处分散阵地',
    'crowd-fronts': '十处百人战场', 'staged-century': '分光剑阵一敌百', profile: '万人分项诊断' };
  if (scene.endsWith('-opening')) return `${battles[scene.slice(0, -8)]} · 固定首轮`;
  if (battles[scene]) return battles[scene];
  const modes = ['普通', '限帧', '协作小步', '协作大步'];
  const views = { near: '近景', map: '地图', fast: '加速', active: '活动人物', actors: '城镇', clock: '时钟' };
  const population = +people > 0 ? `${(+people).toLocaleString()} 登记` : `双城 +${(+added).toLocaleString()} 人`;
  return `${population} · ${views[kind] || kind} · ${modes[mode]} ${speed}`;
}

// 一个像素列可能包含多帧，保留峰值。指针位置按每轮各自的采样进度换算。
function showFrameChart(before, after) {
  const box = $('frameChart');
  const picker = $('runIndex');
  const canvas = $('intervals');
  const samples = [before.intervals, after.intervals];
  box.hidden = !samples.every(runs => Array.isArray(runs) && runs.length === before.runs &&
    runs.every(run => Array.isArray(run) && run.length && run.every(t => Number.isFinite(t) && t >= 0)));
  if (box.hidden) return;
  picker.replaceChildren(...samples[0].map((_, i) => new Option(`第 ${i + 1} 轮`, i)));
  picker.onchange = () => {
    const ctx = canvas.getContext('2d');
    const runs = samples.map(side => side[picker.selectedIndex]);
    const peak = runs.reduce((max, run) => run.reduce((a, b) => Math.max(a, b), max), 1);
    const width = canvas.width, height = canvas.height;
    const y = t => height - 4 - t / peak * (height - 12);
    const read = $('frameReading');
    const summary = `本轮最高 ${peak.toFixed(2)} ms · 横轴为各自采样进度`;
    read.textContent = summary;
    ctx.clearRect(0, 0, width, height);
    ctx.fillStyle = '#53605f';
    if (peak >= 1000/30) ctx.fillRect(0, y(1000/30), width, 1);
    for (let i = 0; i < 2; i++) {
      const run = runs[i];
      ctx.strokeStyle = ['#ecab67', '#72ddce'][i];
      ctx.lineWidth = 2;
      ctx.beginPath();
      for (let column = 0; column < width; column++) {
        const start = Math.floor(column * run.length / width);
        const end = Math.ceil((column + 1) * run.length / width);
        let value = run[start];
        for (let j = start + 1; j < end; j++) value = Math.max(value, run[j]);
        ctx.lineTo(column, y(value));
      }
      ctx.stroke();
    }
    canvas.onpointermove = event => {
      const x = Math.max(0, Math.min(1, event.offsetX / canvas.clientWidth));
      read.textContent = runs.map((run, i) => {
        const frame = Math.min(run.length - 1, Math.floor(x * run.length));
        return `${i ? '改后' : '改前'}第 ${frame + 1} 帧 ${run[frame].toFixed(2)} ms`;
      }).join('　');
    };
    canvas.onpointerleave = () => read.textContent = summary;
  };
  picker.onchange();
}

// 复核时重算全部接触。此处显示同一起点的局部预测，不把额外诊断用时混入正式跑分。
function showLocalTimes(windows) {
  const panel = $('localTimes');
  panel.hidden = !Array.isArray(windows) || !windows.length;
  if (panel.hidden) return;
  const byStart = new Map();
  for (const w of windows) {
    if (![w.t, w.until, w.x, w.y, w.tasks].every(Number.isFinite) || w.until < w.t) continue;
    if (!byStart.has(w.t)) byStart.set(w.t, []);
    byStart.get(w.t).push(w);
  }
  const steps = [...byStart.keys()].sort((a, b) => a - b);
  if (!steps.length) { panel.hidden = true; return; }
  const picker = $('frontStep');
  picker.max = steps.length - 1;
  const spread = t => new Set(byStart.get(t).map(w => w.until)).size;
  picker.value = steps.reduce((best, t, i) => spread(t) > spread(steps[best]) ? i : best, 0);
  picker.oninput = () => {
    const start = steps[picker.valueAsNumber];
    const group = byStart.get(start);
    const durations = group.map(w => 1000 * (w.until - start));
    const longest = Math.max(...durations);
    const shortest = Math.min(...durations);
    $('frontReading').textContent = `${start.toFixed(4)} 秒 · ${group.length} 组次 · 向前预测 ${shortest.toFixed(3)} 至 ${longest.toFixed(3)} 毫秒`;
    const canvas = $('frontPlot');
    const ctx = canvas.getContext('2d');
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    // 同一时刻可能有上百个批次，按预测时长排序。每条保留实际包围中心，便于查找对应位置。
    const ordered = [...group].sort((a,b) => a.until - b.until || a.x - b.x || a.y - b.y);
    const dx = canvas.width / ordered.length;
    for (const [i, w] of ordered.entries()) {
      const h = longest ? (canvas.height - 5) * (w.until - start) * 1000 / longest : 0;
      ctx.fillStyle = w.until === start ? '#ffd386' : '#abe9ff';
      ctx.fillRect(i * dx, canvas.height - h - 3, Math.max(1, dx - 1), h + 3);
    }
    const note = $('frontDetail');
    const summary = '复核场按预测时长排列。金色表示起点已接触。移动指针查看包围中心。';
    note.textContent = summary;
    canvas.onpointermove = event => {
      const index = Math.floor(event.offsetX / canvas.clientWidth * ordered.length);
      const w = ordered[Math.max(0, Math.min(index, ordered.length - 1))];
      note.textContent = `中心 (${w.x.toFixed(1)}, ${w.y.toFixed(1)}) · ${w.tasks} 项求交 · 预测至 ${w.until.toFixed(5)} 秒`;
    };
    canvas.onpointerleave = () => note.textContent = summary;
  };
  picker.oninput();
}

function showCaseReplay(key, available) {
  const clip = $('caseVideo');
  clip.pause();
  const show = available && /^[a-z0-9-]+$/.test(key);
  $('caseReplay').hidden = !show;
  if (!show) {
    if (clip.hasAttribute('src')) { clip.removeAttribute('src'); clip.load(); }
    return;
  }
  clip.src = `clips/${key}.mp4`;
  const speed = $('caseSpeed');
  speed.onchange = () => {
    clip.defaultPlaybackRate = parseFloat(speed.value);
    clip.playbackRate = clip.defaultPlaybackRate;
  };
  speed.onchange();
  clip.onplay = () => video.pause();
}
video.addEventListener('play', () => $('caseVideo').pause());
$('benchmark').addEventListener('toggle', () => {
  if (!$('benchmark').open) $('caseVideo').pause();
});

function loadComparison(data) {
  const picker = $('sceneComparison');
  const entries = Object.entries(data);
  if (!entries.length || entries.some(([, pair]) => [pair.before, pair.after].some(
      r => !Number.isFinite(r?.p95) || !Number.isFinite(r?.frames) || !Array.isArray(r?.rounds)))) {
    throw Error('缺少同场数据');
  }
  picker.replaceChildren(...entries.map(([key]) => new Option(benchmarkLabel(key), key)));
  picker.hidden = false;
  picker.onchange = () => {
    const { before, after } = data[picker.value];
    showCaseReplay(picker.value, data === state.comparison && data[picker.value].clip);
    showFrameChart(before, after);
    showLocalTimes(data[picker.value].verifiedWindows);
    const rows = [['p95', 'P95 毫秒'], ['p99', 'P99 毫秒'], ['p50', '中位毫秒'], ['fps', '平均帧率'],
      ['wall', '总耗时 / 秒'], ['slow', '超过 33.33 毫秒的帧'], ['rate', '模拟秒 / 真实秒'], ['minimumActive', '最低活动文明人数'],
      ['moving', '平均移动人数'], ['targeting', '平均持有目标人数'], ['openings', '开场受理'], ['starts', '构造出招'],
      ['hits', '实际接触'], ['predictions', '整批预测'], ['restores', '提前回退'], ['orders', '行动记录'], ['damage', '实伤笔数'], ['constructedMsPerFrame', '构造毫秒 / 帧'], ['gc', '零代回收'],
      ['restoresPerHit', '每次接触的回退数'], ['motion.rows', '移动槽次'], ['motion.straight', '直行预计算'],
      ['motion.accepted', '采用预计算'], ['motionPercent', '采用占全部移动 %'], ['motion.reordered', '移动槽换人'],
      ['plans.ready', '战术计划'], ['plans.parallel', '分段计算计划'], ['motion.split', '路径拐点细分'],
      ['front.ahead', '预测至较晚时点的组次'], ['front.reused', '复用同刻接触'], ['updateActors', '人物更新毫秒 / 帧'],
      ['peakFive', '最慢五帧占比 %'], ['rebuild', '空间刷新毫秒 / 次'], ['u10_checkSmoothMovement', '平滑移动毫秒 / 帧'],
      ['CheckTargets', '目标执行毫秒 / 帧'], ['FindTargets', '寻找目标毫秒 / 帧'],
      ['updateDirtyMetaContainersAndCleanup', '组织与清理毫秒 / 帧'], ['checkDirtyUnits', '人物刷新毫秒 / 帧'],
      ['actors.capture', '人物采集毫秒 / 帧'], ['b6_updateAI', '原版行为毫秒 / 帧'],
      ['b5_checkPathMovement', '路径毫秒 / 帧'], ['b1_checkUnderForce', '受力毫秒 / 帧'],
      ['u5_curTileAction', '地块作用毫秒 / 帧'], ['Wait', '工作池等待毫秒 / 帧'], ['find.contact', '查找接触毫秒 / 帧'],
      ['predict', '预测毫秒 / 帧'], ['advance', '推进毫秒 / 帧']];
    $('metricRows').replaceChildren();
    for (const [key, name] of rows) {
      const a = before[key], b = after[key];
      if (!Number.isFinite(a) && !Number.isFinite(b)) continue;
      const tr = $('metricRows').insertRow();
      tr.insertCell().textContent = name;
      for (const value of [a,b]) tr.insertCell().textContent = Number.isFinite(value) ? value.toLocaleString('zh-CN', { maximumFractionDigits: 3 }) : '—';
      tr.insertCell().textContent = a && Number.isFinite(b) ? `${b > a ? '+' : ''}${((b / a - 1) * 100).toFixed(1)}%` : '—';
    }
    $('statistics').hidden = false;
    $('benchmarkNote').textContent = `每版 ${after.runs} 轮，改前 ${before.frames} 帧，改后 ${after.frames} 帧。` +
      (picker.value.startsWith('profile/') ? '本组包含方法计时。' : '各轮原始帧合并取分位。') +
      ((before.starts !== after.starts || before.hits !== after.hits || before.orders !== after.orders || before.damage !== after.damage) ? ' 两侧战斗工作量不同，请结合下方记录和固定首轮查看。' : '') +
      (picker.value.endsWith('-opening') ? ` 守方站定，首轮后停止新招，两版各 ${after.hits} 笔接触已逐笔核对。` : '');
    const times = side => side.rounds.map(r => r.p95.toFixed(2)).join(' / ');
    $('rounds').textContent = after.runs > 1 ? `各轮 P95 毫秒　改前 ${times(before)}　改后 ${times(after)}` : '';
  };
  const largest = entries.filter(([key]) => key.startsWith('active/')).sort((a, b) => b[1].after.minimumActive - a[1].after.minimumActive)[0];
  if (largest) picker.value = largest[0];
  picker.onchange();
}
$('openComparison').onclick = () => $('comparisonFile').click();
$('comparisonFile').onchange = async event => {
  const file = event.target.files[0];
  if (!file) return;
  try { loadComparison(JSON.parse(await file.text())); }
  catch { note('请载入同场对照脚本导出的完整 JSON 文件'); }
  event.target.value = '';
};
if (state.comparison) {
  loadComparison(state.comparison);
  $('benchmark').open = true;
}
