/** 浏览器和游戏从同一组碎块、剑身与冰裂几何制作，游戏只加载已导出的部件。 */
import * as T from 'three';
import {bladeGeometry, bladeSections, guardGeometry, iceFractureGeometry, makeTongue, shardGeometry} from './shared_shape_geometry.mjs';
import {formation, forming, motion, part, skin, structure, surfaceData, write} from './form_export.mjs';

const root = {Id: 'root', Position: [0, 0, 0], Rotation: [0, 0, 0, 1]};
const facing = {Forward: [0, 0, 1], Up: [0, 1, 0]};
const axes = new T.Matrix4().set(0, 1, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 1);
const source = 'forms_shared_shapes.mjs';
const progress = (value, start, end) => T.MathUtils.smoothstep(value, start, end);

/** 顺着预览的剑尖方向置为游戏前向，并给需要材质细节的面保留表面坐标。 */
export function orient(geometry, shift = 0) {
    geometry.applyMatrix4(axes).translate(0, 0, shift);
    if (geometry.getAttribute('uv')) return geometry;
    const positions = geometry.getAttribute('position');
    const coords = [];
    for (let i = 0; i < positions.count; i++) {
        coords.push(positions.getX(i) + .5, positions.getZ(i) * .5 + .5);
    }
    geometry.setAttribute('uv', new T.Float32BufferAttribute(coords, 2));
    return geometry;
}

/** 碎块沿指定尺寸制作；壳和内裂面使用完全相同的变换。 */
export function sizedShard(ice, size, centre, roll = 0) {
    const body = orient(shardGeometry(ice));
    body.computeBoundingBox();
    const box = body.boundingBox;
    const middle = box.getCenter(new T.Vector3());
    const extent = box.getSize(new T.Vector3());
    const scale = new T.Vector3(...size).divide(extent);
    function fit(geometry) {
        geometry.userData.keepWinding = true;
        return geometry.translate(-middle.x, -middle.y, -middle.z)
            .scale(scale.x, scale.y, scale.z).rotateZ(roll).translate(...centre);
    }
    fit(body);
    if (ice) {
        const depth = Math.min(size[0], size[1]);
        surfaceData(body, point => T.MathUtils.lerp(depth * .76, depth * .10,
            progress((point.z - centre[2]) / size[2], -.23, .48)));
        body.userData.smoothSeams = false;
    }
    return {body, fracture: () => fit(orient(iceFractureGeometry()))};
}

function publishShard(ice) {
    const id = ice ? 'ice_shared_shard' : 'rock_shared_shard';
    const form = orient(shardGeometry(ice));
    const parts = [];
    const roles = {core: ['projectile.body', 'projectile.core']};
    if (ice) {
        surfaceData(form, point => T.MathUtils.lerp(.43, .052, progress(point.z, -.65, 1.30)));
        form.userData.smoothSeams = false;
        const fractures = orient(iceFractureGeometry());
        parts.push(part('core', form, 'shared_clear_ice', [0, 0, 0], 'root'));
        parts.push({...part('fractures', fractures, 'shared_ice_fracture', [0, 0, 0], 'root'), UseMatterSurface: false});
        roles.fractures = ['decoration'];
    } else {
        parts.push(part('core', form, 'stone_strata', [0, 0, 0], 'root'));
    }
    const contacts = ice
        ? [
            {A: [0, 0, -.61], B: [.011, 0, .32], Radius: .227},
            {A: [.011, 0, .29], B: [.085, 0, .94], Radius: .121},
        ]
        : [{A: [0, 0, -.64], B: [0, 0, .60], Radius: .32}];
    write(id, parts, [{Id: 'root', Part: 0, Position: [0, 0, 0], Direction: [0, 0, 1], Control: 'root'}],
        contacts.map((contact, i) => ({Id: 'core_' + i, Part: 0, AControl: 'root', BControl: 'root', ...contact})),
        [root], [], false, {...facing, HideBelowGround: true},
        structure('rigid', source, 'publishShard', {ice: +ice}, roles));
}

const bladeLength = bladeSections.at(-1)[0] - bladeSections[0][0];
const bladeOrigin = -bladeSections[0][0];
const alongBlade = point => point.z / bladeLength;

function swordBlade(kind) {
    const geometry = orient(bladeGeometry(kind), bladeOrigin);
    if (kind === 'fire') {
        const width = geometry.getAttribute('acrossBlade'), uv = geometry.getAttribute('uv');
        for (let i = 0; i < width.count; ++i) uv.setX(i, width.getX(i));
    }
    if (kind === 'ice') {
        surfaceData(geometry, point => .04 + .42 * (1 - progress(point.z, 0, bladeLength)));
        geometry.userData.smoothSeams = false;
    }
    skin(geometry, () => [[0, 1]]);
    return formation(geometry, alongBlade, point => new T.Vector3(0, 0, point.z));
}

function publishSword(kind) {
    const fire = kind === 'fire', ice = kind === 'ice';
    const controls = [root];
    const roles = {blade: ['blade.edge', 'blade.spine']};
    const surface = fire ? 'shared_fire_blade' : ice ? 'shared_clear_ice' : 'gold';
    const parts = [part('blade', swordBlade(kind), surface)];
    if (fire) {
        for (let i = 0; i < 5; ++i) {
            const id = 'flame_' + i;
            const side = i % 2 ? -1 : 1;
            const pin = [side * (.035 + i * .017), side * .028, i < 3 ? -.065 - i * .085 : (i - 2) * .3];
            controls.push({Id: id, Parent: 'root', Position: pin, Rotation: [0, 0, 0, 1]});
            const puff = orient(makeTongue()).scale(.88, .86, 1.26).rotateY(Math.PI).translate(...pin);
            parts.push({...part(id, puff, 'shared_fire_wisp', pin, id), UseMatterSurface: false});
            roles[id] = ['decoration'];
        }
    } else {
        const guard = orient(guardGeometry(), bladeOrigin);
        const grip = new T.CylinderGeometry(.075, .057, .52, ice ? 6 : 12).rotateX(Math.PI / 2).translate(0, 0, -.30);
        parts.push({...part('guard', guard, surface, [0, 0, 0], 'root'), UseMatterSurface: false},
            {...part('grip', grip, ice ? 'ice' : 'leather', [0, 0, -.30], 'root'), UseMatterSurface: false});
        roles.guard = ['weapon.guard'];
        roles.grip = ['weapon.grip'];
    }
    const contacts = [[.03, .50, .076], [.50, 1.01, .071], [1.01, 1.51, .060], [1.51, bladeLength, .033]]
        .map(([from, to, radius], i) => ({
            Id: 'edge_' + i, Part: 0, A: [0, 0, from], B: [0, 0, to], Radius: radius,
            AControl: 'root', BControl: 'root',
            BuildRange: [.96 * from / bladeLength, .96 * to / bladeLength + .04], BuildAlong: true,
        }));
    const seconds = fire ? .78 : ice ? .57 : .47;
    const growing = motion('form', seconds, false, controls, 28, (index, t, control) => {
        if (index === 0) return {};
        const settle = progress(t, 0, .68);
        const angle = index * 2.39996 + settle * 2.65;
        const radius = (1 - settle) * (.33 + (index % 3) * .14);
        const [x, y, z] = control.Position;
        return {
            position: [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius, z - .24 * (1 - settle)],
            rotation: new T.Quaternion().setFromAxisAngle(new T.Vector3(0, 0, 1), angle * (1 - settle)).toArray(),
        };
    }, [{Id: 'ready', At: seconds}]);
    write(kind + '_shared_sword', parts, [
        {Id: 'root', Part: 0, Position: [0, 0, 0], Direction: [0, 0, 1], Control: 'root'},
        {Id: 'tip', Part: 0, Position: [0, 0, bladeLength], Direction: [0, 0, 1], Control: 'root', BuildAt: .96},
    // 极低的成形进度允许先显示火瓣，锋面接触仍要等实际成形越过剑根。
    ], contacts, controls, [forming(growing, p => Math.max(fire ? .008 : 0, progress(p, fire ? .25 : .06, 1)))],
    false, facing, structure(fire ? 'volume' : 'rigid', source, 'publishSword', {bladeLength, seconds}, roles));
}

export function makeSharedShapes() {
    publishShard(false);
    publishShard(true);
    for (const kind of ['gold', 'ice', 'fire']) publishSword(kind);
}
