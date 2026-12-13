// 与底图同机位烘焙可见部件。游戏只在换物时装配颜色和笔画，转向沿用已有帧。
function buildParts() {
  const output = {};
  const families = specs.concat([["worker", worker, 0, [-.16,.12,.02,.94], .19]]);
  const primary = {
    pill: [red, jade, lilac], seal: [paperMat, bluePaper, palePaper],
    billet: [bronze, silver], thread: [ivory, moon], paper: [ivory, moon],
    powder: [ice, jade], essence: [ice, jade], horn: [hornStone, ivory],
    slices: [hornStone, ivory], sentinel: [jade], dragon: [jade], drake: [jade],
    worker: [jade, jade, jade, jade, jade]
  };
  for (const spec of families) {
    const name = spec[0];
    if (!primary[name]) continue;
    // 各材质款式共用位置。对不同着色影响到可见区域的模型分别输出。
    const variants = name === "worker" ? 5 : name === "seal" ? 3 : 1;
    for (let style = 0; style < variants; style++) {
      const sheet = canvas(144*8,144*4+32).getContext('2d');
      const buf = new Raster(144), small = new Raster(32);
      function role(mat, u, v) {
        if (name === 'seal' && (mat === primary[name][style] || mat === [red,ivory,ink][style])) {
          const x = floor((u-.22)*10/.56), y = floor((v-.57)*14/.31);
          if (x>=0 && x<10 && y>=0 && y<14) return 16 + y*10 + x;
        }
        if (mat === primary[name][style]) return 2;
        if (mat === hornStone) return 4;
        if (mat === light || mat === spark) return 5;
        if (mat === gold || mat === bronze) return 3;
        return 1;
      }
      buf.role = small.role = role;
      for(let frame=0;frame<32;frame++)
        sheet.drawImage(renderFrame(spec,style,frame,buf),frame%8*144,32+floor(frame/8)*144);
      for(let frame=0;frame<9;frame++)
        sheet.drawImage(renderFrame(spec,style,frame ? frame+15 : 0,small),frame*32,0);
      output[name+style] = sheet.canvas.toDataURL().split(',')[1];
    }
  }
  document.body.textContent=JSON.stringify(output);
}
buildParts();
