"use strict";
// 每张图前三行提供十六个方位和八帧正面动画，末行提供八个拆解方位。
const specs = [
  ["lotus", lotus, 2, [0.19, 0.53, -0.06, 1.045], 0.28],
  ["horn", horn, 0, [-0.41, 0.19, 0.26, 1.1], 0.25],
  ["slices", horn, 2, [-0.41, 0.36, 0.26, 1.1], 0.25],
  ["pill", pill, 0, [0.12, 0.23, 0.28, 1.22], 0.16],
  ["seal", talisman, 1, [-0.25, 0.06, 0.235, 1.02], 0.12],
  ["dragon", dragon, 1, [-0.21, 0.08, -0.08, 0.95], 0.14],
  ["sentinel", sentinel, 0, [-0.16, 0.12, 0.02, 0.96], 0.19],
  ["drake", dragon, 0, [-0.21, 0.08, -0.08, 0.95], 0.14],
  ["crystal", ore, 0, [0.23, 0.34, -0.06, 1.05], 0.23],
  ["billet", ore, 1, [-0.48, 0.46, 0.04, 1.03], 0.17],
  ["thread", silk, 0, [-0.28, 0.32, -0.32, 1.08], 0.22],
  ["paper", silk, 1, [-0.44, 0.26, -0.13, 1.04], 0.17],
  ["essence", workshopVessel, 0, [-0.17, 0.16, 0.03, 1.04], 0.32],
  ["powder", workshopVessel, 1, [-0.27, 0.48, 0.06, 1.14], 0.17],
];
function renderFrame(spec, style, frame, buf) {
  const [, draw, phase, [yaw, pitch, roll, zoom], margin] = spec;
  const split = frame >= 24 ? 1 : 0;
  const turn = frame < 16 ? frame / 16 : split ? (frame - 24) / 8 : 0;
  const step = frame >= 16 && frame < 24 ? (frame - 16) / 8 : 0;
  const time = 0.84 + step * tau;
  buf.begin(yaw + turn * tau, pitch, roll, zoom / (1 + margin * split), 0.035);
  draw(buf, time, phase, style, split, true);
  return buf.end();
}
// 从同一份角曲面提取简化的双角，叠加在正式剑格底座上。
function guardMesh() {
  const strips = [];
  const collector = {
    surface(n, k, sample) {
      const rows = [];
      for (let j = 0; j <= 9; j++) {
        const points = [];
        for (let i = 0; i < 6; i++) points.push(sample(i / 6, j / 9).slice(0, 3));
        rows.push(points);
      }
      strips.push(rows);
    },
  };
  for (const sign of [-1, 1])
    antler(collector, [sign * 0.36, 0.005, 0], sign, 0.3, hornStone, false, true, 0);
  return strips;
}
function bake() {
  const result = { guard: guardMesh() };
  const buf = new Raster(144),
    small = new Raster(32);
  const icons = canvas(96, 32 * specs.length).getContext("2d");
  for (const [row, spec] of specs.entries()) {
    const styles = ["dragon", "drake", "sentinel"].includes(spec[0])
      ? 1
      : ["pill", "seal"].includes(spec[0])
        ? 3
        : 2;
    for (let style = 0; style < styles; style++) {
      icons.drawImage(renderFrame(spec, style, 0, small), style * 32, row * 32);
      const sheet = canvas(144 * 8, 144 * 4).getContext("2d");
      for (let frame = 0; frame < 32; frame++)
        sheet.drawImage(renderFrame(spec, style, frame, buf), (frame % 8) * 144, Math.floor(frame / 8) * 144);
      result[spec[0] + style] = sheet.canvas.toDataURL().split(",")[1];
    }
  }
  // 地图只需小尺寸的生长与飞行帧，分离图始终留给检查窗口。
  const map = canvas(32 * 8, 64).getContext("2d");
  for (let frame = 0; frame < 8; frame++) {
    const flower = [...specs[0]];
    flower[2] = (frame / 7) * 2;
    map.drawImage(renderFrame(flower, 0, 0, small), frame * 32, 0);
    map.drawImage(
      renderFrame(
        specs.find((spec) => spec[0] === "sentinel"),
        0,
        16 + frame,
        small,
      ),
      frame * 32,
      32,
    );
  }
  // 品种编号按内容目录的稳定次序取帧，点开一件实物只加载它自己的观察图。
  const resources = canvas(32 * 12, 96).getContext("2d");
  const plants = canvas(32 * 8, 32 * 11).getContext("2d");
  const workers = canvas(32 * 8, 32 * 5).getContext("2d");
  const families = [
    ["herb", herb, 1, [-.32,.27,0,1.06], .19],
    ["outcrop", outcrop, 1, [.29,.31,-.05,1.04], .26],
    ["worker", worker, 0, [-.16,.12,.02,.94], .19],
  ];
  for (const [row, spec] of families.entries()) {
    const styles = row === 2 ? 5 : 12;
    for (let style = row === 0 ? 1 : 0; style < styles; style++) {
      const sheet = canvas(144*8,144*4).getContext("2d");
      for (let i=0;i<32;i++) {
        sheet.drawImage(renderFrame(spec,style,i,buf),i%8*144,Math.floor(i/8)*144);
      }
      result[spec[0]+style] = sheet.canvas.toDataURL().split(",")[1];
      resources.drawImage(renderFrame(spec,style,0,small),style*32,row*32);
      if (row === 2) for (let i=0;i<8;i++)
        workers.drawImage(renderFrame(spec,style,16+i,small),i*32,style*32);
      if (row === 0) for (let i=0;i<8;i++) {
        const seedling = [...spec];
        seedling[2] = i/7;
        plants.drawImage(renderFrame(seedling,style,0,small),i*32,(style-1)*32);
      }
    }
  }
  result.resources = resources.canvas.toDataURL().split(",")[1];
  result.workers = workers.canvas.toDataURL().split(",")[1];
  result.plants = plants.canvas.toDataURL().split(",")[1];
  result.world = map.canvas.toDataURL().split(",")[1];
  result.icons = icons.canvas.toDataURL().split(",")[1];
  document.body.textContent = JSON.stringify(result);
}
bake();
