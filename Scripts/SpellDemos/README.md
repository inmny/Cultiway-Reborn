# 法术、战技与构造验证

游戏脚本在[独立游戏](../../Doc/开发指南/实机验证.md)中执行。从仓库根目录运行命令。先定位具体玩法，再选择验证范围。部分 `.script` 需要填入样本、场景编号和输出路径，另一些只是同名 Python 工具使用的代码片段。

## 当前技能入口

使用独立副本执行 <code>dev.py exec -- python3 Scripts/SpellDemos/verify_skill_study.py</code>，按同一初始档检查修炼后的自主出手、无流派拒绝、单一战技入口、凝神扣费和跨档冷却。现役数值结构按 [逐部位校验](verify_pixelfx_shapes.script) 复查，实际行为对照见[技能统一](../../Doc/规划/技能统一与旧构造退役.md)。

[对练场景](action_scene.py)提供统一的读图、冻结、摆位、事件筛选与时间推进。正式学习、换装、扣费和传承测试从人物实际掌握的技能收集入口。几何和状态机制可在独立游戏中编译一次性计划，不写进技能目录、人物已学或存档。录像工具仅从当前目录选择招式，交锋可用 `--rival-lesson` 指定另一项已登记课程。

从项目根目录执行下面的命令。实机组要在已经启动的独立副本内运行，失败记录在开发副本的输出目录中。

```bash
python3 Scripts/SpellDemos/check_skill_changes.py --plan
python3 -m unittest discover -s Scripts/SpellDemos -p 'test_*.py'
python3 .agents/skills/develop/scripts/dev.py exec --timeout 600 -- python3 Scripts/SpellDemos/check_skill_changes.py runtime formation actions bounds timeline parallel resources weapons spells
```

## 入口选择

| 改动 | 脚本和输入 | 结果 |
|---|---|---|
| 四代基础术 | [目录](verify_skill_v4_catalog.script)，`__CASES__` 填样例表中的编号，如 `v4.ice_lance`，多个用逗号分隔 | 已学入口、命中或受阻、收势与画面 |
| 创法与编排 | [创法](verify_skill_v4_creation.script)、[阵形](verify_skill_v4_arrangements.script)、[装饰](verify_skill_v4_decorations.script) | 成品、节拍、付款和重新读回 |
| 施法源与材料联动 | [交锋](verify_shared_spell_interactions.script)，按需选择 `source-all`、`avatar-facing` 或 `rain-wall` | 实际出口、触点、传导、阻挡和打断 |
| 地面术 | [地块](verify_skill_v4_ground.script) | 实际有效格、地表操作和按拍结算 |
| 状态 | [周期](verify_periodic_statuses.py)、[解除](verify_status_removal.script)，用 `verify_actions.py cleanse` 运行、[画面](verify_status_motion.py) | 实际扣血、治疗、净化结果和结束 |
| 演武 | [局部世界](../UiTests/verify_duel_world.script)、[武器](../UiTests/verify_duel_weapons.script)、[来源](../UiTests/verify_duel_sources.script)、[隔离](../UiTests/verify_duel_isolation.script) | 同一回执驱动演武，关窗后世界和库存完整 |
| 构造与资源 | [按改动选项](check_skill_changes.py)、[结构定义](../../Doc/规划/程序化战斗结构与动作.md)、[构造示例](../../Doc/开发指南/构造操作.md) | 编译、接触、运行隔离和资源边界 |
| 存档 | [正式格式测试](../WorldSaveTests/README.md) | 相邻版本、局部恢复、冷启动和再次保存 |
| 结丹被动 | [派生脚本](verify_formation_area.py) 用 `--derived echo` 核对多体、预付、操练和强化次数，用 `--derived delivery` 核对九种离手点。另运行[两界派生](../UiTests/verify_formation_spaces.script) | 对比实际命中、场内取灵和留守者生命 |
| 结丹领域 | [四个世界规则场景](verify_formation_area.py) | 施术者、友方、敌方脚下逐格回执，另查圈外、净化、吸灵、收势 |
| 战技与装备 | [按用例名运行](verify_actions.py)，例如 `thrust miss drop hammer-miss charge-wall skyfall repulse-swap` | 真实持物、伤害、离地、武器归还和换装中断 |
| 法宝 | [受击和共鸣](verify_artifact_hit_cast_passives.py)、[器灵](verify_artifact_spirit_growth.py) | 扣血位置、同源付款、真实阵亡与复苏 |
| 碰撞数值 | [双向扫掠](verify_pair_sweep.script)、[变径扫掠](verify_sweep_math.script)、[空间索引](verify_spatial_index.script) | 与逐段数值参考或直接空间查询比对 |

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

## 法术画面目录

在独立环境已启动的工作树中运行。先由游戏导出同一场地的空中和地面画层，再把返回的 `folder` 目录传给整理脚本。需要 Pillow 和中文字体，其他系统用 `--font` 指定字体文件。需要保留结果时把 `--output` 指向游戏环境以外的目录。

```bash
python3 .agents/skills/develop/scripts/dev.py run Scripts/SpellDemos/review_spell_ink.script --timeout 600
python3 Scripts/SpellDemos/review_spell_ink.py "$folder" --output "$HOME/Videos/Cultiway-法术目录"
```

[导出脚本](review_spell_ink.script)默认逐一开演武场，在准备、出手、接触和收势期间每术最多取二十帧。需要筛选时复制脚本，填写 `select`。任务类的六种场地术需要地块、人物或炉次，另跑 [阵务实机检查](../UiTests/verify_spell_ink_fields.script)。[整理脚本](review_spell_ink.py)按时间排出代表帧，浅色点标记人物脚下，表格记录遮挡、空画面、过大过小、接触后缺少反馈和绘制量。重复接触和短暂遮挡可能是设计需要。采样笔数只统计组合画笔，不含原画稿与模型。

[双场压测](../UiTests/verify_spell_ink.script)使用同一份齐发配方，检查暂停与加速、并行与串行笔画、结算结果和关场回收。[目录验证](../UiTests/verify_spell_ink_catalog.script)另行比较启用与关闭组合画笔时的实际事件。[飞行存档](../UiTests/verify_battle_flights.script)覆盖跨门、远端和阵位的离手恢复。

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

## 四代创法跨进程复验

用开发副本的 exec 入口运行 `python3 Scripts/SpellDemos/verify_creation.py prepare <空目录>`，在新进程运行 `python3 Scripts/SpellDemos/verify_creation.py restart <同一目录>`。目录放在游戏输出清理范围外。两次核对成品、待办、魔网记录、重新施放与换图清理。自然修炼触发另用领悟测试。

## 维护输入

固定样本保留原始出处和作用。当前战技后招输入见 [knight-spell-follows.json](fixtures/knight-spell-follows.json)。其他创法回归从当前人物的真实知识生成候选。新加入的实机片段应有运行入口，明确指定场景、世界和输出目录。不要在测试里复刻生产公式或加入专供旧输入使用的登记入口。
