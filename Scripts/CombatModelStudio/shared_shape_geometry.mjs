import * as T from 'three';
import {ConvexGeometry} from 'three/addons/geometries/ConvexGeometry.js';

// 同一套切面和三角形，冰只收紧厚度并把前缘拉尖。
const shardCorners = [
    [-1.03,-.10,-.20], [-.94,.33,.15], [-.64,.66,.08], [-.31,.74,-.42], [.30,.65,-.42],
    [.75,.31,-.50], [.97,.15,-.17], [1.03,.08,.15], [.68,.26,.45], [.18,.55,.54],
    [-.22,.51,.57], [-.68,.16,.43], [-.92,-.31,.12], [-.61,-.65,.07], [-.22,-.57,.48],
    [.24,-.44,.56], [.69,-.36,.36], [.65,-.43,-.03], [.26,-.63,-.33], [-.24,-.54,-.51],
    [-.61,-.31,-.51], [-.53,.15,-.66], [.26,.11,-.61],
];

export function shardGeometry(ice) {
    const geometry = new ConvexGeometry(shardCorners.map(point => new T.Vector3(...point)));
    if (ice) {
        const positions = geometry.attributes.position;
        for (let i = 0; i < positions.count; ++i) {
            const x = positions.getX(i), y = positions.getY(i), z = positions.getZ(i);
            const tip = Math.pow(T.MathUtils.clamp((x + 1) / 2, 0, 1), 2.7);
            positions.setXYZ(i, x * .99 + .32 * tip + .17 * y, y * (.81 - .43 * tip) + .10 * x, z * (.79 - .46 * tip));
        }
        geometry.computeVertexNormals();
    }
    return geometry;
}

/** 共用的两条断裂折面位于外壳以内，随冰体转动。 */
export function iceFractureGeometry() {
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
    return geometry;
}

// 正反两面的中脊、刃肩和刃口共用下列截面，端面和尖端封闭。
export const bladeSections = [
    [-.59,.19,.075], [-.51,.23,.082], [-.23,.229,.088], [.15,.206,.078],
    [.46,.182,.068], [.76,.153,.057], [.99,.126,.045], [1.17,.078,.03], [1.36,0,0],
];
const bladeRim = [[1,0],[.58,.68],[0,1],[-.58,.68],[-1,0],[-.58,-.68],[0,-1],[.58,-.68]];
export function bladeGeometry(kind, sections = bladeSections) {
    const positions = [], source = [], triangles = [[], []], groups = [], acrossBlade = [];
    for (const [i, [x, width, depth]] of sections.entries()) {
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
        for (let row = 0; row < sections.length - 1; ++row) {
            const a = row * 8 + cross, b = row * 8 + next;
            face(a, b, a + 8, group);
            if (row < sections.length - 2 || sections.at(-1)[1] > 0) face(b, b + 8, a + 8, group);
        }
    }
    for (let i = 1; i < 7; ++i) face(0, i + 1, i, 1);
    if (sections.at(-1)[1] > 0) {
        const end = (sections.length - 1) * 8;
        for (let i = 1; i < 7; ++i) face(end, end + i, end + i + 1, 1);
    }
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

export function guardGeometry() {
    const outline = [
        [-.030,-.36,.050], [.095,-.27,.055], [.131,-.14,.085], [.065,0,.103],
        [.131,.14,.085], [.095,.27,.055], [-.030,.36,.050], [-.070,.25,.070],
        [-.066,.1,.09], [-.090,0,.103], [-.066,-.1,.09], [-.070,-.25,.070],
    ];
    const points = outline.flatMap(([x, y, z]) => [new T.Vector3(x - .59, y, z), new T.Vector3(x - .59, y, -z)]);
    return new ConvexGeometry(points);
}

export function makeTongue() {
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
