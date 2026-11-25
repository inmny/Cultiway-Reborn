import {createViewer} from './viewer';
import {createComparison} from './compare';

const {entries, surfaces, version} = JSON.parse(document.getElementById('catalogue-data').textContent);
const ui = Object.fromEntries([...document.querySelectorAll('[id]')].map(node => [node.id, node]));
const names = {
    assemble: '拼合', bend: '弯折', bloom: '绽放', brace: '支撑', breach: '跃起', break: '碎裂',
    breath: '吐息', burst: '爆发', cast: '施放', close: '闭合', collapse: '坍塌', crack: '开裂',
    dissolve: '消散', erupt: '喷发', falling_cleave: '下劈', form: '成形', gather: '聚拢',
    gather_fibers: '收拢枝条', grasp: '抓持', hammerfall: '落锤', heave: '隆起', hold_upright: '扶正',
    join: '接合', lift_and_pour: '抬起倾倒', open: '打开', overturn: '翻身', palm_press: '压掌',
    press: '下压', pressure: '承压', recede: '退去', release: '释放', rise: '升起', roll: '翻卷',
    run: '行进', settle: '落稳', spread: '展开', swim: '游动', tail_sweep: '摆尾',
    travel: '推进', wall_lifetime: '起墙至退场', withdraw: '回收',
};
const tint = {'金系':'#d7bb73','木系':'#87be89','水系':'#80b8dd','火系':'#df906c','土系':'#c7a689',
    '冰系':'#abcee1','雷系':'#ada1dc','风与煞风':'#85c6c0','毒系':'#a9bc66','阴与影':'#a3a4d2',
    '阳与生命':'#e6bc82','五相':'#d9b581','混沌':'#c198cf'};
const elementalOrder = ['金系', '木系', '水系', '火系', '土系', '冰系', '雷系', '风与煞风', '毒系',
    '阴与影', '阳与生命', '阴阳', '五相', '混沌', '空间', '时序', '魂契与传讯'];
const byKey = new Map(entries.map(entry => [entry.key, entry]));
const pending = new Map();
window.catalogueData = (key, data) => {
    const request = pending.get(key);
    if (request) request.data = data;
};

let selected = null;
let viewer;
let motion = -1;
let playing = false;
let time = 0;
let lastFrame = 0;
let loadSerial = 0;
let loaded = false;

function element(tag, text, className) {
    const node = document.createElement(tag);
    node.textContent = text;
    if (className) node.className = className;
    return node;
}

function load(entry) {
    if (!entry.file) return Promise.resolve(null);
    if (pending.has(entry.key)) return pending.get(entry.key).promise;
    const request = {};
    const script = document.createElement('script');
    request.promise = new Promise((resolve, reject) => {
        const finish = () => {
            pending.delete(entry.key);
            script.remove();
            if (request.data) resolve(request.data);
            else reject(new Error('找不到模型资料'));
        };
        script.addEventListener('load', finish, {once: true});
        script.addEventListener('error', finish, {once: true});
    });
    pending.set(entry.key, request);
    script.src = entry.file;
    document.head.append(script);
    return request.promise;
}

function unique(values) {
    return [...new Set(values)].sort((a, b) => a.localeCompare(b, 'zh-CN'));
}

function orderedSchools(values) {
    const remaining = new Set(values);
    const major = elementalOrder.filter(name => remaining.delete(name));
    return major.concat(unique(remaining));
}

function options(select, values) {
    for (const value of values) select.add(new Option(value, value));
}

function refreshList() {
    const query = ui.search.value.trim().toLocaleLowerCase();
    const school = ui.school.value, use = ui.purpose.value;
    const filtered = entries.filter(entry => (!school || entry.school === school)
        && (!use || entry.uses.includes(use))
        && (!query || [entry.name, entry.key, entry.school, ...entry.uses].join(' ').toLocaleLowerCase().includes(query)));
    const groups = new Map();
    for (const entry of filtered) {
        if (!groups.has(entry.school)) groups.set(entry.school, []);
        groups.get(entry.school).push(entry);
    }
    const fragment = document.createDocumentFragment();
    for (const title of orderedSchools(groups.keys())) {
        const group = element('section', '', 'model-group');
        const rows = groups.get(title);
        const heading = element('h3', title);
        heading.append(element('span', String(rows.length), 'group-count'));
        group.append(heading);
        const list = element('ul', '');
        for (const entry of rows.sort((a, b) => a.key.localeCompare(b.key, 'en', {numeric: true}))) {
            const row = element('li', '');
            const button = element('button', '', 'model-row');
            button.type = 'button';
            button.dataset.model = entry.key;
            button.setAttribute('aria-pressed', String(selected?.key === entry.key));
            button.append(element('strong', entry.name), element('span', entry.key, 'model-id'));
            if (entry.motions.length) {
                const icon = element('span', '▶', 'motion-mark');
                icon.title = '有动作';
                button.append(icon);
            }
            row.append(button);
            list.append(row);
        }
        group.append(list);
        fragment.append(group);
    }
    ui.count.textContent = filtered.length + ' / ' + entries.length + ' 个条目';
    ui.list.replaceChildren(fragment);
    ui.noResults.hidden = filtered.length !== 0;
}

function updateSelectedRow() {
    for (const button of ui.list.querySelectorAll('[data-model]')) {
        button.setAttribute('aria-pressed', String(button.dataset.model === selected.key));
    }
}

function updatePlayback() {
    const clip = selected?.motions[motion];
    const duration = clip?.seconds ?? 0;
    ui.timeline.disabled = !loaded || !clip;
    ui.timeline.max = duration;
    ui.timeline.value = time;
    ui.position.textContent = time.toFixed(2) + ' / ' + duration.toFixed(2) + ' 秒';
    ui.play.disabled = !loaded || !clip;
    ui.play.textContent = playing ? '暂停' : (duration > 0 && time >= duration ? '重播' : '播放');
    ui.rewind.disabled = !loaded || motion < 0;
}

function showMotion(index) {
    motion = index;
    time = 0;
    playing = index >= 0;
    lastFrame = 0;
    viewer.pose(index, 0);
    updatePlayback();
}

function onFrame(now) {
    if (!loaded || !playing) return;
    const clip = selected.motions[motion];
    if (lastFrame) time += Math.min((now - lastFrame) / 1000, .1);
    lastFrame = now;
    if (time >= clip.seconds) {
        if (clip.loop) time %= clip.seconds;
        else {
            time = clip.seconds;
            playing = false;
        }
    }
    viewer.pose(motion, time);
    updatePlayback();
}

async function select(entry) {
    if (selected?.key === entry.key && loaded) return;
    const request = ++loadSerial;
    selected = entry;
    loaded = false;
    playing = false;
    motion = -1;
    time = 0;
    ui.title.textContent = entry.name;
    ui.resourceId.textContent = entry.key;
    ui.schoolTag.textContent = entry.school;
    ui.schoolTag.style.setProperty('--school-color', tint[entry.school] ?? '#bdc9d6');
    ui.useTags.replaceChildren(...entry.uses.map(use => element('span', use, 'tag')));
    ui.details.textContent = [entry.type, entry.parts > 0 ? entry.parts + ' 个部件' : entry.partGroup,
        entry.motions.length ? entry.motions.length + ' 段动作' : '无自带动作'].filter(Boolean).join(' · ');
    history.replaceState(null, '', '#' + encodeURIComponent(entry.key));
    updateSelectedRow();

    ui.motion.replaceChildren(new Option('基准姿势', '-1'));
    for (const [index, clip] of entry.motions.entries()) {
        ui.motion.add(new Option(names[clip.id] ?? clip.id, String(index)));
    }
    ui.animation.hidden = !entry.motions.length;
    ui.motion.disabled = true;
    ui.cameraTools.hidden = !entry.file;
    ui.message.textContent = '正在读取模型…';
    ui.message.hidden = false;
    updatePlayback();
    viewer.show(entry, null);
    try {
        const data = await load(entry);
        if (request !== loadSerial) return;
        if (!data) {
            ui.message.textContent = entry.key === 'pivot'
                ? '这是挂点，用于安放其他部件。'
                : '这是运行时生成的效果，没有固定模型。';
            return;
        }
        viewer.show(entry, data);
        loaded = true;
        ui.message.hidden = true;
        ui.motion.disabled = false;
        if (entry.motions.length) {
            motion = 0;
            ui.motion.value = '0';
        }
        updatePlayback();
    } catch (error) {
        if (request !== loadSerial) return;
        ui.message.textContent = '读取失败：' + error.message;
    }
}

ui.version.textContent = version;
options(ui.school, orderedSchools(entries.map(entry => entry.school)));
options(ui.purpose, unique(entries.flatMap(entry => entry.uses)));
refreshList();

try {
    viewer = createViewer(ui.stage, surfaces, onFrame);
    ui.list.addEventListener('click', event => {
        const id = event.target.closest('[data-model]')?.dataset.model;
        if (!id) return;
        select(byKey.get(id));
        if (matchMedia('(max-width: 760px)').matches) ui.preview.scrollIntoView({block: 'start'});
    });
    ui.motion.addEventListener('change', () => showMotion(Number(ui.motion.value)));
    ui.timeline.addEventListener('input', () => {
        playing = false;
        time = Number(ui.timeline.value);
        viewer.pose(motion, time);
        updatePlayback();
    });
    ui.play.addEventListener('click', () => {
        const clip = selected.motions[motion];
        if (time >= clip.seconds) time = 0;
        playing = !playing;
        lastFrame = 0;
        viewer.pose(motion, time);
        updatePlayback();
    });
    ui.rewind.addEventListener('click', () => {
        playing = false;
        time = 0;
        viewer.pose(motion, time);
        updatePlayback();
    });
    ui.reset.addEventListener('click', viewer.reset);
    ui.zoomIn.addEventListener('click', () => viewer.zoom(true));
    ui.zoomOut.addEventListener('click', () => viewer.zoom(false));
    const comparison = createComparison(ui.compare);
    let currentGroup;
    function openPage() {
        const page = location.hash.slice(1);
        const group = page === 'compare-shards' ? 'shards' : page === 'compare-swords' ? 'swords' : null;
        ui.workbench.hidden = Boolean(group);
        ui.compare.hidden = !group;
        if (group) {
            ui.modelsNav.removeAttribute('aria-current');
            ui.compareNav.setAttribute('aria-current', 'page');
            if (currentGroup !== group) comparison.open(group);
            currentGroup = group;
        } else {
            if (currentGroup) comparison.close();
            currentGroup = null;
            ui.compareNav.removeAttribute('aria-current');
            ui.modelsNav.setAttribute('aria-current', 'page');
            const requested = entries.find(entry => encodeURIComponent(entry.key) === page);
            select(requested ?? selected ?? byKey.get('water_whale') ?? entries.find(entry => entry.file));
        }
    }
    window.addEventListener('hashchange', openPage);
    openPage();
} catch (error) {
    ui.message.textContent = '无法启动三维预览，请使用支持 WebGL 的浏览器。';
}
ui.search.addEventListener('input', refreshList);
ui.school.addEventListener('change', refreshList);
ui.purpose.addEventListener('change', refreshList);
ui.clear.addEventListener('click', () => {
    ui.search.value = ui.school.value = ui.purpose.value = '';
    refreshList();
    ui.search.focus();
});
