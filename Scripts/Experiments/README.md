# 运行模拟实验

[设计、指标和实测记录](../../Doc/开发指南/模拟实验.md) · [准备独立游戏](../../Doc/开发指南/实机验证.md)

以下命令从仓库根目录执行。单场、流程检查和测量使用当前工作树的独立游戏。先用 `develop` 的 `setup`、`doctor`、`start` 准备好一份，运行时会验证游戏进程、存档目录和源码快照。单场实验会换图，结束后停在实验地图。要继续测别的场景可复用进程。改了游戏源码或运行报错后按 `develop` 的流程重启。完成后把需要的样本留在外部输出目录，再运行 `clean`。

## 诸天万法

[诸天万法第三至十二卷](folio/README.md)含逐门规划检查、正式领悟、实物交互、主图与洞天、人口收放、线程对照、存读和实机影片。

## 万法同修

[玩法与门槛](../../Doc/系统/修炼/境界与成长.md#万法同修)使用同一份人物记录。实验共享已有场地和角色入口。按下表选择所需项，在独立运行环境中执行。每次都给新的输出目录。录像输出是游戏原帧，界面输出是原图，下面命令示例沿用本机默认独立环境。

```sh
python3 Scripts/Experiments/omens/verify.py ways_worlds /tmp/cw-ways-worlds
python3 Scripts/Experiments/omens/verify.py ways_custody /tmp/cw-ways-custody
python3 Scripts/Experiments/omens/verify.py ways_four /tmp/cw-ways-four
python3 Scripts/Experiments/omens/verify.py ways_journal /tmp/cw-ways-journal
```

| 项目 | 预置和采样 | 要核对的结果 |
|---|---|---|
| `ways_power`、`ways_balance` | 预置境界、法杖与等长工课 | 同阶法术在高阶兼修者手中也按本门付款，封存力量不变。强运受伤，分时者无伤，读回后须再练才痊愈 |
| `ways_gates`、`ways_books` | 指定师徒见面、喂养和灵根，实际练两本书 | 同师三讲，承血扣稳定度。书画与丹琴各在七百二十日内分工，卸篇停止 |
| `ways_wallet` | 已有书画相辅，四人用同术，最后一人卸掉辅篇 | 灵气五份不能施放，九份仅付六份，十三份合招付十二份，卸下旁篇恢复六份 |
| `ways_weave`、`ways_guard`、`ways_armed` | 固定对手、选择术和落点，补给起手资源 | 缺料退回原法，受击实扣护劲，连失退相。护劲已满不再收费，持械连击只记一次，未持仙道主篇也能自悟立卷 |
| `ways_twins`、`ways_winds` | 前者预置九转并测裂丹，后者沿用原渡劫场地及补给 | 直接授予不送次婴。风按轮、雷逐次扣款，渡劫由原系统决定成败 |
| `ways_line`、`ways_journal`、`ways_spirit` | 三代人物预置同一门功法，各自闯关。人物志调用实际按钮 | 实体原卷入阁。读书不补亲证，弟子再试改订。开山即存和两次读回无增发。换主、访师、解除控制后只读。核对四路承压与次婴心神显示 |
| `ways_years` | 四名长生的两路初学者，两人有求道者特质。自主运行三十六年，每十二年存读一次 | 对照本人每次读档前后的境界和完整记录，逐年记录交替、亲证和著书。没有保证会有人著书 |
| `ways_life`、`ways_days` | 城、练武场、四人两路初境、分时与武器。后者跟拍一名带求道者特质的居民，五倍速取样 | 不指定工作或升境。看每个人的有效月数、交替和相辅。世界随机，经历、时长和能否顺利相辅都有变化 |
| `ways_four`、`ways_leaves`、`ways_plate` | 镜头固定，四路择主、撤挂辅篇、两名修士交替及冲关；每秒二十帧 | 主次变化不复制境界或余额。撤挂不抬高成色。强运会受伤，调息能恢复。破境后按固定步跳过二十四秒 |
| `ways_duel`、`ways_soul` | 前者记录八次出手及逐帧流水。后者预置金丹初成、妖丹、原术和双路练习，补足冲关资源，间隔调息并触发受击 | 八次出手按本场时钟录制。双丹沿真实三六九转续印，经历失败、分神、还手、合婴，收回不重复。以返回的帧号和本地时钟为准 |
| `ways_worlds`、`ways_flight` | 两座天然洞天有四倍速和停钟，已走完的时钟步按预定份额给泉水。另一场在火球离手后存档 | 切镜、跨界、返程和读档不改剩余课期，空闲世界不代练。飞行中换主和读档后不重复付款或领奖 |
| `ways_custody`、`ways_legacy` | 带伤实人入册七百二十日，统计人口分一、十、一千段。后者另加 `--sample` 指向没有同修记录的旧版存档目录 | 个人记录完整，复员后继续练习。百万、亿级是统计人口，仅验证名额与分工。旧人只按实际境界选主 |
| `ways_threads`、`arts_threads`、`ways_pressure` | 一、四、八线程比较已冻结的取舍、压力和笔画。另有二百四十名实际人物在场 | 同输入逐项一致。密集场景中近景和短时效果各有限额，读档不重播，个人修行不会按画面额度截断 |

## 从一次生产开始

下面的目录名用于示例。每次选择新的输出目录，工具会拒绝覆盖。输入为已有世界目录时，目录里须有 `map.wbox`，运行时使用副本。

```sh
python3 Scripts/Experiments/run.py Scripts/Experiments/scenarios/workshop.json /tmp/cw-forge
python3 Scripts/Experiments/catalog.py /tmp/cw-forge --origin execute --min members=2
python3 Scripts/Experiments/run.py Scripts/Experiments/scenarios/reload.json /tmp/cw-read --save /tmp/cw-forge/sample-0
```

要检验冷启动，在筛选与读回之间停止并重新启动独立游戏。第一场通过真实命令申请建宗、炼丹、炼器，第二场检验读回后的成员数量和重复建宗。若想验证自主行为，换用 `community.json`，看 `job.*`、`start.*`、`step.*`、`made.*`、`output.*` 和 `blocked.*` 的差别。

|场景|校验内容|
|---|---|
|[宗门工坊](scenarios/workshop.json)|弟子不能立宗，师父立宗。每份成品都要按自己的编号经过工序和完成，原料消耗，接收方持有实物|
|[存档读回](scenarios/reload.json)|成员至少两人持续两个模拟秒，观察中没有新的建宗回执|
|[自主村落](scenarios/community.json)|预备师徒、城镇、各五名具备境界的丹器候选人及原料，等待自主建宗和两类成品|
|[材料与方术](scenarios/materials.json)|同一人依次加工矿材、发现丹方、制符|
|[煞风劫](scenarios/tribulation.json)|从元婴九重开始，观察到化神、死亡或到期。每 30 个模拟秒保存并轮换，保留最后两份|
|[修炼](scenarios/cultivation.json) 与 [对照组](scenarios/groups.json)|从一个已有世界运行固定长度的六组对照|

## 分组、开销与回归

`compare.py` 独立准备并回收临时通道。首次使用先完成本机 `develop` 默认环境配置。命令中的 `/path/to/world` 为同一份输入，`--software` 使用软件渲染。对比性能时固定并行数、游戏速度和渲染方式。`benchmark.py` 使用已经启动的独立游戏，在空闲机器上单独运行。

```sh
python3 Scripts/Experiments/compare.py Scripts/Experiments/scenarios/cultivation.json Scripts/Experiments/scenarios/groups.json /path/to/world /tmp/cw-groups --jobs 2 --software --seeds 82417 91657
python3 Scripts/Experiments/benchmark.py /path/to/world /tmp/cw-times.json
python3 .agents/skills/develop/scripts/dev.py run Scripts/Experiments/verify_session.script --timeout 120
python3 .agents/skills/develop/scripts/dev.py run Scripts/Experiments/verify_window.script --timeout 120
python3 .agents/skills/develop/scripts/dev.py run Scripts/Experiments/verify_rates.script --timeout 170
```

`summary.json` 先看 `complete` 和 `sameInput`。核对地图摘要、源码资源快照、初始世界秒、日长、速度和首份普查，再看各组 `<组名>-<种子>/result.json`。同一随机种子也会受到帧切分、对象调度和随机源的影响。组内 `time` 表示达到观察时限。有目标的单场到期会保留数据并返回非零退出码。并行跑批把到期作为一种观察结果，执行异常和输入不一致会使整批失败。

## 新建实验

- `mode` 可选 `natural` 自然观察、`accelerated` 干预、`prepared` 预备场景、`execute` 主动请求。前两种禁用人物、地块及准备命令，只有最后一种接受 `execute` 数组。`natural` 禁用倍率。由人工样本开始时检查 `source.origin` 和 `source.history`。
- 输入二选一，指定 `template` 生成标准大小的地图，或用 `--save` 给存档。`seed` 默认 82417。`speed` 支持 `slow_mo`、`x1`、`x2`、`x3`、`x4`、`x5`、`x10`、`x15`、`x20`、`x40`、`max`，最后一种在 40 倍档上解除渲染限帧。默认沿用游戏调度设置。`"fixedStep":true` 以 0.02 秒固定步推进，`"largeStep":true` 使用协作调度的原版大步。两者互斥。结果中的 `scheduler`、`largeStep` 是实际设置，脚本退出时恢复。`seconds`、`sample`、`every` 用模拟秒，`timeout` 用现实秒。`save` 在结束时额外保存，`keep` 默认 3，允许 1 到 50。`detail` 取 0、1、2，`focus` 可指定本场别名或存档人物编号。
- `tiles` 以 `area` 给出含两端的矩形 `[x1,y1,x2,y2]`，支持 `clean`、`dirty`、`grass`、`fire`。`people` 可给 `name`、`count`、`species`、坐标、`city`、`traits`、八项 `root` 权重、`realm`、`minor`、`full`、`book`、`spells`。多人别名从 1 开始追加编号。城市可填 `new`、`existing` 或已创建的人物名。
- `prepare` 与 `execute` 共用 [场景操作](../../Source/Content/Testing/ExperimentScene.cs)。每条给 `actor` 和 `action`，可用 `expect:false` 表达预期拒绝。已有 `stock`、`process`、`discover`、`alchemy`、`refine`、`talisman`、`recruit`、`found`、`join`、`advance` 和 `spell`。材料批号仅在本次构造中有效。
- `rates` 每项指定 `kind` 和 `value`，作用范围见[倍率表](../../Doc/开发指南/模拟实验.md#倍率与作用范围)。`goal` 使用一个条件树。所有目标在完整模拟步后判断。`event` 数事件，`min`、`max` 查普查值，`absent` 查从开始至指定秒数一直未出现，`sequence` 允许中间有别的事件。`same` 取 `item`、`actor` 或 `world`，默认同一人。`actor` 只筛选事件、缺席或序列。`value` 默认 1。`seconds` 要求持续成立。`all` 和 `any` 可以嵌套。

例如，已有至少一宗，并有同一件丹药经过炼制和服用才停下。

```json
{
  "mode": "natural",
  "seconds": 2160,
  "sample": 10,
  "goal": {"all": [
    {"min": "sects", "value": 1},
    {"sequence": ["made.alchemy", "elixir.consumed"], "same": "item"}
  ]}
}
```

`result.json` 保存输入来源、计划、准备动作、稳定编号、基线提交 `version` 及游戏实际运行的源码资源摘要 `snapshot`。`run.goal` 给出每个子条件开始满足的时间、命中数和最终结果。`run.samples` 是离散普查，`run.counters` 是全程累计，`run.recent` 是详细模式下有上限的事件记录。`sample-N/sample.json` 存放样本索引，旁边是游戏完整存档。摘要校验覆盖 `map.wbox`。天机阁保存的手动样本也可用 `catalog.py --origin manual` 查找。


## 计时与地图场回归

[双场开销](benchmark_diffusion.script)在独立游戏暂停时运行。分别测量自动选择与后台 CPU，报告实际设备、发起和轮询发布耗时、等待帧数。

在独立游戏已载入世界后，用 `dev.py run` 分别运行 [verify_clock.script](verify_clock.script) 与 [verify_diffusion.script](verify_diffusion.script)。前者切换十档速度和两种日长，核对暂停与实际跨月。后者检查后台计算、在途支出、读档、换图、边缘和小图。用 `spread.gpu`、`spread.cpu` 判断实际执行设备，按已交回的层数平均 `spread.latency`，单位为旧档扩散量（10.24 表示一轮）。另按 spread.passes 与 spread.due 核对实际发布的累计轮数和日历需求。`spread.clamped` 汇总合并时截断的绝对量。`resident.gained` 含各类居民吐纳，`resident.clean` 只含居民净灵。`vein.covered` 逐月累计当期实际获供地格数。

## 同档验证人物自主决策

[自主决策入口](autonomy.py)复用当前目录的 `run.py`。先在独立游戏准备一次村庄，之后 `observe` 都使用同一个 `sample-0`。`verify` 会重载副本，主动改变师徒关系和物品持有者，独立于长跑。它检查采药工作绑定、到期合并、读档、长期意愿、筹备、撤单、材料交接、分级和批次计算。

```bash
python3 Scripts/Experiments/autonomy.py prepare /tmp/ai-initial
python3 Scripts/Experiments/autonomy.py observe /tmp/ai-initial/sample-0 /tmp/ai-before
```

切换要测的源码并重启私有游戏。开发工具在代码变化时拒绝使用旧快照。在两个版本上都使用同一套脚本，较早的提交缺少 `autonomy.py` 时可将它复制到对应工作树的 `Scripts/Experiments/`。完成比较后回收副本和无须保留的输出。

```bash
python3 Scripts/Experiments/autonomy.py verify /tmp/ai-initial/sample-0
python3 Scripts/Experiments/autonomy.py observe /tmp/ai-initial/sample-0 /tmp/ai-after
python3 Scripts/Experiments/autonomy.py compare /tmp/ai-before /tmp/ai-after
```

指定开发副本时将 `--name 名称` 放在子命令前。`observe` 默认 21,600 世界秒，使用 `--seconds` 和 `--seed` 调整。日长为六秒时十个游戏年共跨 120 个月。两组都从具备前提的人工存档开始，观察期无强制工作。比较会拒绝初档、首轮普查、执行参数、观察时长不匹配的结果。首个有宗门的普查给出时间上界，误差在采样间隔加一步内。`job` 是派出工作，`made` 是完成工序，`output` 才是交付数量。记录 `ai.blocked` 时尚未派工，不能与 `blocked` 的开工失败直接相加。`ai.group`、`ai.deferred` 计换工时的决策次数，同一个人可以被计多次。

### 成长和成品使用

```bash
python3 Scripts/Experiments/autonomy.py growth /tmp/ai-initial/sample-0
python3 Scripts/Experiments/autonomy.py observe /tmp/ai-initial/sample-0 /tmp/ai-growth --seconds 21600 --seed 82417
python3 Scripts/Experiments/autonomy.py compare /tmp/ai-before /tmp/ai-growth
```

[growth 的独立验收](verify_growth.script)从居民中寻找零级、精神力为零的成年法师。两次载入同档，各执行 24 世界秒冥想，比较净增量，允许 5% 的采样误差。再检查同城预留、离城撤单、失败保留药丸和成功消耗。使用带有丹师、对应原料和零级法师的 `community` 样本。该验收主动指定任务，与自然观察分开执行。

诊断模式的 `result.json` 包含 `outcomes`。其中 `growth` 以人物为键，`products` 的 `Number` 是本次实验的完工序号。`Created`、`Received`、`Used` 按开场后的游戏日记录，负数代表未观察到该事件。`Recipient` 是首位个人持有人，可能是制作者本人。`State` 只表示期末归属。`Active`、`Passive`、`Stats` 分别记录主动使用、响应事件和属性贡献，同一件可以落在多列。纸张在首发消费时记使用，举起又收回不计。

`compare` 把新的 `magic.adult` 和 `magic.child` 普查项作为旧报告的可选字段。旧档没有成品明细时，只比较两边都能观察的总量。满一年使用率只取完工后至少又观察了 360 日的丹药。成年魔法师人年按相邻普查之间的时长乘前一次成年人数估计。`magic.seconds` 包括幼年启蒙，分龄时使用 `magic.adult.seconds` 和 `magic.child.seconds`。长期运行中帧间隔按末段窗口统计，样本量见 `frameWindow`。

## 人口、关系与自主交锋

在已启动的独立环境上使用 `prepare` 得到的 `sample-0`。`population` 构造有空屋的密集城镇，在副本检查重复移交、真实出生、读回、成年补员、两批人缺粮和撤城。`bonds` 取样本里的师父与弟子，授业、保存原书、读回、换任并检查启灵妖兽的契约、护主和供养。脚本只在临时副本中改变出生年、住房、存粮和到期时间。命令中的 `continuity` 换成正在运行的环境名。

```sh
python3 Scripts/Experiments/autonomy.py --name continuity population /tmp/ai-initial/sample-0
python3 Scripts/Experiments/autonomy.py --name continuity million /tmp/ai-initial/sample-0
python3 Scripts/Experiments/autonomy.py --name continuity bonds /tmp/ai-initial/sample-0
python3 .agents/skills/develop/scripts/dev.py --name continuity exec --timeout 240 -- python3 Scripts/ActorActionTests/record_actor_actions.py live-combos --weapon spear --opponents 100
python3 .agents/skills/develop/scripts/dev.py --name continuity exec --timeout 180 -- python3 Scripts/ActorActionTests/record_actor_actions.py autonomous-mixed
```

`live-combos` 的 `--opponents` 支持 1、10、100。十人场让同一人连续面对两种站位，百人场一次性放出所有敌人。`--weapon` 可选 `spear`、`sword`、`shield`、`axe`、`hammer`、`bow`。录像目录里的 `live-combo-*.json` 记录双方出手、主人公的动作与位置、敌人血量和离场时刻。按 `record.json` 中的 `Source` 过滤主角，`KnightIntent` 表示收招预选，`KnightLink` 表示获准发动的接续，`KnightOpening` 给出真实战果。另见[结果和口径](../../Doc/规划/化神阶段/人物自主决策.md#自主交锋验收)。

人口回归使用同一份 `prepare` 产生的 `sample-0`，每条命令独立加载其副本。例如 `python3 Scripts/Experiments/autonomy.py districts /保存位置/sample-0`。

|子命令|布置与检查|
|---|---|
|`members`|从旧档预留一千个原版编号，抽取中间一人，检查重复读取、统计重算、受力时的决策档位和点选交割。|
|`resident_index`|用一亿居民查询最后一个编号和当前路人的名字，核对前二十名、实体数与激活对象。|
|`resident_archive`|在一亿人中保存 1,024 份独立的 ActorData，逐人核对身份、金钱和自定义字段。|
|`resident_worlds`|创建两个小世界并主动从同一户各移交三人，预设住房和仓库，沿正式迁居入口验证编号、主城和撤销后的流民计数。|
|`identity`|在[满员村庄](population_town.script)挑一名普通人，释放实体，存读并核对原编号、姓名、性别、年龄、气运组件、自定义字段和名额|
|`prodigy`|找出双亲的特殊出生序号，用原版分娩和重载检查双亲、灵根、入道与出生计数|
|`households`|有成年师长且少于 180 名居民的最大候选城，装入 4,500 名住户，对照零净灵和充足净灵。核对生死总账、入道人数和实际出现的修士|
|`districts`|从 500 批分别放大为百万、千万、亿人。额外一档从亿人中划出 49,400 个身份。比较串并行计划、十二次月结、同月幂等、地图存读和跳过数|
|`streets`|有住房和开放街道的村庄。预置工作月和 24,000 名居民，验收重排、同门错峰、通勤、重复命中和带伤交接。|
|`visits`|与 `streets` 同一村庄。暂停时交接 17 人，确认临时名额上限、出生统计、受伤和收藏保护、存读与换图释放。实际鼠标和跟拍需另做[实机对照](../../Doc/规划/化神阶段/观察与返家.md)。|

`population` 和 `million` 共同使用 [出生样本](population_sample.script)。`million` 将实机出生的分组按测试用途放大到一百万，预置房位、年龄和一年余粮。输出 `yearMs` 仅限群体的十二个月结算，`saveMs` 为整份地图保存时间。村务管理截图在副本截图目录的 `million-village.png`。战斗命令使用 `autonomous-storm` 可让两名金丹人物分别补学火龙卷和滚石后自主交战。百人场的 `audits` 每约四分之一世界秒记录存活、敌意、职业、目标和行动约束。


### 人物数据与查询联验

在本工作树已准备且停止的独立游戏中运行。输入为 `autonomy.py prepare` 的原始村庄，需包含元婴和金丹样本。`--stress` 增加一年的真实时钟推进及三种查询负载。使用 `--name` 选择同工作树下的指定副本。

```bash
python3 Scripts/Experiments/verify_people.py /保存位置/sample-0 --stress
```

[联验脚本](verify_people.py)仅在本次编译时放入[酿酒测试结构](people/BrewingMastery.test)，退出时检查内容并移除。所有存读在临时副本进行。`qualitytest` 故意装入未知组件验证跳过一条的情况。`owner` 和 `restore` 之间重启游戏，检查收起的两把飞剑、师徒关系和技能容器冷却。`metrics` 使用一亿登记居民、二十万名修士与酿酒样例，`high` 追加一万份金丹与百份元神，`check_edge` 检查零值、缺失、取消与个人标识，`check_map` 验证地图正反选，`names` 完整核对姓名片段。`year` 和 `frames` 的帧间隔来自 `Game.NextFrame()`，进程工作集与托管堆分别采样。真实环境和结果见[统一人物数据与查询](../../Doc/规划/化神阶段/统一人物数据与查询.md)。

### 逐人资料、交接和独立结果

在已经 `setup` 并停止的开发副本中运行[人物交接实验](verify_lives.py)。输入沿用自主决策实验村庄，`sample.json` 要包含丹师和原版编号。输出目录使用独立空目录。`--launch` 只在该次启动放入酿酒样例，结束后停止副本并删除样例源码。省略时需已运行带同一测试结构的副本。

```bash
python3 Scripts/Experiments/verify_lives.py 原档 输出目录 dependencies qualitytest pages links worlds streets complex --launch
python3 Scripts/Experiments/verify_lives.py 原档 输出目录 resume repeat course --launch
python3 Scripts/Experiments/verify_lives.py 原档 输出目录 individual integrity year --count 100000000 --events 5 --save --launch
python3 Scripts/Experiments/verify_lives.py 原档 输出目录 individual --count 100000000 --events 100 --save --launch
```

- `complex` 从名册接回一位掌门，创建真实师承、家属、契约、借剑和装备。`resume` 读取同目录的 `complex-world`，`repeat` 在暂停时每帧交接一次。`course` 预置两段剩余药效，沿实际投料、制药步骤和到期唤醒检查同一半成品与入库。
- `pages` 检查组件增删、旧快照、个人财富和跨页。`links` 检查关系、技艺、经历交集和活动接管。`worlds` 验证两座小世界和流民，`streets` 用真实街区脚点检查受伤、死亡和记录。`qualitytest` 故意注入一项未登记内容，要求报告后保留原值。
- `individual` 可取 100 万、1000 万、一亿人和 1、5、20、50、100 场事件。每十万人独立洗牌，两两建立好友。每人有互不相同的财富、独立写入的技艺等级和每次事件的个人结果。结果为 0 至 255 的随机整数，允许同值。参与者编号贯穿世界，统计与查询读取同一批具体成员。名册和数据由试验预置，只有运行部分按正常游戏时钟推进。
- `--save` 额外测试写入和同进程重新加载。`integrity` 需要前一项已生成大档，会在单独目录验证坏块和并发改值。`year` 从最近保存的 `districts` 推进一年。大档需要给临时页、原档、新档和重新载入的页同时留出空间。计时含设备差异。`times` 按财富、好友编号、首场结果、技艺排序，早期三列基线缺少技艺。`peak` 只采集一般速度观测窗，`bytes` 为回收后托管堆增量，存在前场回收干扰。

复查大档的条件排行与整年推进可在同一份 `individual --save` 输出目录再次运行 `ranking year --launch`。`ranking` 需包含技艺列的新版样本。`complex` 使用独立的 `complex-world`，`pages` 和 `individual` 会重写本次实验目录内的 `districts`，重跑不同规模时使用不同目录保留基线。百亿项结果的实验请留足磁盘空间，实测单份地图约 11 GB，每个同时存活的世界还需要约 10 GB 临时页。输入快照保持只读。

`journal` 在 `complex` 之后读取同一位掌门，从配偶的关系页检查离场人物，再查看本人的守城经历。截图由 DebugToolbox 写入本次开发副本。`repeat` 只在暂停时验证一千轮交接，另用 `course` 验证计时。`year` 采用原版世界日长和 40 倍，每月同步查技艺前十，记录超过 300 毫秒的帧。

## 村庄与路网联验

在已启动的独立游戏中运行[村务试场](settlement.py)。先用新目录生成双村，再从同一个世界分别验证。重复检查单项时省略 `prepare`。`population` 需要 `districts` 留下的最后一份存档。可用 `--name` 指定开发副本。

```bash
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" prepare inventory state roads boundaries hives interface resident_worlds resident_index districts population
```

- `inventory` 验证篝火和仓库分批交接、读档和余货守恒。`hives` 预置工人位置和蜜蜂携粉到场，调用原版归巢、采收和交货行为，检查缺料、半程读档、满仓和重复采收。
- `state` 验证政策、文化、农田合并、矿物来源和护城河回填。`roads` 指定绕行边界，对照串行与 1、4、8 个工作线程读取同一张路网，再查换图、读档和毁路。
- `boundaries` 预置失车和停靠点失配，检查实际调度、车站归属、用书绑定和活鼠门槛。`interface` 检查游戏内按钮引用和提示文本。两项不衡量随机灭村概率或画面布局。
- `resident_worlds`、`resident_index`、`districts` 共用现有人口实验。`population` 用小村、一亿登记人口和原村依次核对主动建巢上限。大人口通过城册构造，按活动份额与后台人口分别核算。

### 初生修法和流民安置

沿用上面的双村试场。先运行第一行，重启独立副本后直接运行第二行，检查临时登记的身体定义能否从存档重建。

```bash
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" lineage admission relief callbacks
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" reopen
```

- `lineage` 遍历已登记初生修法的全部物种，逐一创建、核对职责并读档。另用双亲产子和骑士换身检查血脉与主路。`reopen` 复核活动真身、双亲、换身和四路同修。
- `admission` 预置外部独占资格，测试正式入门、军训、授境、同步、传承和无城冥想。结课条件通过脚本预置，师授扣费与契兽承血另用 `ways_gates` 走满三讲。独占判据只在测试期间临时设置并恢复，未模拟药瓶或药物消化。
- `relief` 预置两队七人和五个空床，检查本月一次结算、余下两人读档和次月入住。`callbacks` 检查旧会面结束时保留新约、藏影无记录回调时隐没和清理。

### 外物魔药

密会命名检查沿用双村试场。已有 `prepare` 起档后运行 `circles`，预置六途径各两名主持人，检查重名避让、名录搜索、换任、改制、旧会补名及两次重读。保留同一目录，重启时切换是否加载「中文名」并再次执行 `circles`。它会先按 `circle-sample.json` 读回前次存档并逐会核对正式会名，再检查新创组织的名字。结果中 `plugin` 表示本轮是否启用命名联动，`reopened` 表示是否读过上一轮的会名。

整合后的长期试场沿用下方双村入口。在新的目录执行 `prepare century`。只在开始时预置六名高序列人物、六名新人和一场生命仪式，之后使用游戏四十倍速和每个游戏日 0.1 秒的设置推进。第 0、1、10、25、50、75、100 年暂停、保存并从原版入口读回。每段核对原件总量和唯一编号、个人进度、组织成员、贡献、主持人、名册反查和日期。中途记录写入 `century.jsonl`，最终结果写入 `century.json`。这是加速日历下的连续演化，不能据此推断默认日长的自然登神率。

交付复验用同一目录依次执行下列命令。分段处停止并重新启动独立游戏，保留试场目录。首次创建试场后，复验已有试场可省略 `prepare`。

```bash
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" prepare hives lineage admission callbacks relief
# 重启后
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" reopen inventory state roads boundaries brewing shipping ports search birthright local pantheon grimoire court orders resonance reading conclave parish districts crowd population
# 再次重启后
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" revisit recovery custody communion grimoire century
```

`grimoire` 将验证命中的目标战力设为与施术者相同，保留阵营、支付和正式伤害逻辑。额外以免疫目标核对猫步无效时不扣血、不扣灵性、不进冷却。每步只记录已确认的结果。它和指定仪式目标的 `pantheon` 都是条件试验，不能作为自然发生的次数统计。

组织与登神联测在同一独立游戏环境中使用同一目录。新目录先运行 `prepare`。运行 `conclave parish pantheon succession relics districts crowd population` 后，重启开发副本，再运行 `communion`。

- `conclave` 预置入门、消化及生命考验前 998 份进度。在组织卷册交付一件实物，通过出生登记送入末次见证。另一家行会以五项真实回执完成议案，核对存读、止戈、教会领用和重复结案。现场截图写入副本输出目录。
- `communion` 重读上组存档，核对行会授予的资格、两名教友分入两座暂停洞天、异地拒领、返乡领用、换身、最终神陨和切档。
- `parish` 对比 512 项组织候选的串行与并行排序，让密会主持人归册 720 天，复员离任后重读验证。亿人口的 `crowd` 另预置一位创教者，240 名入门者都登记在同一教会，检查成员和锚点数量。

同一目录先运行 `prepare`。检查六途径的近景时，以下试场只在开发副本内设置人物和时间。

- `aspects` 预置六人站位、主材、消化、容纳和仪式进度，按序列九至零逐阶取景。检查主形、原件状态、并行绘制与读档。每帧推进本场 0.04 秒。
- `glory` 和 `seals` 读取最近的 `aspects` 存档。`glory` 设置伤员、对手、灵性与冷却，先验证受阻，再让六项权柄实际出手并收势。`seals` 让三人死亡，由配对者拾取原件并完成合相，读档后复查三对主副印及人物志画层。三组帧图的目录在各自结果的 `dir` 中，清理副本前导出。
- `visitors` 让两名访客进入不同洞天。轮换镜头并暂停当地时钟，重读、离开、换档后检查画面。
- `districts density` 在亿人口试场另放 120 名半神，检查近景限额、隐匿、拉远和拉回后的实际绘制人数，再让原版寻路接手，核对移动中的脚点与拖尾。配合 `crowd population` 核对分线程结果与切档。

使用独立副本和同一试场目录，先运行 `prepare hives`，再按需选择下列各组。最后一组读取前面生成的真实存档，先重启独立副本再执行。

```bash
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" brewing pantheon orders relics succession flight
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" shipping ports search birthright
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" passage local suspension resident_worlds districts crowd
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" recovery custody
```

第五阶段用下列命令复核。第一组沿用双村试场，最后一行在重启同一独立游戏后执行。

```bash
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" pantheon grimoire court resonance orders reading witness
python3 Scripts/Experiments/settlement.py "$DEV_WORKDIR/villages" revisit
```

- `grimoire` 读取已登神的六人存档，为每一招预置对象、血量、敌友与灵性。核对主动施放、冷却拒绝、一次付款、原式、融会词条和实际回执。六十招一起收势，由同一画笔工作池逐笔对照串行结果。
- `court` 让持有者入洞天，轮换有绘制节点和无节点的场地。每次先尝试另一场同号对象，再检查本场资格、扣款与拒绝。
- `resonance` 预置蛇毒未消化和满消化两种状态，并切换远景。检查灵性、持续效果与读档。`revisit` 用重启后的游戏再次核对目标和六途径名册。
- `reading` 打开人物志的原有能力页，核对消化前后的说明。`witness` 预置六个场景，每 0.04 游戏秒采一帧，用正式施放入口和相同原版缩放记录画面。原帧在开发副本输出目录。
- `brewing` 读取蜂农实际交货后的村庄，预置灵性资质、井、种植地、谷物、草药和主材。检查争料、催生、收割扮演、缺料、留瓶读档、服药和救治。
- `pantheon` 用赐药预置六途径，逐次设置消化与仪式目标。锁定、登神、上限、教会、属性和六十项能力登记用正式入口。`orders` 检查灾祸之城的预览、实际命中与一次扣款，敌对关系由试场提供。
- `relics` 与 `succession` 直接调用交割、死亡掉落和继承入口，验证编号守恒、野兽吞噬、密会、夺权及血脉复活。`flight` 检查升降、落点和骑乘载客互斥。
- `shipping` 准备两城、三瓶同阶药和马车。核对背包和原货位退料、拒绝异地交仓、途中读档后缺货不重发、到站交割、原城撤回和毁车落物。马车位移和到站由脚本触发。
- `ports` 将两村设为同国，预置铁路货运限额、车站、货车、海湾和港口。用真实车头和商船核对铁路预订、列车停站、跳过死亡计数的报废、商船选港和停靠交易。脚本设置行程和位置，不计全程寻路时间。
- `search` 固定寻物人和落点，模拟同格原件被抢、后来者接手、原件满一年漂移和十年活化。推进到指定日期检查，读档确认已交出主材的生物不会再领。
- `birthright` 预置双亲的序列和可传余份，调用原版出生和城册配对，后者预置生育机会。检查两条路径的血脉、亲本扣份、城册存读与子代复员。出生次数用于等到一次传承成功，不能用来估计传承概率。
- `custody` 在重启后读取 `shipping`、`birthright` 和 `search` 留下的途中、家谱与活化存档，并回到初始双村核对旧物是否清空。
- `passage` 让两名访客进入两个洞天，暂停一界、推进另一界并存读。脚本触发遗迹采获，检查归属、跨界拒绝交仓和回城后一次交仓。`local` 在实际洞天中放置独立战场的试验身体，检查异界拒收、落雷、范围伤害和原格遗物。
- `suspension` 封存一人七百二十日后复员。`crowd` 读取 `districts` 最后一亿人口档，加入二百四十名非凡者，用一、四、八路计算相同家庭输入，比较每一行并复验存读。
- `recovery` 重启后依次读取洞天、药剂师与六神档。安装 GodTools 后可用[天榜兼容实验](../CompatibilityTests/verify_godtools_rankings.script)核对分类与原件总量。

## 人口生态验收

先用当前工作树的独立游戏启动。功能检查复制已有的村庄样本，临时布置有明确年龄和亲缘的居民。自然调查直接开新地图，在四处调用玩家放人入口，每处 16 人，随后由游戏运行。输出目录每次新建。每个并行游戏需要自己的 `--name` 和输出目录。

```bash
python3 Scripts/Experiments/ecology.py /tmp/eco-checks.json --sample /tmp/community/sample-0
python3 Scripts/Experiments/ecology.py /tmp/eco-continent --years 6 --wall 420
python3 Scripts/Experiments/ecology.py /tmp/eco-islands --name delta --template islands --people mixed --seed 48163 --day 0.1 --years 350 --wall 350
python3 Scripts/Experiments/ecology.py /tmp/eco-plains --name ridge --template boring_plains --seed 91657 --day 0.1 --years 350 --wall 415
python3 Scripts/Experiments/ecology.py /tmp/eco-plains --summarize
```

`--day` 是第一年结束后的日长（秒），默认 6。`--wall` 是开局后实际运行的秒数上限。加速组缩短日长，会改变单位走路、建造与收获季的相对频率。`--years` 与实际时限先到者结束。`summary.json` 记录结束原因，`goal` 表示至少一亿且最大城不足一半，`extinct` 表示文明消亡，`stalled` 表示长时间没有月进度。`months.jsonl` 保留每月各城实数，`metrics.json` 汇总人口峰值、期末、最大城占比和最后至多 120 个月的帧间隔。`--summarize` 可在停机后就地重算汇总。脚本在月界采样，少数城市尚在追月，`ended` 为实际已结月份。按城累计的计数在撤城后不再出现在当前城列表里。

四城受控压力组可运行 `python3 Scripts/Experiments/ecology.py /tmp/eco-pressure.json --pressure /tmp/eastern/world-100`。使用含四座安全城市和文明人物的样本，脚本在临时副本中每城准备 500 组共 2,500 万名居民、额外住房及口粮，执行一次正式月结，核对每城收支，存读后按编号复查孩子与双亲。普通功能检查使用 `--sample` 指定 `autonomy.py prepare` 生成的村庄目录。

单城亿人受控压力测试沿用 `autonomy.py districts`。它给定已有的居民、住房和口粮，用于检查编号、供养、显示、并行一致性、月结与存读。自然开局和压力组采用各自的验收口径，参见[人口生态与多城繁衍](../../Doc/规划/化神阶段/人口生态与多城繁衍.md)。

### 固定玩家开局和逐月对照

先启动隔离游戏，再用 `--founders` 把四处各 16 人的世界保存在 `world` 子目录。两份代码各用自己的副本，`--initial` 指向同一世界。首年保持初始日长，随后切换日历。对照时读取两边日志中最后一个共同月份，核对 `map.wbox` 的 SHA-256、配置和实际日长。

```bash
python3 Scripts/Experiments/ecology.py 初始 --founders --template boring_plains --seed 91657
python3 Scripts/Experiments/ecology.py 甲 --initial 初始/world --template boring_plains --seed 91657 --day 0.1 --years 600 --wall 520 --checkpoint-at-end
python3 Scripts/Experiments/ecology.py 乙 --initial 初始/world --template boring_plains --seed 91657 --day 0.1 --years 600 --wall 520 --checkpoint-at-end
python3 Scripts/Experiments/ecology.py 核对.json --compare 甲 乙
```

`--checkpoint-at-end` 保留末帧到输出目录的 `end` 子目录。`--resume --initial 甲/end --day 0.1` 可以继续观察，必须填写存档中的实际日长。续跑从读档月开始重新统计。生成世界和继续运行各使用新的输出目录。不同副本共享机器时，游戏帧耗会相互影响。`tailP50`、`tailP95` 取最后至多 120 个逐月分位数的中位数，快进时每月样本帧数可能很少。

`--review transition` 紧跟自然运行，记录实际出生、接管、归档、保护原因、额度、快照、低频学习、幼儿和计时状态，并将当时的世界保存为 `districts`。其余检查从该目录复制临时世界。选择有人口、带未过期计时状态和同国两城的样本，迁居检查还需一座实体不超过 30、总人口过 30 的新城及富余口粮。水路需要有空余地块供布置海面，铁路需要可铺轨的两座同国城市。示例采用四十五年平原样本。

```bash
python3 Scripts/Experiments/ecology.py 交接 --review transition
python3 Scripts/Experiments/ecology.py 恢复 --review restore --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 日历 --review calendar --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 迁居 --review journey --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 铁路 --review rail --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 港口 --review sea --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 创法 --review archive --checkpoint 交接/districts
```

专项在隔离副本中控制劳力、日长、空床、抵达时间、交通条件或移民法则。铁路用真实车站、手铺线路和实车验证断轨，海面用两个原版港口与运输船查通路。自然运行不执行这些布置。`--pressure` 仍单列预置四城亿人验证。

`--review archive` 在样本中登记一个实伤引出炎柱的阶段，保存再加载，对照全部自创术定义和世界恢复报告，并复查普通居民没有启灵潜力时的处理。`--compare` 输出的 `total` 是城内活动与登记人口之和，`world` 还包含在途人口。`above110Months` 是活动人数超过各城预算总和 110% 的采样月份数，分母取 `sampledMonths`。续跑头部单列 `resumed` 和 `startingWorldPopulation`，读入的在场人物不计为创始人。实测口径与边界见[人口执行与聚落发展](../../Doc/规划/化神阶段/人口执行与聚落发展.md)。

## 统一人物模拟验收

[统一人物模拟](../../Doc/规划/化神阶段/统一人物模拟.md)的分组、工序和共用资源检查使用已有的暂停世界及人物样本。每次 `--review` 用一个新的输出目录。下面的 `交接/districts` 来自上节实际城镇，`原档` 取 `autonomy.py prepare` 产生的 `sample-0`。

```bash
python3 Scripts/Experiments/ecology.py 分组 --review simulation --checkpoint 交接/districts
python3 Scripts/Experiments/ecology.py 交割 --review orders --checkpoint 交接/districts
python3 Scripts/Experiments/verify_lives.py 原档 在岗 practice worlds course
python3 Scripts/Experiments/ecology.py 四城.json --pressure 交接/districts
```

- `simulation` 按倒序装入 1、10、1000 行相同成员，分别请求 1、4、8 路分片。实际工作线程受游戏预算限制。检查生育与学习候选、劳动人数、受同一次风险后的完整存活编号集合。再用跨页整数列验证过期结果、重复提交、读档隔离。
- `orders` 用真实人物和建筑检查认领、取消、保存恢复、重复恢复和释放。仓库部分交付、满仓和实扣采用同一个样本。
- `practice` 在真实冥想开始后交给名册，经过一段世界时间，核对实际数值、反复读详情和显化结果。`course` 检查第一次投入后的重复回调、药效先到和成丹入库。
- `pressure` 在原有四城存读之后选取最多四个有露天居民的街区位置，重复派送同一次火场接触和提交。`total` 是受击前人口。`killed` 是本次实扣，`incidentMs` 包括接触与提交，排除了街区建立和读档时间。这里施加的是受控的致命作用，不代表普通着火每次都会产生同等伤亡。
- `calendar` 对照五种日长，复查未成熟、仓满、住宅扩建、单区和全城封锁。仅在暂停副本中给原版地块设置警戒，退出后复原。
- `--compare` 以 `peakWorld` 记录包括在途人口的峰值，`lastObserved` 保留每个城市最后一次观测的死亡和生产累积量，避免撤城造成的漏计。旧键仍只合计期末存续城市。`topTwoShare` 统计最大的两座城所占城内人口比例，`hungerPerThousandMonths` 用逐月登记人口之和作分母，月度采样残缺时留空。`natural` 同步记录采样时的警戒、作息、仓库数、在田面积、水利和扩仓级数。

```bash
python3 Scripts/Experiments/verify_lives.py 原档 复杂人物 complex resume repeat --launch
python3 Scripts/Experiments/verify_lives.py 原档 个人高差异 individual integrity year --launch --count 100000000 --events 5 --save
```

`--launch` 要求本工作区独立副本已准备且停止。启动时带临时的酿酒技艺测试组件，结束后移除。两个试验分别生成自己的世界文件，亿级个人档需额外磁盘空间。`integrity` 的 `failed` 为真表示故意损坏的页已遭拒绝。

### 城市生产与供养复验

[统一生产与消费](../../Doc/规划/化神阶段/统一生产与消费.md)的验收使用 `ecology.py` 原有的自然长跑、复核和对照入口。每次复核都把输入存档复制到新目录。`--review economy` 需要有九区无风车小城、库存积压以及其他已建风车的真实存档。`production` 需要有仓房和空闲农田，`rail` 需要同国两个具备货仓的城市。正式长跑和人为布置分别保存。

```bash
python3 Scripts/Experiments/ecology.py 选址 --review economy --checkpoint 旧小城档
python3 Scripts/Experiments/ecology.py 田契 --review production --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 救济 --review meal --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 工位 --review orders --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 分段 --review simulation --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 农时 --review calendar --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 陆路 --review journey --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 铁路 --review rail --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 海运 --review sea --checkpoint 多城档
python3 Scripts/Experiments/ecology.py 人口.json --sample 村庄样本
python3 Scripts/Experiments/ecology.py 四城.json --pressure 多城档
python3 Scripts/Experiments/ecology.py 新长跑 --initial 创始档 --day 0.1 --years 200 --template boring_plains --seed 91657 --checkpoint-at-end
python3 Scripts/Experiments/ecology.py 对照.json --compare 原长跑 新长跑
```

`newTowns` 按第一次采样后首次出现的城市编号计，`survivingNewTowns` 只计期末仍有人的新城，`newTownResidents` 是其总人口。旧档没有月度风车或手磨记录时相应汇总为空。`populationBands` 以城内总人数的左闭右开区间分组，记录月份数、城数、活动人数、月内帧间隔中位数和 P95 的中位数。比较时仍要核对实际模拟天数、战争及同机负载。逐月记录中 `hand` 为累计手磨份数，`gap` 为本月未领足的麦粮当量，`aid` 只包括同岛邻城实收援助，`store` 和 `raw` 分别表示扩建仓与原版建筑中的原粮。

## 对照活动人物与独立战场

用同一套脚本分别在两份游戏中执行。将 `before` 和 `after` 换成不同的空输出目录。诊断模式和复核模式单独运行，计时包含诊断开销。场景可在同一命令重复多次。

```bash
python3 Scripts/Experiments/performance.py before active crowd crowd-mixed crowd-spread crowd-fronts staged-century town mass --world /path/to/town
python3 Scripts/Experiments/performance.py after active crowd crowd-mixed crowd-spread crowd-fronts staged-century town mass --world /path/to/town
python3 Scripts/Experiments/compare_performance.py before after comparison.json
python3 Scripts/Experiments/performance.py checks space membership execution crowd-check crowd-spread-check crowd-packed profile --world /path/to/town
```

`active` 追加完整成人。`crowd-spread` 在十二处各布四对，`crowd-fronts` 在十处各布五十对。`crowd-opening`、`crowd-spread-opening`、`crowd-fronts-opening` 让守方留在固定站位，只接受首轮出招。测量脚本在出招受理后临时拦截新的构造请求，退出时解除。对照程序逐笔核对这些场次的 `opening.json`，包含角色、时刻、位置、阶段、结果与受力标记。自主场的命中和调度会分化，比较时同时检查施放数和实际帧数。`comparison.json` 可直接交给万法演武台。更多细节见[阶段记录](../../Doc/规划/活动人物与独立战场.md)。

### 复现批量模拟与战场时间对照

两份工作树使用相同的测试脚本。用各自的独立环境依次启动，两版运行下面同一行的场景顺序，分别写到 `before` 和 `after`。每场使用独立副本读入样本。改后再跑 `checks`，把额外诊断附到导出文件。

```bash
python3 Scripts/Experiments/performance.py after crowd-opening crowd-spread-opening crowd-fronts-opening crowd-spread-opening crowd-fronts-opening crowd-opening crowd-spread crowd crowd-mixed active crowd-fronts staged-century crowd-mixed crowd-spread crowd profile crowd-fronts active mass town --world /path/to/town
python3 Scripts/Experiments/performance.py checks crowd-check crowd-spread-check crowd-packed crowd-fronts-opening-check space membership execution staged-relay staged-peers --world /path/to/town
python3 Scripts/Experiments/compare_performance.py before after comparison.json --checks checks
```

固定首轮用 0.09、0.10、0.11 三档体型，暂停随机变更体型，守方留在原地。各轮输出 `opening.json`，比较前检查输入、受理次数、接触数量和每笔完整内容。`-check` 才订阅额外计数并按原串行路径复算，`fronts.json` 最多保留前 16,384 个求交组的时段和包围中心。固定复核组还要对齐改后正式组的接触数据。`space` 验证换图复用、两个索引、嵌套工作和时间边界，`execution` 包含实际跨格转弯，`membership` 检查地块与组织。`profile` 含方法计时，单独对照。工作量和各轮原始帧随 `comparison.json` 一起保留。完整口径见[阶段记录](../../Doc/规划/批量模拟与战场时间.md)。

### 共用空间导航

先启动独立游戏，用 `python3 Scripts/Experiments/navigation.py <输出目录>` 生成双城输入并运行九组场景。`--source <双城存档目录>` 复用第一次的 `world`，`--cases routes worlds barrier` 可单跑部分。复核旧版时从新版工作树运行同一脚本，传 `--game-root <旧版工作树> --baseline` 选择已经启动的旧版副本。两版分别输出到独立目录，核对 `navigation.json` 的输入指纹。旧版模式保留失败并跳过新增的所有权与工作区专测。脚本会载入试验地图，运行期间由工具控制暂停。口径见[共用空间导航](../../Doc/规划/共用空间导航.md)。

## 气运同档对照

按常规流程在独立副本中启动游戏。在包含实验脚本的工作树用同一输出目录，先 prepare 一次，分别用基线和新实现启动游戏，在对应版本上运行 before 和 after。若基线不含新脚本，只带入实验驱动与 run 的 daySeconds 参数。日长使用正式日历入口，不跳年月。每次切换源码须重启。最后重启游戏后用 reload 读回两个新存档。脚本会切换世界、预置人物和改动副本，不能连接玩家游戏。

```sh
python3 Scripts/Experiments/fortune/verify.py prepare "$DEV_WORKDIR/fortune"
python3 Scripts/Experiments/fortune/verify.py before "$DEV_WORKDIR/fortune"
python3 Scripts/Experiments/fortune/verify.py after "$DEV_WORKDIR/fortune"
python3 Scripts/Experiments/fortune/verify.py compare "$DEV_WORKDIR/fortune"
python3 Scripts/Experiments/fortune/verify.py check "$DEV_WORKDIR/fortune"
python3 Scripts/Experiments/fortune/verify.py reload "$DEV_WORKDIR/fortune"
```

完整验收口径见[天地人气运](../../Doc/规划/化神阶段/天地人气运.md)。check 顺序运行并行与数学检查、地域和组织、人物志与地图、正式进阶与生产、跨界以及亿人名册。检查脚本由驱动替换输入占位符。compare 以存档摘要、速度、时长、日长、随机种子配对。样本目录中的 sample.json 是实验元数据，存储统计不含此文件。

## 天地机缘和遗府

先启动独立副本。下列命令在仓库根目录运行，输出目录放在本次独立实验临时区。验收准备、限额和实际效果见[天地机缘与异象](../../Doc/规划/机缘道统/天地机缘与异象.md)。

```bash
python3 Scripts/Experiments/omens/verify.py check "$DEV_WORKDIR/checks"
python3 Scripts/Experiments/fortune/verify.py prepare "$DEV_WORKDIR/community"
python3 Scripts/Experiments/omens/verify.py prepare "$DEV_WORKDIR/pair" --sample "$DEV_WORKDIR/community/seed/sample-0"
python3 Scripts/Experiments/omens/verify.py compare "$DEV_WORKDIR/pair"
python3 Scripts/Experiments/omens/verify.py reload "$DEV_WORKDIR/pair"
```

check 将 people、save、legacy、door 和 fund 中需要的共用段与各场景拼接。也可将 check 换成 origins、opening、vault、rumor、contest、gather 或 destiny。新用例 witness 检查原物、消息和地图，accord、betray、late 共用同一份受控分宝脚本，coalition 检查四人两队与读档，currents 检查实际迁徙派工及串并行，lineage 检查两次修订、影响、沉寂与复兴。参见[争宝与道统演化](../../Doc/规划/机缘道统/争宝与道统演化.md)。欲核对跨层追逐，在同一独立环境执行 UiTests/verify_wonder_pursuit.script。名册额外覆盖随气运的 residents.script 进行。每个 case 都有脚本预置或主动加速，勿用作自然发生率估计。

compare 按相同的 base 读两份输入，控制第一处遗址在本轮保持封存，另一组允许正常显露。两边都运行完整模拟，输出 summary 内的 origin 记录了地点、已获消息、接触和结果。目录体积要排除 sample.json。对照包含后续人口和世界差异，不是单项开销测量。

## 天地演化和空间寿命

[实施和验收口径](../../Doc/规划/机缘道统/天地演化与空间寿命.md)。下列命令分别在独立环境运行。只准备一次初始社区和遗府，两个代码版本读取同一份 base。基线和改后各自重新启动，实际运行期间不修改冻结的源文件。

```bash
python3 Scripts/Experiments/fortune/verify.py prepare "$DEV_WORKDIR/community"
python3 Scripts/Experiments/omens/verify.py prepare "$DEV_WORKDIR/pair" --sample "$DEV_WORKDIR/community/seed/sample-0"
python3 Scripts/Experiments/omens/millennium.py "$DEV_WORKDIR/pair/base" "$DEV_WORKDIR/before"
# 换到待测版本，重启独立游戏
python3 Scripts/Experiments/omens/millennium.py "$DEV_WORKDIR/pair/base" "$DEV_WORKDIR/after"
python3 Scripts/Experiments/omens/compare_epochs.py "$DEV_WORKDIR/before" "$DEV_WORKDIR/after" "$DEV_WORKDIR/millennium.json"
python3 Scripts/Experiments/omens/verify.py epochs_reload "$DEV_WORKDIR"
```

millennium 的输入为实际存档，使用原有 run.script 和 SimulationLab。日长 0.1、40 倍、36000 模拟秒。每百年取一次样，记录实例编号和托管内存，最后再统计存档目录。compare_epochs 要求输入散列、初始普查、起始实例、种子、日长、速度、年份与步数一致。目录排除实验说明 sample.json，各段按紧凑 JSON 的 UTF-8 字节重算；不将分段长度相加当作实际磁盘占用。两次单样本允许世界自行分岔。

使用 `python3 Scripts/Experiments/omens/verify.py 场景 "$DEV_WORKDIR/checks"` 单项检查。seasons 覆盖选择、并行、扣账和存读，firmament 依次安排十二个真实天象并推进落点，riches 测七类材料的成熟和加工，cycle 调整实际供给检查大势反转，spaces 检查停表、唤醒、冷却与预算，age_space 只推进维持月结至自然崩塌，decay 检查恢复、封门、存读、访客和原物。再用 Scripts/UiTests/verify_wonder_rifts.script 检查共享下层。涉及布置人物、改变库存或加速月份的实验只判断机制，不推算自然频率。

## 比较同档日历、供养与天裂

从含有居民与城镇的存档目录出发。以下示例依次跑同一份输入。并行时为每份实验准备独立的游戏环境并传入 `--name`。

```sh
python3 Scripts/Experiments/omens/settlements.py "$SAMPLE" "$DEV_WORKDIR/short" .1 150 300
python3 Scripts/Experiments/omens/settlements.py "$SAMPLE" "$DEV_WORKDIR/slower" .1 75 300
python3 Scripts/Experiments/omens/settlements.py "$SAMPLE" "$DEV_WORKDIR/longer" .4 150 300
python3 Scripts/Experiments/omens/settlements.py "$SAMPLE" "$DEV_WORKDIR/fixed" .1 150 1 --fixed
```

后面三个数依次为每日秒数、实验倍率和年数。实验覆盖游戏速度档的倍率，实际倍率见 `speed.txt`。用 `run.elapsed` 和 `run.steps` 复核实际逻辑步。比较单个居民的代谢次数前须确认他在窗口内一直存活。死亡的最后攻击者只作为线索。用 `records` 首末两次 `trend` 差统计连接，`rows.Linked` 数的是响应端，不能当穿越次数。存档大小合计 `sample-0` 下的游戏文件，排除实验描述 `sample.json`。

同档补充条件可用 `--students 18` 为样本里最先找到的十八名成年居民赋予金丹初始身份，或用 `--failure-year 36` 在指定年将一处动物最多的有门根空间健康降至 4%。之后由原有寿命流程决定封闭、撤离和回收。受控条件单独记录在 conditions.txt，结果中 stressed 为被干预的实例号，零表示没有找到目标。两类实验不能计为普通居民的自然长跑。

[工时](omens/shifts.script)、[大人口段](omens/food_scale.script)、[崩塌迁移](omens/migration.script)与[订单选址](omens/expedition.script)使用 omens/verify.py 和同一份带聚落及奇观的样本。订单场景只预置门、角色和材料条件，不设置人物任务。对照需同时检查人物轨迹、两地实际剩余资源、原身份返还与收获回执。

### 同档修行与传授对照

各短测使用 [verify.py](omens/verify.py) 的场景入口。practice_cycle 比较不同日长，practice_clock 中途改历并打断，practice_sites 查地貌和竞争，practice_events 查特殊来源与职位，practice_specialty 查专长和失效线索。practice_school、practice_cost 和 manual_population 需要四城样本。实际过程与结果见[修行时间与传承生态](../../Doc/规划/机缘道统/修行时间与传承生态.md)。

用 `python3 Scripts/Experiments/omens/compare_training.py 实验目录` 复算。目录结构按“种子 / 条件 / pre 或 post”组织，每侧保留 plan.json、observed.json、trace.csv、inputs.json 和 sizes.json。另有 opt 时单列复测，原有配对不被替换。cost.json 是正式资产触发目录和单次询价用时，存在时会再计算剔除纯事件法后的静修亲练率。若保留原始 world 和 sample-0，优先重算档案散列及大小。实验观测只随 SimulationLab 开启。

### 修行目标与专长

[场景和口径](../../Doc/规划/机缘道统/修行目标与专长.md)沿用上面的脚本入口及四城样本。新增 practice_health 验证成功升阶时健康比例的交接，practice_horizon 检查满灵预期与境界剩余工作，practice_retry 区分错位和耗尽。practice_goal 分离相符经历与一般实践，practice_aid 检查实际运转的辅本、共同功底和读回，practice_light 核对分段日照与月相，practice_market 固定同一名居民对照供给请求与授业评分。只有独立副本可运行这些改变人物状态的用例。

同档比较按月采集 hp、maxhp 和 regen，分别是实际生命、上限和当时面板的恢复属性。旧轨迹没有生命列时不要据此推断低血比例。compare_training.py 接受与 pre 和 post 同级的 mid，只用于单列中间版。window 使用首次可见的九层、筑基和结丹月份，缺席不推定死亡。matched 先在每个同条件配对内固定相同类别的主动专修时长，再汇总亲练比例。cost.json 中 after.kinds 提供实机方法目录，缺目录时不计算主动专长分组。

practice_beds 需要先在独立环境中跑 [verify_subworld_observation](../WorldSaveTests/runtime/verify_subworld_observation.script)，保留输出目录下的 subworld-observation-save。该用例实际重载已迁驻宗门，控制一个床位和两名新成员，核对登记、出行资格与派遣对象。

### 修行环境与持续活动

[完整实验口径](../../Doc/规划/机缘道统/修行环境与持续活动.md)沿用四城样本。practice_entry 记录选址、抵达、首笔和分来源收支，practice_clock 核对班次、打断与改历，practice_stay 检查个人地点的生命周期，practice_shore 查邻接水体、地形变化和 512 份并行计算，practice_value 比较同一段行程在短修、长修及库存不足时的取舍，practice_exchange 核对邻格资源与自身残余。practice_beds 在原有派遣测试后追加了本地灵泉和主图隔离测试。practice_days 每组还原同一层次、掌握、札记，避免中途自动创法改变控制变量。

把实验设置 traceStart 打开可输出文明人物的起点和行动等待。需要重放的配对组只在独立输入目录提供 paired-start.json，内容为基线实测的待配对人物数组，每项有 id、tile_id 与 timer_action。重放时位置、身份和等待合法性必须通过。若只选择七名修士，双方都要以同一名单导出 start.json，不能一侧用全体居民、另一侧用修士。compare_training.py 在新实验中同时核对起点、在岗、实收、月份及步数。旧实验缺少的首笔与到场字段保留为空。

### 活动时间与资源利用

参见[实施记录与验收口径](../../Doc/规划/机缘道统/活动时间与资源利用.md)。沿用上面的三层目录和 compare_training.py。前三批冻结的短、长两局放入对应条件的 mid，正式基线与终版为 pre、post。两端实际身份、脚点、等待或总步数不同会拒绝配对。日历对照同时给出初始人物前十年、相同功法按共同在岗日、同种子同倍速按相同修法共同炼气人年加权的结果。比较新旧实验时注意旧记录的住宅进出会重开行程。任务抽样含准备、行走和在岗，不能代替训练日回执。

新增可通过 omens/verify.py 组装的独立用例如下。

- practice_session 从四城档 18 号的原版活动入口执行完整同地任务，三档日长用同一起点比较。
- practice_proposal 核对转修建议只取一次、主修改变后失效、新书不继承旧兼修收益。
- practice_cost 计单个落点选择、当前与候选书评价、十种主动途径逐本与批量评价并核对分数。
- practice_seek 验证入地线索、危险高点附近的寻访、真实支付和线索消退。practice_segments 核对同地分段、个人余量及重复提款。
- practice_pressure 在 32 人共享同一片区域时依次检查空缺、有限库存、供给恢复及多次受敌中断。

decision 统计当前主修与基础比较的第一轮选择，后续兼修和分段会改变实际入账。segments 统计余时、留存和再炼化。survey 统计只读评价，不把预估当作扣款。spread.due 和 spread.passes 合计净、浊两张场，前者为累计应处理量，后者为已交回轮数，允许期末存在尚未发布的在途工作。

### 活动预约与稀有资源

用 [阶段表和口径](../../Doc/规划/机缘道统/活动预约与稀有资源.md) 对照 omens/verify.py 注册的 practice_boundary、practice_booking、practice_demand、practice_work、practice_hint、practice_source、practice_carry 和 practice_stress 等实机用例。依赖初始存档的用例使用同一个四城七人样本。practice_beds 先在同一独立游戏里运行 Scripts/WorldSaveTests/runtime/verify_subworld_observation.script，读取它留下的迁驻样本。

百年结果按种子、条件序号、版本存放。pre 和 post 必须配对，mid 和 opt 是两次冻结的独立样本。运行 `python3 Scripts/Experiments/omens/compare_training.py <数据根目录>` 检查开局、时长、模拟步数、工日、途径、回执和随身收支，输出按日历、功法和阶段的汇总。activity.due 为复查次数，同一个人能进入多次。activity.accept 包含其他工种。只有同人、同一份工作后续的开工、到场、首收才计入 activity.depart、activity.arrive、activity.first。旧版没有观察的字段应标为未采集。

### 文明供养与活动分配

[分批记录和口径](../../Doc/规划/机缘道统/文明供养与活动分配.md)。town_flow、town_capacity、town_supply、work_period 分别检查人口流量、承接余量、城市库存和替班。price_month 与 price_long 固定 30 天和 60 天，分别运行三次，各取七组每组 256 次。两侧比较前检查返回的 actual、targets 和 scores。practice_stress 含五种干预场，独立于长期样本。

沿用 compare_training.py，在 pre、post 同级可以放 civil 和 shift。前 30 年按最近一次年度样本划分，实际时刻保存在 townHistory。全程合计时只加现场出生和城册出生。移民来自 City.increaseMigrants，居民归还、恢复和不计死的退出单列。旧样本没有回执时留空。别从人口净变动倒推出自发生育。

### 活动时钟、聚落应灾和存档

使用 omens/verify.py 的 town_observe、town_clock 检查动作和计时，town_watch、town_raid、town_waves 检查边境警报、协防及五种来袭安排。world_columns、world_parallel、world_switches、world_footprint 分别检查数值列、并行隔离、重载和同档保存。world_sections 在独立副本重读指定地图，单独测量已有角色、世界分段和文本打包，显式回收只用于实验。使用同一份四城起档，按 [四十项检查及口径](../../Doc/规划/机缘道统/活动时钟与聚落应灾.md) 区分自然百年样本、介入场与存档微测。compare_training.py 读取已有行动和警报计数，缺失项留空。

### 活动执行与城册分页

在独立副本上用 omens/verify.py 运行以下用例。每项以 --sample 指定同一份带编号 18 的居民的四城档。

- town_publish 核对运行态、干净快照与读回。
- town_pages 核对稀疏编号、独立身份和损坏页拒绝。
- town_route 对照普通出行与避险目的地，在清空风险源后并发检查已冻结的请求。
- town_waves 按发起方单独核对聚落撤离和任务回执，按开局成员编号核对死亡、仍在场和留在原城的人数。
- town_scale 是高内存专项，构造一亿居民、十万条记录、一万份独立身份和两组互相配对的联系人。单独运行，按批写入个人经历和关系，再执行完整保存、重载和抽查。
- audit_population.py 在保存了末档 sample-0 的分组目录核对人口编号。原始 map.wbox 和起档必须在场。该脚本只对起档已有的文明种族核账。

阶段与实机测量口径见[活动执行与城册分页](../../Doc/规划/机缘道统/活动执行与城册分页.md)。

## 听松应弦

只在独立副本中运行。启动后以 `python3 Scripts/Experiments/omens/verify.py qin_compare "$DEV_WORKDIR/qin"` 调用。逐次替换场景名，每项都会重建世界。录制帧与逐帧数据在返回的 `dir` 里，清理环境前取出。

- `qin_journey` 预置村落、树木、地气、灵根、琴心、求道者和初入仙路身份，关闭饥饿与自然灾害，每日 0.1 秒。跟拍只移动镜头和切换速度，不写功法、真气、层数和进阶。逐帧保存游戏秒、层数、真气、功法、行功日、实收、声源、段落、工作、速度、画面笔数和坐标。结束检查所有实践来源。世界和个人选择会影响完成功课的日期与层数。
- `qin_compare` 同一人固定机位，按帧调用闲演任务、基础法和应弦结算。每次重置真气和地气，后两组同为六日。随后建寺、应钟、拆寺，核对来源变更。
- `qin_supply` 在远景验证无灵不练、断供停拍、实扣与恢复、旧六项经历扩展。仅在验证笔记格式时分次腾出真气容量。
- `qin_worlds` 在两处天然洞天用四倍、暂停与恢复常速推进当地时钟，以固定供给调用灵泉正式交割，检查主图不扣款、切镜头、读档和出界。此项没有让人物自行寻找灵泉。
- `qin_custody` 在应弦时回册、存读并交还，比较分段与连续运转。另将百万和一亿人的名册分别拆为 1、10、1000 段，比较 1、4、8 路的候选与总劳力。并行测试只传入数值，分组压力测试不生成等量现场人物。

## 一曲渡劫

沿用上节的独立环境和命令。原始画面、逐帧表和存档须在清理之前导出。各场景均重建独立副本的地图。

- `chord_journey` 预置村落、城仓、地气、高资质灵根和长寿、再生等特质，炼气零层、真气为零。开拍后不派任务、不付费用、不补血、不授境。随本人变速，闲时稀采，破境与劫风加密。核对凡由行功取得的实践均属本法，保留失败，不将不同人物录成一条。游戏里仍有无关的收支。逐帧记录在上一节的字段后追加劫数、当前和最大气血、余韵、复拍剩余日、受惊与复拍次数、成果名、掌握度和所在格净灵。
- `chord_compare` 同一份预置筑基和金丹的存档重放两次。镜头固定，脚本触发闲演、攻击和行功。首击核对双方失血之和，再以重击检验断弦与复拍。
- `chord_bell` 相隔六格，同机位以相同威力攻击三次，核对空地无响应、建寺可传声、拆寺再断开。
- `chord_reach` 人工授境分别测试近距、林风、拆寺、借潮、断供、闲演、合练、存读与复拍。使用真实受击结算，援手本身的抗性可以导致分担比报价低。
- `chord_worlds` 先隔界受伤，再同界分伤。手动推进两处洞天时钟，交付固定灵泉份额，存读后出界核账。没有模拟人物自行寻找灵泉。
- `qin_custody` 追加实伤断弦、回册、存读、接回续练及旧字段缺省值。对带剩余复拍时间的片段，用同一输入核对串行与多个工作线程的结果。

## 异业同悟与独行

沿用上文独立副本。运行 `python3 Scripts/Experiments/omens/verify.py way_table "$DEV_WORKDIR/ways"`，逐个替换场景名。长片保留帧目录与逐帧表，清理前导出。脚本会重建地图，不能连接玩家进程。

- `way_table` 先练半局再请另一人应手，复盘封口的反例，验证旁听不护身、身处绝地能留一线。`way_exchange` 用真实制符与材料部署，预置一面旗的断损和三株果丛的生长期。验证不足时失败、交割、不能重复领取、口授与异业印证后的气耗。
- `way_film` 三组同机位。预置取舍条件、真气和相同来伤，调用正式行动。阵器先等游戏登记完再拍，记录护身、气血、开花与旗姿。
- `way_worlds` 两个天然洞天，手动推进四倍、暂停和恢复常速时钟，按当地交割固定灵泉份额。先隔界各练半局，再同界应手、切镜头、存读回主图。`way_custody` 带三日余局回城册，存读后续练，另验空白旧记录、线程分片和百万、亿级分组名册。
- `way_road` 从零真气连续跟拍至化神，`way_stones` 独弈至筑基。两者都预置独居山谷、免进食体质、高资质灵根、长寿、再生、高气血、幸运等条件，关闭饥饿与自然灾害。每帧检查八格内其他智慧生灵，记录取样帧与实际行功数据。开拍后只调镜头和游戏速度。时间上限内未完成的尝试不能冒充成功。

## 书画成真

在独立游戏副本运行 `python3 Scripts/Experiments/omens/verify.py brush_hand "$DEV_WORKDIR/ink"`，其他场景替换名称并分目录保存。各场重建地图，清理前导出帧序列与逐帧表。

- `brush_hand`、`brush_view` 预置与独行相同的富灵山谷、体质与高资质，另带一百份石材或绢，允许自行耗材。从零真气、无主篇跟到化神。开拍后只取景、记录与调速。须全程只练对应法门，亲历煞风并成功化神。
- `brush_tablet`、`brush_scroll` 同一岸边、同一机位，预置元婴、笔势与一份材料。依次落三笔，碑下受击，最后拆除。记录段数、余料、余墨、桥长和内境编号。
- `brush_link` 预置两处化神碑，验证远碑接续余墨。`brush_lease` 检查缺料、材料占用、让印、续笔、存读后分伤、断供、复写和毁碑。`brush_gate` 在画中存读，出画后复入，脚本放置桥上行人并毁卷，检查安全退人和延迟收桥。`brush_garden` 预置化神和草叶，移栽后保存。只推进画境时钟，验证未熟拒采、成熟后访客寻路采收、出界仍保留母批且不可重复领取。
- `brush_worlds` 以两个天然洞天对比四倍、暂停和恢复常速，交割定量灵泉。分别落碑留卷，读档后只续一界。`brush_custody` 半笔入册，存读后激活续练。另对两种运笔节奏做等量串并行对照，检查百万、亿级分组人口的候选数和现场人数。

## 百家争鸣

在独立游戏副本中运行 `python3 Scripts/Experiments/omens/verify.py school_line "$DEV_WORKDIR/line"`，按需替换场景和输出目录。全部场景会重建地图，录像需在回收副本前导出。

- `school_line` 从零真气、无主篇起步。沿用独行山谷的高资质与生存条件，预设四处石台、性情、公开意愿和站位。开场后只跟拍和变速，核对白石翁、许知微、江照雪三代亲传，陆怀素的异说、旧谱增订与末篇生效。自然结果有分支，镜头跟丢、转练别路或无人传授时不能当作指定结局。
- `school_retune` 读同一个起档，分别禁止和允许两位异师公开所学。脚本给练习机会、同量受击、补气和恢复气血，比较第四次惊弦。验证另一名访客学到新版而没有复制解厄次数，并在领悟当日存读。
- `school_turn` 预置元婴书修和可求教的琴修。存读分岔对比保碑、毁碑与复立。试修阶段预置真气，失败则推进九十一日再给机会。核对原境界、新主篇、旧版笔记和解除失依。
- `school_worlds` 分别在两个天然洞天推进当地时钟，交付定量灵泉，比较异界、同界停钟、同界行功和存读后归还。`school_custody` 带师授、问题与异说回册，跨档后激活续练。使用相同输入核对一、四、八线程下的择师评分和增订资格，再测百万与亿级分组人口。
- `school_cohort` 同档同人分别预置普通吐纳、荒煞吞元、残局三种同层练习本。先给六次一日练习，再观察五年。记录首段实收与格上支出、境界、寿命属性和本版师承记录字节数。短期观察不能代表终身胜负。

## 百艺通玄

在独立副本运行 `python3 Scripts/Experiments/omens/verify.py art_fire "$DEV_WORKDIR/arts"`，其他场景替换名称并分目录。会重建地图，清理副本前导出成片、原帧和逐帧表。

- `legacy_years` 开局布置丹坊、两城、四位各带一批果药的主顾。开拍后只隐藏取景云层、调速、记录交件、回验与名匠开派。人选、工期和成交量由游戏决定。
- `legacy_compare` 初验后同档同机位，分别设清炉、浊炉返工、浊炉失约，指定站位和日历，核查实物杂质、赔付和黑榜。`legacy_lineage` 安排三件原料、同门、求道者、离门与旧物返还，读档核查亲传、旁学、失传和重参。`legacy_war` 预置会馆木石，宣战毁炉、安排避乱站位、停战补料，读档后分段推进一百年无单期，核查两地收入与封炉。
- `legacy_garden` 脚本提供一枚种果和甲虫，推进行功和季节，核验授粉的当季损耗、托虫和下一代再播。`legacy_beast` 预置无亲缘成年双亲，亲手启灵、护养后按实际配对条件生幼，存读后复查父母。`legacy_inn` 预置楼馆、三味、来客和接手人，读档后开茶膳、推进酒龄、换人启封。`legacy_market` 供给库金和辅料，复核本城收购、跨档领料、同批果实入膳。
- `legacy_worlds` 两洞天异速、停钟、跨档续工，再送货主入界验证不能隔界回验。`legacy_custody` 签收后货主入册六十日，跨档恢复后只验一次。额外比对一、四、八路浊气、品系等纯数值和百万、亿级城册分段。
- `ocean_journey` 预置两国、两岛、码头、运输船、商会、工匠和来料。开场后只调速和取景，核对两次实乘、保金与原批成坯。人物若在听讲或另有任务、航路不通，委托可能落空。
- `ocean_save` 在原船载客时存档，同档续航和拆港，核查放人、归船与托款。`ocean_compare` 从初验后同一存档录照常履约、宣战退件、第三人取走原锭三路。安排站位与工时。`ocean_bond` 先拒绝给自家人盖印，再用无钱镖师承运，满钱包退件存读后只补领一次。
- `ocean_branch` 安排首单、弟子定居、会馆木石、补料、离门与工期，走原有立支、营建、验货和接印，存读两地账本。`ocean_worlds` 两名工匠首验后分居快钟和停钟洞天，读档后逐一回来。`ocean_custody` 货主入册跨档，原批交回后核对一、四、八路数值计算及百万、亿级人口分段。
- `caravan_journey` 预置两国、工坊、工匠、镖师、货主和一批矿料，开拍后自主交件、垫付、原路返还和签收。对照镖师接单时钱包与最后净收。`caravan_years` 预置四位客人各一批料，观察同一间丹坊自然经营到封炉或观察期满。两场只在开拍前布置人物，之后取景、调速与间隔记录。自然时长和成交数依地形、世界发展而异。
- `caravan_compare` 同一份已垫首款的存档三路重读，照常、真实宣战和第三人取走原件。脚本安排到场、工时及返程站位，核对实物、垫款和脚钱。`caravan_rivals` 同城两门争十单，交替调换报价顺序。脚本安排供料、站位、歇业两年、掌印离门、再闲四年，核对口碑消退、择坊、接班和重开后读档。
- `caravan_receipt` 国内镖件欠款，在途存读后补款，两次验付只准收一次钱。`caravan_worlds` 异国托工后，首验与终验之间让两位工匠分居快钟和停钟洞天，存读后归还。`caravan_custody` 货主入册六十日，镖师保管半成品，重读后交回原批。核对一、四、八路的竞价、口碑、路期与验收数值和百万、亿级城册调度。
- `estate_road` 预置同国两城、宗门、已完工的百炼工坊、金丹工匠、主顾整料和旅费。开拍后只观察、调速与取样，核对自行接单、出发、三人到场、两验分账和原批回城。按脚下坐标另查返程。若随机地图道路不通，原单到期不记成功。
- `estate_build` 不预置工坊，由营建订单选址、起工，再用原版建造进度推进到完工，核对开工前提、限建与存读。`estate_compare` 从同一个首款已付的存档分支，比较完工、毁坊和帮工撤回。`estate_heir` 脚本推进四笔药坊订单、旧掌印离门、授予长老职权与新手补位，核对个人工价、份额、代次、添火、公账与重读。
- `estate_worlds` 初验后让两位工匠分居快钟和停钟洞天，存读后分次归还，核对无隔界代工。`estate_custody` 抄纸客带半成品入册六十日，读档续工。用一、四、八路核对工价、分段付款、路期、验收和行功，另对照百万、亿级分组人口调度。定点场景由脚本安排站位、工时和交付日历。
- `trade_ore`、`trade_paper`、`trade_dew` 预置富灵山谷、免食、长寿、再生、高气血、幸运、高资质、本门心性和愿掌坊。山客预带整料、三十金和愿托工，开场候工十二个游戏秒。工匠无主篇、零真气起步，此后只调速、取景和取样。验证原客、原批付清，单一修法与九轮煞风后化神。
- `trade_compare` 从同一场地重读三次，预置金丹与客料，按工时推进初验、终验、传印与接印者独立复现。`trade_terms` 从初验已付二金的同档三次重读，对照原锭、换锭、钱不够与过期。
- `trade_test` 连做四单，对照冲突、缺钱、成品积压、余火、涨价、杂质拒收。`trade_worlds` 异界不接单，入同一洞天、停钟存读、初验付钱后离界。`trade_custody` 半成品随人入册六十日，存读后激活原人续做。按一、四、八路对照 65,536 份数值输入，核对百万及一亿城册人口分段。
- `oracle_lots`、`oracle_vein`、`oracle_stars` 从无主篇、零真气跟拍至化神。预设富灵山谷、长寿、高气血、再生、幸运、高资质、免进食、本门心性与愿问天。开拍后仅取景、调速与间隔取样。记录初兆、实测、应验、实效与九轮煞风。
- `oracle_compare` 同档金丹三路对照，脚本推进行功、试关与受击，核对原穴实扣和星衣消耗。`oracle_reverse` 起卦后存档，三十气血承受四十二点同境伤害，两路只改变是否点灯，读档检查不能重立。
- `oracle_test` 检查抢验、改地、清浊、运不足、灯誓与旧批过期。`oracle_gift` 核对同门交接、实挡上限和过重伤势。`oracle_worlds` 双洞天异速、停钟重读、复验和离界。`oracle_custody` 带批语入册六十日，存读后交还原人，检查旧批过期与重起。用一、四、八路对照 65,536 组相同输入，另以百万与一亿分组人口核对分段调度。
- `loom_meal`、`loom_wine`、`loom_robe` 各从无主篇、零真气开拍，核对全程唯一修法、成品实际使用、九轮煞风和化神。预设富灵山谷、长寿、高气血、再生、幸运、高资质、免进食、入门心性和自动意愿。灵厨与酿酒师各有三批整果配整莲或石料，灵织师有四批丝料。此后只取景、变速和间隔记录。
- `loom_compare` 同一存档重读三次，预置元婴师徒与原料，脚本推进行功、交接、伤势及酒龄。核对耗麦耗石、分份实收、余量、穿戴、真伤和交接后重读。`loom_ages` 同坛新酒、一年与三年对照，开后再饮及过期清理。
- `loom_test` 检查缺粮、实饱、食物走味、脱衣与穿衣受击、首盏与再饮。`loom_worlds` 携酒入洞天，比较两界流速，停钟、换主、存读、出界后检查酒龄。`loom_custody` 主人入册三百九十日，再激活喝原坛，比较一、四、八路的六万五千五百三十六份强度与行功输入，并用百万、一亿分组人口核对调度。
- `grove_seed` 与 `grove_hare` 在富灵谷中从零真气和无主篇起步。开局有本门心性、护生心、高资质、长寿、幸运、免进食、高气血与再生。灵植师得一枚有可继承形态的果实，御兽师所在山坳周围多铺一圈山石，放入长寿、高气血、免进食、未启灵的成年兔。开拍后只跟随、变速、取样。核对主篇、实收、原生灵编号、九轮煞风与化神。
- `grove_compare` 同档同机位两支，预置元婴、种果与凡兔，推进行功、托付和伤情。查原果消耗、分株续养、换契首餐、灵兽回护和交接后读档。`grove_test` 在零积累、启灵途中与结契后分别读档，查失株接续、互救和断供。
- `grove_worlds` 核对两处洞天独立时钟、播种扣料、早采失败、成熟唯一交割、带果出界。`grove_custody` 照料人离册再激活，核对原株、手记和实收。对照六万五千五百三十六份输入与百万、一亿分组城册的一、四、八路计算。
- `relic_blade`、`relic_seal`、`relic_array`、`relic_puppet` 各跟拍一位修士。富灵孤谷、体质、资质与丹医镜头相同，预置本门心性、匠心与四块导灵淬坯。除器修外另教火球术。零真气、无主篇起步，此后只取景、变速、间隔取样。核对本门独修、实物生效、九轮煞风与化神。每片附 `story.tsv`。
- `relic_compare` 同一空谷存档、同一镜头，分四支预置元婴并推进行功，检查器灵、库存子符、地块净灵和傀心。 `relic_transfer` 同档两支先耗尽旧剑再交接，一支加一块淬坯，另一支缺料。重读后核对原批、修补者与唯一归属。
- `relic_test` 检查四类实物交接、本命限制、收阵放傀和重读。 `relic_use` 重读后施放子符、补印，比较两次等额伤害。 `relic_worlds` 两个洞天分别试停钟、异速、隔界拒绝、合流交接和新主续养。
- `relic_custody` 定料后入城册，跨档激活后由本人续原批。对照一、四、八路的六万五千五百三十六份节律与灵纹计算。百万和一亿人口以分组记录核对调度，不创建相应数量的人物。
- `art_fire`、`art_pulse` 分别跟拍丹修和医修。预设富灵山谷、三处落点、高资质灵根、长寿、再生、高气血、幸运、免进食和愿施药。两名修士零真气、无主篇。朱果每批一百份、品级三十五，两个场景分别预备三批和一批。伤员起始约四分之一气血，前三十秒卧床。开拍后只调速、记录与取景。原行为可以自行决定服药，必须实有成丹、施药、有效复诊，并且跟拍者全程以本法过九轮煞风、成就化神才算成功。
- `art_compare` 同一份预置金丹存档分别保留和开放药师的供药意愿。脚本推进工时、提供真气，记录库存、病人服用、分候实收与复诊。未授权时不能动用丹修的药。
- `art_batch` 预置化神，分别在候火初诊、第一候生效后和复诊后跨档。检查无材料、原批占用、无授权、长期缺药、供药后唯一消费与实收，续脉单独核账。
- `art_worlds` 用两个天然洞天的现场访客。按时钟手动推进四倍、暂停、常速并交付定量灵泉。验证跨界不能诊治、同界才可施药、停钟不抢收、存读后余药与复诊。
- `art_custody` 候火时回城册，过六十天再存读并激活，确认不代工、恢复后使用原批。按相同输入比较一、四、八线程的三候节奏和伤势排序，检查百万、亿级分组名册拆分后的候选人与现场人数。

## 清浊分润

在 [develop](../../.agents/skills/develop/SKILL.md) 的独立工作树与私有游戏里运行。以下用 `$DEV_WORKDIR` 代表本次实验目录。两次启动之间须保留同一目录。只装 .NET 10 而已有调试客户端面向 .NET 8 时，可在这组命令所在的终端设置 `export DOTNET_ROLL_FORWARD=Major`。脚本会重建副本中的世界，不能连接玩家进程。

```bash
tool=.agents/skills/develop/scripts/dev.py
verify=Scripts/Experiments/omens/verify.py
out="$DEV_WORKDIR/practice"
python3 "$tool" start
for test in practice_origin practice_payments practice_compete practice_crossing practice_custody manual_layers practice_shares
do
    python3 "$verify" "$test" "$out" || exit 1
done
sample=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["folder"])' "$out/practice_shares.json")
cp -r "$sample" "$out/cold"
python3 "$tool" stop
python3 "$tool" start
python3 "$verify" practice_readback "$out" --sample "$out/cold"
```

- [自行入门](omens/practice_origin.script)固定灵根和环境，重复真实行功，未预授功法。检查能产生两版并将护体实际记到人物，截图为 `practice-origin.png`。样本最多 256 人，遇到两版就停，人数不能作为自然分布。
- [阵眼](omens/practice_payments.script)预置法术、材料和功法，实际制符、加工、布阵、行功，核对部分充能、满阵自留和杂质。[争用](omens/practice_compete.script)让两人兼修同名功法，争用十二份原料，切换到另一版检查失效。
- [随身加工](omens/practice_shares.script)比较 4096 组数值在单路、四路、八路与池忙时的结果，用工作池实际登记的参与槽位核对调度。对同一个人分开实扣原法与附文法，检查缺篇、满灵、受击、存读和消散。[冷读](omens/practice_readback.script)另起进程加载副本，核对原主、比例和余额。
- [跨界](omens/practice_crossing.script)创建两位真实访客，预付等量原料。暂停主图，直接推进当地固定时钟，一个四倍、一个暂停。校验主图门口不可支取、两个访客和独立档案用同一算法，存读后正常退出。独立档案部分单独调用换钟与投影，没有模拟整城迁居。
- [人口](omens/practice_custody.script)将一位已开始加工的修士交给真实城册，按预置日数推进，检查反复查询、存读与接管。另以百万和一亿个编号分别分成 1、10、1000 段，比较 1、4、8 路的受教候选与劳力总量，核对原版实体数量不增长。压力部分是分段名册，未生成一亿个修士。

本阶段在 Linux 独立副本验证。预付 20 份、经过三日、显化后已炼 3 份且仍有 17 份。双界按实际跨过的日历段比较，不能只按末次设置的日长推算。原法、缺篇、附文在相同地格和同一人上分别实扣 40 份，附文把其中 10 份用于护体，受击后余 6，冷读仍为 6。单独运行旧 `practice_carry` 和 `practice_segments` 仍通过自身断言，重新生成人物的实收有波动。软件渲染结果只用于核对玩法，不代表性能验收。交付前导出所需截图和结果，再按开发流程清理独立副本。

## 生死与遗留

按[清浊分润](#清浊分润)准备独立环境和客户端。下列脚本会换图和修改人物，只在独立游戏执行。使用跨步骤保留的实验目录，在下一次启动前复制未决样本。

```bash
tool=.agents/skills/develop/scripts/dev.py
verify=Scripts/Experiments/omens/verify.py
out="$DEV_WORKDIR/remains"
python3 "$tool" start
for test in death_origin death_shares death_retreat death_organs death_crossing death_custody death_claims
do
    python3 "$verify" "$test" "$out" || exit 1
done
sample=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["saved"])' "$out/death_claims.json")
cp -r "$sample" "$out/cold"
python3 "$tool" stop
python3 "$tool" start
python3 "$verify" death_readback "$out" --sample "$out/cold"
```

- [入门](omens/death_origin.script)预置灵根、五次击杀经历及附近供给，走实际行功获得首本。找到目标后停止，人物志截图为 `death-origin.png`。该结果用于核对可获得性，不能估计自然普及率。
- [血道取用](omens/death_shares.script)预置三名可取用的修士，原版确认死亡，核对地表沉积和随身浊气之和、整具取用、真实致命伤、重塑与耗尽。第二击使用无来源伤害，避免原版把友方轻伤切磋改成一点伤害。另验非死亡销毁。
- [脱险](omens/death_retreat.script)使用真实伤害与地面移动，另给同一人预置已成元婴和十二滴真血，确认元婴接手。[器官](omens/death_organs.script)按妖兽试验清除随机先天体系，正式启灵后预置器官和妖丹。确认吞下的鳞片不会再拆取、不可重领精华、完整取用无额外材料、满仓则交付全部三件原料，以及涅槃与真血不会同时花费。
- [回生与拆取](omens/death_claims.script)让三人实际阵亡，等待原演员回收后保存。读回后用正式回生术救一人，另外两人到期分别交给整具取用和拆分。重复推进到期队列，数量保持不变。[重启读回](omens/death_readback.script)另读同一个未决存档，不施法，三人均到期。两次运行应保有相同初始余时，第二次多交割一具。
- [双世界](omens/death_crossing.script)通过两处奇观让击杀者与目标入界，原版身份仍在主图，按当地死亡交接入口确认战果。主图入口不变。预置四倍与暂停，直接推进两个本地时钟，检查随身提纯、保存与归还。
- [托管与并行](omens/death_custody.script)预置一位已学功法的真实居民。离场后按日历提纯，在名册致命伤时重塑并保存读回，交还同一编号。另用 4096 组余额比较单路、四路、八路。以一亿登记编号分别拆成 1、10、1000 段，每次从一段选 1000 人，在固定地点执行同一伤亡并重复投递，均只沉积 100000 份浊气。测试不生成一亿名活动人物，也不测自然长跑的帧率。

检查完成后按开发约定保存结果、截图并清理本任务的游戏副本。

## 寄托与根基

按[清浊分润](#清浊分润)准备独立游戏。脚本换图并预置书版、师徒、神识和法器，供养、亲授、攻防、部署与存读使用正式入口。[共用场景](omens/pledge.inc)让传授者只掌握护身罡，便于对照。以下命令在同一临时工作目录执行。

```bash
tool=.agents/skills/develop/scripts/dev.py
verify=Scripts/Experiments/omens/verify.py
out="$DEV_WORKDIR/pledges"
python3 "$tool" start
for test in pledge_offer pledge_field pledge_seal pledge_window pledge_crossing pledge_custody pledge_formation pledge_capture
do
    python3 "$verify" "$test" "$out" || break
done
python3 "$tool" run Scripts/WorldSaveTests/runtime/verify_formation_sources.script
sample=$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["saved"])' "$out/pledge_capture.json")
cp -r "$sample" "$out/cold"
python3 "$tool" stop
python3 "$tool" start
python3 "$verify" pledge_readback "$out" --sample "$out/cold"
```

- [寄念与易主](omens/pledge_offer.script)用幡和剑分别承接同一原术。受击后易主，旧请求作废，受益人取回才能借术。截图 `pledge.png` 记录亲授后的功法页。[幡阵](omens/pledge_field.script)预置首轮维持时刻，核对原启动费、维持费与余招。[护山法印](omens/pledge_seal.script)预置宗门大殿，检查实际供奉、同门无权、离殿失联、归殿履约和原主史册。
- [回生](omens/pledge_window.script)同场两人进入保护期，存读后救回一人，推进期限后仅余一人交付。[强拘](omens/pledge_capture.script)比较压服失败与成功。先保存，读回借一招，转交弱主后反噬。[冷读](omens/pledge_readback.script)在新进程读回最初两招，查唯一实物、原主与供养。
- [双界](omens/pledge_crossing.script)在主图受击后携物入界，确认旧的出手不能跟随。两界各由实际敌手开启交锋，借术后直接推进四倍与暂停时钟，存读后返回。原主留在外界不再支付。
- [托管](omens/pledge_custody.script)预置尚需两日定神的佩剑弟子，入城册、重复查看、存读再显化。4096 份混合余额比较单路、四路、八路和倒序池忙回退。另以一亿登记编号分成 1、10、1000 段，每次实际取末尾同一千人，逐个核对永久编号，再重投同一伤亡核对沉积及在场人数。此项不等于一亿现场生灵的性能测试。
- [形成](omens/pledge_formation.script)预置不同实修输入与九转层数，逐层调用真气和仙基组合，再核对金丹、元婴和元神继承。未炼原料作空白对照。[来源检查](../WorldSaveTests/runtime/verify_formation_sources.script)另查全部形成原子的实际效果来源、同族合并和代表术。

导出所需结果后按开发约定清理游戏副本。

## 生灵暗传与道统

与[寄托与根基](#寄托与根基)共用独立环境和控制客户端。脚本会换图和存读，只对游戏副本执行。跨调用目录保存结果，重启前把暗约刚成立的样本复制出来。

```bash
set -e
tool=.agents/skills/develop/scripts/dev.py
verify=Scripts/Experiments/omens/verify.py
out="$DEV_WORKDIR/lineage"
python3 "$tool" start
for test in lineage_origin lineage_life lineage_worlds lineage_town lineage_turn lineage_seed
do
    python3 "$verify" "$test" "$out"
done
sample=$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["saved"])' "$out/lineage_seed.json")
cp -r "$sample" "$out/seed-cold"
python3 "$tool" stop
python3 "$tool" start
python3 "$verify" lineage_legacy "$out" --sample "$out/seed-cold"
for test in lineage_school lineage_gate lineage_years
do
    python3 "$verify" "$test" "$out"
done
```

- [自然入门](omens/lineage_origin.script)预置地表、灵根和部分人物的杀伐经历，按加速日历走正式首本流程。见齐五本即停止。师父掌握和师徒关系由脚本设置，亲授实际生效后截图 `lineage.png`。这只能证明存在获得路径。
- [养成与分伤](omens/lineage_life.script)预置书版和供养，实际交割遗躯，检查满槽退回、消化和排异、两种新身份、伤害守恒及读档失主。[双界](omens/lineage_worlds.script)预置同一笔六日工序，师徒先后出入两处天然小世界。直接推进四倍、暂停和恢复常速的时钟，核对余日、同场重连和离场断供。
- [城册](omens/lineage_town.script)让持有真实未出巢幼体的授业人退场，核对同一编号的余日、批量、活约和重新激活。共用[人口与线程对照](omens/refinement.inc)复核 4096 份混合输入的单路、四路、八路、倒序和池忙回退。另将一亿编号分成不同段数，逐人核对选中伤亡编号并确认同一批不会重复结算。这项不创建一亿名现场角色。
- [亲授与改版](omens/lineage_seed.script)在已经实际授业的世界预设正式机会的改判结果，重复调用同一支付回执，检查抄本、差额、无灵拒绝、逆练、保留明篇和原主死亡。[真实争夺](omens/lineage_turn.script)只设置初始余额和原始概率，按原有气运抽样直到实际改变结果，检查双方序号及代付款。[重启读档](omens/lineage_legacy.script)要求已抽取的感悟只出现一份。
- [宗门收支](omens/lineage_school.script)明确推进供养月和待查期限，核对已出资的悬赏、到场结案、拒绝重复支付、读档过期及断供。[遗府与换代](omens/lineage_gate.script)预置墓主寿限和遗府成熟度，人物真实入府后协商，手动触发封门结算，再分别执行掌门退出和宗门移除，检查旧盟与旧令失效。
- [同档演化](omens/lineage_years.script)在一城十五人、已有主典和一份师徒约的起点存档。两个分组读取同一份样本并复设随机种子。只更换周边初始浊气，每天 0.1 秒，四十倍速各运行 1080 游戏秒，约三十年。记录本版习得和主修人数、受业记录、仍有师父和师祖的在场人数、未解约数、史册、供养和污染。人数只统计当时在场者，跨两级师承不保证所传为同一版。该实验可观察传播与退出，不代表多代平衡或性能验收。

回收前导出实测结果、截图与构建记录。日常补测只重跑受影响的用例。

## 八派破境

沿用下节四系的独立实机入口 `python3 Scripts/Experiments/omens/verify.py 场景 输出目录`。每一场只进入当前工作树的游戏副本。用[试演布置](omens/rites_stage.inc)预置前境、书版和资源，魂道需正式亲授寄念，尸道和蛊道须在真实死亡结算中取得一批原料。

| 场景 | 布置和结果 |
| --- | --- |
| [rites_matrix](omens/rites_matrix.script) | 依次运行八派四境。逐行核对登记的修法、实际等级、主件与分支数量，上一场撤离后再开下一场。化神用提交样例 |
| [rites_wind](omens/rites_wind.script) | 关闭突破显示，预置元婴九重、定身、生命加成、补血和补灵，分组走煞风劫。保留实际结果、受理修法与落地记录 |
| [rites_echo 和 rites_gift](omens/rites_echo.script) | 两名预置元婴九重的修士各渡一次完整煞风劫，分别在起劫前、风停后接受一次亲授。记录当时正在运转的寄念数和实际出现的流派 |
| [rites_lure](omens/rites_lure.script) | 镜前安排普通人和守卫，检查实际受理的行走者编号及后续移动距离 |
| [rites_field](omens/rites_field.script) | 两批各四个场地，在成形中途存读。拆莲台、倒幡、掘穴、断粮补给、领取残锋、核对灵气回流、碎镜和改接星桩 |
| [rites_edges](omens/rites_edges.script) | 同一星盘换水岸，比较落点。同场核对无原料、佩器与剑意、只许印记。剑意样例只取受理时的修法和器物资料 |
| [rites_rooms](omens/rites_rooms.script) | 真实访客进入两座奇观，分别暂停与四倍速。核对未领走的灵气、诱影、镜壁、拆除和恢复 |
| [rites_roll](omens/rites_roll.script) | 让冢前居民入册再交还原人。验证同一份矿料不能多领，沿用 [refinement](omens/refinement.inc) 的串并行和分组人口验证 |
| [rites_0 到 rites_7](omens/rites_reel.script) | 依次为血、魂、尸、蛊、煞、吞天、天魔、劫运。每次从同一草地起档依次拍四境，中心 (70.5, 74.65)，缩放 6.28，按世界时钟取 12 秒。约 0.55 秒尝试晋升。元婴段约 6.35 秒安排破坏或来人。前三境自然晋升，化神只取晋升后的提交样例。单独补拍煞道拾取用 rites_pick |

每个录制任务在本次输出位置写入 `rites-序号.json` 和原始画面。按每条的 `take` 找到 `record.json`，按 `frameTimes - startWorld` 同步不同流派。检查 `path`、`first`、`peak` 和 `drift`，避免将未受理、未落地或机位偏移的片段当作有效对照。摄制时给主角定身，来人只暂停自主选择，仍可正常接触实物。脚本不会直接创建场地、替角色取走残锋或直接配对新生的同伴。

## 四系破境

独立游戏启动后用 `python3 Scripts/Experiments/omens/verify.py 场景 输出目录`。各场从新世界起步，选「自然」并预置地表、前境、练习与资源。主图定步只推进场地时钟。洞天调用当地完整模拟。录像的原帧在独立环境的输出目录，收尾前导出。

| 场景 | 观察结果 |
| --- | --- |
| [rise_matrix](omens/rise_matrix.script) | 仙、魔法、骑士、妖修依次走 4、9、9、4 次，逐项核对目标等级、独立异象、扣款、实物和最后撤场。每次先收完上一场。化神、妖丹、化形在这里用提交样例 |
| [rise_trials](omens/rise_trials.script) | 另开实机挑战，预备元婴九重、炼尽血脉的妖躯和已有妖丹的妖兽。预置定身、生命、资源和补血，裂丹可重新准备。煞风和两场雷劫自行结算，留存每次尝试、实际波数和落地结果 |
| [rise_field](omens/rise_field.script) | 四个支点同档重读，采矿、穿门、重建出口、破盾和收养。场地散后再次重读，确认幼兽仍活着 |
| [storm_start](omens/storm_start.script) | 在独立副本以空输出目录准备一份 224 人升境前存档。保存该目录下的 crowd 与 storm_start.json。前后版本的下列同档试验各用独立输出目录，并传入 `--sample 起档目录` |
| [storm_measure](omens/storm_measure.script)、[storm_film](omens/storm_film.script) | 先不录像量八人与全员的近景、地图。再重读同档固定机位，脚本授予境界并重放升境提交，不跑 224 场风劫。每步 0.05 秒，原帧在各自 take 目录。换版本时带上相同的试验脚本，使用 [storm_compare.py](omens/storm_compare.py) 加两个输出目录对比帧间隔、人物和地点画层、实际地块交割 |
| [storm_switch](omens/storm_switch.script)、[storm_history](omens/storm_history.script)、`storm_silent` | 同一起档对照显示开关、换镜与后台记账。后两项各分七批提交，按游戏日历走 1200 个月的气运和灵物月结，五次存读，记录峰值、归还、库存、主档字节数和人口，不快进原版生育与地貌 |
| [storm_spaces](omens/storm_spaces.script)、[storm_legacy](omens/storm_legacy.script) | 单独准备两座内景、主图和一座城的试验，不需要外部起档。前者同刻争第 32 个名额，切焦点、暂停与重读。后者逐月核对退潮后镇潮石堤、奠基者、出料城与界石期限 |
| [ascent_trial](omens/ascent_trial.script) | 预置元婴九重、再生体质、河床、灵气、天运、真实城仓和岸边两人，保存起档，再调用自然冲关。供以下同档试验使用，须在同一轮游戏里先运行它 |
| [ascent_film](omens/ascent_film.script)、`ascent_hand`、`ascent_eye`、`ascent_map`、`ascent_quiet` | 分别录连续化神、拆左掌、破眉、远观和撤去天象积蓄。每次重读起档，同机位中心 (68.35, 74.7)，近景 8.65、远景 52。第一卷在 take，暂停换卷的续段在 extra，按实际世界时间接回。冲关和复试时补灵气，低血线保护次数见 healed。突破后 10.5 秒起一天从 5 秒调到 0.1 秒。实物受地貌变化约束，先查三印是否实在生成及 breakAt，不能把未落地的录次当成已拆印 |
| [ascent_save](omens/ascent_save.script) | 在劫中、落掌前、首格筑完、退潮及采收后读档。施工段单独步进异象以隔离城仓开销，采收段单独推进滋养和寻宝 |
| [ascent_supply](omens/ascent_supply.script)、[ascent_weather](omens/ascent_weather.script) | 前者用同档化神提交样本撤去供给、天气、改地许可或石料，后者把实际发起的天气调到中段，比较一月实扣 |
| [ascent_inner](omens/ascent_inner.script)、[ascent_roll](omens/ascent_roll.script) | 独立生成试验世界。两界分别进阶、破印、暂停与重读。另把领工人交还城册，再让原人回岸，核对工时、城仓和分段人口 |
| [rise_rooms](omens/rise_rooms.script) | 两座内景一快一停，兼修者按本次体系进阶。再生成剑碑与灵巢。读档核对四个支点，在当地过门、查破墙前后步数和巢散后幼兽 |
| [rise_motion](omens/rise_motion.script) | 界桩前结契上鞍，随后下鞍施法和取消。核对行动期间不穿门，收势后放行。改为仅印记，旧物退场，新升境不建造 |
| [rise_roll](omens/rise_roll.script) | 城册收回入门格的居民，交还原身份后过门，再站回原格。对照 4096 份修行输入和一亿个分段人口编号，沿用 [ford_roll](omens/ford_roll.script) 的并行与嵌套验证 |
| [rise_reel](omens/rise_reel.script)、`rise_xian`、`rise_magic`、`rise_knight`、`rise_yao` | 首项录四系交互，后四项逐境录制。每组复用同一草地起档，固定中心 (70.5, 74.9)、缩放 5.95，每游戏秒取 20 帧。高境提交样例同上。来人站位、拆墙、拆桩由脚本安排，结果读真实场地 |

## 血莲渡口

在独立游戏内运行 `python3 Scripts/Experiments/omens/verify.py ford "$DEV_WORKDIR/ink"`。替换 `ford` 可分别执行下表场景。[共同准备](omens/ford_stage.inc)布置三格浅滩、野岸、可用灵气和血道功法。预置筑基，补足灵气后请求自然结丹。脚本不生成桥面、莲台、蜉蝣或莲实。

| 场景 | 经过和核对项 |
|---|---|
| [ford](omens/ford.script) | 关闭突破显示，蜉蝣在桥上时存读。核对三格通行面、原使者、行人上岸、存活的幼苗和浅水复原。读取后重新发出步行请求 |
| [ford_worlds](omens/ford_worlds.script) | 两个洞天实际入界后结丹，脚本分别步进四倍速和暂停的当地时钟。主图单独开渡，第一格改高地、第二格剥叶。退出后只恢复第二格 |
| [ford_roll](omens/ford_roll.script) | 在岸边将仙修收入城册，确认蜉蝣仍能播种。交还原修士后在渡口仍存续时跑修行工作池和分段人口对照，检查灵植、库存和撤离 |
| [ford_take](omens/ford_take.script) | 另一位仙修守在东岸，只得到一份莲实，原地无苗 |
| [ford_retreat](omens/ford_retreat.script) | 行人走到桥中，脚本拆台并让行人停步，离开后才撤桥 |
| [ford_drop](omens/ford_drop.script) | 脚本让蜉蝣死亡。读档后同一批次只有一份可采实物 |
| [ford_wind](omens/ford_wind.script) | 预置元婴九重、额外生命和渡劫补血。关突破显示，核对正式煞风劫、化神、立台、播种与退出 |
| [ford_reel](omens/ford_reel.script) | 同一存档三次读入，固定镜头与游戏时间，依次放行、首叶拆台、修士截种。输出目录内 `crossings.json` 记录时间、实物编号、经过的格子与镜头偏差。原帧依各目录 `record.json` 的世界时间对齐 |

共用 `moving_batch`、`ink_stress` 核对串并行绘制、近远切换和同屏限额，`lineage_town` 核对真实人物入册、读档、返回、相同修行输入和一亿分段编号。世界交割只在主线程推进。分段样本不代表同屏活跃人口，软件渲染帧数不作性能依据。

### 洞天渡口

用上节相同命令替换场景名。[取景准备](omens/ford_room.inc)选两座正式天然奇观，在当地布置同宽的浅滩、灵气和访客开场位置。每次按指定时速积累并执行完整的本地逻辑步，步间暂停，避免洞天在主图暂停时自行多走。脚本定站位与请求，建筑、运种者、灵莲、材料与寻路由游戏结算。

| 入口 | 核对结果 |
|---|---|
| [ford_inner](omens/ford_inner.script) | 主图与两界同场自然结丹。四倍速和暂停互不串物。蜉蝣在途存读，切到另一界拆台同址重建，确认旧责任只收回原物 |
| [ford_claim](omens/ford_claim.script) | 同格截种与成熟采集的身份、原批次和数量，未熟和重复派发均不得领取。空间销毁后核对访客及物品的归还 |
| [ford_safety](omens/ford_safety.script) | 一次自然进阶加一份脚本构造的竞争计划。查同一段水的排他占用、支付、铺叶途中和有人占桥时存读、花谢、第一版资料转换样例、选岸串行与四路八路及池忙回退 |
| [ford_spring](omens/ford_spring.script) | 预置宗门、泉水储备与弟子站位，保留云台模板的原生泉谷，核对正式入境、泉眼保护、五格通路与本地出资 |
| [ford_leave](omens/ford_leave.script) | 预置门旁浅滩，原主立台后走正式出界流程。镜头在主图，留在当地的蜉蝣仍应完成送种 |
| [ford_funds](omens/ford_funds.script) | 两界都无战斗余灵。一界只有原奇观库存，另一界库存也为空。检查实际扣款、拒绝生成、入口灵气不动和进行中销毁 |
| [ford_inner_reel](omens/ford_inner_reel.script) | 同一存档录四局，每局十七个当地秒。游戏画面按每秒二十四个当地逻辑步对齐，主图时间仅作记录标尺。原帧旁的 `record.json` 与输出目录 `terraces.json` 分别记时点和结果 |

## 修法显象

沿用[清浊分润](#清浊分润)的独立游戏环境。以下各场会重新生成世界，录制时保留当前环境的输出目录，回收前将成片与事件记录移到环境外。

```bash
for test in ink_stress lineage_worlds lineage_town ink_reel ink_escape
do
    python3 Scripts/Experiments/omens/verify.py "$test" "$DEV_WORKDIR/ink" || break
done
```

- [同场取景](omens/ink_stress.script)让 32 人支取同一份额，冻结时间切换远近、移出镜头再移回。工作池输出与串行逐笔比较。另在一格内让 72 人依次付款，检查限额、真实支出与退场。
- [双界](omens/lineage_worlds.script)在两处当地时钟上切镜头核对画层归属，返回主图与读档均不留残影。[城册](omens/lineage_town.script)核对托管、恢复和分段伤亡都没有额外画稿。
- [八派试演](omens/ink_reel.script)预置站位、书版和储备。暂停自由行动，每录一帧推进三十分之一游戏秒，跳过养成等待。每段的目录见输出清单，按每秒 30 帧播放原帧可还原游戏时间。核对同目录 record.json 里的事件、双方身份和触发帧。
- [形体动作对照](omens/moving_forms.script)用同一地块和相机录八位人物，每人 120 帧，每秒 30 帧。第 30 帧施加致命伤或调用正式行功画面，血道核对真血扣除与重塑次数。对照两个版本时核对每段的世界时间、相机、实际体系、境界和修法。不同世界里人物编号和待机相位可以不同。
- [同场转向](omens/moving_batch.script)复用[同一组人物](omens/motion_cast.inc)，在起势、换向与收势期间逐笔比较工作池与串行结果。再用 `ink_stress` 检查远近和重叠，用 `lineage_worlds` 检查化神访客暂停、推进和隔界发力，用 `lineage_town` 检查回册期间与归还后的动作。
- [动静衔接](omens/action_flow.script)沿用同一取景，运行 `python3 Scripts/Experiments/omens/verify.py action_flow "$DEV_WORKDIR/ink"`。前两段预置走位，第二、三段按整身动作排演对练，不结算攻击。第四、五段正式学习和施法，一段核对悬剑释放，另一段在蓄势中取消。末段由元婴授予化神，保留异象收尾。结果中的 `tally` 指向各帧站位、起势、发力和破境记录。用 `moving_batch` 核对普通攻击收势，用 `lineage_worlds` 同时检查本地对练和突破剩余时间。
- [血遁](omens/ink_escape.script)单独开图，让世界正常运行，以真实受伤推动后撤。核对余量、实际移动与画面，按记录中的游戏时间回放。

### 人物常驻样片

在同一独立环境运行 `python3 Scripts/Experiments/omens/verify.py presence "$DEV_WORKDIR/ink"`。脚本预置站位、书版、血量储备和剑道仙基，寄念由亲授取得。近景依次看静立和脚本触发的行功，最后用真实伤害触发血莲，放开暂停让人物按指定目的地行走。前面各段按每秒 30 帧推进游戏时间，行走段按每帧的当地时间回放。脚本会临时隐藏界面，导出后恢复。

复用 `ink_stress` 对照常驻笔画和短时余势，分别核对远近、回镜、密集上限及工作池与串行输出。用 `lineage_worlds` 检查两个场地的常驻轨迹和归属，用 `lineage_town` 检查人物退场和城册伤亡。

### 四系境界同机位对照

独立环境运行 `python3 Scripts/Experiments/omens/verify.py realm_grid "$DEV_WORKDIR/ink"`。脚本在开录前选一次空场，按游戏的境界授予入口准备人物，妖修另做启灵、淬血和凝丹准备。屏蔽原版界面和临时突破动画，保留常驻气象。每段 108 帧，每帧推进三十分之一游戏秒，第 36 帧触发行功画面。每次渲染记录机位和缩放偏差，核对每位人物实际显示的体系、等级和工作池笔画。

前六段分别展示仙道五境、魔法前后五级、骑士前后五级、妖修五境。后五段从左至右固定为仙道、魔法、骑士、妖修，魔法与骑士取第 1、3、5、8、10 级与其余两系并排观察，仅为外观对照，不表示战力相等。各段输出与相机记录见 realm_grid.json。回收独立环境前另存录像及记录。

### 八派五境同机位对照

沿用四系的独立环境，分别运行 `path_costume`、`ink_stress`、`lineage_worlds`、`lineage_town` 和 `path_grid`。例如 `python3 Scripts/Experiments/omens/verify.py path_grid "$DEV_WORKDIR/ink"`。

- [随身变化](omens/path_costume.script)让同一名寄念持有人转修收煞，实际受伤借完一招，再检查改练、残篇、收藏和辅修。密集场景混排八派，双界与城册另查暗传主形的归属和归还。
- [八派试演](omens/path_grid.script)与[四系试演](omens/realm_grid.script)共用[取景和逐笔对照](omens/ink_grid.inc)。按游戏入口授予境界，预置功法与掌握度，魂道由亲授取得实际器中寄念。前八段从炼气至化神，后十段将同一批人按境界重排，每境两组。脚本只调用行功画面，录制不代表自然成长。每段 108 帧，按每秒 30 帧播放，机位、体系、等级和实际主形记录在 path_grid.json。

## 世界画层与遮挡

在独立游戏中运行，输出目录选用空目录。沿用同一份 `layers_sample` 可以跨版本重放，旧版本使用同一组外部脚本。录像输出在各自同名目录，脚本原图每帧一张。

```sh
runner=Scripts/Experiments/omens/verify.py
out="$DEV_WORKDIR/layers"
python3 "$runner" layers_seed "$out"
python3 "$runner" layers_film "$out" --sample "$out/layers_sample"
python3 "$runner" layers_states "$out" --sample "$out/layers_sample"
python3 "$runner" layers_cross "$out" --sample "$out/layers_sample"
python3 "$runner" layers_model "$out" --sample "$out/layers_sample"
python3 "$runner" layers_wind "$out" --sample "$out/layers_sample"
python3 "$runner" layers_pillar "$out" --sample "$out/layers_sample"
python3 "$runner" layers_worlds "$out"
python3 "$runner" layers_threads "$out"
python3 "$runner" layers_custody "$out"
```

- [固定轨迹](omens/layers_film.script)暂停摆位，人物与盾墙来自存档，脚本控制飞剑和灵门。比较两版 `story.tsv` 和画面。第 0 至 100 帧各自对照后移 120 帧的同一位置。去程露出墙面，回程剑身连贯，灵门在远处升起不应改变遮挡。两圈各 120 帧，按每秒 15 帧观看。
- [双状态](omens/layers_states.script)用正式服务开关剑胚、真身，按每帧 0.04 秒推进时间。看两者能否同场，收势后相机归属计数清零。
- [切换场地](omens/layers_worlds.script)故意把三界画片重叠放进相机，混入屏外片。切换焦点、存读档、撤回访客，核对实际入镜的来源。
- [并行](omens/layers_threads.script)在游戏进程中倒序填写相同输入，比较投影和排序。这里只测数值计算。[托管](omens/layers_custody.script)用实际人物外观和战斗批次检查交接、读档、重新入场，并在两种名册规模下核对现场人数和画片数。

- [同场交叉](omens/layers_cross.script)沿用盾墙存档，前 120 帧同步摆放法术和真实器影，第 72 帧按授予入口进阶。后 120 帧两张斜率相反的透明画片交叉。按每秒 12 帧观看。比较第 149 与 151 帧、第 209 与 211 帧，检查画面中心是否整片跳色。区域为原图左上角起横向 [552,842)、纵向 [196,360)，任一通道差至少 25 就计一个变化像素。
- [实物模型](omens/layers_model.script)把当前法宝的原精灵挤出为实体，以相同屏幕位置穿过盾墙前后，检查退场释放。[风柱](omens/layers_wind.script)前 90 帧按脚本推进风眼轮次，再调用正式退云入口检查消散。两个场景均为画面验证，不结算攻击或渡劫成败。

- [炎柱](omens/layers_pillar.script)复用盾墙存档，两次落点分别在墙后和墙前。前后各 32 帧，取第 11 和 43 帧核对柱身、火星与墙面，回收后确认相机提交量恢复。
- 正式施放走独立环境下的 `dev.py exec --timeout 360 -- python3 Scripts/SpellDemos/demo_spell.py Cultiway.FireballSeal --scope all --cases base --zoom 12 --pixel-export --fps 24 --output "$out/fire"`。对直接启动世界法术的来源，同时核对施法者和该次序列的作用域，从 `executionLog` 读取实际启动，再用导出的 `record.json` 核对出手、接触与伤害。受理或扣费本身不能证明已出手。

## 百艺画稿与回执

沿用上节的独立环境、`runner`、`out` 和盾墙存档。跨版本复用同一份输入，同一组演员的职业、镜头和时点由脚本固定。第三位人物由游戏创建，服色和环境小物可能随开局变化。

```sh
python3 "$runner" arts_idle "$out" --sample "$out/layers_sample"
python3 "$runner" arts_show "$out" --sample "$out/layers_sample"
python3 "$runner" arts_pair "$out" --sample "$out/layers_sample"
python3 "$runner" arts_meet "$out" --sample "$out/layers_sample"
python3 "$runner" arts_album "$out" --sample "$out/layers_sample"
python3 "$runner" arts_fair "$out" --sample "$out/layers_sample"
python3 "$runner" arts_court "$out" --sample "$out/layers_sample"
python3 "$runner" arts_realms "$out" --sample "$out/layers_sample"
python3 "$runner" arts_receipts "$out"
python3 "$runner" arts_lesson "$out"
python3 "$runner" arts_pressure "$out"
python3 "$runner" arts_rooms "$out"
python3 "$runner" arts_threads "$out"
python3 "$runner" arts_crowd "$out"
python3 "$runner" art_worlds "$out"
python3 "$runner" art_custody "$out"
python3 "$runner" art_compare "$out"
python3 "$runner" relic_transfer "$out"
```

- [八组同机位](omens/arts_show.script)每组三人，按[工课表](omens/arts_roles.inc)走兴趣选课。每组 72 帧，每秒 20 帧，第 18 帧提交结果画稿。用 `arts_idle` 可在原机位全程只看随身物。只演示外观，不发放物品。对比前后两份 `story.tsv` 的时钟和三个脚点。
- 六门近景 `arts_pair` 沿用同一对人物，各组前六秒不施法，第 120 帧行艺，三组各 180 帧。其余十八门用 `arts_album`，九组各 160 帧，每组前五秒看常驻，第 100 帧行艺。跨版本比较时按时钟、两人的脚点和修法逐帧核对。[临水集会](omens/arts_meet.script)固定相机半高十格，预置十二名同道和六名路人。`arts_fair` 放置十八门各一人和六名路人，脚本给出目的地和行艺时点，实际走路由游戏处理。`arts_court` 复用集会布景和缩放，固定脚点逐帧推进游戏时钟看常驻。帧率用记录中的游戏时钟换算。
- [十九门五境](omens/arts_realms.script)同机位并排五人，预置兴趣和境界，每门三秒共 1140 帧。用于看常驻外观，未演示自然晋升。
- [验收与传印](omens/arts_receipts.script)从同一存档改变赤晶浊度，推进工时，核对退件、工钱和持印代数。[丹医授业](omens/arts_lesson.script)检查师徒来路、二代身份和读档，授法不能平添丹药或完工次数。
- [密集交接](omens/arts_pressure.script)让 240 人站在 60 处，连续四轮提交授业、失手、交印与托付画稿。核对重复提交、每界和局部限额、串并行一致、到期和读档退场。仅压测画面，未给这批人结算交易。另用 `art_custody`、`trade_custody` 检查百万和一亿人口名册的分批处理与实人恢复。
- [洞天交替](omens/arts_rooms.script)两座洞天各入十二人，入口同格只保留一个完整随身物，当前人物离场后再看下一人。切回主图检查残留。
- [逐笔核对](omens/arts_threads.script)在 1、4、8 个工作线程上用相同相位倒序生成主形、实作和部件。手绘画稿另查各相位的笔画、显隐和变化，低精度另查主体是否保留。[同屏试验](omens/arts_crowd.script)在实际游戏镜头切近、切远、切回，核对常驻人数和工作池的逐笔结果。
- [洞天诊疗](omens/art_worlds.script)检查人物和画稿随焦点进出、停钟和读档。[入册候火](omens/art_custody.script)核对名册里不代工、原批回到原人，真实人物数量和画面不随统计名册膨胀。
- [丹医同档](omens/art_compare.script)预置境界、伤势与材料，在正式操作之间补足工时。只有愿意赠药的一支可以取用丹药、完成回访。[旧剑交接](omens/relic_transfer.script)先传同一把旧剑，仅一支补给修料。以道具原批、持有者、磨损和回访记录核对实际结果。
