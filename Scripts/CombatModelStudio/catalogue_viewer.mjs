import * as T from 'three';
import {OrbitControls} from './orbit';
import {OBJLoader} from './obj';
import {MTLLoader} from './mtl';

const up = new T.Vector3(0, 1, 0);
const identity = new T.Matrix4();

function makeMaterial(surface, hasBuild) {
    const [r, g, b, alpha = 1] = surface.color;
    const color = new T.Color(r, g, b);
    const metalness = [0, 7].includes(surface.kind) ? 0.35 : 0;
    const emissive = [6, 14, 15, 19, 20, 26, 28, 30].includes(surface.kind) ? color : 0x000000;
    const material = new T.MeshStandardMaterial({
        color, emissive, emissiveIntensity: 0.28, roughness: surface.roughness, metalness,
        opacity: alpha, transparent: alpha < 0.99, depthWrite: alpha >= 0.99, side: T.DoubleSide,
    });
    if (hasBuild) {
        const build = {value: 1};
        material.userData.build = build;
        material.onBeforeCompile = shader => {
            shader.uniforms.formProgress = build;
            shader.vertexShader = 'uniform float formProgress;\nattribute vec4 buildPoint;\n' +
                shader.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\n' +
                    'transformed = mix(buildPoint.xyz, transformed, clamp((formProgress - buildPoint.w) / 0.04, 0.0, 1.0));');
        };
    }
    return material;
}

function formModel(data, surfaces) {
    const model = new T.Group();
    const bones = data.controls.map(() => new T.Bone());
    const index = new Map(data.controls.map((control, i) => [control.Id, i]));
    data.controls.forEach((control, i) => {
        const bone = bones[i];
        (bones[index.get(control.Parent)] ?? model).add(bone);
        bone.position.fromArray(control.Position);
        bone.quaternion.fromArray(control.Rotation).normalize();
    });
    model.updateMatrixWorld(true);
    const skeleton = bones.length ? new T.Skeleton(bones) : null;
    const materials = [];
    for (const part of data.parts) {
        const geometry = new T.BufferGeometry();
        geometry.setAttribute('position', new T.Float32BufferAttribute(part.positions, 3));
        geometry.setAttribute('normal', new T.Float32BufferAttribute(part.normals, 3));
        geometry.setIndex(part.triangles);
        if (part.build) geometry.setAttribute('buildPoint', new T.Float32BufferAttribute(part.build, 4));

        const material = makeMaterial(surfaces[part.surface], Boolean(part.build));
        materials.push({material, opacity: material.opacity});
        if (part.skin) {
            geometry.setAttribute('skinIndex', new T.Uint16BufferAttribute(part.indices, 4));
            geometry.setAttribute('skinWeight', new T.Float32BufferAttribute(part.weights, 4));
            const mesh = new T.SkinnedMesh(geometry, material);
            mesh.bind(skeleton, identity);
            mesh.frustumCulled = false;
            model.add(mesh);
        } else {
            const mesh = new T.Mesh(geometry, material);
            const control = index.get(part.control);
            if (control === undefined) model.add(mesh);
            else {
                bones[control].add(mesh);
                mesh.matrix.copy(skeleton.boneInverses[control]);
                mesh.matrixAutoUpdate = false;
            }
        }
    }
    const nextPosition = new T.Vector3();
    const nextRotation = new T.Quaternion();
    function pose(clip, time) {
        const motion = data.motions[clip];
        if (!motion) {
            data.controls.forEach((control, i) => {
                bones[i].position.fromArray(control.Position);
                bones[i].quaternion.fromArray(control.Rotation).normalize();
            });
            updateSurfaces(1, 0);
            return;
        }
        const keys = motion.Keys;
        let upper = keys.findIndex(key => key.At > time);
        if (upper < 1) upper = keys.length - 1;
        const a = keys[upper - 1], b = keys[upper];
        const mix = T.MathUtils.clamp((time - a.At) / (b.At - a.At), 0, 1);
        bones.forEach((bone, i) => {
            bone.position.fromArray(a.Positions, i * 3).lerp(nextPosition.fromArray(b.Positions, i * 3), mix);
            bone.quaternion.fromArray(a.Rotations, i * 4).normalize()
                .slerp(nextRotation.fromArray(b.Rotations, i * 4).normalize(), mix);
        });
        updateSurfaces(T.MathUtils.lerp(a.Build, b.Build, mix), T.MathUtils.lerp(a.Fade, b.Fade, mix));
    }
    function updateSurfaces(progress, fade) {
        for (const {material, opacity} of materials) {
            material.opacity = opacity * (1 - fade);
            material.transparent = material.opacity < 0.99;
            material.depthWrite = !material.transparent;
            if (material.userData.build) material.userData.build.value = progress;
        }
    }
    return {model, pose, skeleton, axis: new T.Vector3().fromArray(data.up ?? [0, 1, 0]).normalize()};
}

function classicModel(data, key) {
    const geometry = new T.BufferGeometry();
    const positions = [], normals = [], colors = [];
    const tint = new T.Color({cloud: 0xabc5d9, flame: 0xff7c30, wave: 0x71c8e5, dragon: 0xf2cb76, avatar: 0xacccf1}[key]);
    for (const [i, vertex] of data.triangles.entries()) {
        const start = vertex * 3;
        positions.push(...data.positions.slice(start, start + 3));
        normals.push(...data.normals.slice(start, start + 3));
        const packed = data.colors[Math.floor(i / 3)];
        colors.push(tint.r * (packed & 255) / 255, tint.g * ((packed >>> 8) & 255) / 255, tint.b * ((packed >>> 16) & 255) / 255);
    }
    geometry.setAttribute('position', new T.Float32BufferAttribute(positions, 3));
    geometry.setAttribute('normal', new T.Float32BufferAttribute(normals, 3));
    geometry.setAttribute('color', new T.Float32BufferAttribute(colors, 3));
    return {
        model: new T.Mesh(geometry, new T.MeshStandardMaterial({vertexColors: true, side: T.DoubleSide})),
        axis: new T.Vector3(0, 0, 1),
    };
}

function artifactModel(data) {
    const loader = new OBJLoader();
    if (data.materials) loader.setMaterials(new MTLLoader().parse(data.materials));
    return {model: loader.parse(data.object), axis: up};
}

function studioReflection() {
    const canvas = document.createElement('canvas');
    canvas.width = 256;
    canvas.height = 128;
    const context = canvas.getContext('2d');
    context.fillStyle = '#3a404b';
    context.fillRect(0, 0, 256, 128);
    for (const [x, y, width, height, color] of [
        [42, 20, 76, 26, '#fff3df'], [144, 30, 41, 63, '#d5e7ff'],
        [203, 13, 37, 34, '#eeeeee'], [20, 82, 90, 10, '#c7b497'],
    ]) {
        context.fillStyle = color;
        context.fillRect(x, y, width, height);
    }
    const texture = new T.CanvasTexture(canvas);
    texture.colorSpace = T.SRGBColorSpace;
    texture.mapping = T.EquirectangularReflectionMapping;
    return texture;
}

export function createViewer(stage, surfaces, onFrame, {studio = false, refractionGrid = false, onView} = {}) {
    const renderer = new T.WebGLRenderer({antialias: true, alpha: true});
    renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
    renderer.toneMapping = T.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.22;
    stage.prepend(renderer.domElement);
    renderer.domElement.setAttribute('aria-label', '三维模型，可拖动旋转、滚轮或双指缩放');
    const scene = new T.Scene();
    const camera = new T.PerspectiveCamera(39, 1, 0.02, 90);
    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    if (onView) controls.addEventListener('change', () => onView({
        position: camera.position, target: controls.target,
    }));
    controls.minDistance = 1.6;
    controls.maxDistance = 13;
    const hemisphere = new T.HemisphereLight(0xfff4e5, 0x48515e, 2.6);
    const key = new T.DirectionalLight(0xffecd2, 3.1);
    key.position.set(4, 6, 5);
    const rim = new T.DirectionalLight(0xbcd6ff, 1.9);
    rim.position.set(-3, 3, -4);
    scene.add(hemisphere, key, rim);
    const grid = refractionGrid ? new T.GridHelper(12, 24, 0x4c6271, 0x354853)
        : new T.GridHelper(12, 24, 0x51616e, 0x38434c);
    grid.position.y = -1.17;
    // 折射会读取不透明物体的图像，飞冰用较暗的实色网格作参照。
    grid.material.transparent = !refractionGrid;
    grid.material.opacity = refractionGrid ? 1 : studio ? .20 : .58;
    if (studio) {
        hemisphere.intensity = 1.35;
        key.intensity = 2.7;
        rim.intensity = 2.1;
        scene.background = new T.Color(0x252e39);
        scene.environment = studioReflection();
        scene.environmentIntensity = 1.25;
    }
    scene.add(grid);
    const holder = new T.Group();
    scene.add(holder);
    let current = null;

    function resize() {
        if (!stage.clientWidth || !stage.clientHeight) return;
        camera.aspect = stage.clientWidth / stage.clientHeight;
        camera.updateProjectionMatrix();
        renderer.setSize(stage.clientWidth, stage.clientHeight, false);
    }
    const observer = new ResizeObserver(resize);
    observer.observe(stage);
    function reset() {
        const distance = (studio ? 4.20 : 4.75) * Math.max(1, 0.88 / camera.aspect);
        if (studio) camera.position.set(.19 * distance, .29 * distance, .94 * distance);
        else camera.position.set(0.62 * distance, 0.36 * distance, 0.69 * distance);
        controls.target.set(0, -0.02, 0);
        controls.update();
    }
    function clear() {
        if (!current) return;
        const disposed = new Set();
        current.model.traverse(object => {
            if (!object.geometry) return;
            disposed.add(object.geometry);
            for (const material of [object.material].flat()) disposed.add(material);
        });
        for (const resource of disposed) resource.dispose();
        current.skeleton?.dispose();
        holder.clear();
        current = null;
    }
    function show(entry, payload) {
        showModel(!payload ? null : entry.type === '形体' ? formModel(payload, surfaces)
            : entry.type === '法宝外观部件' ? artifactModel(payload) : classicModel(payload, entry.key.slice(8)));
    }
    function showModel(view) {
        clear();
        if (!view) return;
        current = view;
        const mount = new T.Group();
        mount.add(current.model);
        mount.quaternion.setFromUnitVectors(current.axis, up);
        // 装台只调整查看尺度，原模型各部件和姿态仍在同一坐标内。
        const bounds = new T.Box3().setFromObject(mount);
        const center = current.span ? new T.Vector3() : bounds.getCenter(new T.Vector3());
        const max = current.span ?? Math.max(...bounds.getSize(new T.Vector3()).toArray());
        const scale = 2.25 / (max || 1);
        mount.scale.setScalar(scale);
        mount.position.copy(center).multiplyScalar(-scale);
        holder.add(mount);
        reset();
    }
    function zoom(inward) {
        const offset = camera.position.clone().sub(controls.target);
        const distance = T.MathUtils.clamp(offset.length() * (inward ? 0.81 : 1.23),
            controls.minDistance, controls.maxDistance);
        camera.position.copy(controls.target).add(offset.setLength(distance));
        controls.update();
    }
    function setView({position, target}) {
        camera.position.copy(position);
        controls.target.copy(target);
        controls.update();
    }
    function dispose() {
        renderer.setAnimationLoop(null);
        observer.disconnect();
        controls.dispose();
        clear();
        grid.geometry.dispose();
        grid.material.dispose();
        scene.environment?.dispose();
        renderer.dispose();
        renderer.forceContextLoss();
        renderer.domElement.remove();
    }
    resize();
    reset();
    renderer.setAnimationLoop(time => {
        if (!stage.clientWidth) return;
        onFrame(time);
        controls.update();
        renderer.render(scene, camera);
    });
    return {show, showModel, reset, zoom, setView, dispose, pose: (clip, time) => current?.pose?.(clip, time)};
}
