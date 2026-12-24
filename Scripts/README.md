# 开发工具

| 用途 | 入口 |
|---|---|
| 遍历全部法术，录制词条与轨迹变化 | `python3 Scripts/SpellDemos/demo_all.py` |
| 指定一个法术或能力演示 | `python3 Scripts/SpellDemos/demo_spell.py 火球` |
| 演示工具完整参数、范围与输出说明 | [SpellDemos/README.md](SpellDemos/README.md) |
| 按技能改动选择编译、实机及存档复验 | `python3 Scripts/SpellDemos/check_skill_changes.py --plan` |
| 随包 Friflo 组件编号、事件、查询和关系回归 | `python3 Scripts/FrifloTests/verify.py` |
| 正式存档测试与测试世界 | [WorldSaveTests/README.md](WorldSaveTests/README.md) |
| 战斗结构与表面 | [结构定义](../Doc/规划/程序化战斗结构与动作.md)、[材质构建](ShaderBuild/build_surfaces.sh) |
| 着色器资源包构建 | `ShaderBuild/build.sh` |
| 法宝组合模型生成 | [artifact_compose/README.md](artifact_compose/README.md) |
| 妖兽器官资源生成 | [organ_gen/README.md](organ_gen/README.md) |
| 像素图逐像素编辑 | `pixel_text.py` |
| 角色演武与造物窗口 | [UiTests](UiTests/) |
| 模拟实验、成长诊断、宗门工坊和同档对照 | [场景与命令](Experiments/README.md) · [设计与实测](../Doc/开发指南/模拟实验.md) |
| 六世界自主调查与性能统计 | [启动](AutonomySurvey/launch.py)、[汇总](AutonomySurvey/report.py)、[观察原则](../Doc/规划/化神阶段/第1阶段-世界长跑.md) |
| Worldfall 建模 | [约定](Worldfall/建模约定.md) |

在独立环境中执行游戏验证。[实机验证](../Doc/开发指南/实机验证.md)说明准备、输出归属与回收。
