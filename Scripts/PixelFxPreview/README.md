# 像素斗法预览

生成寸掌葬岳、剑冢开天、雷神凿世、天鲸覆城的本地网页。可以逐招和并排播放，也可以跳到蓄力、接触和收势查看。四招效果用二维绘制，人物来自模组贴图，场地取自仓库测试存档。

```bash
python3 Scripts/PixelFxPreview/build.py --game-assets /path/to/.GameSource/Assets/Resources
```

在浏览器里打开生成的 `artifacts/worldbox-spell-preview/index.html`。如果原版资源已放在当前仓库的 `.GameSource` 里，可以省略参数。网页构建会读取本机的游戏地形、树木等贴图，生成文件保存在本地。

每格地块使用贴图中心 4×4 像素作为间距。整张贴图按游戏地形层次重叠绘制。人物动作、特效时序和受击位置在网页里编排，用来观察接触和后续传播。
