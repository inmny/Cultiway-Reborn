"use strict";

(() => {
    const {width, height, clamp, load} = window.Drawing;
    const {spells, paint, hit} = window.Spells;
    const length = 4.20;
    const select = query => document.querySelector(query);
    const all = query => [...document.querySelectorAll(query)];
    const make = (tag, text, className) => {
        const element = document.createElement(tag);
        if (text) element.textContent = text;
        if (className) element.className = className;
        return element;
    };

    const timeline = select(".timeline");
    const clock = select(".time");
    const playButton = select(".play");
    const marks = select(".markers input");
    const speed = select(".speed");
    const main = select(".main-canvas");
    const compares = select(".comparison");
    const catalogue = select(".catalogue");
    const stages = select(".beats");
    const catalogueButtons = new Map();
    const compareCanvases = new Map();
    const dedicated = document.body.dataset.spell;
    let active = spells.find(spell => spell.id === dedicated) ?? spells[0];
    let layout = new URLSearchParams(location.search).get("view") === "compare" && !dedicated ? "compare" : "single";
    let time = active.poster;
    let poster = true;
    let playing = false;
    let hold = 0;
    let previous = null;
    let request = 0;

    function canvas(name, css) {
        const output = make("canvas", "", css);
        output.width = width;
        output.height = height;
        if (name) output.setAttribute("aria-label", name + "的画面");
        else output.setAttribute("aria-hidden", "true");
        return output;
    }

    function draw() {
        timeline.value = time;
        clock.value = time.toFixed(2) + " / " + length.toFixed(2) + " 秒";
        if (layout === "compare") {
            for (const spell of spells) paint(compareCanvases.get(spell.id), spell, time, marks.checked);
        } else {
            paint(main, active, time, marks.checked);
            select(".stage-phase").textContent = active.beats.findLast(stage => stage[0] <= time)?.[1] ?? "准备";
        }
    }

    function updateControls() {
        compares.hidden = layout !== "compare";
        document.body.dataset.layout = layout;
        select(".stage-scene").textContent = active.stage;
        select(".caption-name").textContent = layout === "compare" ? "四招同屏" : active.name;
        select(".caption-note").textContent = layout === "compare"
            ? "同步看出手、接触和后续效果。点击招式名可单独播放。"
            : active.note;
        select(".standalone").href = active.id + ".html";

        for (const button of all("[data-layout]")) {
            if (button.tagName === "BUTTON") button.setAttribute("aria-pressed", String(button.dataset.layout === layout));
        }
        for (const [spell, button] of catalogueButtons) button.setAttribute("aria-pressed", String(spell === active));
        const sections = layout === "compare"
            ? [[1, "出手前"], [hit, "主体接触"], [1.94, "余势"], [2.96, "收势"]]
            : active.beats;
        stages.replaceChildren(...sections.map(([at, label]) => {
            const button = make("button", label);
            button.type = "button";
            button.addEventListener("click", () => seek(at));
            return button;
        }));
    }

    function pause() {
        cancelAnimationFrame(request);
        playing = false;
        previous = null;
        playButton.textContent = "播放";
    }

    function seek(at) {
        pause();
        poster = false;
        hold = 0;
        time = clamp(at / length) * length;
        draw();
    }

    function tick(now) {
        if (!playing) return;
        let dt = previous === null ? 0 : Math.min(.085, (now - previous) * .001) * Number(speed.value);
        previous = now;
        if (hold > 0) {
            const spent = Math.min(dt, hold);
            hold -= spent;
            dt -= spent;
        }
        if (time < hit && time + dt >= hit) {
            hold = (layout === "compare" ? .078 : active.stop) - (time + dt - hit);
            time = hit + Math.max(0, -hold);
        } else {
            time = Math.min(length, time + dt);
        }
        draw();
        if (time >= length) pause();
        else request = requestAnimationFrame(tick);
    }

    function play() {
        if (playing) return;
        if (poster || time >= length) seek(0);
        poster = false;
        playing = true;
        previous = null;
        playButton.textContent = "暂停";
        request = requestAnimationFrame(tick);
    }

    function setSpell(spell) {
        pause();
        layout = "single";
        active = spell;
        time = spell.poster;
        poster = true;
        hold = 0;
        updateControls();
        draw();
    }

    function buildGallery() {
        for (const spell of spells) {
            const button = make("button");
            button.type = "button";
            const thumb = canvas();
            paint(thumb, spell, spell.poster);
            const label = make("span");
            label.append(make("b", spell.name), make("small", spell.school));
            button.append(thumb, label);
            button.addEventListener("click", () => setSpell(spell));
            catalogue.append(button);
            catalogueButtons.set(spell, button);

            const cell = make("article", "", "compare-cell");
            const output = canvas(spell.name, "compare-canvas");
            const link = make("a", spell.name);
            link.href = spell.id + ".html";
            link.append(make("span", spell.school));
            cell.append(link, output);
            compares.append(cell);
            compareCanvases.set(spell.id, output);
        }
    }

    async function start() {
        await load();
        if (!dedicated) buildGallery();
        for (const button of all(".mode button")) {
            button.addEventListener("click", () => {
                layout = button.dataset.layout;
                updateControls();
                draw();
            });
        }
        playButton.addEventListener("click", () => playing ? pause() : play());
        select(".replay").addEventListener("click", () => { seek(0); play(); });
        timeline.addEventListener("input", () => seek(Number(timeline.value)));
        marks.addEventListener("change", draw);
        document.addEventListener("keydown", event => {
            if (event.code === "Space" && !event.target.closest("input, button, select, a")) {
                event.preventDefault();
                if (playing) pause(); else play();
            }
        });
        updateControls();
        draw();
        select(".notice").textContent = "";
        document.body.dataset.ready = "true";

        // 同一时刻可直接截图，便于比较接触前后。
        window.preview = {
            chapters: spells.map(({id, poster, beats}) => ({id, poster, beats})),
            render(id, t, showMarks = false) {
                const output = canvas();
                const state = paint(output, spells.find(spell => spell.id === id), t, showMarks);
                return {state, image: output.toDataURL("image/png")};
            }
        };
    }

    start().catch(error => {
        document.body.dataset.ready = "error";
        select(".notice").textContent = "预览贴图加载失败。";
        console.error(error);
    });
})();
