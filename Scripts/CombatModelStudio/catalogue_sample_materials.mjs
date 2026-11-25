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
    clearIce: {
        options: {roughness: .055, transmission: .98, thickness: .58, ior: 1.31,
            clearcoat: .32, clearcoatRoughness: .05, attenuationColor: 0xb6edfb, attenuationDistance: .85},
        pattern: `
            vec3 p = samplePosition;
            float frost = smoothstep(.54, .82, mineral(p * vec3(10., 34., 31.)));
            frost *= 1. - smoothstep(-.78, -.34, p.x);
            diffuseColor.rgb *= mix(vec3(.89, .97, 1.), vec3(1.), frost);
            sampleRoughness = 1. + frost * 2.1;
            sampleHeight = .00065 * frost;
        `,
        transmission: `
            float thinEdge = smoothstep(-.42, 1.23, samplePosition.x);
            material.thickness *= mix(1.15, .20, thinEdge);
            material.transmission *= 1. - frost * .18;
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
    flame: {
        unlit: true,
        feather: true,
        options: {transparent: true, depthWrite: false, blending: T.AdditiveBlending, toneMapped: false},
        pattern: `
            vec3 p = samplePosition;
            float drift = mineral(p * vec3(20., 8., 25.) - vec3(sampleTime * .93, sampleTime * 5., 0.));
            float facing = max(0., dot(normalize(flameNormal), normalize(flameToEye)));
            float rise = smoothstep(.003, .051, p.y) * (1. - smoothstep(.125, .286, p.y));
            float heat = smoothstep(.16, .87, drift * .46 + .56 * facing + .16 - p.y * 1.9);
            vec3 flame = mix(${glslColor('#e43106')}, ${glslColor('#ffbe42')}, heat);
            diffuseColor.rgb *= flame;
            diffuseColor.a *= rise * smoothstep(.10, .83, facing) * (.55 + .38 * drift);
        `,
    },
};

/** 以局部三维坐标上色，旋转模型时，层理和裂纹留在材料内部。 */
export function sampleMaterial(name, time) {
    const {options, pattern, unlit, transmission, feather} = recipes[name];
    const material = unlit ? new T.MeshBasicMaterial(options) : new T.MeshPhysicalMaterial(options);
    material.customProgramCacheKey = () => 'catalogue-sample-' + name;
    material.onBeforeCompile = shader => {
        shader.uniforms.sampleTime = time;
        shader.vertexShader = 'varying vec3 samplePosition;\n' + shader.vertexShader.replace(
            '#include <begin_vertex>', '#include <begin_vertex>\nsamplePosition = position;');
        shader.fragmentShader = noise + shader.fragmentShader
            .replace('#include <color_fragment>', `#include <color_fragment>
                float sampleHeight = 0., sampleRoughness = 1.;
                ${pattern}`)
            .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor *= sampleRoughness;')
            .replace('#include <normal_fragment_maps>', `#include <normal_fragment_maps>
                vec3 sampleDx = dFdx(-vViewPosition), sampleDy = dFdy(-vViewPosition);
                vec3 sampleX = cross(sampleDy, normal), sampleY = cross(normal, sampleDx);
                float sampleDet = dot(sampleDx, sampleX);
                vec3 slope = dFdx(sampleHeight) * sampleX + dFdy(sampleHeight) * sampleY;
                normal = normalize(max(abs(sampleDet), 1e-8) * normal - sign(sampleDet) * slope);
            `);
        if (feather) {
            const varyings = 'varying vec3 flameNormal, flameToEye;\n';
            shader.vertexShader = varyings + shader.vertexShader.replace('#include <project_vertex>', `#include <project_vertex>
                flameNormal = normalMatrix * normal;
                flameToEye = -mvPosition.xyz;
            `);
            shader.fragmentShader = varyings + shader.fragmentShader;
        }
        if (transmission) {
            shader.fragmentShader = shader.fragmentShader.replace('#include <transmission_fragment>',
                T.ShaderChunk.transmission_fragment.replace('vec3 pos = vWorldPosition;', transmission + 'vec3 pos = vWorldPosition;'));
        }
    };
    return material;
}

/** 冰内部的折面只在裂缝附近留下薄雾，空处保留与外壳之间的深度。 */
export function iceFractureMaterial() {
    const material = new T.MeshBasicMaterial({color: 0xccefff, side: T.DoubleSide, alphaToCoverage: true, alphaTest: .14});
    material.onBeforeCompile = shader => {
        shader.vertexShader = 'varying vec2 fractureUV;\n' + shader.vertexShader.replace(
            '#include <begin_vertex>', '#include <begin_vertex>\nfractureUV = uv;');
        shader.fragmentShader = 'varying vec2 fractureUV;\n' + shader.fragmentShader.replace(
            '#include <color_fragment>', `#include <color_fragment>
                float fold = 1. - smoothstep(.02, .98, fractureUV.y);
                float root = smoothstep(0., .12, fractureUV.x) * (1. - smoothstep(.59, 1., fractureUV.x));
                float grain = .68 + .32 * sin(fractureUV.x * 77. + sin(fractureUV.x * 33.));
                diffuseColor.a *= fold * root * grain * .65;
            `);
    };
    return material;
}

/** 剑身由两层流动的火构成。轴向伸展决定锋尖在哪，横向聚拢决定刃面何时出现。 */
export function fireBladeMaterial(uniforms, outer) {
    return new T.ShaderMaterial({
        uniforms: {...uniforms, shell: {value: outer ? 1 : 0}},
        transparent: true, depthWrite: false,
        blending: outer ? T.AdditiveBlending : T.NormalBlending,
        vertexShader: `
            uniform float sampleTime, reach, edgeWidth, shell;
            attribute float acrossBlade;
            varying vec3 samplePosition;
            varying float bladeEdge;
            void main() {
                samplePosition = position;
                bladeEdge = acrossBlade;
                vec3 p = position;
                float along = clamp((p.x + .59) / 1.95, 0., 1.);
                p.x = -.59 + (p.x + .59) * reach;
                float forming = mix(edgeWidth, edgeWidth * .53, along * (1. - reach));
                float ripple = sin(p.x * 8. - sampleTime * 15.) * sin(p.x * 13. - sampleTime * 8.);
                float heel = mix(.49, 1., smoothstep(0., .16, along));
                p.yz *= heel * forming * (vec2(1.) + shell * vec2(.27,.49)) * (1. + ripple * (.06 + shell * .13));
                p.y += along * ripple * (.023 + shell * .013);
                gl_Position = projectionMatrix * modelViewMatrix * vec4(p, 1.);
            }
        `,
        fragmentShader: noise + `
            uniform float fade, shell;
            varying float bladeEdge;
            void main() {
                vec3 p = samplePosition;
                vec3 flow = p * vec3(3.75, 23., 28.) - vec3(sampleTime * 4.5, sampleTime * .45, 0.);
                float stream = mineral(flow);
                float wave = mineral(flow * vec3(.61,.81,1.) + 7.);
                float ridge = 1. - smoothstep(.08, .94, bladeEdge + (stream - .5) * .31);
                float heat = smoothstep(.24,1.19, ridge * .65 + stream * .68 + .09 * wave);
                vec3 fire = mix(${glslColor('#d9340b')}, ${glslColor('#ff9f28')}, heat);
                fire = mix(fire, ${glslColor('#fff3c2')}, smoothstep(.72,1.,heat) * .77);
                float core = (1. - smoothstep(.71,.99,bladeEdge + (stream - .5) * .18)) * (.75 + .25 * heat);
                float corona = (1. - smoothstep(.53,1.0,bladeEdge)) * smoothstep(.20,.72,stream) * .24;
                gl_FragColor = vec4(fire, mix(core, corona, shell) * fade);
                #include <tonemapping_fragment>
                #include <colorspace_fragment>
            }
        `,
    });
}
