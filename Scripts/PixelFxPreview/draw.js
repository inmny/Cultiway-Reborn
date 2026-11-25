"use strict";

// 所有轮廓画在与地块同一张低分辨率画布上，颜色用少量明暗档。
window.Drawing = (() => {
    const width = 224;
    const height = 128;
    const { scenes, images: sources } = window.PREVIEW_ASSETS;
    const images = {};
    const maps = {};

    const clamp = x => Math.max(0, Math.min(1, x));
    const lerp = (a, b, t) => a + (b - a) * t;
    const between = (t, start, end) => clamp((t - start) / (end - start));
    const smooth = t => t * t * (3 - 2 * t);
    const ease = (t, start, end) => smooth(between(t, start, end));
    const out = t => 1 - (1 - clamp(t)) ** 3;
    const noise = (i, seed) => {
        const n = Math.imul(i + 97, 0x45d9f3b) ^ Math.imul(seed + 37, 0x27d4eb2d);
        const hash = Math.imul(n ^ (n >>> 16), 0x45d9f3b);
        return ((hash ^ (hash >>> 16)) >>> 0) / 4294967296;
    };
    const mixPoint = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t)];

    function pixel(ctx, x, y, w, h, color) {
        ctx.fillStyle = color;
        ctx.fillRect(Math.round(x), Math.round(y), Math.max(1, Math.round(w)), Math.max(1, Math.round(h)));
    }

    // 按行填色，斜边也按整像素截断。
    function poly(ctx, points, color) {
        const top = Math.max(0, Math.floor(Math.min(...points.map(p => p[1]))));
        const bottom = Math.min(height, Math.ceil(Math.max(...points.map(p => p[1]))));
        ctx.fillStyle = color;
        for (let y = top; y < bottom; y++) {
            const cuts = [];
            const scan = y + .5;
            for (let i = 0; i < points.length; i++) {
                const [a, b] = [points[i], points[(i + 1) % points.length]];
                if ((a[1] > scan) !== (b[1] > scan))
                    cuts.push(lerp(a[0], b[0], (scan - a[1]) / (b[1] - a[1])));
            }
            cuts.sort((a, b) => a - b);
            for (let i = 0; i + 1 < cuts.length; i += 2) {
                const x = Math.ceil(cuts[i] - .5);
                const end = Math.ceil(cuts[i + 1] - .5);
                if (x < end) ctx.fillRect(x, y, end - x, 1);
            }
        }
    }

    function disc(ctx, x, y, rx, ry, color) {
        ctx.fillStyle = color;
        for (let row = Math.ceil(y - ry); row <= y + ry; row++) {
            const half = rx * Math.sqrt(Math.max(0, 1 - ((row - y) / ry) ** 2));
            const edge = Math.ceil(x - half);
            ctx.fillRect(edge, row, Math.floor(x + half) - edge + 1, 1);
        }
    }

    function shade(ctx, x, y, width, depth, strength = 1) {
        disc(ctx, x, y, width, depth, `rgba(15,24,22,${.35 * strength})`);
        disc(ctx, x, y, width * .77, Math.max(1, depth * .65), `rgba(14,20,18,${.23 * strength})`);
    }

    function glow(ctx, x, y, rx, ry, rgb, strength) {
        if (strength <= 0) return;
        ctx.save();
        ctx.globalCompositeOperation = "lighter";
        for (const factor of [1, .71, .43])
            disc(ctx, x, y, rx * factor, Math.max(1, ry * factor), `rgba(${rgb},${.095 * clamp(strength)})`);
        ctx.restore();
    }

    function bar(ctx, a, b, half, color) {
        const length = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1;
        const dx = (a[1] - b[1]) * half / length;
        const dy = (b[0] - a[0]) * half / length;
        poly(ctx, [[a[0] + dx, a[1] + dy], [b[0] + dx, b[1] + dy],
            [b[0] - dx, b[1] - dy], [a[0] - dx, a[1] - dy]], color);
    }

    function stone(ctx, x, y, size, angle, colors, seed = 0) {
        const points = [[-.87, .20], [-.66, -.48], [-.15, -.8], [.62, -.59], [.88, -.12], [.57, .52], [-.34, .48]];
        const c = Math.cos(angle);
        const s = Math.sin(angle);
        const outline = points.map(([px, py], i) => {
            const spread = .80 + .38 * noise(i, seed);
            return [x + size * spread * (px * c - py * s), y + size * spread * (px * s + py * c)];
        });
        poly(ctx, outline, colors[0]);
        poly(ctx, [outline[1], outline[2], outline[3], [x + s * size * .17, y - c * size * .17], outline[0]], colors[2]);
        poly(ctx, [outline[0], outline[3], outline[4], outline[5], [x, y + size * .18]], colors[1]);
        if (size > 5) poly(ctx, [outline[1], outline[2], outline[3], [x - size * .1, y - size * .38]], colors[3]);
    }

    function chips(ctx, origin, age, options) {
        const { count, seed, colors, kind = "stone", direction = 1, strength = 1 } = options;
        if (age < 0 || age > 1.7) return;
        for (let i = 0; i < count; i++) {
            const t = age - noise(i, seed) * .13;
            const lifetime = .62 + noise(i, seed + 1) * .84;
            if (t < 0 || t > lifetime) continue;
            const side = noise(i, seed + 2) - .39;
            const speed = (22 + noise(i, seed + 3) * 88) * strength;
            const lift = 28 + noise(i, seed + 4) * 64;
            const air = Math.max(0, (lift - 109 * t) * t);
            const bounce = (t > lift / 109) ? Math.max(0, (11 - 70 * (t - lift / 109)) * (t - lift / 109)) : 0;
            const x = origin[0] + direction * side * speed * out(t * 1.25);
            const floor = origin[1] + (noise(i, seed + 5) - .5) * 24 * t;
            const y = floor - air - bounce;
            const size = (.8 + noise(i, seed + 6) ** 3 * (kind === "stone" ? 4.6 : 3.2)) * Math.min(1, (lifetime - t) * 11);
            const angle = noise(i, seed + 7) * 5 + t * 4;
            if (size < .6) continue;
            if (kind === "stone" && size > 1.7) {
                shade(ctx, x, floor, size, 1, .28);
                stone(ctx, x, y, size, angle, colors, i + seed);
            } else if (kind === "metal" && size > 1.4) {
                const end = [x + Math.cos(angle) * size * 2.8, y + Math.sin(angle) * size * 2.8];
                poly(ctx, [[x - size, y + size], [x, y - size], end], colors[0]);
                bar(ctx, [x, y - size], end, .55, colors[t < .4 ? 3 : 2]);
            } else {
                pixel(ctx, x, y, size, t < .36 ? size * 1.5 : size, colors[t < .25 ? 3 : t < .62 ? 2 : 1]);
            }
        }
    }

    function actor(ctx, who, x, y, pose = {}) {
        const { frame = 0, flip = false, lean = 0, lift = 0, crouch = 0, showShadow = true } = pose;
        const art = images[who + "/" + frame];
        const w = art.width * 2;
        const h = art.height * 2 - Math.round(crouch);
        if (showShadow) shade(ctx, x + 1, y, 7, 2.8);
        ctx.save();
        ctx.translate(Math.round(x), Math.round(y - lift));
        ctx.transform(flip ? -1 : 1, 0, -lean, 1, 0, 0);
        ctx.drawImage(art, -Math.round(w / 2), -h, w, h);
        ctx.restore();
    }

    function spark(ctx, x, y, radius, color) {
        poly(ctx, [[x - radius, y], [x - 1, y - 1], [x, y - radius], [x + 1, y - 1],
            [x + radius, y], [x + 1, y + 1], [x, y + radius], [x - 1, y + 1]], color);
    }

    function isWater(scene, x, y) {
        return scenes[scene].water[Math.floor(y / 8)]?.[Math.floor(x / 8)] === 1;
    }

    function world(ctx, scene, t) {
        ctx.drawImage(maps[scene], 0, 0);
        if (scene !== "coast") return;
        for (let i = 0; i < 152; i++) {
            const x = 1 + Math.floor(noise(i, 22) * (width - 7));
            const y = 1 + Math.floor(noise(i, 23) * (height - 2));
            const phase = Math.sin(t * (2 + noise(i, 21)) + noise(i, 24) * 25);
            if (phase > .71 && isWater(scene, x, y) && isWater(scene, x + 5, y)) {
                pixel(ctx, x, y, 2 + noise(i, 25) * 3, 1, phase > .94 ? "#90cbcf66" : "#75bebb3c");
            }
        }
    }

    function props(ctx, scene) {
        for (const [key, x, y] of scenes[scene].props) {
            const art = images[key];
            shade(ctx, x + 2, y + 1, art.width * .31, 2.4, .58);
            ctx.drawImage(art, Math.round(x - art.width / 2), Math.round(y - art.height + 1));
        }
    }

    function marker(ctx, [x, y], color, radius = 5) {
        pixel(ctx, x - radius, y, radius * 2 + 1, 1, "#162427");
        pixel(ctx, x, y - radius, 1, radius * 2 + 1, "#162427");
        pixel(ctx, x - radius, y, radius - 1, 1, color);
        pixel(ctx, x + 2, y, radius - 1, 1, color);
        pixel(ctx, x, y - radius, 1, radius - 1, color);
        pixel(ctx, x, y + 2, 1, radius - 1, color);
        pixel(ctx, x, y, 1, 1, color);
    }

    async function load() {
        await Promise.all(Object.entries(sources).map(async ([key, src]) => {
            const art = new Image();
            art.src = src;
            await art.decode();
            images[key] = art;
        }));
        for (const [key, map] of Object.entries(scenes)) {
            const canvas = Object.assign(document.createElement("canvas"), {width, height});
            const ctx = canvas.getContext("2d");
            ctx.imageSmoothingEnabled = false;
            ctx.fillStyle = "#3370cc";
            ctx.fillRect(0, 0, width, height);
            // 每格只占贴图中心 4×4 个原像素。整张贴图按地形层叠放，外圈自然盖过邻格。
            for (const [tile, x, y] of map.patches) {
                const art = images[tile];
                ctx.drawImage(art, x * 8 + 4 - art.width, y * 8 + 4 - art.height,
                    art.width * 2, art.height * 2);
            }
            ctx.fillStyle = "#15303b1d";
            ctx.fillRect(0, 0, width, height);
            maps[key] = canvas;
        }
    }

    return {width, height, clamp, lerp, between, ease, out, noise, mixPoint,
        pixel, poly, disc, shade, glow, bar, stone, chips, actor, spark, isWater, world, props, marker, load};
})();
