import * as T from 'three';
import {ConvexGeometry} from './convex';
import {sampleMaterial} from './sample-materials';

const clamp = value => T.MathUtils.clamp(value, 0, 1);
const ease = value => T.MathUtils.smoothstep(value, 0, 1);
const phase = (time, from, to) => clamp((time - from) / (to - from));
const lerp = T.MathUtils.lerp;
const vector = values => new T.Vector3(...values);

export const combinations = {
    shards: {
        title: '碎块 · 飞石与飞冰', seconds: 2.8, frames: [[0, '凝聚'], [.39, '出手'], [.72, '碎裂']],
        note: '共用一套碎块轮廓。看岩石的断面和层理、冰的薄边和裂层，以及出手后的重量差异。',
        samples: [
            {id: 'rock', name: '飞石', school: '土系', detail: '粗粝断层 · 翻滚砸落'},
            {id: 'ice', name: '飞冰', school: '冰系', detail: '薄边透光 · 尖端贯前'},
        ],
    },
    swords: {
        title: '剑形 · 金、冰、火', seconds: 2.7, frames: [[0, '凝剑'], [.45, '出剑'], [.67, '收势']],
        note: '共用剑尖、剑脊和双刃。看金属反光、冰晶厚薄和火焰贴合剑身的方式。',
        samples: [
            {id: 'gold-sword', name: '凝金剑', school: '金系', detail: '打磨刃面 · 提剑横斩'},
            {id: 'ice-sword', name: '凝冰剑', school: '冰系', detail: '晶化刃面 · 沿锋直刺'},
            {id: 'fire-sword', name: '凝火剑', school: '火系', detail: '炽热剑芯 · 回转上挑'},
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
    const material = sampleMaterial(ice ? 'ice' : 'rock', time);
    const core = new T.Mesh(geometry, material);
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
    const positions = [], source = [], triangles = [[], []], groups = [];
    for (const [i, [x, width, depth]] of bladeSections.entries()) {
        const widest = kind === 'ice' ? [1, 1.12, 1.01, 1.09, .92, 1.02, 1.07, .92, 1][i] : 1;
        const shift = kind === 'ice' ? (i % 2 - .5) * .035 : 0;
        for (const [y, z] of bladeRim) source.push([x, width * y * widest + shift, depth * z * (kind === 'ice' ? 1.38 : 1)]);
    }
    function face(a, b, c, group) {
        for (const index of [a, b, c]) positions.push(...source[index]);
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
        [0,0],[.057,.018],[.098,.063],[.092,.116],[.059,.171],[.025,.235],[0,.287],
    ].map(point => new T.Vector2(...point)), 14);
    const positions = geometry.attributes.position;
    for (let i = 0; i < positions.count; ++i) {
        const y = positions.getY(i), t = y / .287;
        positions.setXYZ(i, positions.getX(i) * 1.58 - .245 * t * t, y, positions.getZ(i) * (.62 - .27 * t) + .035 * Math.sin(t * 5));
    }
    geometry.computeVertexNormals();
    return geometry;
}

function swordModel(kind) {
    const model = new T.Group(), draw = new T.Group();
    model.add(draw);
    const time = {value: 0};
    const gold = kind === 'gold', ice = kind === 'ice';
    const main = sampleMaterial(gold ? 'gold' : ice ? 'ice' : 'ember', time);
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
    const tongues = [];
    const embers = [];
    if (!gold && !ice) {
        const flame = sampleMaterial('flame', time);
        const lobe = makeTongue();
        for (const [x, side, size, angle] of [
            [-.45, 1, 1.18, .15], [-.26, -1, .58, .19], [-.08, 1, .85, .27],
            [.34, -1, .94, .03], [.72, 1, .72, -.28], [1.02, 1, .42, .05],
        ]) {
            const tongue = new T.Mesh(lobe, flame);
            tongue.position.set(x, side * (.145 - x * .064), side * .024);
            tongue.rotation.x = side > 0 ? .21 : Math.PI - .26;
            tongue.rotation.z = angle;
            draw.add(tongue);
            tongues.push({tongue, size});
        }
        const sparkGeometry = new T.IcosahedronGeometry(.020, 0);
        const sparkMaterial = new T.MeshBasicMaterial({color: 0xffad42});
        for (let i = 0; i < 12; i++) {
            const spark = new T.Mesh(sparkGeometry, sparkMaterial);
            draw.add(spark);
            embers.push(spark);
        }
    }
    function pose(at) {
        const still = at === null;
        time.value = still ? .84 : at * 2.7;
        const gather = ease(phase(at, 0, .42));
        const strike = ease(phase(at, .45, .69));
        const finish = ease(phase(at, .65, 1));
        const drawAngle = ice ? .34 : gold ? .94 : -.61;
        const strikeAngle = ice ? -.14 : gold ? -1.16 : 1.31;
        draw.position.set(still ? 0 : lerp(-.42, .34, strike) - .26 * finish,
            still ? 0 : .10 * gather + (ice ? -.05 : gold ? -.23 : .39) * strike - .16 * finish, 0);
        draw.rotation.set(still ? -.11 : -.15 + .52 * gather - .49 * strike,
            still ? -.13 : -.22 + (ice ? -.11 : .74) * strike * (1 - finish),
            still ? .35 : .23 + drawAngle * gather + strikeAngle * strike);
        draw.scale.setScalar(still ? 1 : (.42 + .58 * gather) * (1 - .72 * finish));
        tongues.forEach(({tongue, size}, i) => {
            const pulse = Math.sin(i * 1.72 + time.value * 12);
            tongue.scale.set(size * (1 + .21 * strike), size * (1 + pulse * .21), size);
        });
        embers.forEach((spark, i) => {
            const age = (time.value * (1.12 + i * .022) + i * .238) % 1;
            spark.visible = !still && at > .21 && at < .94;
            spark.position.set(.97 - (i % 6) * .25 - age * (.40 + .28 * strike),
                (i % 2 ? 1 : -1) * (.13 + age * .48), Math.sin(i * 2 + age * 4) * .13);
            spark.scale.setScalar(Math.sin(age * Math.PI) * (.35 + i % 3 * .21));
        });
    }
    return {model, pose, span: 2.92};
}

export function sampleModel(id) {
    const view = id.endsWith('-sword') ? swordModel(id.split('-')[0]) : shardModel(id === 'ice');
    view.axis = new T.Vector3(0, 1, 0);
    view.pose(null);
    return view;
}
