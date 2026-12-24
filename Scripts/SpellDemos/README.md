# 法术、战技与构造验证

游戏脚本在[独立游戏](../../Doc/开发指南/实机验证.md)中执行。从仓库根目录运行命令。先定位具体玩法，再选择验证范围。部分 `.script` 需要填入样本、场景编号和输出路径，另一些只是同名 Python 工具使用的代码片段。

## 当前技能入口

使用独立副本执行 <code>dev.py exec -- python3 Scripts/SpellDemos/verify_skill_study.py</code>，按同一初始档检查修炼后的自主出手、无流派拒绝、单一战技入口、凝神扣费和跨档冷却。现役数值结构按 [逐部位校验](verify_pixelfx_shapes.script) 复查，实际行为对照见[技能统一](../../Doc/规划/技能统一与旧构造退役.md)。

旧脚本中直接向世界注册自定义构造、调用旧编辑器、读取外部形体或验证旧存档转换的试验属于历史输入，仅在归档提交 <code>54aeb77ff</code> 所处版本复盘。当前游戏已移除这些能力。不要为重跑这些输入重新开放登记或学习通道。

## 入口选择

| 改动 | 脚本和输入 | 结果 |
|---|---|---|
| 四代基础术 | [目录](verify_skill_v4_catalog.script)，`__CASES__` 填样例表中的编号，如 `v4.ice_lance`，多个用逗号分隔 | 已学入口、命中或受阻、收势与画面 |
| 创法与编排 | [创法](verify_skill_v4_creation.script)、[阵形](verify_skill_v4_arrangements.script)、[装饰](verify_skill_v4_decorations.script) | 成品、节拍、付款和重新读回 |
| 施法源与材料联动 | [交锋](verify_shared_spell_interactions.script)，按需选择 `source-all`、`avatar-facing` 或 `rain-wall` | 实际出口、触点、传导、阻挡和打断 |
| 地面术 | [地块](verify_skill_v4_ground.script) | 实际有效格、地表操作和按拍结算 |
| 状态 | [周期](verify_periodic_statuses.py)、[解除](verify_status_removal.py)、[画面](verify_status_motion.py) | 实际扣血、治疗、净化结果和结束 |
| 演武 | [局部世界](../UiTests/verify_duel_world.script)、[武器](../UiTests/verify_duel_weapons.script)、[来源](../UiTests/verify_duel_sources.script)、[隔离](../UiTests/verify_duel_isolation.script) | 同一回执驱动演武，关窗后世界和库存完整 |
| 构造与资源 | [按改动选项](check_skill_changes.py)、[结构定义](../../Doc/规划/程序化战斗结构与动作.md)、[构造示例](../../Doc/开发指南/构造操作.md) | 编译、接触、改造、运行隔离和资源边界 |
| 存档 | [正式格式测试](../WorldSaveTests/README.md) | 相邻版本、局部恢复、冷启动和再次保存 |

## 录一招

启动副本后，在仓库根目录生成临时脚本。样本从[第一版固定输入](../WorldSaveTests/Fixtures/world-format-1/)读取。临时脚本放在工作树外，结束后随本次测试清理。

```bash
python3 - <<'PY'
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess
import sys

program = Path('Scripts/SpellDemos/verify_skill_v4_catalog.script').read_text(encoding='utf-8')
fixture = Path('Scripts/WorldSaveTests/Fixtures/world-format-1').resolve().as_posix()
with TemporaryDirectory() as folder:
    script = Path(folder) / 'ice.script'
    script.write_text(program.replace('__FIXTURE__', fixture).replace('__CASES__', 'v4.ice_lance'), encoding='utf-8')
    subprocess.run([sys.executable, '.agents/skills/develop/scripts/dev.py', 'run', str(script), '--timeout', '150'], check=True)
PY
```

输出位于该次 `CULTIWAY_DEV_OUTPUT` 的 `skill-v4-catalog`。核对返回的实际场景数、结果、帧时刻与事件。比较画面时统一地图、角色、站位、镜头和速度。模板会布置测试角色，长期自主使用率另由[自然运行调查](../../Doc/规划/化神阶段/第1阶段-世界长跑.md)测量。

## 清单与专项工具

```bash
python3 Scripts/SpellDemos/check_skill_changes.py --plan
python3 .agents/skills/develop/scripts/dev.py exec --timeout 600 -- python3 Scripts/SpellDemos/demo_all.py --list
python3 .agents/skills/develop/scripts/dev.py exec --timeout 600 -- python3 Scripts/SpellDemos/demo_all.py --inventory
```

[通用演示](demo_all.py)与[指定能力](demo_spell.py)共用 [common.py](common.py)。按 `--help` 选择来源、目标和 `--pixel-export`，先用实际登记确认支持范围。需要对照技能登记时，以同次运行的 `inventory.json` 为输入，替换下面的示例目录。

```bash
python3 Scripts/SpellDemos/build_ability_inventory.py path/to/inventory.json
python3 Scripts/SpellDemos/build_ability_inventory.py path/to/inventory.json --entrypoints
```

表格默认写入输入文件所在目录。`--entrypoints` 还会生成同名 JSON。用 `--output` 可指定新表路径。用与导出时一致的源码定位回调，登记、来源、执行体和状态各自计数。表中有登记只能说明可以定位，实际施放与存读仍需验证。

## 维护输入

[构造输入](../../Doc/技能系统全面重构/构造输入/)、[编译输入](../../Doc/技能系统全面重构/编译验证输入/)、[合成输入](../../Doc/技能系统全面重构/合成输入/)与[补全输入](../../Doc/技能系统全面重构/补全输入/)保留脚本依赖的路径。新增固定场景时写清脚本读哪些输入、成功与失败预期、是否需要新进程。新测试优先同工具存放。
