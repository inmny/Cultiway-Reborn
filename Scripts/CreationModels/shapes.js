const frost = ramp("11355c 1a759a 49bdd1 9ff0e8 dcfef7 ffffee", 0.31),
  blush = ramp("5d1c49 a23a68 e57699 fdb3bd ffe4d8 fffff1", 0.32),
  plum = ramp("281843 573e89 897adb ccbafa eee5ff fffbe6", 0.28),
  hornStone = ramp("161430 273453 395877 7da6ae bde1ce fafce3", 0.47),
  moon = ramp("1e2958 5458a1 9294e3 e9dfff fffffa", 0.5, 0.13);
const polar = (a, r, y) => [sin(a) * r, y, cos(a) * r];
function lotus(g, t, state, style, split, lit) {
  const mat = [frost, blush, plum][style],
    open = state < 1 ? mix(0.13, 0.6, state) : mix(0.6, 1, state - 1),
    breath = sin(t * 1.65) * 0.024;
  const base = -0.48 - split * 0.31;
  for (let side of [-1, 1]) {
    g.surface(
      46,
      10,
      (u, v) => {
        const a = (u * 0.953 + 0.03) * tau - 0.23 * side,
          r = v * (1 + 0.055 * sin(a * 5) + 0.035 * cos(a * 11));
        return [
          side * 0.64 + sin(a) * r * 1.29,
          base - 0.27 + 0.19 * v + 0.07 * sin(4 * a) * v + 0.13 * sin(a) * v * side,
          0.12 + cos(a) * r * 1.27,
        ];
      },
      leaf,
      (u, v) => (abs(sin(u * 53.41)) < 0.045 / v ? 0.17 : -0.04 + sin(v * 38 + u * 8) * 0.018),
    );
  }
  const pos = (l, i, u, v) => {
    let w = u * 2 - 1,
      a = (tau * i) / [10, 9, 8, 7][l] + l * 0.42 + sin(v * pi) * 0.04;
    let f = open * (1 - 0.135 * l) + breath,
      angle = 0.2 + f * 1.25 - l * 0.052 + 0.07 * sin(i * 8 + l),
      len = [1.73, 1.61, 1.4, 1.13][l] * (1 + 0.06 * sin(i * 53.3));
    let width = pow(max(0.0001, sin(pi * v)), 0.69) * [0.61, 0.526, 0.427, 0.318][l] * (0.88 + 0.21 * open),
      bend = sin(pi * v);
    let r =
      0.13 +
      len * v * sin(angle) +
      (0.47 - 0.42 * f) * bend +
      0.095 * cos(angle) * bend * (1 - w * w) +
      split * (0.29 - 0.05 * l);
    let y =
      base +
      0.055 * l +
      len * v * cos(angle) +
      0.25 * pow(v, 5) +
      0.19 * bend * w * w +
      0.1 * v * w * sin(i * 6.1) -
      0.09 * bend +
      split * l * 0.26;
    return [
      r * sin(a) + w * width * cos(a),
      y,
      r * cos(a) - w * width * sin(a),
      0.22 * v - 0.15 + 0.14 * w * w + 0.065 * cos(w * 8) * bend,
    ];
  };
  for (let l = 0; l < 4; l++)
    for (let i = 0; i < [10, 9, 8, 7][l]; i++) {
      let fn = (u, v) => pos(l, i, u, v);
      g.surface(10, 15, fn, mat, (u, v) => {
        let w = abs(u - 0.5) * 2,
          vein = abs(sin((w + 0.12 * sin(v * pi) * w) * pi * 3));
        if (w > 0.963 || v > 0.96) return 0.26;
        if (vein < 0.11 && v < 0.85) return 0.13;
        return (
          0.034 * cos(w * 31 - v * 3) +
          0.03 * sin(v * 14 + w * 19) +
          (lit ? 0.125 * pow((1 + sin(v * 5 - t * 2 + i * 0.4)) * 0.5, 6) : 0)
        );
      });
      if (l < 2 && i % 3 === 0) {
        let p = fn(0.48, 0.68);
        p[1] += 0.034;
        g.ball(p, 0.047, light, 7);
      }
    }
  const y = base + 0.47 + split * 1.06;
  g.ball([0, y, 0], [0.32, 0.23, 0.32], gold, 18);
  for (let j = 0; j < 26; j++) {
    let a = (tau * j) / 26,
      r = 0.245 + 0.14 * (j % 2),
      h = 0.29 + 0.08 * sin(j * 4.29);
    const tip = polar(a, r, y + h + breath);
    g.line([polar(a, 0.155, y - 0.09), polar(a, 0.9 * r, y + 0.14), tip], 0.014, gold);
    g.ball(tip, [0.034, 0.059, 0.034], spark, 6);
  }
  for (let j = 0; j < 8; j++) g.ball(polar((tau * j) / 8, 0.16, y + 0.2), 0.055, ivory, 7);
  {
    const p = [0, y + 0.41 + 0.05 * sin(t * 2), 0];
    g.ball(p, 0.135, lit ? light : mat, 12);
  }
}
function antler(g, at, side, s, mat, broken, lit, t, split = 0) {
  function path(v, branch) {
    let x = 0.26 * sin(v * 4) + 0.92 * v,
      y = 2.68 * v,
      z = -0.39 * v + 0.08 * sin(v * 9);
    if (branch) {
      let b = [0, 0.235, 0.49, 0.64][branch],
        p = path(b, 0),
        dir = branch === 1 ? -1 : 1;
      return add(p, [
        dir * (0.8 * sin(v * 1.56) + 0.08 * sin(v * 5)) * (branch === 3 ? 0.77 : 1) + dir * split * 0.25,
        v * v * 0.51 + v * (branch === 3 ? 0.22 : 0.56) + split * 0.11,
        0.22 * sin(v * 3 + branch) * v,
      ]);
    }
    return [x, y, z];
  }
  for (let j = 0; j < 4; j++) {
    if (broken && j === 3) continue;
    let end = broken && j === 0 ? 0.588 : 1,
      steps = j ? 15 : 33;
    function skin(u, v) {
      let a = u * tau,
        b = v * end,
        p = path(b, j),
        dir = unit(sub(path(b + 0.001, j), p)),
        r =
          (j ? 0.151 : 0.301) * pow(1 - b, 0.72) * (0.98 + 0.054 * cos(b * 76) + 0.049 * cos(a * 7 + b * 4));
      return [
        at[0] + side * s * (p[0] + dir[1] * cos(a) * r),
        at[1] + s * (p[1] - dir[0] * cos(a) * r),
        at[2] + s * (p[2] + sin(a) * r),
        0.29 * b - 0.09,
      ];
    }
    g.surface(12, steps, skin, mat, (u, v) => {
      let a = u * tau,
        b = v * end;
      if (b > 0.83) return gold;
      if (!j && b < 0.13) {
        if (b < 0.018 || b > 0.12) return gold;
        let band = abs(0.064 - b + 0.026 * sin(9 * a));
        if (band < 0.009 || abs(0.064 - b - 0.026 * sin(9 * a)) < 0.009) return gold;
        return b > 0.035 && b < 0.093 ? ink : bronze;
      }
      if (abs(sin(a * 2 + b * 3 + 0.4 * sin(31 * b) + 0.18 * cos(68 * b))) < 0.115 && !broken)
        return lit ? light : gold;
      return 0.06 * cos(a * 7 + b * 4) - 0.11 * pow(sat(cos(b * 76)), 4);
    });
    if (broken && !j) {
      let p = path(end, 0);
      g.ball(
        [at[0] + side * s * p[0], at[1] + s * p[1], at[2] + s * p[2]],
        [0.159 * s, 0.056 * s, 0.16 * s],
        ivory,
      );
    }
  }
}
function horn(g, t, state, style, split, lit) {
  let mat = [hornStone, ivory, jade][style],
    o = [-0.37, -1.48, 0];
  if (state !== 2) {
    antler(g, o, 1, 1.14, mat, state === 1, lit, t, split);
    g.ball(o, [0.315, 0.07, 0.315], ivory, 14);
    return;
  }
  for (let i = 0; i < 5; i++) {
    let a = t * 0.29 + i * 1.6,
      y = (i - 2) * (0.51 + 0.23 * split),
      r = 0.78 - i * 0.084;
    g.surface(
      32,
      4,
      (u, v) => add(polar(u * tau, r + 0.02 * sin(u * 31), y + 0.25 * v), [0.3 * sin(a), 0, 0.26 * cos(a)]),
      mat,
      (u, v) => (v > 0.8 || v < 0.12 ? gold : 0.06 * sin(u * 67)),
    );
    g.surface(
      36,
      14,
      (u, v) => add(polar(u * tau, r * v, y + 0.25), [0.3 * sin(a), 0, 0.26 * cos(a)]),
      ivory,
      (u, v) => (sin(v * 44 + sin(u * 39) * 0.32) > 0.86 ? bronze : 0),
    );
  }
}
function pill(g, t, state, style, split, lit) {
  const shell = [red, jade, lilac][style],
    fire = [spark, light, moon][style],
    r = 1.22;
  const coord = (u, v, radius) => [
    radius * sin(u * tau) * cos(pi * (v - 0.5)),
    radius * sin(pi * (v - 0.5)),
    radius * cos(u * tau) * cos(pi * (v - 0.5)),
  ];
  const cracking = (u, v) =>
    sin(6 * pi * u + 5 * v + 0.53 * sin(25 * v) + 0.2 * sin(67 * v) + 0.1 * sin(155 * v));
  const center = (v) => 0.5 + 0.09 * sin(v * 4 * pi) + 0.026 * sin(26 * v);
  const cut = (u, v) =>
    state === 2
      ? cos(tau * (u - 0.04)) > 0.25 && v > 0.15 && v < 0.85
      : state === 1 && abs(cracking(u, v)) < 0.065 + v * 0.071;
  const core = 0.72 + 0.034 * sin(2 * t);
  g.ball([0, 0, 0], core, lit ? fire : ivory, 27, (u, v) =>
    sin(9 * tau * u + 4 * sin(v * 8) - t) > 0.35 ? -0.21 : 0,
  );
  for (let i = 0; i < 3; i++) {
    let a = i * 2.094 + t * 0.22;
    g.tube((v) => coord(v + a, 0.5 + 0.18 * sin(v * tau + a), 0.84), 0.028, i % 2 ? gold : fire, 37, 5);
  }
  for (let side of [-1, 1]) {
    const skin = (u, v) => {
      let h = 0.5 + side * v * 0.499,
        p = coord(u, h, r + 0.008 * sin(u * 41) * cos(v * 43));
      p[1] += split * side * 0.72;
      return p;
    };
    g.surface(54, 24, skin, shell, (u, v) => {
      let y = 0.5 + side * v * 0.5;
      if (cut(u, y)) return null;
      let s = sin(u * 4 * tau + 1.35 * sin(y * 10 + u * tau)),
        f = y - center(u);
      if (abs(f) < 0.01 || abs(f - 0.04) < 0.005) return gold;
      let vein = sin(y * 42 + s * 4 + cos(y * 21 + u * 6 * tau) * 2 + sin(u * tau * 3));
      if (vein > 0.975 && abs(f) < 0.24 && s > -0.45) return lit ? spark : gold;
      if (state === 1 && abs(cracking(u, y)) < 0.24) return gold;
      return (
        0.08 * vein +
        0.04 * sin(151 * u + cos(y * 56) * 7) * cos(126 * y) +
        0.06 * s +
        (lit ? 0.13 * sin(f * 8 - t) : 0)
      );
    });
    if (split > 0.01)
      g.surface(
        52,
        12,
        (u, v) => {
          let p = coord(u, 0.5, r * v);
          p[1] = side * split * 0.72;
          return p;
        },
        ivory,
        (u, v) => (v < 0.53 ? shell : sin(v * 73) > 0.49 ? gold : 0),
      );
  }
  for (let j = 0; j < 6; j++) {
    let u0 = (j + 0.01) / 6,
      side = j % 2 === 0 ? 1 : -1;
    const mark = (a) => {
      let u = u0 + 0.05 * cos(a * 10) * a,
        v = 0.5 + side * (0.19 + 0.115 * sin(a * 10) * a);
      let p = coord(u, v, r + 0.015);
      p[1] += split * side * 0.72;
      return p;
    };
    if (state === 0 || (state === 2 && cos(tau * (u0 - 0.04)) < 0))
      g.tube(mark, (v) => 0.012 + 0.02 * v, gold, 27, 5);
  }
}
function makeWriting() {
  const ctx = canvas(240, 520).getContext("2d");
  ctx.lineCap = "round";
  ctx.lineJoin = "round";
  function stroke(points, width, color = "red") {
    ctx.strokeStyle = color;
    ctx.lineWidth = width;
    ctx.beginPath();
    points.forEach(([x, y]) => ctx.lineTo(x, y));
    ctx.stroke();
  }
  for (let i of [10, 17])
    stroke(
      [
        [i, 29],
        [i, 506 - i],
        [240 - i, 506 - i],
        [240 - i, 29],
      ],
      i === 10 ? 4 : 1.7,
      "blue",
    );
  for (let side of [-1, 1]) {
    const half = (path, w, c) =>
      stroke(
        path.map(([x, y]) => [120 + side * x, y]),
        w,
        c,
      );
    for (let j = 0; j < 3; j++)
      half(
        [
          [4, 40 + j * 16],
          [41, 54 + j * 16],
          [81, 40 + j * 16],
          [67, 62 + j * 16],
        ],
        6,
      );
    half(
      [
        [4, 90],
        [60, 99],
        [74, 119],
        [49, 165],
        [72, 195],
        [40, 227],
        [79, 263],
        [57, 287],
        [76, 310],
      ],
      7,
    );
    half(
      [
        [23, 109],
        [38, 126],
        [17, 151],
        [24, 166],
      ],
      5,
    );
    half(
      [
        [8, 297],
        [59, 333],
        [43, 361],
        [21, 348],
        [39, 336],
      ],
      7,
    );
    for (let j = 0; j < 3; j++)
      half(
        [
          [6, 373 + j * 19],
          [31, 388 + j * 19],
          [80, 358 + j * 19],
        ],
        6,
      );
    half(
      [
        [87, 432],
        [87, 471],
        [52, 471],
        [52, 451],
        [71, 451],
      ],
      4,
      "blue",
    );
    for (let j = 0; j < 6; j++)
      half(
        [
          [93, 137 + 31 * j],
          [87, 147 + 31 * j],
          [93, 154 + 31 * j],
        ],
        3,
        "blue",
      );
  }
  stroke(
    [
      [114, 32],
      [126, 64],
      [120, 112],
      [93, 186],
      [153, 158],
      [94, 251],
      [156, 225],
      [111, 307],
      [128, 283],
      [121, 435],
      [108, 460],
    ],
    11,
  );
  stroke(
    [
      [67, 204],
      [169, 203],
    ],
    7,
  );
  stroke(
    [
      [67, 284],
      [170, 268],
    ],
    7,
  );
  stroke(
    [
      [120, 427],
      [143, 453],
      [120, 476],
      [97, 453],
      [120, 427],
    ],
    5,
  );
  for (let y of [202, 275])
    stroke(
      [
        [120, y - 11],
        [131, y],
        [120, y + 11],
        [109, y],
        [120, y - 11],
      ],
      6,
      "blue",
    );
  return ctx.getImageData(0, 0, 240, 520).data;
}
const writing = makeWriting(),
  paperMat = ramp("683823 b46b31 d9a654 f1c86c ffe59c fffbd9"),
  bluePaper = ramp("10152f 20315b 335887 568cbc 89d4f0 b6ffff"),
  palePaper = ramp("495653 a3b09d c2c9b2 edebd8 ffffee");
function talisman(g, t, state, style, split, lit) {
  const paper = [paperMat, bluePaper, palePaper][style],
    pigment = [red, ivory, ink][style];
  let cutoff = state === 2 ? 0.56 + 0.07 * sin(t * 1.4) : 1.2;
  let burn = (u) => cutoff + 0.043 * sin(8 * u) + 0.028 * sin(42 * u) + 0.007 * cos(130 * u);
  function sheet(u, v, z = 0) {
    let h = (u - 0.5) * 1.66;
    return [
      h + 0.18 * v * v * sin(6 * v - t),
      1.86 - 3.72 * v + 0.14 * h * h * sin(7 * v - t),
      0.25 * sin(v * 7 - t) * v + 0.24 * v * v + 0.18 * h * h * cos(v * 5 + t) + z,
    ];
  }
  g.surface(16, 48, sheet, paper, (u, v) => {
    if (v > burn(u)) return null;
    if (burn(u) - v < 0.022) return bronze;
    if (u < 0.007 || u > 0.993 || v > 0.992 || v < 0.007) return gold;
    return (
      0.032 * sin(352 * u + sin(v * 15)) + 0.053 * sin(v * 834 + sin(23 * u)) + 0.026 * cos(312 * u - 599 * v)
    );
  });
  for (let side of [1, -1])
    g.surface(
      16,
      48,
      (u, v) => sheet(u, v, (0.019 + split * 0.57) * side),
      pigment,
      (u, v) => {
        if (v > burn(u)) return null;
        let k = 4 * (floor(sat(v) * 519) * 240 + floor(sat(u) * 239));
        if (!writing[k + 3]) return null;
        if (writing[k + 2]) return style === 0 ? bronze : gold;
        if (lit && state !== 0 && v < (t * 0.4) % 1.25) return style === 1 ? light : spark;
        return 0.02;
      },
    );
  for (let side of [-1, 1]) {
    g.tube((u) => sheet(u, 0.027, 0.012 * side), 0.054, gold, 13, 7);
    g.line([sheet(0.27, 0.026), [0, 2.13, 0.02], sheet(0.73, 0.026)], 0.021, red);
  }
  g.ball([0, 1.76, 0.067], [0.14, 0.135, 0.065], jade);
  if (state === 2 && lit) {
    for (let j = 0; j < 41; j++) {
      let u = j / 40,
        v = burn(u),
        p = sheet(u, v),
        h = 0.05 + 0.29 * pow(sat(cos(j * 8 + t * 9)), 2);
      g.tube(
        (f) => add(p, [f * 0.062 * sin(f * 6 + t * 7 + j), f * h, 0.06 + f * 0.14]),
        (f) => 0.044 * (1 - f),
        j % 3 ? spark : red,
        6,
        4,
      );
    }
  }
}
function dragon(g, t, state, style, split, lit) {
  const scales = [jade, ice, red][style],
    hair = [frost, plum, coral][style];
  const spine = [
    [0.02, 0.87, 0.58],
    [0.69, 1.04, 0.37],
    [1.29, 0.82, 0.12],
    [1.36, 0.38, -0.12],
    [0.83, 0.04, -0.27],
    [-0.36, -0.12, -0.29],
    [-1.12, -0.45, -0.06],
    [-1.26, -0.91, 0.22],
    [-0.52, -1.27, 0.34],
    [0.52, -1.34, 0.33],
    [1.36, -1.13, 0.09],
    [1.74, -0.83, -0.29],
    [1.79, -0.57, -0.63],
  ];
  function body(v) {
    let a = v * (spine.length - 1),
      i = floor(a),
      s = a - i;
    const p = (j) => spine[max(0, min(i + j, spine.length - 1))];
    let q = p(0).map((x, j) => {
      let A = p(-1)[j],
        B = p(1)[j],
        C = p(2)[j];
      return x + 0.5 * s * (B - A + s * (2 * A - 5 * x + 4 * B - C + s * (3 * (x - B) + C - A)));
    });
    return add(q, [
      0.083 * sin(10 * v - t * 1.4),
      (0.05 + 0.135 * v) * sin(11 * v - 1.8 * t),
      0.12 * sin(9 * v - t * 1.4),
    ]);
  }
  const width = (v) => 0.336 * pow(max(0, 1 - v * v), 0.72) + 0.015;
  g.tube(body, width, scales, 84, 22, (u, v) => {
    let x = v * 48,
      y = (u - 0.25) * 14,
      ring = x + 0.19 * cos(y * pi * 2 + pi * floor(x + 0.2)),
      dist = abs(y);
    if (dist > 6.4) return sin(v * 328) > 0.79 ? bronze : ivory;
    if (dist > 6.08) return gold;
    let q = (ring + 1) % 1;
    return q > 0.87 ? -0.19 : 0.112 * cos(y * tau) + 0.14 * (1 - q) - 0.045;
  });
  for (let i = 1; i <= 40; i++) {
    const v = i / 41,
      d = unit(sub(body(v + 0.005), body(v - 0.005))),
      up = [-d[1], d[0], 0],
      r = width(v),
      p = add(body(v), up, r * 0.75 + split * 0.26);
    let len = 0.1 + 0.22 * (1 - v) + 0.07 * sin(i * 5);
    g.tube(
      (f) => add(add(p, up, f * len), d, 0.26 * f * f),
      (f) => 0.088 * (1 - f),
      i % 3 ? hair : gold,
      5,
      5,
    );
  }
  for (let j = -3; j <= 3; j++) {
    let tip = body(1);
    g.tube(
      (f) => add(tip, [f * (0.059 * j + 0.23 * sin(t + f * 4)), f * (0.58 - 0.045 * abs(j)), f * j * 0.12]),
      (f) => 0.073 * sin(f * pi) * 0.7 + 0.035 * (1 - f),
      j % 2 ? hair : gold,
      9,
      5,
    );
  }
  for (let side of [-1, 1])
    for (let j = 0; j < 2; j++) {
      let p = body(j ? 0.61 : 0.106),
        toe = add(p, [j ? -0.27 : -0.06, j ? -0.56 : -1.06, 0.73 * side]);
      let joint = add(p, [j ? 0.24 : 0.35, j ? -0.32 : -0.46, 0.57 * side]);
      g.line([p, joint], (f) => 0.165 - 0.051 * f, scales, 10);
      g.ball(joint, 0.129, scales);
      g.line(
        [joint, toe],
        (f) => 0.116 - 0.042 * f,
        scales,
        9,
        (u, v) => (abs(v - 0.78) < 0.07 ? gold : 0.05 * sin(v * 26)),
      );
      g.ball(toe, [0.136, 0.087, 0.104], scales);
      for (let k = 0; k < 3; k++)
        g.line(
          [add(joint, [0, k * 0.081, 0]), add(joint, [0.22 + k * 0.055, 0.12 + k * 0.048, 0.07 * side])],
          (f) => 0.058 * (1 - f),
          hair,
        );
      for (let i = -1; i <= 1; i++)
        g.line(
          [toe, add(toe, [-0.12, i * 0.086, 0.05]), add(toe, [-0.22, i * 0.131 - 0.14, 0.075])],
          (v) => 0.052 * (1 - v),
          ivory,
        );
    }
  const head = body(0),
    pt = (x, y, z = 0) => add(head, [x, y, z]);
  for (let s of [-1, 1]) {
    for (let i = 0; i < 9; i++) {
      let a = i * 0.32 + 0.44,
        p = pt(0.06 + 0.06 * i, 0.36 * cos(a), s * (0.327 + 0.18 * split)),
        L = 0.51 + 0.18 * cos(i * 4);
      g.tube(
        (f) => add(p, [L * f, f * 0.29 * cos(a) + 0.09 * sin(7 * f + t * 2) * f, s * 0.13 * sin(f * pi)]),
        (f) => 0.114 * (1 - f),
        i % 3 ? hair : gold,
        8,
        6,
      );
    }
    const root = pt(-0.11, 0.27 + 0.21 * split, 0.21 * s);
    if (state !== 0) antler(g, root, 1, 0.335, hornStone, state === 2 && s === 1, lit, t);
    g.tube(
      (f) => pt(f * 0.46, 0.15 + 0.21 * f, s * (0.22 + 0.31 * f)),
      (f) => 0.123 * (1 - f),
      gold,
      7,
      7,
    );
  }
  g.ball(pt(-0.2, 0.032), [0.532, 0.43, 0.439], scales, 23, (u, v) => 0.04 * cos(v * 33 + 3 * cos(u * 42)));
  g.ball(pt(-0.68, -0.083), [0.427, 0.201, 0.293], scales, 17);
  g.ball(pt(-0.746, -0.247), [0.385, 0.09, 0.27], ink, 15);
  g.ball(pt(-0.674, -0.323), [0.462, 0.092, 0.259], ivory, 17);
  g.ball(pt(-1.01, -0.078), [0.228, 0.181, 0.274], scales, 14);
  for (let s of [-1, 1]) {
    for (let k = 0; k < 5; k++) {
      let p = pt(-0.37 + 0.064 * k, -0.04 - 0.048 * k, s * 0.421);
      g.tube(
        (v) => add(p, [0.27 * v, 0.06 * sin(pi * v) + v * (0.12 - 0.042 * k), s * 0.062 * v]),
        (v) => 0.042 * (1 - v),
        k === 0 ? ivory : hair,
        7,
        5,
      );
    }
    g.ball(pt(-1.117, 0.018, 0.15 * s), [0.069, 0.053, 0.065], ink);
    g.ball(pt(-0.525, 0.09, s * 0.321), [0.171, 0.107, 0.085], ink);
    g.ball(pt(-0.57, 0.087, s * 0.388), [0.108, 0.057, 0.043], lit ? spark : gold);
    g.ball(pt(-0.599, 0.083, s * 0.429), [0.018, 0.056, 0.014], ink);
    g.line(
      [
        pt(-0.71, 0.106, 0.29 * s),
        pt(-0.41, 0.259, 0.42 * s),
        pt(-0.07, 0.301, 0.44 * s),
        pt(0.15, 0.42, 0.38 * s),
      ],
      (f) => 0.07 * (1 - 0.88 * f),
      ivory,
    );
    for (let i = 0; i < 3; i++)
      g.line(
        [pt(-0.94 + i * 0.139, -0.183, 0.222 * s), pt(-0.89 + i * 0.139, -0.354 + 0.023 * i, 0.247 * s)],
        (f) => 0.044 * (1 - f),
        ivory,
      );
    g.tube(
      (f) =>
        pt(
          -1 - 0.61 * sin(4.45 * f) - 0.09 * f,
          -0.012 + 0.165 * sin(6 * f + t) * f - 0.85 * f,
          s * (0.229 + 0.63 * f),
        ),
      (f) => 0.027 * (1 - 0.82 * f),
      gold,
      28,
      6,
    );
  }
  for (let i = -2; i <= 2; i++)
    g.tube(
      (f) =>
        pt(-0.945 + 0.37 * f * f + 0.074 * sin(6 * f + t) * f, -0.37 - 0.46 * f + 0.016 * i * i, 0.088 * i),
      (f) => 0.064 * (1 - f),
      hair,
      11,
      6,
    );
}

// 守山傀儡。胸前悬芯，两侧羽片绕肩轴开合，背后的金环与身躯共用深度缓冲。
function sentinel(g, time, state, style, split) {
  const pulse = sin(time);
  const y = pulse * 0.068;
  const crown = y + 0.68 + 0.32 * split;
  g.ball([0, y - 0.25, 0], [0.68, 0.77, 0.56], ink, 18);
  g.ball([0, crown, 0.12], [0.72, 0.54, 0.61], bronze, 18);
  g.ball([0, crown, 0.33], [0.64, 0.41, 0.49], ink, 16);
  g.tube((u) => polar(u * tau, 0.61, crown + 0.17), 0.067, gold, 30, 6);
  g.tube(
    (u) => [1.08 * cos(u * tau), y + 0.29 + 1.08 * sin(u * tau), -0.62 - 0.24 * split],
    0.06,
    gold,
    40,
    6,
  );
  for (const side of [-1, 1]) {
    g.tube(
      (u) => [side * (0.15 + 0.31 * u), crown + 0.11 * u, 0.814 - 0.14 * u * u],
      (u) => 0.079 * (1 - 0.42 * u),
      light,
    );
    g.tube(
      (u) => [side * (0.44 + 0.36 * u), crown + 0.3 + 0.64 * u * u, 0.03 - 0.2 * u],
      (u) => 0.16 * (1 - u) + 0.006,
      gold,
      12,
      6,
    );
    const shoulder = side * (0.74 + split * 0.29);
    g.ball([shoulder, y + 0.07, 0.04], [0.31, 0.34, 0.37], bronze, 12);
    g.ball([shoulder, y + 0.07, 0.37], [0.17, 0.17, 0.09], jade, 10);
    for (let i = 0; i < 5; i++) {
      let bend = 0.6 - 0.32 * i + pulse * 0.11;
      g.surface(
        10,
        12,
        (u, v) => {
          const w = (2 * u - 1) * (0.065 + 0.195 * sin(v * pi)) * (1 - v * 0.42);
          const length = v * (1.21 - 0.05 * i + 0.17 * split);
          return [
            shoulder + side * (cos(bend) * length - w * sin(bend)),
            y + 0.14 + sin(bend) * length + w * cos(bend) - v * v * 0.51,
            0.04 + i * 0.067 + 0.086 * sin(pi * u) - 0.28 * v,
          ];
        },
        i % 2 ? jade : bronze,
        (u, v) =>
          u < 0.088 || u > 0.91 || v > 0.89 ? gold : abs(u - 0.5) < 0.055 ? light : 0.08 * cos(v * 18),
      );
    }
    for (let i = 0; i < 3; i++)
      g.tube(
        (u) => [
          side * (0.22 + i * 0.15) * (0.85 + 0.2 * sin(pi * u)),
          y - 0.41 - u * (1.22 - 0.21 * i) - 0.28 * split,
          0.1 + 0.085 * cos(5 * u + time),
        ],
        (u) => 0.13 * (1 - u * u) + 0.011,
        i === 1 ? gold : jade,
      );
  }
  g.ball([0, crown - 0.14, 0.82], [0.1, 0.145, 0.115], gold);
  const front = 0.57 + split * 0.65;
  g.tube((u) => [0.403 * cos(u * tau), y - 0.19 + 0.403 * sin(u * tau), front], 0.083, gold, 28, 7);
  g.ball([0, y - 0.19, front], [0.33, 0.33, 0.33], jade, 15, (u, v) =>
    abs(v - 0.5 + sin(6 * u * tau) * 0.09) < 0.045 ? gold : 0,
  );
  g.ball([0, y - 0.19, front + 0.31], [0.14, 0.14, 0.08], light, 12);
}

// 分层图示将容器、内料和封口沿实际装配轴拉开。
function workshopVessel(g, t, powder, style, split) {
  const shade = style ? jade : ice;
  const glaze = powder ? bronze : white;
  const profile = powder
    ? [[0.46,-1.09],[0.75,-1],[1.35,-0.44],[1.56,0.14],[1.55,0.25],[1.35,0.25],[1.14,-0.18],[0.3,-0.62]]
    : [[0.48,-1.57],[0.82,-1.42],[1.05,-0.67],[1.01,0.09],[0.82,0.48],[0.36,0.76],[0.34,1.02],[0.44,1.08],[0.44,1.21],[0.3,1.21]];
  for (let j = 1; j < profile.length; j++) {
    const [a,y] = profile[j-1], [b,z] = profile[j];
    g.surface(36, 4, (u,v) => polar(tau*u, mix(a,b,v), mix(y,z,v) - split*0.43),
      j === 1 || j === profile.length - 2 || (powder && j === 4) ? gold : j === 3 ? shade : glaze,
      (u,v) => (cos(u*tau*14) > 0.5 + abs(v-.5) ? .1 : -.05));
  }
  if (powder) {
    g.ball([0,split*.57,0],[1.34,.78,1.34],shade,28,(u,v)=>.11*sin(347*u+123*v));
    for (let i = 0; i < 102; i++) {
      let r = 1.18 * Math.sqrt((i+.2)/102);
      const pos = polar(i*2.4,r,split*.57 + .75*Math.sqrt(1-r*r/1.8));
      g.ball(pos, .055 + .036*sin(i*4), i%8 ? shade : gold, 5);
    }
  } else {
    g.ball([0,1.32+split*.61,0],[.35,.26,.35],bronze);
    g.ball([0,1.53+split*.61,0],[.27,.12,.27],gold);
    g.tube(u=>polar(u*tau,.38,.93-split*.43),.07,red,26);
    for (const sign of [-1,1]) {
      g.tube(v=>[sign*(.2+sin(v*pi)*.35),.91-v*.85-split*.43,.27+v*.59],.04,gold);
    }
    const y = -.35 + split*1.41;
    g.ball([0,y,1.03],[.32,.43,.14],gold,14);
    g.ball([0,y,1.13],[.24,.34,.11],shade,14);
    for (let j = 0; j < 3; j++) {
      const step = (j/3 + t/tau)%1;
      g.ball([.09*sin(j+t),y+step*.4-.21,1.24],.038,light,6);
    }
  }
}

function ore(g, t, cut, style, split, tint) {
  const stone = tint || (style ? jade : moon);
  if (cut) {
    // 方坯由倒角的八边截面叠合，淬火后显出两道束箍和中部导纹。
    for (let j = 0; j < 3; j++) {
      const y = (j - 1) * (.56 + .34*split);
      const skin = (u,v) => {
        const a = u*tau + pi/8, r = 1 - .12*pow(abs(v*2-1), 4);
        return [1.66*r*sin(a), y+(v-.5)*.56, .93*r*cos(a)];
      };
      g.surface(8, 8, skin, style ? silver : bronze);
      for (const side of [0,1]) g.surface(8,2,(u,v)=>along([0,y+(side-.5)*.56,0],skin(u,side),v),style ? white : bronze);
      if (style) for (const x of [-.96,.96]) {
        g.tube(v=>[x,y+.31*cos(v*tau),.75*sin(v*tau)],.086,gold,18,7,undefined,[1,0,0]);
      }
      g.line([[-.55,y,.87],[-.12,y+.12,.87],[.11,y-.12,.87],[.52,y,.87]],.05,style ? light : gold);
    }
    return;
  }
  for (let i = 0; i < 8; i++) {
    const angle = i*2.4, r = i === 0 ? 0 : .75 + split*.35;
    const point = (u,v) => {
      const length = (i === 0 ? 2.95 : 1.87+.47*sin(i*5)) * v;
      const width = (i === 0 ? .69 : .45) * min(1,(1-v)*4.5);
      return add(polar(angle,r*(.76+.69*v),-1.23+length),polar(tau*u,width,0));
    };
    g.surface(6,9,point, i%3 ? stone : ice, (u,v)=>.25*v-.11);
    for (let j=0;j<6;j++) g.line([point(j/6,.76),point(j/6,1)],.018, i===0 ? gold : light);
  }
}

function silk(g, t, sheet, style, split) {
  const textile = style ? moon : ivory;
  if (sheet) {
    for (let i = 0; i < 5; i++) {
      const page = (u,v) => [2.3*(u-.5)+.07*i, 3*(v-.5)+.08*i-.18,
        (i-2)*(.08+.26*split) + .14*sin(v*6.3+.5*t+u) + .22*pow(u,6)];
      g.surface(16,28,page,textile,(u,v)=>sin(240*u+v*30)*.034+sin(320*v)*.03);
      for (const x of [.07,.93]) g.tube(v=>page(x,v),.025,gold,24);
    }
  } else {
    for (let j=0;j<25;j++) {
      const strand = v => [1.51*sin(v*tau),.9*cos(v*tau)+.075*sin(j*5)+split*(j-12)*.05,
        .35*sin(v*tau*2+j*1.23)+.15*cos(j*3)];
      g.tube(strand,.072,j%5 ? textile : white,36,6);
    }
    for (let i=0;i<6;i++) g.tube(u=>[(i-2.5)*.105,1.18*sin(u*tau),.61*cos(u*tau)],.062,i%5 ? red : gold,28,6,undefined,[1,0,0]);
  }
}

// 按植株型、叶形和可采部位生成同一批地图、行囊与观察帧。第一行沿用寒玉莲原模型。
const herbs = [
  null,
  ["grass", leaf, light, 14], ["vine", leaf, red, 10], ["tree", plum, lilac, 11],
  ["bamboo", plum, moon, 9], ["fungus", ivory, coral, 4], ["tree", leaf, red, 13],
  ["flower", leaf, gold, 14], ["flower", jade, moon, 6], ["grass", jade, plum, 8],
  ["vine", red, blush, 8], ["tree", jade, ivory, 15],
];
function herb(g, t, age, style, split) {
  const [family, green, fruit, count] = herbs[style];
  const full = .32 + age * .68, bloom = sat((age - .56) * 2.28);
  const root = [0, -1.28, 0];
  const tip = [sin(t) * .055, -1.28 + full * 2.34, 0];
  const woody = family === "tree" || family === "vine";
  if (family === "fungus") {
    for (let i = 0; i < count; i++) {
      const foot = polar(i * 2.4, i ? .93 : 0, root[1]);
      const cap = add(foot, [0, (i ? 1.22 + .42 * sin(i*3.6) : 2.02) * full, 0]);
      g.line([foot, cap], .2 * full, ivory);
      const size = (i ? .73 : 1.13) * full;
      cap[1] += split * .43;
      g.ball(cap, [size, .42 * size, size], fruit, 16);
      for (let j=1; j<=3; j++) g.tube(u => add(cap, polar(tau*u, size*j*.25,
        size*.42*sqrt(1-j*j/16))), .03, j === 3 ? ivory : gold, 22, 5);
      if (bloom > 0) g.ball(add(cap,[0,.42*size,0]), .13*bloom, spark, 8);
    }
    return;
  }
  if (family === "bamboo") {
    for (let i = -1; i <= 1; i++) {
      const foot = [i*.53, root[1], .19*abs(i)];
      const head = add(foot, [i*.42, full*(2.91 - .77*abs(i)), 0]);
      g.line([foot, head], .16, green);
      for (let k = 1; k <= 4; k++) g.ball(along(foot, head, k*.245), [.2,.065,.2], k === 4 ? moon : gold, 9);
    }
  } else if (family !== "grass") {
    g.tube(u => add(along(root, tip, u), [.13*sin(tau*u),0,0]),
      u => (woody ? .24 : .1) * (1-.66*u), woody ? bronze : green, 17, 8);
  }
  for (let i = 0; i < count; i++) {
    const a = i*2.4 + .12*sin(t+i), v = (i+.5)/count;
    const ground = family === "grass" || family === "flower";
    const fork = ground ? root : along(root,tip,.15+.78*v);
    const spread = full * (ground ? .08 : .94 - .45*v) + split * .24;
    const start = add(fork, polar(a, spread, ground ? .05 : .18));
    if (!ground) g.line([fork,start],.065, woody ? bronze : green);
    const width = family === "grass" ? .15 : family === "bamboo" ? .18 : .36;
    const length = full*(ground ? 1.65-.38*v : 1.02-.22*v);
    g.surface(8,12,(u,w) => {
      const s = (2*u-1)*width*pow(max(.0001,sin(pi*w)),.72);
      const p = add(start,polar(a,w*length,full*((ground?1.12:.47)*sin(pi*w*.82)+v*w*(ground?1.1:.38))));
      return add(p,polar(a+pi/2,s,abs(s)*.3));
    },green,(u,w) => abs(u-.5)<.065 ? .24 : .08*cos(19*w+abs(u-.5)*5));
    if (bloom > 0 && family !== "flower" && i%2 === 0) {
      const bud = add(start,polar(a,.39 + split*.3,ground ? .98 + v*.3 : .06));
      const r = bloom*(family === "grass" ? .09 : .2);
      g.ball(bud,[r,r*1.17,r],fruit,10);
      g.ball(add(bud,[-.04,.11,.08]),.042*bloom,light,6);
    }
  }
  if (family === "flower") {
    const center = add(tip, [0,.28*split,0]);
    for(let i=0; i<count; i++) {
      const a = tau*i/count;
      g.surface(8, 12, (u,v) => {
        const p = add(center,polar(a, (.25+.8*bloom)*v, .68*v-.64*bloom*sin(v*pi*.7)));
        return add(p,polar(a+pi/2,(u-.5)*sin(pi*v)*.63,abs(u-.5)*.1));
      },fruit,(u,v) => v*.24-.13);
    }
    g.ball(center,[.38,.25,.38],gold,14);
    g.ball(add(center,[0,.17,0]),.14,spark,8);
  }
}

// 完整矿料保留晶簇、层状断面或砂砾，内部亮脉由同一曲面采样。
const ores = [ink,bronze,jade,ivory,frost,red,moon,plum,gold,silver,light,lilac];
function outcrop(g,t,age,style,split) {
  const hue = ores[style];
  if ([3,4,10,11].includes(style)) {
    ore(g,t,0,0,split,hue);
    return;
  }
  if (style === 7) {
    for (let i=0; i<115; i++) {
      const u = sqrt(i/115), r = 1.54*u + split*.22, a = i*2.4;
      g.ball(polar(a,r,.67-1.55*u+.1*cos(i*16)),[.25,.19,.24],i%7===0?silver:i%3?ink:hue,6);
    }
    return;
  }
  for (let i=0;i<5;i++) {
    const y = (i-2)*(.43+.25*split), tilt=.15*sin(i*2.9);
    const surface = (u,v) => {
      const a = u*tau+i*.49;
      const r = (1.67-.17*abs(i-2))*(1-.22*abs(v-.5)+.105*sin(3*a+1.3*i));
      return [sin(a)*r,y+(v-.5)*.5+tilt*sin(a),cos(a)*r*.84];
    };
    g.surface(9,7,surface,hue,(u,v)=>v*.27-.22);
    for (const v of [0,1]) g.surface(9,5,(u,w)=>along([0,y+(v-.5)*.5,0],surface(u,v),w),v?hue:ink);
    g.tube(u=>surface(u,.69+.12*sin(9*u+i)),.038,style===5?spark:style===6?light:i%2===0?silver:gold,27,5);
  }
}

// 机架保留原来的动力核心。不同工位只改变肩部挂载的工具，收纳和飞行复用同一组转轴。
function worker(g, time, phase, style, split) {
  sentinel(g, time, phase, 0, split);
  const tint = [silver,leaf,red,bronze,jade][style];
  for (const side of [-1,1]) {
    const shoulder = [side*(.74+.29*split), .07+.068*sin(time), .39];
    const wrist = [side*(1.12+.34*split), -.45+.1*sin(time), .85];
    g.line([shoulder, wrist], .102, bronze);
    g.ball(wrist, .174, gold, 10);
    if (style === 3) {
      const box = [wrist[0],wrist[1]-.22,wrist[2]];
      g.ball(box,[.52,.45,.46],bronze,8);
      for (const band of [-1,1]) g.tube(u=>add(box,[.49*sin(tau*u),band*.18,.44*cos(tau*u)]),.045,gold,20,6);
      g.ball(add(box,[0,.11,.4]),.122,jade,9);
      continue;
    }
    const base=add(wrist,[side*.12,-.19,.06]);
    if (style === 0) {
      g.line([base,add(base,[side*.32,-.73,.08])],.13,ink);
      g.tube(u=>add(base,[side*.45*(1-u),-.78*u,.13]),u=>.28*(1-u)+.017,silver,14,6);
      for(let j=0;j<3;j++) g.ball(add(base,[side*.38,-.16*j,.18]),[.19-.04*j,.065,.16],gold,9);
    } else {
      for (const finger of [-1,1]) {
        const grip = .17+.06*sin(time+side);
        g.tube(u=>add(base,[finger*(grip+.16*sin(pi*u)),u*-.62,.14*u]),
          u=>.11-.07*u,style === 2?bronze:tint,15,7);
      }
      if (style !== 4) {
        const p=add(base,[0,-.3,.08]);
        g.ball(p,[.18,.31,.19],tint,12);
        g.ball(add(p,[0,.12,.12]),.105,style===2?spark:light,9);
      }
    }
  }
}
