# 六门新谱实机复验

见[招式编排](../../../Doc/系统/法术/招式编排.md)。在工作树根目录用 develop 启动独立的图形版游戏，所有实验都只在该副本里顺序执行。录制沿用 [诸天万法实机实验](../folio/README.md) 的制图、镜头、授课和逐帧工具。记录写入 `artifacts/cadence`。会新建世界、更换世界和使用副本存档。

## 登记、接触与持久化

```bash
t=Scripts/Experiments/cadence
python3 "$t/take.py" catalog steel knaves formations brushes ranges board missed silence flood
python3 "$t/audit.py"
for book in 3-body 3-sword 5-maw 6-stones 6-strings 4-crimson
do
  scene=scene-$book
  if [ "$book" = 6-strings ]; then scene=scene-6-strings-4-alone-quiet; fi
  python3 "$t/take.py" "$scene" "ledger-$book"
done
```

- 登记表逐项编译原术、进阶、旁支和各门练习谱，并和规划逐门比对。加 `--write` 可按当前登记重建逐门目录。登记表中的距离和时间是原式静态定义，具体出招以运行记录为准。
- 阵位、触点与画稿以相同输入对照单路、四路、八路并发。人口试验以百万和亿级名册分组核对汇总值，另以六名实际修士分别入册、跳过 720 天、存读、唤回两次，核对所学、身份和是否重复生成。没有在地图上同时放置亿人。
- 逐一在洞天出手，对照主图停留者和停钟旁界。琴修在系统处理入场行动后才授课，并把双方自动决策的下一次时间移到第九秒，避免试招之前耗掉唯一的一拍。独立的自主录像无此操作。
- `missed` 在蓄势后移开目标，核对伤损、接续和控制归还。`silence` 用真实伤损检验失拍。`board` 实际弃子后在局中存读。`flood` 建山墙、拆墙、在冲击结算期间存读、再筑墙，核对已付花费、接触队列、实收与退水。存读时未决的异步外部操作仍遵循既有存档边界。

## 录像

```bash
for m in tier mix
do
  python3 "$t/take.py" "b3-$m-body" "b3-$m-sword" "b4-$m-crimson" "b5-$m-maw" "b6-$m-stones" "b6-$m-strings"
done
while read -r tag; do python3 "$t/take.py" "$tag"; done <"$t/lineup.txt"
python3 "$t/render.py" all duel join
python3 "$t/pack.py"
```

同门两组固定镜头，分别按境界和金丹词条授课。吞天与御剑另有来剑，是否截住以实际结果为准。检查每段的编号、出手、结束和帧序。对战预置双方所学、装备、敌意和起始生命，之后仅取帧和读事件。游戏用二倍速推进，成片按世界时间每秒 20 帧播放，字幕读自记录。重新对战可能出现不同胜负，超时未决的素材不进入完整斗法。连播用原片拼接，逐章核对并全片解码。

`pack.py` 可另给一个尚未存在的目录，导出可离线使用的索引、视频、清单和记录。页面单格放大只裁取已有录像，不增加游戏画面。
