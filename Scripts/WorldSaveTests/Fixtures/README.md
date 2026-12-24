# 正式格式第一版样板

这些是 2026-10-20 用实际原版保存入口生成、退出游戏后重新读取通过的独立测试世界。统一格式及本轮登记的数据部分均为第 1 版，不是从预览旧档迁来的资料。

- `world-format-1/map.wbox`：128×128 主地图、45 名人物、186 个世界对象、2 个小世界；包含动态功法、丹方、书册、普通法术、来源技能冷却、法宝与克隆、宗门财产及师徒、半成品与材料、持续状态及元神。`actors.json` 保留五个样板人物和对应生命、魔力、体力、饱食。
- `train-format-1/map.wbox`：真实车站、铁轨、正在行驶的列车及一名车上乘客；`actors.json` 保留人物、车站编号和行驶距离。

提高数据版本时保留这些文件，在独立验收进程中把对应目录交给原版 `World.world.save_manager.loadWorld`，检查转换报告、实际数值和再次保存。转换会按正常规则备份原样板，故建议先复制到临时验收目录。不要用新版重新生成的世界覆盖旧版样板。后续正式格式也按版本保留新的样板。

`runtime/verify_full_world_restart.script` 与 `runtime/verify_transport_world_restart.script` 展示本轮的读取及检查过程，默认读取 `artifacts/full_world_save/` 下本轮生成的样本。未来转换需要比较当前玩法的实际结果；格式结构合法改变时，不要求新版输出和旧版原始文本相同。

## 仍在用的对照

`skills-rebuild-current` 仍是[导航实验](../../Experiments/navigation/prepare.script)的起始地图。`world-format-1` 同时供技能对练、世界读入等场景使用。二者都按原样保留。正式课程、传授和冷却的保存由[技能领悟复验](../../SpellDemos/verify_skill_study.py)重新建档核对。
