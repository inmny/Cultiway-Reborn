import * as T from 'three';
import {bladeGeometry, guardGeometry, iceFractureGeometry, makeTongue, shardGeometry} from './shared-shape-geometry';
import {fireBladeMaterial, iceFractureMaterial, sampleMaterial} from './sample-materials';

const clamp = value => T.MathUtils.clamp(value, 0, 1);
const ease = value => T.MathUtils.smoothstep(value, 0, 1);
const phase = (time, from, to) => clamp((time - from) / (to - from));
const lerp = T.MathUtils.lerp;

export const combinations = {
    shards: {
        title: '碎块 · 飞石与飞冰', seconds: 2.8, frames: [[0, '凝聚'], [.39, '出手'], [.72, '碎裂']],
        note: '共用一套碎块轮廓。转动飞冰，可以对照透过冰体的网格、薄边倒光和冰内部的裂面。',
        samples: [
            {id: 'rock', name: '飞石', school: '土系', detail: '粗粝断层 · 翻滚砸落'},
            {id: 'ice', name: '飞冰', school: '冰系', detail: '薄边透光 · 尖端贯前'},
        ],
    },
    swords: {
        title: '剑形 · 金、冰、火', seconds: 2.7, frames: [[0, '聚势'], [.23, '凝锋'], [.45, '出剑'], [.67, '收势']],
        note: '共用剑尖、剑脊和双刃。播放动作，可看火焰从聚拢到伸长剑脊、收出刃口的过程。',
        samples: [
            {id: 'gold-sword', name: '凝金剑', school: '金系', detail: '打磨刃面 · 提剑横斩'},
            {id: 'ice-sword', name: '凝冰剑', school: '冰系', detail: '晶化刃面 · 沿锋直刺'},
            {id: 'fire-sword', name: '凝火剑', school: '火系', detail: '聚焰成脊 · 凝锋上挑'},
        ],
    },
};

/** 裂面和细泡位于冰壳内部。 */
function addIceInterior(core) {
    core.add(new T.Mesh(iceFractureGeometry(), iceFractureMaterial()));
    const bubbles = [
        [-.48,-.09,.045,.021],[-.5,-.04,.09,.012],[-.55,.006,.13,.008],
        [-.30,-.08,.09,.012],[-.05,.10,-.043,.016],[.077,.14,-.06,.009],
        [-.29,-.244,.08,.015],[.104,-.19,.043,.010],[-.67,.08,-.17,.013],
    ];
    const pearls = new T.InstancedMesh(new T.IcosahedronGeometry(1, 1),
        new T.MeshPhysicalMaterial({color: 0xaad8ea, roughness: .26, metalness: .08}), bubbles.length);
    const matrix = new T.Matrix4();
    for (const [i, [x, y, z, size]] of bubbles.entries()) {
        pearls.setMatrixAt(i, matrix.makeScale(size, size, size).setPosition(x, y, z));
    }
    core.add(pearls);
}

function shardModel(ice) {
    const model = new T.Group();
    const time = {value: 0};
    const geometry = shardGeometry(ice);
    const material = sampleMaterial(ice ? 'clearIce' : 'rock', time);
    const core = new T.Mesh(geometry, material);
    if (ice) addIceInterior(core);
    model.add(core);
    const chips = Array.from({length: 11}, (_, i) => {
        const chip = new T.Mesh(geometry, material);
        const angle = i * 2.39996;
        const speed = .38 + (i % 5) * .17;
        model.add(chip);
        return {chip, direction: new T.Vector3(Math.cos(angle) * speed, .22 + (i % 4) * .26,
            Math.sin(angle) * speed * .61), size: .08 + (i % 4) * .045};
    });
    function pose(at) {
        const still = at === null;
        time.value = at ?? 0;
        const gather = ease(phase(at, 0, .39));
        const shoot = Math.pow(phase(at, .39, .72), ice ? 1 : 1.45);
        const breakApart = phase(at, .72, 1);
        const weight = ice ? .26 : .62;
        const impactX = .84;
        core.visible = still || at < .72;
        core.scale.setScalar(still ? 1 : lerp(.58, 1, gather));
        core.position.set(still ? 0 : lerp(-.71, impactX, shoot),
            still ? 0 : .15 + .32 * gather - weight * shoot ** 2 + .06 * Math.sin(Math.PI * shoot), 0);
        core.rotation.set(still ? -.17 : -.17 + (ice ? .10 : 1.26) * (gather + shoot),
            ice ? .06 : -.23, still ? (ice ? .15 : -.12) : lerp(.12, -weight, shoot) + (ice ? .04 : 1.82) * shoot);
        chips.forEach(({chip, direction, size}, i) => {
            chip.visible = !still && (at >= .72 || at < .39);
            const scatter = at >= .72;
            const t = scatter ? breakApart : (1 - gather) * .78;
            const origin = scatter ? impactX : -.71;
            chip.position.copy(direction).multiplyScalar(t);
            chip.position.x += origin + (scatter ? t * (ice ? .73 : .31) : 0);
            chip.position.y += scatter ? (.15 + .32 - weight) + t * .69 - t ** 2 * (ice ? .57 : 1.27) : .36;
            chip.rotation.set(i * .39 + t * 3.8, i * 1.37, t * 2.6);
            chip.scale.setScalar(size * (scatter ? 1 - ease(phase(t, .42, 1)) : 1 - gather));
        });
    }
    return {model, pose, span: 2.64};
}

function swordModel(kind) {
    const model = new T.Group(), draw = new T.Group();
    model.add(draw);
    const time = {value: 0};
    const gold = kind === 'gold', ice = kind === 'ice';
    const main = sampleMaterial(gold ? 'gold' : 'ice', time);
    const edge = gold ? sampleMaterial('bevel', time) : main;
    const grip = gold ? sampleMaterial('grip', time) : main;
    draw.add(new T.Mesh(bladeGeometry(kind), [main, edge]));
    draw.add(new T.Mesh(guardGeometry(), edge));

    const handle = new T.Mesh(new T.CylinderGeometry(.075, .056, .50, gold ? 12 : 6), grip);
    handle.position.x = -.88;
    handle.rotation.z = Math.PI / 2;
    draw.add(handle);
    for (const x of [-.655, -1.112]) {
        const collar = new T.Mesh(new T.CylinderGeometry(.096, .096, .072, 10), edge);
        collar.rotation.z = Math.PI / 2;
        collar.position.x = x;
        draw.add(collar);
    }
    const pommel = new T.Mesh(new T.IcosahedronGeometry(.108, 0), main);
    pommel.position.x = -1.175;
    pommel.scale.set(.94, 1.05, .80);
    draw.add(pommel);
    if (gold) {
        // 护手两端的小块冷金与暗色柄芯衔接。
        for (const y of [-.217, .217]) {
            const cap = new T.Mesh(new T.OctahedronGeometry(.078), main);
            cap.position.set(-.529, y, .035);
            cap.scale.set(.73, 1.1, .71);
            draw.add(cap);
        }
    }
    function pose(at) {
        const still = at === null;
        time.value = still ? .84 : at * 2.7;
        const gather = ease(phase(at, 0, .42));
        const strike = ease(phase(at, .45, .69));
        const finish = ease(phase(at, .65, 1));
        const drawAngle = ice ? .34 : .94;
        const strikeAngle = ice ? -.14 : -1.16;
        draw.position.set(still ? 0 : lerp(-.42, .34, strike) - .26 * finish,
            still ? 0 : .10 * gather + (ice ? -.05 : -.23) * strike - .16 * finish, 0);
        draw.rotation.set(still ? -.11 : -.15 + .52 * gather - .49 * strike,
            still ? -.13 : -.22 + (ice ? -.11 : .74) * strike * (1 - finish),
            still ? .35 : .23 + drawAngle * gather + strikeAngle * strike);
        draw.scale.setScalar(still ? 1 : (.42 + .58 * gather) * (1 - .72 * finish));
    }
    return {model, pose, span: 2.92};
}

/** 聚拢火瓣，推出共用截面的剑脊，收出双刃，最后把剑形还原成散火。 */
function fireSwordModel() {
    const model = new T.Group(), draw = new T.Group();
    model.add(draw);
    const uniforms = {sampleTime: {value: 0}, reach: {value: 1}, edgeWidth: {value: 1}, fade: {value: 1}};
    const geometry = bladeGeometry('fire');
    const core = new T.Mesh(geometry, fireBladeMaterial(uniforms, false));
    const outer = new T.Mesh(geometry, fireBladeMaterial(uniforms, true));
    core.renderOrder = 1;
    outer.renderOrder = 2;
    draw.add(core, outer);

    const flame = sampleMaterial('flame', uniforms.sampleTime);
    const lobe = makeTongue();
    const wisps = Array.from({length: 6}, () => {
        const mesh = new T.Mesh(lobe, flame);
        mesh.renderOrder = 3;
        draw.add(mesh);
        return mesh;
    });
    const emberGeometry = new T.IcosahedronGeometry(.022, 0);
    const emberMaterial = new T.MeshBasicMaterial({color: 0xffa034, toneMapped: false});
    const sparks = Array.from({length: 19}, () => {
        const mesh = new T.Mesh(emberGeometry, emberMaterial);
        draw.add(mesh);
        return mesh;
    });
    const up = new T.Vector3(0, 1, 0);
    const away = new T.Vector3();

    function pose(at) {
        const still = at === null;
        const t = still ? .42 : at;
        const coil = ease(phase(t, 0, .19));
        const grow = ease(phase(t, .13, .39));
        const edge = ease(phase(t, .23, .42));
        const strike = ease(phase(t, .45, .69));
        const release = ease(phase(t, .77, 1));
        const spread = 1 - release;
        uniforms.sampleTime.value = t * 2.7;
        uniforms.reach.value = (.04 + .96 * grow) * (1 - .65 * release);
        uniforms.edgeWidth.value = (.12 + .88 * edge) * (1 - .75 * release);
        uniforms.fade.value = ease(phase(t, .13, .23)) * spread;
        core.visible = outer.visible = uniforms.fade.value > 0;
        draw.position.set(still ? 0 : -.15 * (1 - coil) + .32 * strike - .25 * release,
            still ? 0 : -.17 * coil + .56 * strike - .13 * release, 0);
        draw.rotation.set(still ? -.11 : -.15 + .34 * coil - .27 * strike,
            still ? -.13 : -.22 + .41 * strike * spread, still ? .35 : .19 - .50 * coil + 1.24 * strike);

        // 火瓣先绕向剑根，剑脊伸出后随火流往刃根和两侧倒伏。
        wisps.forEach((mesh, i) => {
            const side = i % 2 === 0 ? 1 : -1;
            const angle = i * 2.4 + coil * 2.1;
            const radius = (1 - coil) * (.62 + (i % 3) * .12);
            const along = i < 3 ? -.50 - .044 * i : -.60 + grow * (.28 + (i - 3) * .42);
            mesh.position.set(lerp(-.59, along, edge) + Math.cos(angle) * radius * .68,
                Math.sin(angle) * radius + side * edge * (i < 3 ? .035 + i * .024 : .085),
                Math.cos(angle) * radius * .46 + side * .04 * edge);
            away.set(lerp(Math.cos(angle) * .84, -1, coil), lerp(Math.sin(angle), side * (.27 + strike * .22), coil),
                Math.cos(angle) * .28 * (1 - coil)).normalize();
            mesh.quaternion.setFromUnitVectors(up, away);
            const pulse = .89 + .11 * Math.sin(t * 56 + i * 1.73);
            const size = pulse * (.64 + (i % 3) * .12) * spread;
            mesh.scale.set(size * (1.65 - edge * .94), size * (2.10 + edge * .32 + strike * .7), size * 1.15);
            mesh.visible = spread > .012;
        });

        sparks.forEach((spark, i) => {
            const angle = i * 2.39996 + t * 7;
            const scatter = phase(t, .72, 1);
            const age = (t * (3.1 + i * .04) + i * .167) % 1;
            const radius = ((1 - coil) * .57 + .12 + .47 * scatter) * (.49 + age * .69);
            spark.visible = !still && t < 1;
            spark.position.set(-.59 + grow * ((i % 7) * .27 - age * .37) + Math.cos(angle) * radius * .66 - scatter * .81,
                Math.sin(angle) * radius + scatter * .35, Math.cos(angle) * radius * .72);
            spark.scale.setScalar(Math.sin(age * Math.PI) * (.37 + (i % 5) * .14) * (1 - scatter));
        });
    }
    return {model, pose, span: 2.92};
}

export function sampleModel(id) {
    const view = id === 'fire-sword' ? fireSwordModel() : id.endsWith('-sword') ? swordModel(id.split('-')[0]) : shardModel(id === 'ice');
    view.axis = new T.Vector3(0, 1, 0);
    view.pose(null);
    return view;
}
