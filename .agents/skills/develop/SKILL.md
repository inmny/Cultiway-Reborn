---
name: develop
description: 在 Cultiway 中用独立 worktree 完成开发、游戏内验证、提交 PR 和环境收尾；也用于准备或恢复独立调试环境、PR 返工及合并后的工作目录回收。纯讨论和只读分析不创建环境。
---

# 独立开发与调试

一个任务使用自己的 worktree、功能分支和游戏环境。工具使用已安装的 WorldBox 和 DebugToolbox。Linux 支持完整流程。Windows 已接入副本准备、检查和回收，实机独立运行待接入。

实现前读仓库 `Prompts/ARCHITECTURE.md` 和 `Prompts/CODING.md`；UI 和复杂设计继续遵守仓库对应约定。这里只说明环境与交付流程。

只在需要本机游戏依赖或实机验证时 `setup`。本轮用过环境，就在回复前按下方流程收尾。临时脚本、原帧和测试素材优先放到所属环境的输出目录，方便统一回收。

## 进入正确的工作目录

- 已在任务所属 worktree 时继续使用它；不要每轮新建目录。
- 需要新建时，先查看现有工作目录与当前修改，选用明确的主线提交。桌面端优先使用 `list_artifacts/create_worktree`，随后显式使用返回路径；命令行可使用 Git worktree。
- 命名分支为 `codex/<任务名>`。应用创建的目录可能起初没有分支，推送前创建功能分支。
- 主工作区的其他任务改动不带入，不整体暂存或重置。用户要求搬运的改动才单独迁移。

以下命令中的 `<工具>` 是本技能目录下 `scripts/dev.py` 的绝对路径；在目标 worktree 运行。脚本可从其他位置调用，并用 `--worktree <路径>` 明确目标。

## 一次准备

首次提供本机路径；脚本记住它们，后续 worktree 可直接执行 setup：

```bash
python3 <工具> setup --game <WorldBox游戏目录> --toolbox <DebugToolbox仓库目录>
python3 <工具> doctor
dotnet build Cultiway.csproj -c Debug
```

默认运行目录为 `~/.local/state/cultiway-dev`，位于源码和玩家安装之外。`--root <目录>` 可更改位置；同一环境后续命令使用相同选项。`--name <名称>` 可在一个 worktree 内区分多个环境。

需要 Python 3.11 以上、.NET SDK、Git；PR 交付检查使用已登录的 `gh`。Linux 复制使用 GNU cp。本机图形驱动无法建立 OpenGL 上下文时，可在 setup 加 `--software-rendering`，仅对该环境使用 Mesa 软件渲染；它的结果不能作为性能验收。

setup 准备私有游戏和客户端，不启动游戏。它生成被 Git 忽略的 `.cultiway-dev.props`，为当前 worktree 设置游戏引用。不要把这些本机路径提交到仓库。

文档改动无需准备游戏。无需反复 clean 或构建客户端；setup 会复用相同工具版本。

临时截图或输入验证可以用 `python3 <工具> --name ui-check setup --temporary`。同名副本再次准备时沿用此选择，`--no-temporary` 可改回。临时副本只写自己的记录，工作树和全局默认路径由正常 `setup` 管理。

### Windows

运行目录默认在 `%LOCALAPPDATA%\cultiway-dev`。指定已安装的 Windows 游戏和 DebugToolbox 仓库即可准备副本和编译引用。

```powershell
py -3 -X utf8 .agents/skills/develop/scripts/dev.py setup --game "<WorldBox游戏目录>" --toolbox "<DebugToolbox仓库目录>"
py -3 -X utf8 .agents/skills/develop/scripts/dev.py doctor
dotnet build Cultiway.csproj -c Debug
py -3 -X utf8 .agents/skills/develop/scripts/dev.py clean
```

`doctor` 的 `runtimeIssue` 表明实机入口是否可用。Windows 的 `start`、`run` 和 `exec` 会在启动游戏或验证前检查这一状态。继续实现见[Windows 接入说明](../../../Doc/开发指南/实机验证.md#windows-接入框架)。

## 开发与验证

```bash
python3 <工具> start
python3 <工具> run <验证脚本.script> --timeout 120
python3 <工具> exec --timeout 600 -- python3 Scripts/SpellDemos/demo_all.py --list
python3 <工具> status
python3 <工具> stop
```

- 默认启动时先查游戏目录的 `Mods/ChineseName`，再查 DebugToolbox 旁的 `ChineseName`。找到声明为 `CHINESENAME` 的模组就一起复制，未安装时仍可单独调试修仙。`start` 和 `status` 返回的 `chineseName` 表示最近一次启动的修仙是否编入中文名联动。需单独验证修仙时，先 `stop` 再用 `start --no-chinese-name`，只影响这次启动。联动实测可用 `run Scripts/CompatibilityTests/verify_geographic_naming.script`，会在副本中建城并保存重读。
- 每次 start 在私有游戏内冻结当前代码、资源、本地化和依赖；启动后修改这些输入，需 stop/start 再验证。不能用旧进程验证新代码。
- `stop` 适用于保存重启和明确还要继续的排查，保留测试存档。按次记录的日志、录像原帧和测试输出在启动时自动只留当前与上一轮。跨两次以上重启的对照，在开始后续录制前导出基线片段。
- `run` 保存实际脚本和响应。`exec` 为现有验证命令注入同一个客户端、配置、临时目录和输出位置。每次成功验证后，只保留本轮最近六份命令记录。使用共用 `common.py/baseline_scenarios.py` 的入口可接入，固定目录的旧入口按具体需要迁移。
- 游戏脚本用 `Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT")` 获取当前输出目录。旧版游戏脚本写到模组 `artifacts` 的资料会在私有环境中保留到收尾，供保存重启的验证读取。测试入口若自行写入源码工作区，迁到当前输出目录再纳入这个流程。需要交付的成片、独有复现存档或完整日志，要在收尾前导出到环境之外。
- 同一环境一次只接受一条控制命令。另一个任务必须用自己的环境；桌面输入与性能测量还要单独安排。
- 命令失败或中断会标记状态不确定，不自动重发世界修改。检查已保存的错误，stop/start 后重新验证，通过后才能 finish。
- 使用 `debug` 技能中的脚本写法和调试约束，但启动和客户端选择统一走本技能，不能使用系统默认会话文件。

## 任务收尾

完成必要验证并导出用户要看的资料后，按本轮结果执行对应的命令，再报告：

| 本轮结果 | 立即做的收尾 |
| --- | --- |
| 验证做完，本轮没有交付 PR 或明确要保留的现场 | `python3 <工具> clean` |
| 仍需保存重启、排查问题，或用户明确要求保留现场 | `python3 <工具> stop`，并说明这次保留的原因 |
| PR 已正式交付 | `python3 <工具> finish --pr <完整PR地址>` |
| 改动已经直接合并并推送 | `python3 <工具> reap --merged-into codex/dev` |

`clean` 和 `finish` 先把近期验证结果、输入脚本和日志摘要放进运行根目录的 `evidence/`，再回收独立游戏、副本存档、录像原帧和临时输出。单份诊断文件在 128 KiB 以内完整保留，较大文件保留同样大小的末尾，文件名以 `.tail` 结尾。已经发布的图鉴和导出的成片在环境之外管理。

有 PR 时，先按中文 Conventional Commit 提交，核对工作分支、评审基线和最后实测快照。用已登录的 `gh` 核对交付，说明玩法影响和验证，桌面端把 PR 附加到当前聊天。PR 推送或验证失败时如实报告，只有继续排查确实需要的现场才保留。`clean` 可以结束本轮调试，代码和未提交改动继续留在 worktree。

`clean` 也适用于结束试用或放弃任务，归档时记为普通收尾。若归档后回收中断，重试原命令会继续清理剩余目录并保留已有记录。

## 返工、恢复和合并后回收

- 返工在原 worktree 再执行 setup/start，使用同一个 PR；不要创建重复任务。
- 异常退出后，status 查看已有进程。start 不另起一个重复实例；必要时 stop 后恢复。同环境的锁会随进程退出释放。
- PR 合并后执行 `reap`。直接合并并推送后执行 `reap --merged-into codex/dev`。工具会核对远端是否包含当前提交和本地是否干净，回收所属的独立游戏，并返回工作树是否可回收：

```bash
python3 <工具> reap
```

- 应用管理的 worktree 在检查通过后用应用的 `archive_worktree`。普通 Git worktree 在同一条 `reap` 命令上加 `--remove-worktree`。两种流程都保留分支和简要证据。
- 玩家安装、其他工作树及其进程、共享调试工具留在原处。强制关闭程序可能跳过收尾，下次启动会按保留数量清理旧运行。

验证范围与证据示例见[实机验证](../../../Doc/开发指南/实机验证.md)。
