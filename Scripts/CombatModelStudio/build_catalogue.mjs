/** 生成可直接打开的本地目录，只读取制作几何、发布描述和器物资源。 */
import {mkdirSync, readdirSync, readFileSync, writeFileSync, cpSync} from 'node:fs';
import {basename, dirname, join, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {artifactFamilies, formFilters, formLabel} from './catalogue_labels.mjs';

const studio = dirname(fileURLToPath(import.meta.url));
const root = resolve(studio, '../..');
const output = resolve(process.argv[2] ?? join(root, 'artifacts/combat-model-catalogue'));
const forms = join(root, 'Content/Forms');
const authored = join(root, 'artifacts/skill_rebuild/form_sources');
const artifacts = join(root, 'Content/Artifacts/AppearanceCatalog/Models');
const files = (dir, suffix) => readdirSync(dir).filter(name => name.endsWith(suffix)).sort();
const text = path => readFileSync(path, 'utf8');
const json = path => JSON.parse(text(path));
const safeJSON = value => JSON.stringify(value).replaceAll('<', '\\u003c');
const locale = json(join(root, 'Locales/construction_editor/cz.json'));
const version = json(join(root, 'mod.json')).version;
const entries = [];
const meshes = new Map();

mkdirSync(join(output, 'models'), {recursive: true});
for (const filename of files(authored, '.json')) {
    const model = json(join(authored, filename));
    for (const part of model.Parts) meshes.set(model.Id + '_' + part.Id, part);
}

function add(info, geometry) {
    entries.push(info);
    if (!geometry) return;
    info.file = 'models/' + info.key + '.js';
    writeFileSync(join(output, info.file), 'window.catalogueData(' + safeJSON(info.key) + ',' + safeJSON(geometry) + ');');
}

const materialCode = text(join(root, 'Source/Core/Visuals/Forms/FormResource.cs'));
const surfaces = {};
for (const [, name, kind, color, roughness] of materialCode.matchAll(/"([^"]+)" => \(([\d.]+)f, new Color\(([^)]+)\), ([\d.]+)f\)/g)) {
    surfaces[name] = {kind: Number(kind), color: color.split(',').map(value => parseFloat(value)), roughness: Number(roughness)};
}
for (const [, name, kind, shade, roughness] of materialCode.matchAll(/"([^"]+)" => \(([\d.]+)f, Color\.(white|black), ([\d.]+)f\)/g)) {
    const value = shade === 'white' ? 1 : 0;
    surfaces[name] = {kind: Number(kind), color: [value, value, value], roughness: Number(roughness)};
}

for (const filename of files(forms, '.json')) {
    const form = json(join(forms, filename));
    const parts = form.Parts.map(part => {
        const mesh = meshes.get(basename(part.MeshAsset, '.asset'));
        if (!mesh || Boolean(mesh.Skin) !== Boolean(part.Skin)) {
            throw new Error(form.Id + ' 缺少对应制作网格 ' + part.MeshAsset + '。先按 README 生成形体资料。');
        }
        if (!surfaces[part.Surface]) throw new Error(form.Id + ' 缺少材质颜色 ' + part.Surface);
        return {
            id: part.Id, surface: part.Surface, control: part.Control, skin: part.Skin,
            positions: mesh.Positions, normals: mesh.Normals, triangles: mesh.Triangles,
            ...(part.Skin ? {indices: mesh.SkinIndices, weights: mesh.SkinWeights} : {}),
            ...(part.HasBuildData ? {build: mesh.BuildData} : {}),
        };
    });
    // 与游戏读取旧动作时使用相同的缺省成形与淡去数值。
    const motions = form.Motions.map(motion => ({
        ...motion, Keys: motion.Keys.map(key => ({Build: 1, Fade: 0, ...key})),
    }));
    add({
        key: form.Id, name: formLabel(form.Id, locale), type: parts.length ? '形体' : '动态效果',
        ...formFilters(form),
        motions: motions.map(({Id, Duration, Loop}) => ({id: Id, seconds: Duration, loop: Loop})),
        parts: parts.length,
    }, parts.length ? {parts, controls: form.Controls, motions, up: form.Up} : null);
}

const oldModels = {cloud: '云体', flame: '焰体', wave: '卷浪', dragon: '龙形', avatar: '法相'};
const oldData = join(root, 'Content/CombatModels');
for (const filename of files(oldData, '.json')) {
    const key = basename(filename, '.json');
    add({key: 'classic-' + key, name: oldModels[key], type: '早期共用模型', school: '早期共用',
        uses: ['招式主体'], motions: [], parts: 1}, json(join(oldData, filename)));
}

for (const item of readdirSync(artifacts, {withFileTypes: true}).filter(item => item.isDirectory())) {
    const folder = join(artifacts, item.name);
    const family = artifactFamilies[item.name.split('_')[0].replace(/3d$/, '')];
    if (!family) throw new Error('缺少法宝分类 ' + item.name);
    for (const filename of files(folder, '.obj')) {
        const variant = basename(filename, '.obj');
        const object = text(join(folder, filename));
        const mtl = /^mtllib\s+(.+)$/m.exec(object)?.[1]?.trim();
        add({
            key: item.name + '-' + variant, name: variant.replaceAll('_', ' '), type: '法宝外观部件',
            school: '法宝 · ' + family, uses: ['法宝部件'], partGroup: item.name, motions: [],
        }, {object, materials: mtl ? text(join(folder, mtl)) : ''});
    }
}
if (new Set(entries.map(entry => entry.key)).size !== entries.length) throw new Error('模型编号重复');

const modules = {
    core: text(join(studio, 'vendor/three.core.min.js')),
    three: text(join(studio, 'vendor/three.module.min.js')),
    orbit: text(join(studio, 'vendor/OrbitControls.js')),
    obj: text(join(studio, 'node_modules/three/examples/jsm/loaders/OBJLoader.js')),
    mtl: text(join(studio, 'node_modules/three/examples/jsm/loaders/MTLLoader.js')),
    hull: text(join(studio, 'node_modules/three/examples/jsm/math/ConvexHull.js')),
    convex: text(join(studio, 'node_modules/three/examples/jsm/geometries/ConvexGeometry.js')),
    viewer: text(join(studio, 'catalogue_viewer.mjs')),
    app: text(join(studio, 'catalogue_app.mjs')),
    sampleMaterials: text(join(studio, 'catalogue_sample_materials.mjs')),
    sharedShapeGeometry: text(join(studio, 'shared_shape_geometry.mjs')),
    samples: text(join(studio, 'catalogue_samples.mjs')),
    compare: text(join(studio, 'catalogue_compare.mjs')),
};
const page = text(join(studio, 'catalogue.html'))
    .replace('<!-- CATALOGUE_STYLES -->', () => '<style>' + text(join(studio, 'catalogue.css')) + '</style>')
    .replace('<!-- CATALOGUE_DATA -->', () => safeJSON({version, entries, surfaces, modules}));
writeFileSync(join(output, 'index.html'), page);
cpSync(join(studio, 'node_modules/three/LICENSE'), join(output, 'Three-LICENSE.txt'));
console.log(entries.length + ' 个条目，目录：' + join(output, 'index.html'));
