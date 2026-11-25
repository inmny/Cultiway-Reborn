"use strict";

window.Spells = (() => {
    const {clamp, lerp, between, ease, out, noise, mixPoint, pixel, poly, disc, shade, glow,
        bar, stone, chips, actor, spark, isWater, world, props, marker} = window.Drawing;

    const hit = 1.60;
    const earth = ["#2d302a", "#514838", "#836a46", "#ba9562"];
    const blueStone = ["#23363e", "#3c5260", "#657c83", "#b4cbd0"];
    const steel = ["#243946", "#6b8897", "#9dd3dd", "#effff4"];
    const water = ["#214852", "#398596", "#80dbda", "#effffc"];

    function enemy(ctx, x, y, t, contact, travel, side = 1) {
        const age = t - contact;
        const knock = age < 0 ? 0 : out(age / .53);
        const recovery = 1 - ease(age, .25, .88);
        const lift = Math.max(0, (18 - age * 38) * age) * (travel / 20);
        const stepping = age >= .032 && age < .62;
        const pose = age < 0 ? 0 : stepping ? [1, 3, 2, 1][Math.floor(age * 10) % 4] : 0;
        const feet = [x + side * travel * knock, y + 2 * knock];
        actor(ctx, "target", ...feet, {frame: pose, flip: false, lift, crouch: 3 * knock * recovery,
            lean: side * .47 * ease(age, 0, .12) * recovery});
        return feet;
    }

    function arm(ctx, shoulder, hand, light) {
        const elbow = [lerp(shoulder[0], hand[0], .50), Math.max(shoulder[1], hand[1]) + 2];
        bar(ctx, shoulder, elbow, 1.8, "#4b5354");
        bar(ctx, elbow, hand, 1.7, "#7b7770");
        pixel(ctx, hand[0] - 1, hand[1] - 1, 3, 3, light ? "#ffe3aa" : "#c7a984");
    }

    // 裂土从接触点沿方向传播。破面、抬起的岩块和落下的碎片各走各的时间。
    function fracture(ctx, origin, age, length, width, colors, seed) {
        if (age < 0 || age > 2.22) return;
        const settle = 1 - ease(age, 1.57, 2.22);
        ctx.save();
        ctx.globalAlpha = settle;
        const count = Math.ceil(length / 9);
        const knots = Array.from({length: count + 1}, (_, i) => [
            origin[0] + length * i / count,
            origin[1] + (noise(i, seed) - .48) * width * (i === 0 ? 0 : .58)
        ]);
        for (let i = 0; i < count; i++) {
            const dt = age - .055 * i;
            if (dt <= 0) continue;
            const [a, b] = knots.slice(i, i + 2);
            const end = mixPoint(a, b, out(dt * 19));
            const opening = out(dt * 7) * (1 - .39 * ease(dt, .4, 1.4));
            const edge = (1.7 + 3.5 * noise(i, seed + 7)) * opening * (1 - i / (count * 1.28));
            poly(ctx, [[a[0], a[1] - edge], [end[0], end[1] - edge * .34], [end[0], end[1] + edge], [a[0], a[1] + edge]],
                colors[0]);
            poly(ctx, [[a[0], a[1] + edge], [end[0], end[1] + edge], [end[0] - 2, end[1] + edge + 1.4],
                [a[0] + 1, a[1] + edge + 2]], colors[2]);
            if (i % 2 === 0) {
                const side = i % 4 === 0 ? 1 : -1;
                const point = [end[0] + 11 * opening, end[1] + side * width * .47 * opening];
                bar(ctx, end, point, Math.max(.5, edge * .29), colors[0]);
                if (i !== 0) {
                    const rise = out(dt * 7) * (1 - .69 * ease(dt, .29, .78));
                    const x = end[0] - 3;
                    const y = a[1] + side * 4;
                    const size = (3.3 + noise(i, seed + 5) * 5.6) * opening;
                    shade(ctx, x, y, size * .87, 1.9, .72);
                    stone(ctx, x - 2 * rise, y - (size + 4) * rise, size, side * rise * .94, colors, seed + i);
                }
            }
        }
        ctx.restore();
    }

    function palm(ctx, t) {
        const age = t - hit;
        const coil = ease(t, .34, 1.24) * (1 - ease(t, 1.43, hit));
        const jab = between(t, 1.43, hit) ** 2.2;
        const follow = ease(age, .05, .33);
        const recovery = ease(age, .40, 1.13);
        const x = 82 - 4 * coil + 6 * jab + 4 * follow - 2 * recovery;
        const y = 85;
        const shoulder = [x + 4, y - 12 + coil * 2];
        const contact = [103, 73];
        const hand = [lerp(x + 4 - 8 * coil + 11 * jab + 1.8 * follow, x + 3, recovery), shoulder[1] + recovery * 2];
        const armTip = age >= 0 && age <= .054 ? contact : hand;
        const reset = 1 - ease(age, .19, .48);
        const step = t > 1.44 && t < hit + .42;
        fracture(ctx, [107, 85], age - .078, 95, 30, earth, 67);
        actor(ctx, "caster", x, y, {frame: step ? (age > .24 ? 3 : 1) : 0, flip: true,
            lean: .38 * jab * reset - .28 * coil, crouch: 3 * coil + 2 * follow * (1 - recovery)});
        const receiverFeet = enemy(ctx, 110, 85, t, hit, 28);
        arm(ctx, shoulder, armTip, age > -.14 && age < .19);
        if (coil > .22 && t < 1.48) {
            glow(ctx, hand[0], hand[1], 7, 6, "212,150,64", .68 * coil);
            if (t > 1.1) spark(ctx, hand[0], hand[1], 2, "#ffe49a");
        }

        if (t > 1.46 && age < .25) {
            // 掌劲沿手臂伸出的方向展开，前沿只在出掌时亮。
            const push = ease(age, 0, .18);
            const open = (.33 + .67 * jab) * (1 - ease(age, .085, .25));
            const center = [armTip[0] + push * 18, armTip[1] - push * 1.5];
            const spread = open * (8 + push * 15);
            const x0 = armTip[0] - 10 * open;
            const [cx, cy] = center;
            ctx.save();
            if (age < 0) {
                ctx.beginPath();
                ctx.rect(0, 0, Math.min(contact[0], armTip[0] + 1), window.Drawing.height);
                ctx.clip();
            }
            poly(ctx, [[x0 - 6, cy], [cx - 3, cy - spread * .72], [cx + 6, cy - spread],
                [cx + 9, cy - spread * .52], [cx + 4, cy - spread * .17],
                [cx + 9, cy + spread * .1], [cx + 5, cy + spread * .62],
                [cx - 4, cy + spread], [cx - 9, cy + spread * .48]], "#79513d");
            poly(ctx, [[x0, cy + 1], [cx + 2, cy - spread * .64], [cx + 7, cy - spread * .83],
                [cx + 3, cy - 1], [cx + 7, cy + spread * .22], [cx - 4, cy + spread * .55]], "#db9655");
            poly(ctx, [[cx - 9, cy], [cx + 2, cy - spread * .51], [cx + 6, cy - spread * .62],
                [cx + 1, cy + 1], [cx + 4, cy + spread * .25]], "#fff0b4");
            glow(ctx, ...center, 19 * open + 3, 13 * open + 2, "224,153,71", 1.1 * open);
            ctx.restore();
        }

        if (age >= 0) {
            if (age < .092) spark(ctx, ...contact, lerp(7, 2, age / .092), "#ffffd7");
            chips(ctx, [111, 85], age - .052, {count: 37, seed: 83, colors: earth, strength: 1.04});
            chips(ctx, [143, 84], age - .29, {count: 19, seed: 31, colors: earth, strength: .83});
        }
        return {contact, reaction: hit, hit: age >= 0, source: armTip, receiverFeet,
            ground: age > .078 ? [107 + Math.min(95, (age - .078) * 157), 85] : null};
    }

    function swordShape(ctx, grip, angle, size, strength = 1) {
        const c = Math.cos(angle);
        const s = Math.sin(angle);
        const at = (x, y) => [grip[0] + size * (c * x - s * y), grip[1] + size * (s * x + c * y)];
        const shape = (points, color) => poly(ctx, points.map(point => at(...point)), color);
        ctx.save();
        ctx.globalAlpha = strength;
        shape([[-.2,-.022],[-.14,-.037],[.014,-.024],[.022,-.115],[.088,-.09],[.08,-.043],
            [.22,-.082],[.82,-.057],[1,0],[.82,.057],[.22,.082],[.08,.043],[.088,.09],
            [.022,.115],[.014,.024],[-.14,.037],[-.2,.022]], steel[0]);
        shape([[.09,-.028],[.23,-.065],[.83,-.044],[1,0],[.18,-.007]], steel[2]);
        shape([[.092,.029],[.18,-.007],[1,0],[.83,.041],[.24,.062]], "#608095");
        shape([[.17,-.036],[.28,-.055],[.83,-.041],[1,0],[.78,-.023]], steel[3]);
        shape([[-.011,-.068],[.049,-.096],[.053,-.051],[.035,.082],[.006,.094]], "#ab8249");
        shape([[-.179,-.013],[-.141,-.024],[.02,-.009],[.013,.014],[-.152,.024]], "#574940");
        if (size > 27) shape([[.09,-.009],[.14,-.031],[.197,-.005],[.143,.023]], "#c9fff4");
        ctx.restore();
        return at(1, 0);
    }

    const swordEnd = [143, 85];
    const swordLength = 65;
    const swordAngle = .39;

    function swordPose(t) {
        const attack = between(t, 1.31, hit) ** 2.18;
        const ready = ease(t, .91, 1.28);
        const angle = lerp(-1.49 - ready * .13, swordAngle, attack);
        const endGrip = [swordEnd[0] - Math.cos(swordAngle) * swordLength,
            swordEnd[1] - Math.sin(swordAngle) * swordLength];
        const grip = mixPoint([94 - 7 * ready, 83 - 15 * ready], endGrip, attack);
        return {grip, angle, tip: [grip[0] + swordLength * Math.cos(angle), grip[1] + swordLength * Math.sin(angle)]};
    }

    function sword(ctx, t) {
        const age = t - hit;
        const gather = ease(t, .57, 1.18);
        const aim = swordPose(t);
        fracture(ctx, swordEnd, age, 62, 19, earth, 125);
        shade(ctx, 124, 85, 44, 5, .58 * gather * (1 - ease(age, .78, 1.28)));

        for (let i = 0; i < 11; i++) {
            const k = ease(t, .12 + (i % 4) * .11, .98 + (i % 3) * .12);
            const origin = [26 + i * 14, 85 + (noise(i, 108) - .5) * 35];
            const tip = mixPoint(origin, [88 + (i % 4) * 5, 55 - (i % 3) * 4], k);
            tip[1] -= Math.sin(k * Math.PI) * (9 + noise(i, 15) * 27);
            const a = (noise(i, 21) - .5) * .55 - 1.4 - k * 4.7;
            const alpha = 1 - ease(k, .64, 1);
            if (alpha > 0) swordShape(ctx, tip, a, 9 + i % 3 * 2.5, alpha);
        }

        // 擦光沿真实剑尖轨迹出现。没有挥到的那段空间不会被画亮。
        const arcStart = Math.max(1.32, t - .15 - ease(age, 0, .22) * .15);
        const arcEnd = Math.min(hit, t);
        const arcAlpha = 1 - ease(age, .055, .27);
        if (arcEnd > arcStart && arcAlpha > 0) {
            const tips = [];
            const inward = [];
            for (let i = 0; i <= 12; i++) {
                const pose = swordPose(lerp(arcStart, arcEnd, i / 12));
                tips.push(pose.tip);
                inward.push(mixPoint(pose.tip, pose.grip, (.17 + .09 * arcAlpha) * Math.sin(i / 12 * Math.PI)));
            }
            ctx.save();
            ctx.globalAlpha = arcAlpha;
            poly(ctx, [...tips, ...inward.reverse()], "#4c8d9b");
            poly(ctx, [...tips, ...tips.map((tip, i) => mixPoint(tip, inward[12 - i], .29)).reverse()], "#d9fff6");
            ctx.restore();
        }

        const sink = ease(age, 0, .23);
        const vanish = ease(age, .64, 1.46);
        if (gather > 0 && vanish < 1) {
            const size = lerp(15, swordLength, gather);
            const grip = [aim.grip[0], aim.grip[1] + 1.6 * sink];
            swordShape(ctx, grip, aim.angle, size, gather * (1 - vanish));
            if (t > 1.11 && t < 1.35) spark(ctx, ...aim.tip, 3, "#c2f7f1");
        }

        const brace = ease(t, 1.39, 1.63) * (1 - ease(age, .3, 1.0));
        const x = 52 + brace * 4 - gather * 2;
        actor(ctx, "caster", x, 88, {flip: true, frame: brace > .3 ? 1 : 0, lean: .27 * brace});
        arm(ctx, [x + 3, 77], [x + 9 + 6 * brace, 76 - gather * 4], brace > .6);
        const receiverFeet = enemy(ctx, 149, 86, t, hit, 24);
        if (age >= 0) {
            chips(ctx, swordEnd, age, {count: 24, seed: 542, colors: earth, strength: 1.2});
            chips(ctx, swordEnd, age - .017, {count: 24, seed: 771, colors: steel, kind: "metal", strength: 1.27});
            glow(ctx, ...swordEnd, 20, 11, "100,217,226", 1 - ease(age, .03, .25));
            if (age < .13) spark(ctx, ...swordEnd, 8 - 3 * age / .13, "#f5fff2");
        }
        return {contact: swordEnd, reaction: hit, hit: age >= 0, source: aim.tip, receiverFeet};
    }

    function hammerShape(ctx, grip, face) {
        const heading = Math.atan2(face[1] - grip[1], face[0] - grip[0]);
        const c = Math.cos(heading);
        const s = Math.sin(heading);
        const at = (x, y) => [face[0] + c * x - s * y, face[1] + s * x + c * y];
        const shape = (points, color) => poly(ctx, points.map(point => at(...point)), color);
        bar(ctx, grip, at(-10, 0), 2.6, "#29323c");
        bar(ctx, grip, at(-9, 0), 1, "#ae9768");
        shape([[-18,-14],[-4,-15],[1,-11],[1,10],[-5,14],[-18,12],[-22,7],[-22,-9]], "#253241");
        shape([[-19,-11],[-5,-15],[-5,11],[-17,12],[-20,7]], "#597582");
        shape([[-18,-11],[-5,-14],[-7,-8],[-17,-5],[-20,-7]], "#9fb5b7");
        shape([[-5,-14],[0,-10],[0,10],[-6,13],[-7,8],[-7,-8]], "#7eaeba");
        bar(ctx, at(-4,-8), at(-4,8), .7, "#d0eee6");
        shape([[-18,-1],[-14,-6],[-9,-1],[-14,3]], "#264f63");
        spark(ctx, ...at(-14,-1), 3, "#bbfaff");
    }

    function bolt(ctx, a, b, seed, color, luminous = 1) {
        if (luminous <= 0) return;
        const parts = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) / 6);
        const points = [a];
        for (let i = 1; i < parts; i++) {
            const [x, y] = mixPoint(a, b, i / parts);
            points.push([x + (noise(i, seed) - .5) * 10, y + (noise(i, seed + 1) - .5) * 10]);
        }
        points.push(b);
        ctx.save();
        ctx.globalAlpha = luminous;
        for (let i = 1; i < points.length; i++) {
            bar(ctx, points[i - 1], points[i], 1.7, "#4e91b2");
            bar(ctx, points[i - 1], points[i], .7, color);
        }
        ctx.restore();
    }

    const hammerPoint = [147, 86];
    const thunderTarget = [174, 86];
    const currentSpeed = 111;
    const currentDelay = .066;
    const thunderReaction = hit + currentDelay + (thunderTarget[0] - hammerPoint[0]) / currentSpeed;

    function thunder(ctx, t) {
        const age = t - hit;
        const build = ease(t, .14, .84);
        const load = ease(t, .74, 1.26);
        const strike = between(t, 1.28, hit) ** 2.6;
        const recoil = ease(age, .14, .45);
        const clear = 1 - ease(age, 1.29, 2.44);
        const alpha = build * clear;
        const x = 92 + 8 * strike - 4 * recoil;
        const feet = 88;
        const headY = feet - 53 * build - 5 * load + 10 * strike - 4 * recoil;
        const waist = feet - 23 * build + 6 * strike;
        const shoulder = [x + 8, headY + 12];
        const hammer = age < 0
            ? mixPoint(mixPoint([106, 67], [88, 17], load), hammerPoint, strike)
            : [hammerPoint[0] - 8 * recoil, hammerPoint[1] - 10 * recoil];
        const grip = [x + 13 + 7 * strike, headY + 12 - 10 * load + 18 * strike - 5 * recoil];
        const front = Math.max(0, Math.min(51, (age - currentDelay) * currentSpeed));
        fracture(ctx, hammerPoint, age, 62, 20, blueStone, 198);
        if (alpha > 0) {
            ctx.save();
            ctx.globalAlpha = alpha;
            shade(ctx, x + 3, feet, 31, 6, 1.1);
            // 石甲按块移动，脚掌在出锤前后都压在同一片地上。
            bar(ctx, [x - 8, waist], [84, feet - 4], 6, "#304552");
            bar(ctx, [x + 10, waist], [115, feet - 4], 7, "#263b45");
            stone(ctx, 84, feet - 2, 9, -.12, blueStone, 13);
            stone(ctx, 115, feet - 2, 10, .12, blueStone, 20);
            stone(ctx, x + 1, (waist + headY) / 2 + 11, 20 * build, -.12 + .4 * strike, blueStone, 27);
            stone(ctx, x - 12, headY + 13, 10 * build, .42, blueStone, 39);
            stone(ctx, x + 10, headY + 14, 12 * build, -.36 + .68 * strike, blueStone, 74);
            poly(ctx, [[x-8,headY+7],[x-9,headY-3],[x-5,headY-9],[x+5,headY-10],[x+11,headY-3],
                [x+10,headY+7],[x+4,headY+11],[x-4,headY+9]], "#324955");
            poly(ctx, [[x-8,headY-3],[x-4,headY-9],[x+5,headY-10],[x+10,headY-4],
                [x+3,headY-3],[x-1,headY+3],[x-6,headY+1]], "#8499a0");
            pixel(ctx, x + 2, headY, 6, 2, "#bffaff");
            const elbow = mixPoint(shoulder, grip, .6);
            const other = [grip[0] - 5, grip[1] + 3];
            bar(ctx, [x - 13, headY + 16], other, 5, "#3d5157");
            bar(ctx, shoulder, elbow, 5.8, "#687f83");
            bar(ctx, elbow, grip, 4.7, "#94a5a1");
            hammerShape(ctx, grip, hammer);
            stone(ctx, ...grip, 5, .4 + strike, blueStone, 32);
            if (load > .26 && age < 0) {
                glow(ctx, hammer[0], hammer[1], 11 + 8 * load, 10, "104,204,255", load);
                const frame = Math.floor(t * 14);
                bolt(ctx, [hammer[0] - 18, hammer[1] - 7], [hammer[0] + 10, hammer[1] + 4],
                    frame, "#d6f9fe", load * (.34 + .63 * noise(frame, 34)));
            }
            ctx.restore();
        }

        const collect = ease(t, .27, .85) * (1 - ease(age, .30, .82));
        actor(ctx, "caster", 47 + 3 * collect, 89, {flip: true, frame: collect > .35 ? 3 : 0,
            lean: -.17 * collect, crouch: 1.5 * collect});
        arm(ctx, [52, 76], [55 + 3 * collect, 74 - 6 * collect], collect > .5);
        const receiverFeet = enemy(ctx, ...thunderTarget, t, thunderReaction, 20);
        if (age >= 0) {
            chips(ctx, hammerPoint, age - .023, {count: 42, seed: 628, colors: blueStone});
            const flash = 1 - ease(age, .075, .46);
            glow(ctx, ...hammerPoint, 27, 19, "105,191,255", flash);
            if (age < .087) {
                spark(ctx, ...hammerPoint, 10, "#effffe");
                bolt(ctx, [hammerPoint[0] - 8, 5], hammerPoint, 49 + Math.floor(age * 30), "#e4faff");
            }
            if (front > 1) {
                const bright = 1 - ease(age, .34, .75);
                const end = [hammerPoint[0] + front, hammerPoint[1]];
                bolt(ctx, hammerPoint, end, 83 + Math.floor(t * 19), "#dbffff", bright);
                if (front > 11) bolt(ctx, mixPoint(hammerPoint, end, .42),
                    [end[0] - 6, end[1] + 12], 65 + Math.floor(t * 17), "#99def9", .72 * bright);
            }
        }
        return {contact: hammerPoint, reaction: thunderReaction, hit: t >= thunderReaction,
            source: hammer, receiverFeet, ground: front > 0 ? [hammerPoint[0] + front, hammerPoint[1]] : null};
    }

    const whaleImpact = [90, 91];
    const waveTarget = [90, 60];
    const waveDelay = .06;
    const waveTime = .68;
    const waveDepth = 38;
    const waveReaction = hit + waveDelay + waveTime * (1 - (1 - (whaleImpact[1] - waveTarget[1]) / waveDepth) ** (1/3));

    function whaleBody(ctx, belly, tilt, wag, scale) {
        const [bx, by] = belly;
        const c = Math.cos(tilt);
        const s = Math.sin(tilt);
        function coords(x, y) {
            const tail = Math.max(0, x - 12) / 31;
            const yy = y + wag * tail * tail * 8;
            return [bx + scale * (c * x - s * yy), by + scale * (s * x + c * yy)];
        }
        const shape = (points, color) => poly(ctx, points.map(point => coords(...point)), color);

        // 头、腹、胸鳍和尾鳍沿同一条背脊分层绘制。
        shape([[12,-5],[24,-10],[33,-16],[37,-23],[43,-29],[51,-26],[48,-19],[44,-12],
            [53,-13],[59,-7],[55,-3],[44,-4],[35,-9],[26,-1],[14,4]], "#17394c");
        shape([[24,-8],[35,-17],[40,-23],[48,-26],[44,-20],[38,-13],[52,-11],[55,-8],
            [45,-8],[35,-11],[27,-4]], "#467f9a");
        shape([[-37,-10],[-32,-19],[-20,-25],[-6,-26],[5,-25],[16,-19],[23,-16],[34,-14],
            [38,-13],[37,-9],[24,-3],[16,1],[5,4],[-12,4],[-26,0],[-34,-4]], "#16364a");
        shape([[-35,-12],[-29,-17],[-20,-20],[-7,-21],[8,-20],[19,-14],[31,-12],
            [37,-12],[32,-8],[18,-5],[7,-1],[-10,1],[-23,-3],[-33,-7]], "#2f6b88");
        shape([[-32,-15],[-20,-23],[-7,-25],[5,-24],[16,-18],[30,-14],[17,-15],[3,-18],
            [-9,-18],[-19,-16],[-26,-15]], "#609eae");
        shape([[-34,-7],[-26,-8],[-17,-7],[-8,-5],[8,-5],[18,-5],[11,0],[3,3],
            [-12,3],[-27,-1],[-33,-4]], "#b6ccc5");
        shape([[-33,-6],[-24,-5],[-17,-3],[-9,-2],[-16,1],[-27,-1]], "#e0e6d4");
        shape([[6,-22],[11,-28],[16,-29],[16,-24],[23,-18],[15,-19]], "#346982");
        shape([[-11,-7],[-4,-8],[5,-4],[10,3],[13,8],[6,9],[1,6],[-6,1]], "#163d58");
        shape([[-10,-6],[-4,-6],[4,-2],[9,6],[5,6],[-2,2]], "#437e97");
        for (let i = 0; i < 5; i++) {
            const [x, y] = coords(-26 + i * 2, -2 + i * .56);
            pixel(ctx, x, y, 2, 1, "#619899");
        }
        pixel(ctx, ...coords(-27, -11), 3, 2, "#102d3e");
        pixel(ctx, ...coords(-27, -12), 1, 1, "#e3f6df");
        pixel(ctx, ...coords(-11, -23), 5, 1, "#88b7b9");
    }

    function wavefront(ctx, t, origin, age) {
        const p = out(age / waveTime);
        const maxWidth = 20 + 51 * p;
        const depth = waveDepth * p;
        const fade = 1 - ease(age, .83, 2.0);
        if (age <= 0 || fade <= 0) return null;

        function edge(x) {
            const sideways = x / maxWidth;
            const wobble = (Math.sin(x * .38 + age * 7) * .8 + Math.sin(x * .92) * .4) * Math.min(1, Math.abs(x) / 12);
            return origin[1] - depth * (1 - .79 * sideways * sideways) + wobble;
        }

        // 厚浪有暗水、翻起的浪脊和白沫。最前一排像素的位置也用来判断岸上受击。
        for (let dx = -Math.floor(maxWidth); dx <= maxWidth; dx++) {
            const side = Math.abs(dx) / maxWidth;
            const x = origin[0] + dx;
            const top = edge(dx);
            const vein = .65 + .33 * Math.sin(dx * .87 + age * 19) + .30 * Math.sin(dx * .29 + t * 6);
            const layer = 7 + 11 * p * (1 - side) - 3 * vein;
            const foam = Math.max(1, 3 * (1 - side) + vein);
            ctx.save();
            ctx.globalAlpha = fade * (.59 + (1 - side) * .35);
            pixel(ctx, x, top + 2, 1, layer + 6, "#1c718e");
            pixel(ctx, x, top + 1, 1, layer, vein > .64 ? "#459bad" : "#347e98");
            pixel(ctx, x, top + 1, 1, foam + 1, "#84d9d8");
            if (vein > .53 && fade > .17) pixel(ctx, x, top, 1, foam, vein > .94 ? "#f0fff4" : "#b6f6e8");
            if (vein < .42) pixel(ctx, x, top + layer, 1, 3 + foam, "#89d7d5");
            ctx.restore();
        }

        for (let i = 0; i < 49; i++) {
            const dx = (noise(i, 70) - .5) * 2 * maxWidth;
            const x = origin[0] + dx + (noise(i, 16) - .5) * 8 * p;
            const lift = Math.max(0, (22 + noise(i, 88) * 16 - age * 84) * age);
            const y = edge(dx) + 2 + noise(i, 9) * 18 - lift;
            if (noise(i, 19) * fade < .26) continue;
            pixel(ctx, x, y, noise(i, 606) * 4, 1, fade > .72 ? "#d2faea" : "#83d4d0");
        }
        return [origin[0], origin[1] - depth];
    }

    function whale(ctx, t) {
        const age = t - hit;
        const jumpAt = .55;
        const flight = between(t, jumpAt, hit);
        const rise = 46 * 4 * flight * (1 - flight);
        const priming = ease(t, .05, jumpAt);
        const plunge = ease(age, .012, .37);
        const start = [167, 107];
        const body = [lerp(start[0], whaleImpact[0], flight) - 8 * plunge,
            lerp(start[1], whaleImpact[1], flight) - rise + 14 * plunge];
        const scale = (.72 + .25 * ease(t, .28, .85)) * (1 - .25 * plunge);
        const angle = lerp(.31, -.38, ease(flight, .39, 1)) - .14 * plunge;
        const alpha = priming * (1 - ease(age, .095, .39));
        const groundY = lerp(start[1], whaleImpact[1], flight);
        const source = [56, 63];
        const raise = ease(t, .21, .72) * (1 - ease(age, .1, 1.2));

        if (alpha > 0) {
            shade(ctx, body[0] + 1, groundY + 1, 30, 5 + .1 * rise, alpha * (.7 - .009 * rise));
            ctx.save();
            ctx.globalAlpha = alpha;
            whaleBody(ctx, body, angle, Math.sin(flight * 9 + .6) * (1 - plunge), scale);
            ctx.restore();
        }
        chips(ctx, [start[0] - 8, start[1]], t - jumpAt, {count: 19, seed: 221, kind: "water", colors: water});
        if (age >= 0) {
            chips(ctx, whaleImpact, age, {count: 49, seed: 752, kind: "water", colors: water, direction: -1, strength: 1.13});
            glow(ctx, ...whaleImpact, 22, 12, "105,226,224", 1 - ease(age, .06, .35));
        }
        const front = wavefront(ctx, t, whaleImpact, age - waveDelay);
        actor(ctx, "caster", ...source, {flip: true, frame: raise > .5 ? 3 : 0, lean: .2 * raise});
        arm(ctx, [source[0] + 4, source[1] - 12], [source[0] + 7 + raise * 3, source[1] - 9 - raise * 9], raise > .6);
        const recoil = t < waveReaction ? 0 : out((t - waveReaction) / .50);
        const receiverFeet = [waveTarget[0] - 2 * recoil, waveTarget[1] - 14 * recoil];
        actor(ctx, "target", ...receiverFeet,
            {frame: recoil > 0 && recoil < 1 ? 1 + (Math.floor(t * 11) % 3) : 0, lean: -.36 * recoil * (1 - ease(t, 2.06, 2.8))});
        actor(ctx, "guard", 154, 37, {frame: 0});
        if (t >= waveReaction && t - waveReaction < .14)
            chips(ctx, waveTarget, t - waveReaction, {count: 14, seed: 563, kind: "water", colors: water, strength: .68});
        return {contact: whaleImpact, reaction: waveReaction, hit: t >= waveReaction, source: body, receiverFeet, ground: front,
            dryGuard: [154, 37], receiver: waveTarget, impactInWater: isWater("coast", ...whaleImpact),
            targetOnLand: !isWater("coast", ...waveTarget)};
    }

    const spells = [
        {id: "palm", name: "寸掌葬岳", school: "近身掌法", map: "field", stage: "稻地",
            poster: 1.87, stop: .068, draw: palm,
            note: "短踏出掌，手掌先碰到对手。地面沿同一方向翻开，飞岩落回地上。",
            beats: [[1.13, "压身蓄力"], [hit, "掌面接触"], [1.99, "错步裂土"], [2.75, "收势"]]},
        {id: "sword", name: "剑冢开天", school: "御剑", map: "field", stage: "稻地",
            poster: 1.69, stop: .079, draw: sword,
            note: "残剑归拢成大剑，剑尖切到地面才扬起碎刃。刃形和斩过的亮面各自可见。",
            beats: [[.78, "残剑归拢"], [hit, "剑尖触地"], [1.86, "碎刃前飞"], [2.89, "主刃消散"]]},
        {id: "thunder", name: "雷神凿世", school: "雷法", map: "field", stage: "稻地",
            poster: 1.84, stop: .107, draw: thunder,
            note: "石像抬锤发力。锤面凿地后，裂层和雷光抵达对手脚下，对手才被推出去。",
            beats: [[1.22, "踏稳举锤"], [hit, "锤面触地"], [thunderReaction, "雷到脚下"], [2.76, "余力收住"]]},
        {id: "whale", name: "天鲸覆城", school: "水法", map: "coast", stage: "浅海与岸边",
            poster: 1.95, stop: .043, draw: whale,
            note: "鲸腹压回水面，厚浪随后推到岸上。近处对手被推开，远处角色留在原地。",
            beats: [[.97, "摆尾起跃"], [hit, "腹侧入水"], [waveReaction, "浪锋抵岸"], [2.78, "退水"]]}
    ];

    function paint(canvas, spell, time, showMarks = false) {
        const ctx = canvas.getContext("2d");
        ctx.imageSmoothingEnabled = false;
        world(ctx, spell.map, time);
        props(ctx, spell.map);
        const state = spell.draw(ctx, time);
        if (showMarks) {
            marker(ctx, state.contact, time >= hit ? "#ffdf87" : "#f7d98080", 5);
            if (state.ground) marker(ctx, state.ground, "#97ffde", 4);
            if (state.receiver) marker(ctx, state.receiver, state.hit ? "#fff7da" : "#99d9fa", 4);
        }
        return state;
    }

    return {spells, paint, hit};
})();
