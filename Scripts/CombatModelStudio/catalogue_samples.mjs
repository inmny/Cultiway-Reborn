import * as T from 'three';
import {ConvexGeometry} from './convex';
import {fireBladeMaterial, iceFractureMaterial, sampleMaterial} from './sample-materials';

const clamp = value => T.MathUtils.clamp(value, 0, 1);
const ease = value => T.MathUtils.smoothstep(value, 0, 1);
const phase = (time, from, to) => clamp((time - from) / (to - from));
const lerp = T.MathUtils.lerp;
const vector = values => new T.Vector3(...values);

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

// 同一套切面和三角形，冰只收紧厚度并把前缘拉尖。
const shardCorners = [
    [-1.03,-.10,-.20], [-.94,.33,.15], [-.64,.66,.08], [-.31,.74,-.42], [.30,.65,-.42],
    [.75,.31,-.50], [.97,.15,-.17], [1.03,.08,.15], [.68,.26,.45], [.18,.55,.54],
    [-.22,.51,.57], [-.68,.16,.43], [-.92,-.31,.12], [-.61,-.65,.07], [-.22,-.57,.48],
    [.24,-.44,.56], [.69,-.36,.36], [.65,-.43,-.03], [.26,-.63,-.33], [-.24,-.54,-.51],
    [-.61,-.31,-.51], [-.53,.15,-.66], [.26,.11,-.61],
];

/** 两条断裂折面和少量细泡都位于外壳以内，随飞冰转动与折射。 */
function addIceInterior(core) {
    const folds = [
        [
            [[-.80,-.20,.09],[-.62,-.11,.15],[-.38,-.12,.13],[-.24,.062,.19],[-.03,.15,.13],[.32,.23,.043],[.59,.24,.015]],
            [[-.78,-.32,.018],[-.54,-.265,-.06],[-.41,-.19,-.14],[-.20,-.08,-.12],[.02,-.012,-.13],[.30,.15,-.08],[.58,.23,-.02]],
        ],
        [
            [[-.38,-.12,.13],[-.21,-.19,.14],[-.103,-.225,.12],[.095,-.20,.09],[.23,-.25,.03]],
            [[-.32,-.11,-.09],[-.13,-.17,-.06],[-.08,-.17,-.01],[.09,-.16,-.04],[.23,-.22,-.03]],
        ],
    ];
    const positions = [], uv = [];
    for (const [ridge, fringe] of folds) {
        for (let i = 0; i < ridge.length - 1; ++i) {
            for (const [row, j] of [[0,i],[1,i],[0,i+1],[1,i],[1,i+1],[0,i+1]]) {
                positions.push(...(row ? fringe[j] : ridge[j]));
                uv.push(j / (ridge.length - 1), row);
            }
        }
    }
    const geometry = new T.BufferGeometry();
    geometry.setAttribute('position', new T.Float32BufferAttribute(positions, 3));
    geometry.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
    core.add(new T.Mesh(geometry, iceFractureMaterial()));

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
    const geometry = new ConvexGeometry(shardCorners.map(vector));
    if (ice) {
        const positions = geometry.attributes.position;
        for (let i = 0; i < positions.count; ++i) {
            const x = positions.getX(i), y = positions.getY(i), z = positions.getZ(i);
            const tip = Math.pow(clamp((x + 1) / 2), 2.7);
            positions.setXYZ(i, x * .99 + .32 * tip + .17 * y, y * (.81 - .43 * tip) + .10 * x, z * (.79 - .46 * tip));
        }
        geometry.computeVertexNormals();
    }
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

// 正反两面的中脊、刃肩和刃口共用下列截面，端面和尖端封闭。
const bladeSections = [
    [-.59,.19,.075], [-.51,.23,.082], [-.23,.229,.088], [.15,.206,.078],
    [.46,.182,.068], [.76,.153,.057], [.99,.126,.045], [1.17,.078,.03], [1.36,0,0],
];
const bladeRim = [[1,0],[.58,.68],[0,1],[-.58,.68],[-1,0],[-.58,-.68],[0,-1],[.58,-.68]];
function bladeGeometry(kind) {
    const positions = [], source = [], triangles = [[], []], groups = [], acrossBlade = [];
    for (const [i, [x, width, depth]] of bladeSections.entries()) {
        const widest = kind === 'ice' ? [1, 1.12, 1.01, 1.09, .92, 1.02, 1.07, .92, 1][i] : 1;
        const shift = kind === 'ice' ? (i % 2 - .5) * .035 : 0;
        for (const [y, z] of bladeRim) source.push([x, width * y * widest + shift, depth * z * (kind === 'ice' ? 1.38 : 1)]);
    }
    function face(a, b, c, group) {
        for (const index of [a, b, c]) {
            positions.push(...source[index]);
            if (kind === 'fire') acrossBlade.push(Math.abs(bladeRim[index % 8][0]));
        }
        groups.push(group);
    }
    for (let cross = 0; cross < 8; ++cross) {
        const next = (cross + 1) % 8;
        const group = cross % 4 === 0 || cross % 4 === 3 ? 1 : 0;
        for (let row = 0; row < bladeSections.length - 1; ++row) {
            const a = row * 8 + cross, b = row * 8 + next;
            face(a, b, a + 8, group);
            if (row < bladeSections.length - 2) face(b, b + 8, a + 8, group);
        }
    }
    for (let i = 1; i < 7; ++i) face(0, i + 1, i, 1);
    const geometry = new T.BufferGeometry();
    geometry.setAttribute('position', new T.Float32BufferAttribute(positions, 3));
    if (kind === 'fire') geometry.setAttribute('acrossBlade', new T.Float32BufferAttribute(acrossBlade, 1));
    geometry.computeVertexNormals();
    groups.forEach((group, i) => triangles[group].push(i * 3, i * 3 + 1, i * 3 + 2));
    geometry.setIndex(triangles.flat());
    geometry.addGroup(0, triangles[0].length, 0);
    geometry.addGroup(triangles[0].length, triangles[1].length, 1);
    return geometry;
}

function guardGeometry() {
    const outline = [
        [-.030,-.36,.050], [.095,-.27,.055], [.131,-.14,.085], [.065,0,.103],
        [.131,.14,.085], [.095,.27,.055], [-.030,.36,.050], [-.070,.25,.070],
        [-.066,.1,.09], [-.090,0,.103], [-.066,-.1,.09], [-.070,-.25,.070],
    ];
    const points = outline.flatMap(([x, y, z]) => [new T.Vector3(x - .59, y, z), new T.Vector3(x - .59, y, -z)]);
    return new ConvexGeometry(points);
}

function makeTongue() {
    const geometry = new T.LatheGeometry([
        [0,0],[.056,.026],[.077,.060],[.080,.108],[.060,.153],[.029,.224],[0,.287],
    ].map(point => new T.Vector2(...point)), 14);
    const positions = geometry.attributes.position;
    for (let i = 0; i < positions.count; ++i) {
        const y = positions.getY(i), t = y / .287;
        positions.setXYZ(i, positions.getX(i) * 1.16 - .224 * t * t + .035 * Math.sin(t * 5),
            y, positions.getZ(i) * (.74 - .26 * t) + .051 * Math.sin(t * 6));
    }
    geometry.computeVertexNormals();
    return geometry;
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
