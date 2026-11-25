import * as T from 'three';

const glslColor = hex => 'vec3(' + new T.Color(hex).toArray().map(value => value.toFixed(5)).join(', ') + ')';

const noise = `
    varying vec3 samplePosition;
    uniform float sampleTime;
    float grainHash(vec3 p) {
        p = fract(p * .3183099 + .17);
        p *= 17.;
        return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
    }
    float grain(vec3 p) {
        vec3 i = floor(p), u = fract(p);
        u = u * u * (3. - 2. * u);
        return mix(
            mix(mix(grainHash(i), grainHash(i + vec3(1,0,0)), u.x),
                mix(grainHash(i + vec3(0,1,0)), grainHash(i + vec3(1,1,0)), u.x), u.y),
            mix(mix(grainHash(i + vec3(0,0,1)), grainHash(i + vec3(1,0,1)), u.x),
                mix(grainHash(i + vec3(0,1,1)), grainHash(i + vec3(1,1,1)), u.x), u.y), u.z);
    }
    float mineral(vec3 p) {
        return .56 * grain(p) + .28 * grain(p * 2.11 + 17.) + .16 * grain(p * 4.27 + 31.);
    }
`;

const recipes = {
    rock: {
        options: {roughness: .88, metalness: .02},
        pattern: `
            float sediment = grain(samplePosition * vec3(11., 46., 13.));
            float weather = mineral(samplePosition * 8.);
            float layers = abs(sin((dot(samplePosition, vec3(.32,1.,.14)) + .075 * weather) * 37.));
            float mica = smoothstep(.72, .91, grain(samplePosition * 146.));
            vec3 slate = mix(${glslColor('#464341')}, ${glslColor('#9b8a76')}, smoothstep(.15, .84, weather));
            slate = mix(slate, ${glslColor('#51433b')}, .38 * sediment);
            slate = mix(slate, ${glslColor('#bcaa90')}, .20 * (1. - smoothstep(.04, .35, layers)) + .27 * mica);
            diffuseColor.rgb *= slate;
            sampleHeight = .011 * weather + .0035 * sediment + .0018 * mica;
        `,
    },
    ice: {
        options: {roughness: .18, transmission: .51, thickness: .52, ior: 1.31,
            clearcoat: .68, clearcoatRoughness: .14, attenuationColor: 0x65b8db, attenuationDistance: 2.2},
        pattern: `
            vec3 p = samplePosition;
            float frost = mineral(p * vec3(7., 18., 20.));
            float warp = mineral(p * 8. + 11.);
            float fracture = abs(sin((dot(p, vec3(1.8,-.65,.73)) + .72 * warp) * 20.));
            float cracks = (1. - smoothstep(.027,.21,fracture)) * smoothstep(.39,.71,warp);
            float pockets = smoothstep(.52,.79,frost);
            diffuseColor.rgb *= mix(${glslColor('#4694bd')}, ${glslColor('#e3f4ff')}, .26 + .53 * pockets + .21 * cracks);
            sampleRoughness = mix(.65, 1.85, pockets + .21 * cracks);
            sampleHeight = .0014 * frost + .0012 * cracks;
        `,
    },
    gold: {
        options: {roughness: .29, metalness: .91, clearcoat: .29, clearcoatRoughness: .27},
        pattern: `
            float brushed = grain(samplePosition * vec3(25., 240., 210.));
            float patina = mineral(samplePosition * 11.);
            diffuseColor.rgb *= mix(${glslColor('#b78537')}, ${glslColor('#f4d798')}, .22 + .66 * patina);
            sampleRoughness = .68 + .45 * brushed + .22 * patina;
            sampleHeight = .00009 * brushed;
        `,
    },
    bevel: {
        options: {roughness: .19, metalness: .96, clearcoat: .47, clearcoatRoughness: .18},
        pattern: `
            float brushed = grain(samplePosition * vec3(34., 202., 184.));
            diffuseColor.rgb *= mix(${glslColor('#be9a5c')}, ${glslColor('#fff0bb')}, .55 + .30 * brushed);
            sampleRoughness = .57 + .48 * brushed;
            sampleHeight = .00006 * brushed;
        `,
    },
    grip: {
        options: {roughness: .82},
        pattern: `
            float leather = mineral(samplePosition * 140.);
            diffuseColor.rgb *= mix(${glslColor('#121b1b')}, ${glslColor('#3e4a43')}, leather);
            sampleHeight = .0018 * leather;
        `,
    },
    ember: {
        options: {roughness: .54, metalness: .18, emissive: 0xffffff, emissiveIntensity: 1},
        pattern: `
            vec3 p = samplePosition;
            float plates = mineral(p * vec3(4., 27., 26.));
            float flow = mineral(p * vec3(3.6, 22., 18.) - vec3(sampleTime * 1.65, 0., .19 * sampleTime));
            float heat = smoothstep(.30,.85, .62 * flow + .23 * plates + smoothstep(-.55,1.13,p.x) * .26);
            diffuseColor.rgb *= mix(${glslColor('#291421')}, ${glslColor('#dc4b13')}, heat);
            sampleEmission = mix(${glslColor('#6e180c')} * .36, ${glslColor('#ffb837')} * 1.9, heat * heat);
            sampleHeight = .0048 * plates;
        `,
    },
    flame: {
        unlit: true,
        options: {transparent: true, depthWrite: false, blending: T.AdditiveBlending, toneMapped: false},
        pattern: `
            vec3 p = samplePosition;
            float drift = mineral(p * vec3(25., 17., 34.) - vec3(sampleTime * 2.1, sampleTime * 3.8, 0.));
            float heat = smoothstep(.06, .76, .69 * drift + .36 - p.y * 1.9);
            vec3 flame = mix(${glslColor('#f03904')}, ${glslColor('#ffaa24')}, heat);
            diffuseColor.rgb *= flame;
            diffuseColor.a *= clamp((1.17 - p.y * 3.8) * (.30 + .66 * drift), 0., .85);
        `,
    },
};

/** 以局部三维坐标上色，旋转模型时，层理和裂纹留在材料内部。 */
export function sampleMaterial(name, time) {
    const {options, pattern, unlit} = recipes[name];
    const material = unlit ? new T.MeshBasicMaterial(options) : new T.MeshPhysicalMaterial(options);
    material.customProgramCacheKey = () => 'catalogue-sample-' + name;
    material.onBeforeCompile = shader => {
        shader.uniforms.sampleTime = time;
        shader.vertexShader = 'varying vec3 samplePosition;\n' + shader.vertexShader.replace(
            '#include <begin_vertex>', '#include <begin_vertex>\nsamplePosition = position;');
        shader.fragmentShader = noise + shader.fragmentShader
            .replace('#include <color_fragment>', `#include <color_fragment>
                float sampleHeight = 0., sampleRoughness = 1.;
                vec3 sampleEmission = vec3(0.);
                ${pattern}`)
            .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor *= sampleRoughness;')
            .replace('#include <normal_fragment_maps>', `#include <normal_fragment_maps>
                vec3 sampleDx = dFdx(-vViewPosition), sampleDy = dFdy(-vViewPosition);
                vec3 sampleX = cross(sampleDy, normal), sampleY = cross(normal, sampleDx);
                float sampleDet = dot(sampleDx, sampleX);
                vec3 slope = dFdx(sampleHeight) * sampleX + dFdy(sampleHeight) * sampleY;
                normal = normalize(max(abs(sampleDet), 1e-8) * normal - sign(sampleDet) * slope);
            `)
            .replace('#include <emissivemap_fragment>', '#include <emissivemap_fragment>\ntotalEmissiveRadiance *= sampleEmission;');
    };
    return material;
}
