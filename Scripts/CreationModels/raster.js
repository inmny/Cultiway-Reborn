"use strict";
const pi = Math.PI,
  tau = 2 * pi,
  { sin, cos, pow, sqrt, abs, min, max, floor } = Math;
const sat = (x) => max(0, min(x, 1)),
  mix = (a, b, t) => a + (b - a) * t;
const add = (a, b, s = 1) => [a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s];
const sub = (a, b) => add(a, b, -1);
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = (a) => {
  const l = sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) || 1;
  return [a[0] / l, a[1] / l, a[2] / l];
};
const along = (p, q, t) => p.map((v, i) => mix(v, q[i], t));
function canvas(w, h = w) {
  let c = document.createElement("canvas");
  c.width = w;
  c.height = h;
  return c;
}
function ramp(str, shine = 0, glow = 0) {
  const cols = str.split(" ").map((s) => parseInt(s, 16));
  const p = [];
  for (let i = 0; i < 32; i++) {
    let at = (i / 31) * (cols.length - 1),
      a = cols[floor(at)],
      b = cols[Math.ceil(at)],
      f = at % 1;
    const ch = (k) => Math.round(mix((a >> k) & 255, (b >> k) & 255, f));
    p.push(0xff000000 | (ch(0) << 16) | (ch(8) << 8) | ch(16));
  }
  p.shine = shine;
  p.glow = glow;
  return p;
}
const gold = ramp("391c21 7a3926 b06630 de9840 fbd572 fff6bf fffff3", 0.56),
  bronze = ramp("171625 45242a 835038 c38b49 f3c97e fff3ae", 0.4),
  jade = ramp("072330 0d4649 198778 46d7a6 bbffe0 f2ffff", 0.4),
  ice = ramp("0c1b41 174880 237fbd 6bdeee c8faff fffffa", 0.4),
  white = ramp("142e47 366383 64a2bc c3e6e9 f4faff fffff1", 0.35),
  silver = ramp("0b1832 284566 5d90a1 accfda e2f6f9 fffffd", 0.6),
  ink = ramp("050e19 0b1e2c 132c3b 244657 4d6f78 7d9198", 0.2),
  red = ramp("2f0e26 71192a c32d27 ee5427 ff9453 ffe496", 0.24),
  coral = ramp("521f3a a42e44 e95958 ff9c6d ffe2a3 ffffde", 0.36),
  lilac = ramp("1c1a40 493b83 875ccd cc99f9 f5deff fffde9", 0.4),
  leaf = ramp("09262d 074241 167160 50b477 a8da77 fff8b9", 0.18),
  light = ramp("0d9ab6 55eefa cbffff ffffff", 0.4, 0.48),
  spark = ramp("e07b24 ffb937 fff38b fffff9", 0.3, 0.46),
  ivory = ramp("342539 805549 d29967 f7d394 fff2bb fffbe3", 0.27);
// 正交投影。按目标像素精度采样法线、纹理、高光和前后遮挡。
class Raster {
  constructor(size) {
    this.resize(size);
  }
  resize(n) {
    this.n = n;
    this.image = canvas(n);
    this.ctx = this.image.getContext("2d");
    this.frame = this.ctx.createImageData(n, n);
    this.pixels = new Uint32Array(this.frame.data.buffer);
    this.depth = new Float32Array(n * n);
    this.temp = new Uint32Array(n * n);
  }
  begin(yaw, pitch, roll, zoom, dy = 0) {
    this.yaw = yaw;
    this.pitch = pitch;
    this.cy = cos(yaw);
    this.sy = sin(yaw);
    this.cp = cos(pitch);
    this.sp = sin(pitch);
    this.cr = cos(roll);
    this.sr = sin(roll);
    this.scale = (this.n / 4.8) * zoom;
    this.dy = dy;
    this.depth.fill(-1e4);
    this.pixels.fill(0);
  }
  project(p, normal = false) {
    let x = p[0] * this.cy + p[2] * this.sy,
      z = p[2] * this.cy - p[0] * this.sy,
      y = p[1] * this.cp - z * this.sp;
    let a = x * this.cr + y * this.sr,
      b = y * this.cr - x * this.sr,
      h = z * this.cp + p[1] * this.sp;
    return normal ? [a, b, h] : [this.n / 2 + a * this.scale, this.n * (0.5 + this.dy) - b * this.scale, h];
  }
  vertex(p, n, u = 0, v = 0) {
    const q = this.project(p),
      [x, y, z] = this.project(n, true),
      sign = z < 0 ? -1 : 1;
    const base = 0.34 + 0.41 * sign * (-0.54 * x + 0.76 * y + 0.37 * z) + 0.2 * (1 - abs(z)) ** 3;
    const spec =
      pow(max(0, sign * (-0.33 * x + 0.49 * y + 0.805 * z)), 22) +
      0.55 * pow(max(0, sign * (0.8 * x + 0.53 * y + 0.28 * z)), 16);
    return [...q, base + (p[3] || 0), spec, u, v];
  }
  triangle(a, b, c, m, texture) {
    const n = this.n,
      dx = b[0] - a[0],
      dy = b[1] - a[1],
      ex = c[0] - a[0],
      ey = c[1] - a[1],
      det = dx * ey - dy * ex;
    if (abs(det) < 0.00001) return;
    const x0 = max(0, Math.ceil(min(a[0], b[0], c[0]))),
      x1 = min(n - 1, floor(max(a[0], b[0], c[0]))),
      y0 = max(0, Math.ceil(min(a[1], b[1], c[1]))),
      y1 = min(n - 1, floor(max(a[1], b[1], c[1])));
    const du = ey / det,
      dv = -dy / det;
    for (let y = y0; y <= y1; y++) {
      let u = (x0 - a[0]) * du - ((y - a[1]) * ex) / det,
        v = (x0 - a[0]) * dv + ((y - a[1]) * dx) / det;
      for (let x = x0; x <= x1; x++, u += du, v += dv) {
        const w = 1 - u - v;
        if (u < -0.000001 || v < -0.000001 || w < -0.000001) continue;
        const i = y * n + x,
          z = a[2] * w + b[2] * u + c[2] * v;
        if (z < this.depth[i]) continue;
        let value = a[3] * w + b[3] * u + c[3] * v,
          mat = m;
        if (texture) {
          const sample = texture(a[5] * w + b[5] * u + c[5] * v, a[6] * w + b[6] * u + c[6] * v, z);
          if (sample === null) continue;
          if (typeof sample === "number") value += sample;
          else if (sample) mat = sample;
        }

        if (this.role) {
          const id = this.role(mat, a[5]*w+b[5]*u+c[5]*v, a[6]*w+b[6]*u+c[6]*v);
          this.pixels[i] = 0xff000000 | id;
        } else this.pixels[i] =
          mat[floor(31 * sat(value + mat.glow + (a[4] * w + b[4] * u + c[4] * v) * mat.shine))];
        this.depth[i] = z;
      }
    }
  }
  surface(n, k, point, m, texture) {
    const pts = [],
      row = n + 1;
    for (let j = 0; j <= k; j++) for (let i = 0; i <= n; i++) pts.push(point(i / n, j / k));
    const verts = [];
    for (let j = 0; j <= k; j++)
      for (let i = 0; i <= n; i++) {
        const x = j * row + i,
          du = sub(pts[x + (i < n)], pts[x - (i > 0)]),
          dv = sub(pts[x + row * (j < k)], pts[x - row * (j > 0)]);
        verts.push(this.vertex(pts[x], unit(cross(du, dv)), i / n, j / k));
        if (i && j) {
          let a = verts[x - row - 1],
            b = verts[x - row],
            c = verts[x],
            d = verts[x - 1];
          this.triangle(a, b, c, m, texture);
          this.triangle(a, c, d, m, texture);
        }
      }
  }
  ball(p, r, m, n = 10, tex) {
    let [x, y, z] = typeof r === "number" ? [r, r, r] : r;
    this.surface(
      n,
      Math.ceil(n * 0.65),
      (u, v) => {
        let a = tau * u,
          b = pi * (v - 0.5) * 0.9999;
        return [p[0] + x * sin(a) * cos(b), p[1] + y * sin(b), p[2] + z * cos(a) * cos(b)];
      },
      m,
      tex,
    );
  }
  tube(fn, r, m, k = 12, n = 6, tex, axis = [0, 0, 1]) {
    let rows = [];
    for (let j = 0; j <= k; j++) {
      const t = j / k,
        p = fn(t),
        d = unit(sub(fn(min(1, t + 0.002)), fn(max(0, t - 0.002))));
      let a = unit(cross(d, axis)),
        b = cross(a, d);
      axis = b;
      rows.push([p, a, b, typeof r === "function" ? r(t) : r]);
    }
    this.surface(
      n,
      k,
      (u, v) => {
        let [p, a, b, rad] = rows[Math.round(v * k)];
        return add(add(p, a, cos(u * tau) * rad), b, sin(u * tau) * rad);
      },
      m,
      tex,
    );
  }
  line(points, r, m, n = 5) {
    this.tube(
      (t) => {
        let a = t * (points.length - 1),
          i = floor(a);
        return along(points[i], points[Math.ceil(a)], a - i);
      },
      r,
      m,
      points.length - 1,
      n,
    );
  }
  end() {
    const n = this.n,
      d = this.depth,
      p = this.pixels,
      o = this.temp;
    o.set(p);
    const edge = max(0.092, 2 / this.scale);
    for (let i = n + 1; i < n * n - n - 1; i++) {
      let z = d[i],
        near = max(d[i - 1], d[i + 1], d[i - n], d[i + n]);
      if (!p[i]) {
        if (near > -999) o[i] = 0xea1c1006;
        continue;
      }
      let delta = near - z;
      if (delta > edge) {
        let a = delta > edge * 2 ? 5 : 7;
        let c = p[i];
        o[i] = 0xff000000 | (((c & 0xfefefe) >> 1) + ((c & 0xf8f8f8) >> 3) * (a - 4));
      }
    }
    if (!this.role) p.set(o);
    this.ctx.putImageData(this.frame, 0, 0);
    return this.image;
  }
}
