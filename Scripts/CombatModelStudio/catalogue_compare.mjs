import {combinations, sampleModel} from './samples';
import {createViewer} from './viewer';

const schoolColors = {'土系': '#d0ad8e', '冰系': '#abd5ef', '金系': '#ead090', '火系': '#f2a17e'};

function modelCard(sample) {
    const card = document.createElement('article');
    card.className = 'comparison-card';
    const header = document.createElement('header');
    const school = document.createElement('span');
    school.textContent = sample.school;
    school.className = 'school-tag';
    school.style.setProperty('--school-color', schoolColors[sample.school]);
    const title = document.createElement('h3');
    title.textContent = sample.name;
    header.append(school, title);
    const stage = document.createElement('div');
    stage.className = 'stage comparison-stage';
    stage.dataset.sample = sample.id;
    const description = document.createElement('p');
    description.textContent = sample.detail;
    card.append(header, stage, description);
    return {card, stage};
}

export function createComparison(root) {
    const title = root.querySelector('h2');
    const note = root.querySelector('.comparison-note');
    const status = root.querySelector('.comparison-status');
    const cards = root.querySelector('.comparison-cards');
    const play = root.querySelector('#comparePlay');
    const inspect = root.querySelector('#compareInspect');
    const timeline = root.querySelector('#compareTime');
    const position = root.querySelector('#comparePosition');
    const phases = root.querySelector('#comparePhases');
    const views = [];
    let selected;
    let settingView = false;
    let playing = false;
    let inspecting = true;
    let time = 0;
    let lastFrame = 0;

    function syncView(source, pose) {
        if (settingView) return;
        settingView = true;
        for (const {viewer} of views) {
            if (viewer !== source) viewer.setView(pose);
        }
        settingView = false;
    }

    function draw() {
        for (const {model} of views) model.pose(inspecting ? null : time);
        timeline.value = (time * selected.seconds).toFixed(3);
        play.textContent = playing ? '暂停' : time >= 1 ? '重播' : '播放动作';
        inspect.setAttribute('aria-pressed', String(inspecting));
        const currentPhase = selected.frames.findLast(([start]) => start <= time)[1];
        position.textContent = inspecting ? '静态造型' :
            (time * selected.seconds).toFixed(2) + ' / ' + selected.seconds.toFixed(1) + ' 秒 · ' + currentPhase;
    }

    function advance(now) {
        if (!playing) return;
        if (lastFrame) time = Math.min(1, time + Math.min(.08, (now - lastFrame) / 1000) / selected.seconds);
        lastFrame = now;
        if (time === 1) playing = false;
        draw();
    }

    function playToggle() {
        if (!views.length) return;
        if (time === 1) time = 0;
        inspecting = false;
        playing = !playing;
        lastFrame = 0;
        draw();
    }

    function showPose() {
        playing = false;
        inspecting = true;
        time = 0;
        draw();
    }

    function destroyViews() {
        playing = false;
        for (const {viewer} of views) viewer.dispose();
        views.length = 0;
        cards.replaceChildren();
    }

    function open(key) {
        destroyViews();
        selected = combinations[key];
        title.textContent = selected.title;
        note.textContent = selected.note;
        timeline.max = selected.seconds;
        cards.dataset.columns = selected.samples.length;
        for (const tab of root.querySelectorAll('[data-comparison]')) {
            if (tab.dataset.comparison === key) tab.setAttribute('aria-current', 'page');
            else tab.removeAttribute('aria-current');
        }
        phases.replaceChildren(...selected.frames.map(([start, name]) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.textContent = name;
            button.addEventListener('click', () => seek(start));
            return button;
        }));
        try {
            for (const [index, sample] of selected.samples.entries()) {
                const {card, stage} = modelCard(sample);
                cards.append(card);
                const viewer = createViewer(stage, {}, index === 0 ? advance : () => {}, {
                    studio: true, refractionGrid: sample.id === 'ice', onView: pose => syncView(views[index]?.viewer, pose),
                });
                const model = sampleModel(sample.id);
                viewer.showModel(model);
                views.push({viewer, model});
            }
            status.hidden = true;
        } catch (error) {
            destroyViews();
            status.textContent = '样板预览无法启动：' + error.message;
            status.hidden = false;
        }
        for (const control of root.querySelectorAll('button, input')) control.disabled = !views.length;
        showPose();
    }

    function seek(value) {
        playing = false;
        inspecting = false;
        time = value;
        draw();
    }

    play.addEventListener('click', playToggle);
    inspect.addEventListener('click', showPose);
    timeline.addEventListener('input', () => seek(Number(timeline.value) / selected.seconds));
    root.querySelector('#compareReset').addEventListener('click', () => views[0]?.viewer.reset());
    root.querySelector('#compareZoomIn').addEventListener('click', () => views[0]?.viewer.zoom(true));
    root.querySelector('#compareZoomOut').addEventListener('click', () => views[0]?.viewer.zoom(false));
    return {open, close: destroyViews};
}
