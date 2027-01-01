# 诸天万法实机试招

游戏规则见[招式编排](../../../Doc/系统/法术/招式编排.md)。这里借用[演武脚本](../folio)、[六脉的站位](../schools)与[原有的技能测试](../../SpellDemos)。模块入口只生成试场、记录和影集，正式游戏不加载这些脚本。

## 只看一招

下面从仓库根目录运行。沿用[实机验证](../../../Doc/开发指南/实机验证.md)里的独立游戏。试场会载入演武世界、替换地形并临时安排人物，不使用玩家存档。每次改了游戏代码都要重启独立游戏。每份试场同一时刻只跑一个游戏命令。

```bash
J=Scripts/Experiments/scrolls
Q=artifacts/scrolls
python3 .agents/skills/develop/scripts/dev.py start
python3 -Bu "$J/reprise.py" catalog steel knaves bindings
python3 -Bu "$J/pressure.py" board-0
python3 -Bu "$J/reprise.py" post-sabre-13 words-sabre-13 ranks-sabre-13
python3 -B "$J/reel.py" sabre --pick=part_sea
```

在有 FFmpeg 和 ffprobe 的 Linux 试场，逐招实拍、同境改作、自主交锋、密集对照与共用同一相机的实地试招默认按整批录成无损视频。设备不支持异步取帧时可在单场命令前设 `CULTIWAY_FILM_MODE=jpg`，批次用 `--jpg`。

这是分江的金丹原式、同境两种成品和其他四境。用试场目录里的 `proof.json` 对照题签。输出位于用户视频目录下的 `Cultiway-诸天万法-全卷`。合片用 FFmpeg、ffprobe、Pillow 与 Noto 简繁中文字体，字形文件路径见 [reel.py](reel.py)。没有旧片也能拍现版，同一目录有对应旧片时才合成前后对照。源帧收走以后要重剪某格，先重拍这一格。

| 要看什么 | 入口 |
| --- | --- |
| 各门原术与战技 | `post-门路-序号` 里的序号从零开始，对应实机目录里本门的 `lessons`。普通进阶、巨相、旁支和接招从本门最后一门原术之后接着编号。 |
| 各境同名原术 | 将前缀换为 `ranks`，末尾加 `-t3` 可单独拍第三次进境。中间一格共用 `post` 的金丹原片，法师和骑士共用各自第八阶原片。实际入门有条件时保留被拒绝的原样。 |
| 同境不同词条 | 前缀用 `words`，可加 `-w0` 或 `-w1`。先按原术支持的词条选，带回锋的看回锋，能改起点的换起点，只有蓄力可改的保留真实蓄势。持械战技由 [steel.py](steel.py) 选改编与接法。 |
| 六脉 | [precursor.py](precursor.py) 的 `direct` 后跟原术场名，如 `words-stones-6`。[returning.py](returning.py) 的 `take post` 录原有各卷的进阶与旁支。 |
| 天地、通用与卷外 | [appendix.txt](appendix.txt) 列何种试场能满足依托，`appendix.py post-rivers-10` 可试归渊困蛟。药物、营生和物件在场内先按原流程备齐。原有营火、楼房、阵地和受术者会实际占地，发生干扰时分开读回同一原岸。 |
| 同门对比 | 影集选一门术，点「同门辨招」。两种术都取本次实录的右格，隐去名字后可以切换灰度、逐格走或揭名。不同招式各按其真实射程取景。 |

## 批量录制

整卷按[待补镜头](crew.py)分场。先看清单，只有缺镜头、出手未完成、同机位不一致、配方变更或登记过重画范围的条目需要重新录。已经验过的逐图素材仍可直接与新视频同框。片中保持每秒 20 帧，比较时从蓄势起点对齐，实战另按真实时间跟拍。

```bash
python3 -B "$J/crew.py" lessons wood ice --plan
python3 -B "$J/crew.py" healthy 0 1 29 --plan
python3 -B "$J/crew.py" finish --plan
```

只动一套形体时，按术名或登记号检查[引用它的招式](refresh.py)。例如下面会找到抱山印、翻山坠、叠嶂横空、落岳陷泽、五岳镇天。时间标记在改动完成、补录开始前只建一次，本次中断后继续沿用。新回执所指的原片缺失、长度不符或帧号超界时，相关镜头会重新进入队列。只想查看所有相关镜头时可省略 `--since`。

```bash
python3 -B "$J/crew.py" changed 抱山印 --plan
touch "$Q/山体改定"
python3 -Bu "$J/crew.py" changed v4.peak_seal --since "$Q/山体改定" --lanes default ink2 ink3
```

按原术、主线和后招的引用、持械接法中的前后两式找出受影响的同机位镜头。原来要拆场的仍拆，未改的同门和重制前的原片不动。相同术名对应多个登记时，命令会列出编号供选择。若改动影响人物的选招、装配或群战，另选对应的实战场次。只有元数据与新回执一致且成片仍在时，排版才跳过该片。

场间相互影响时，可用 `python3 -Bu "$J/crew.py" pick post-sabre-17 post-elixir-11 --lanes ink2 ink3` 在各自原岸上重开两个独立镜头。旧片另起对应的游戏版本，单独选 `pre` 场次。

主试场单独录制可直接去掉 `--plan`。想同时录制，先按[独立游戏](../../../.agents/skills/develop/SKILL.md)用同一份代码启动其他临时副本，每一份都要有相同的演武开局。下面的命令假定三份游戏已经启动且空闲。主试场和临时副本各自使用本次启动的输出目录，复制开局时只取同一版本的演武地图。一个游戏一次只接一场。切换代码前全部停止。

```bash
python3 -Bu "$J/crew.py" finish --lanes default ink2 ink3
python3 -B "$J/editions.py" list
python3 -B "$J/chronicles.py" status
python3 -B "$J/refusal.py" status
```

- `finish` 先接按现行招谱重打的对局与满血场，再接成品的境界、词条和反制缺项。也可各自用 `round`、`healthy`、`lessons`、`test`。重制前后分别用 `pre` 和 `post`，依据 [revision.py](revision.py) 逐格重拍。使用 `CULTIWAY_FILM_PAUSE` 指定一个原本不存在的文件路径，需要停时才创建它。各路先保存当前完整一批，再停止领取。换一条新路径后用同一命令接着补。
- 能连续施放的境界和词条格同门最多一批 18 格，依托较多的最多 12 格。前一场留下燃烧、地形、病案或建筑会改变下一场时，分别读入同一份开局。封术验证复用实拍的站位和依托，按最终采用的场次与样本号挑选。新放进原岸的随行者先经原版登记，再试是否受理。
- [相机](film.inc)按提交顺序保留五个画面位置。游戏线程只负责真实相机和读取已完成的数据，后台按序写入 FFmpeg。没有空位时等待，超时、显存读取失败或进程异常时停止收片。只在取帧时临时解除显示上限，成功或失败都归还相机与原上限。既有游戏规则、模拟线程、世界速度和人物行动不由写片线程访问。
- 同一场直接得到一份无损的 `take.mkv`，每秒留一个可定位的关键帧。[收片](film.py)核对尺寸、帧率、帧数和最后一格，保留 `footage.json` 与原施放回执。同盘归档复用同一份数据，回收副本后仍可读取。未通过的试场保留日志。系统不支持异步取帧或缺少 FFmpeg 编码器时，使用 `--jpg`。旧式试场也可设置 `CULTIWAY_FILM_MODE=video` 和 `CULTIWAY_FILM_INSTANCE=ink2` 选用同一套取帧与分流。
- [归档旧素材](pack_frames.py) 沿用原片的帧号、色彩和起止时刻。可先用 `python3 -Bu "$J/pack_frames.py" pre fight trials --limit 2` 试算。只对本次演武留下、已停止写入的素材加 `--replace`。读取回执内每一帧，对照归档前后解码数据，核对内容相同、占用降低和源文件未被改动才回收对应逐图文件。计时比较用的逐图基线单独保留。
- [同批计时](throughput.py)用三个已就绪且空闲的游戏。执行 `python3 -Bu "$J/throughput.py" all default ink2 ink3`。木、冰、土各 18 格，逐图单路、直出单路、合批单路、合批并行分别计时。开始接片到归档结束计入耗时，游戏启动和成片排版另算。对照摄像机、脚点、境界、费用、释放和扣血。记录介质的去重字节，单列原片与含归档占用。游戏本身的性能另在没有录像负担的情况下测量。
- 自然分批时下一格遇到的人物体质可能不同。另用 `python3 -Bu "$J/throughput.py" all --fixed` 将人物编号、初始气血、位置和随机数逐格对齐。候场者留在场外，测试起手前检查近处没有其他人。观测窗口按上一组最长动作预留，超过窗口仍录到底并标出差异。计时对照单列，不替换影集中的自然镜头。可用 `python3 -B "$J/throughput.py" report --fixed` 从原回执重做逐格对照。把每次人物触点、伤害对象与时刻、扣血数值和地块处理批次分开核对。目标脚下最终地类相同不能推断整片地表相同。

### 怎样把人物也固定下来

计时的四种录制方式可以使用同一批真人。用上面的三路计时先确定观测窗口。`throughput.py prepare` 从主试场生成一份 18 对真人的存档，返回 `fieldPath`。把这一个 `scroll-players` 目录原样复制给另外两份游戏本轮启动的输出目录。三份游戏各读自己的副本，不共用可写存档。

```bash
python3 -Bu "$J/throughput.py" prepare
# 另外两份游戏也放好相同的 scroll-players 后执行
python3 -Bu "$J/throughput.py" all default ink2 ink3 --seated
python3 -B "$J/throughput.py" report --seated
```

只设随机种子时，即使气血、编号和境界相同，出生时得到的五行精通和抗性仍有可能不同。另用 `python3 -Bu "$J/throughput.py" surface` 从同一存档连续复演两遍冰道，保留每一拍世界运行，省去取帧和写片。只重读记录时用 `surface-report`。同档对照逐格检查这些数值，候场静坐状态在读档前登记。记录出手时和收势时场中 33 × 21 格里所有结冰位置。比较地块回执和结冰结果时，留意上一格已经改变的地表和游戏本身的融冰。保留实际差异，不能为方便对齐而替游戏清除冰面。重新取景时，依赖实际地表的术仍各自读回最初的场地。

### 留用原片与节省空间

新录直接写成无损视频。需要长期保留、以后还会逐格重剪的直出原片，可在试场停写之后另用 `python3 -Bu "$J/pack_frames.py" fight lesson --direct --limit 2` 估算归档大小。加 `--replace` 逐段归档。先对照原分辨率、所有三色像素、帧率和总帧数，确认缩小后才替换这一份归档。保留原始收片大小、内容校验值、镜头回执和每秒可定位的关键帧。逐图原片沿用上文的普通归档方式。两种方式都不处理计时基线，也不改变成片和重新取景的判断。计时场次单独进行，暂停归档、排片和便携版转码。

## 整卷取景

本轮按登记编号去重。861 门四代原术与 67 项持械战技分开数。进阶 293、顶阶巨相 81、旁支 134、持械接法 18。六脉原有的 65 门已包含在内，沿用前录入口。同一境界的原式和两种词条组合只算一门。

- 两版分别保留各自的 `catalog/all.json`、`steel/forms.json` 和 `knaves/paths.json`。旧登记位于 `artifacts/scrolls/archive/`。新旧配方可能不同，按卷内位置和原术对应，装配与受理按各自版本的登记检查。换版本先停游戏，切到对应代码再启动。拍旧片时用 `pre`，也要在旧版生成演武地图，不能把新版卷册当旧档读进去。这个目录只作实录对照，不参与存档迁移。
- 分场前后检查场中有没有前一招留在地上的物件，核对开局、展开、收势。地景试招会检查实际落脚与瞄准处是否被新生的洞天入口遮住。遇到遮挡在干净的试场重录，保留游戏里正常的受阻和伤损。前录所用的近身距离与画幅在生成该场脚本后归还，不能沿用到同一游戏接到的下一门术。
- 画幅由 [framing.py](framing.py) 和 [stage.py](stage.py) 统一。相同的岸、树、空地和地块提供参照。屏蔽心情图标只影响相机取帧。离体法术的云发、天降给镜头预留上方空间。同一组的摄像机位置、缩放、施法站位及目标都可在逐格记录中核查。弃子指向本人棋阵的那枚实子，固定的是人和阵心，实子随阵幅移位。
- 正片在 `artifacts/scrolls/` 留有每场生成的脚本、游戏日志和回执。控制台的 `CHECK`、`ERROR` 都需看对应日志。演武脚本可以继续录别的术，退出码不能代替回执。`reel.py` 只收已出手且完成收势的录像和真实拒绝的门槛格。每秒二十帧，短格收势后标明定格。试场按画面与本场世界时间之差核对时长。
- [takes.py](takes.py) 的 `all` 只含第一至十六卷。加拍天地和卷外用 [retakes.py](retakes.py)，六脉单独走上述入口。现有素材没改的格子直接用检查与补录命令，避免重录整个项目。

```bash
python3 -B "$J/framing.py" list all post words ranks opening
python3 -B "$J/audit.py" check all post words ranks
python3 -B "$J/armtest.py" list all post words ranks
python3 -B "$J/extra_reels.py" list post,words,ranks,opening
python3 -B "$J/continuity.py" list
```

前四项缺少某格时，将相应的 `list` 或 `check` 换成 `fix`。确认旧片和现版都齐备后再用 `continuity.py publish` 导出全量记录。它逐格核对 1,454 条前后、1,454 条同境、1,373 条不同境界、87 条各境所学。81 种最高阶巨相单看本阶改法及各境所学。

### 进阶、旁支、巨相和持械接法

[改谱与各境](editions.py)在现版原片可用后另拍。先查每门成品的原件、两至三份改作、实际阵位、火候与力道。单式其中一格优先换锋路或发力，群阵优先看抢先和蓄息怎样改变换阵。若还有原谱和前两格未出现的打法，再取一份合法改作，单独对照回扫、分锋、生长、变更来路或留阵。持械只换接出的后半招。能否施用仍须在试场由本人验过。保持原阵与后招时会另核对人物能否借形。替换实质词条时由出手本身决定动作。持械接法保留前半招和受理条件，把不同编法放进后半招。画面中若未接出，用回执找原因。

```bash
python3 -Bu "$J/editions.py" prepare
python3 -Bu "$J/editions.py" direct lesson-sabre-2w0-2w1-2t4
python3 -Bu "$J/editions.py" take
python3 -Bu "$J/editions.py" list
python3 -Bu "$J/editions.py" publish
```

单个例子给江断两岸换两种编法，再让化神刀修用同一本原谱。卷内序号从零起。缺格用 `fix` 从同一河岸补录。每门术的主片、词条片和各境片保持相同镜位。分江的浪头、伏月的圆心和画桥的实桥另见 `turns.py`。

## 验证什么

- [motion_book.py](motion_book.py) 读取装配回执。[gradation.py](gradation.py) 的 `take` 固定颜色与尺寸，给同门相邻两阶换相同的方向和时刻，检查部件坐标和画层。再按开阵时的完整席位表分别只保留第一位、中位和末位。与[屏前实测](colonnade.py)合看，后者逐拍把阵席表同游戏里的法体核对。这一项用于找需要复看的候选，不把笔画不相等当作画面一定好认。
- [refusal.py](refusal.py) 的 `fix` 以确定成功的现版试场为底，探查远处空地、同等战力封术和解封后再出手。拒绝前后同时查资源和气血。已有成功回执时用 `publish` 生成表。这里的试探仅发生在独立复验中，不混入正片。
- [turns.py](turns.py) 固定镜位，把来敌换到正北、正南、东北、正西、正东。火镰另试等距隔墙。[agency.py](agency.py) 比较借水、借火、寄印、法身、灵兽、机关和法宝的实际出手点。两项依次用 `take`、`report`、`render` 录制、查回执和出片。
- [ferry.py](ferry.py) 让两门术在渡口按固定时点交手，比较影身能否挨刀、藏影是否被揭破、横刀能否截住火球。个人斗法和群战另录。用 [scarp.py](scarp.py) 试地裂横纵斜向，以及铁墙或浅滩拦住单边的情况。两组使用 `take`、`report`、`render`。
- [vigil.py](vigil.py) 记录举矛和同样沿折线发力的器形。只读每帧已经交出的折点，核对矛尖与真实尖端、退场是否留物。[rebuff.py](rebuff.py) 比较退步后的四向排枪和跃步砸盾后四种不同的实战结果。对手在起跳后按预设方向移动，接续看实际伤损。
- [footprint.py](footprint.py) 用三组起手时机对照溯回与引风步。[airtime.py](airtime.py) 改变原版抛起的初速，看拨翎能否赶在落地前出手。[door.py](door.py) 分开测同伴与敌人过门，以及火球进出时停。
- [borders.py](borders.py) 在五种落区试内外边界。[circlet.py](circlet.py) 用内沿、外沿和挡墙试焰环。[interpose.py](interpose.py) 按真实来袭事件验证拦截、回击和落空。[cures.py](cures.py) 给同一个人挂一伤或数伤，逐项核对治疗后留下的症状。上述各项依次用 `take`、`report`、`render`，需要单组补拍时先查各脚本的参数。
- [colonnade.py](colonnade.py) 让对手架起灵屏，逐拍检查阵中实际留存、已经出发和画稿中的原位。另用 [resonance.py](resonance.py) 测洞天内改谱和在途保存恢复。两项均从 `take` 开始，按 `report` 看结果。廊桥实拍另有 `render`。
- [joins.py](joins.py) 的 `both` 授合参，再看缺少辅修时的结果。[unions.py](unions.py) 逐对检查资源、实物、灵兽形貌与机关移动。追招的受理、离手、撞到和真正造成影响由 [outcomes.py](outcomes.py) 分开记录。落点修订前的在场记录另存为 `first-grounds.json`、`reach-*-single`。它们属于本轮中途的改法对照，不能充当重制前的全库基线。
- [landing.py](landing.py) 分开放行和阻挡。[sideclock.py](sideclock.py) 在活动洞天出手，主图同位留一人，旁界停钟，分别做不停机、保存一次和保存两次。[fracture.py](fracture.py) 先 `take` 再 `compose`，破阵后一份现场向前走，另一份读档再走，前后两侧的受击者分别计数。
- [shelter.py](shelter.py) 安排三次错时御剑，第一剑被挡时保存。比较另外两剑是否继续、消耗的挡力和挡面消失时刻。[breach_book.py](breach_book.py) 从廊桥试场找灵屏已受力、阵中已缺位、两边都能独立保存的时点。两侧前半共用存点以前的原帧，随后分别现场继续与读回再看。先运行 `take`，查 `report`，再按实际出现的时点选场 `render`。
- [weapon_contact.py](weapon_contact.py) 从保留的触身未接片段和最近通过的片段里，按技法、词条、站位、境界、首耗与镜位配对。真实结算用前招施放号、对象和接触时刻核对。早期没有记下结算时只列观察到的气血差，不推断免疫或护盾。
- [glass.py](glass.py) 的 `glass-start` 在洞天准备两人和一座停钟旁界。`suite` 用同一份开局录取火球、凝锋剑气和四锋剑阵的碰撞结果，比较途中读回、连续读回、镜碎后的最后一批触点与已铺开的霜地。错过拦截时段的来招应直接穿过。用 `report` 核对两边各自的费用、释放、受伤时点及退场后的残留。时刻取自当地时钟，按当地更新间隔取样。[实地取景](mirror_stage.py)用同一开局，先用 `take`，后用 `render`。画面上下两组分别对照火球错时入场与双翼衔锋的回程。
- [lineages.py](lineages.py) 试合参入洞天、入籍和回场。另可用 `reprise.py ledger-3-sabre` 单试刀修。[transmission.py](transmission.py) 检查面授、讲道、著书、读书后的实用。后台入册与在场妖修分别记录，不用招式总数代替人口数。
- [winter.py](winter.py) 的 `seal` 在独立游戏输出里按正常流程保存，再把试场副本留在 `artifacts/scrolls/winter-books`。同一版游戏重启后把其中的 `scroll-winter-*` 复制到这次游戏的输出目录，执行 `winter.py read`、`winter.py report`。对照会检查进程不同、在途敌我身份、候发数、灵力、两界时钟和书中所学。
- [findings.py](findings.py) 从真实记录汇总。也能单独运行某一项，如 `findings.py clocks`、`findings.py fractures`。逐帧笔画和瞬时余光不进存档。在途可保存的边界见[四代法术](../../../Doc/系统/法术/四代法术.md)。

### 一记来剑怎样结算

同一片场地上，三名守岸人和持盾人同时入场。用 `interpose.py take` 先拍迎面、偏开与错时三招。`higher` 只给无实伤组再换一档修为或守方余力。用 `misc` 拍画壁两档来招，用 `layers` 补齐法器承力的正挡、侧挡和背挡，最后用 `render` 输出挡面片和逐拍表。圣者施魔力弹的另一组用 `dispatch render`。试招不以血条变化代替触身和反照。出招取付费那一路的修为，兼修者另记人物战力。

护身法器在人物进场后接入。每拍读它实际存在的护力项，第一次接入时的数值单列。承伤按人物实际吸收的通知记，同一击有可能既耗护力又使人受伤，恢复按两拍之间的储备差与本拍实耗回算。核对初始护力加恢复、减实耗，是否等于收势余力。测量只在试场期间订阅，用完立即解除。

`ferry.py take image nearer` 让刀修在渡口相距零点六一格的两个位置先后出手。同一拍拔刀，近位的残影先命中，对手未受理，远位才有挥空。影身按召出的活人编号确认第一记承伤，再核对余劲有没有打到本体。试场没有替影身停步或改血。

### 复验同一处地面与不同世界

[wetland.py](wetland.py) 让主图和一座暂停的洞天在同一坐标都有水。施法者所在的洞天分别试干土、施放前退水、远水、常有浅滩和第一锋后退水。预检、支付、当地出手和实际扣血分别记录。取洞天自己的回执，主图上的施法记录只核对是否串场。

[restage.py](restage.py) 的 `pick` 可按录制名补单个镜头。已经改变地貌的术要在相同的新图分别拍摄，尤其是余火、冻面和护幕。不清除仍在生效的规则来让下一式通过。若地块取景这一格被拒绝，查看本次生成的 `denied.txt`，其中一并记录燃烧、术后余火和拒绝前后的消耗。

```bash
python3 -Bu "$J/wetland.py" take
python3 -B "$J/wetland.py" report
python3 -Bu "$J/restage.py" pick words-tile-25-w0 words-tile-25-w1
python3 -Bu "$J/turns.py" take shoe slip crack kiln star
python3 -B "$J/turns.py" report shoe slip crack kiln star
```

## 性能和并行

`pressure.py board-1 board-24 board-64` 先保存对应规模的场地和人员。两个版本做等量计时时，用 `neutral-1 neutral-24 neutral-64` 另存尚无人物成品的演武地形，开局由各版实授同一组术。计时、录像、额外逐笔检查分别跑。演武地形清空默认练习卷的步骤只用在两版计时上，实际回城、洞天、传承和在途存读均使用正常世界。

```bash
python3 -Bu "$J/pressure.py" pressure-proof-choir-24-0-0 pressure-proof-choir-24-1-0 pressure-proof-choir-24-4-0 pressure-proof-choir-24-8-0 pressure-proof-choir-24-0-100000000
python3 -B "$J/pressure_reading.py" parity proof 24
```

这是二十四人在同一场地混施八门顶阶术。额外检查只调整这批画稿分成几个连续区间，执行与回收仍由游戏工作池负责。整场参与过的线程与实际同时绘制峰值分别记。最后一项增加一亿汇总人口，不会产生一亿个在场人物。计时用 `pressure-now0-choir-24-0-0-common` 一类的场名，每版各取三轮。加 `-film` 才会取帧。设置 `CULTIWAY_FILM_MODE=video` 可让密集场景直接出片，计时场和并行复核场都不启动编码器。两版输入人数、所学、施放、实伤及退场后遗留一起列出。

比较改画与复用的开销时，用 `pressure_reading.py profile then reedbay 3 now`。其中 `then`、`reedbay`、`now` 分别指重制前、定稿、重制后尚未复用空画稿的三批试场。录入时按重制前、优化前、定稿排列。对照要求同一组内逐人费用、施放、伤害、状态、地块变化和拦截结果完全一致。每轮先算当轮有效帧的中位、95 分位和最大耗时，再按同一指标取三轮中位数。

## 自主斗法与出片

[duels.py](duels.py) 只在入场前处理授法、装备、储备、站位与敌我，开场后只跟拍。原实录的准备条件保存在 [battles.txt](battles.txt)。`endurance.py shoot 0` 录第一组满血开战。上限 315 秒，胜负、停手、脱战与未决分别标明。原本就满血的四组法师另从 8.2 格开场。记录中的供力取自本人的当前修炼体系。

[assembly.py](assembly.py) 的 `take` 安排三对三和四对四，`report` 查看实际出招与结果，`render` 输出群战。`take crossing` 与 `take ford` 采用相同开局，前者延长观战上限，分别记录胜负、脱战与到时未决。人的编号按开场队列，战后从相机拍到的落脚坐标定位，影集可以单选一人标记。远离镜头时标记移到全场图，离场即止。交手记录可按人和招名筛选，点已用招名回到第一次出手前半秒。召唤物能在场行动，独立记在施术回执里，不补入原来队列。

[chronicles.py](chronicles.py) 以实际施放编号核对每个早期场次，接法变过的标成改谱前。`fix` 使用相同对手、开局气血、起手供力与距离再授现行术谱，不能把没有实际出过的招放进时间轴。若原局按满血初始化，再战按原片记录的开局气血准备，保持个体原有上限，另有全员满血组。总目里的「直达斗法」只取现谱单挑中本人确已学会并亲自用出的招式。先取满血场，再取最早出现的一次，链接带上实际出手时间。分册也按同一条时间记录跳到原场。未被人物选用的原术可回逐招入口单看。

```bash
python3 -B "$J/bouts.py" --round
python3 -B "$J/bouts.py" --healthy
python3 -B "$J/reel.py" all
python3 -B "$J/reel.py" 17,18
python3 -B "$J/reel.py" 0
python3 -B "$J/editions.py" publish
python3 -B "$J/folio_book.py" --partial --brief
python3 -B "$J/selection.py" short render
python3 -B "$J/selection.py" long render
python3 -B "$J/folio_book.py"
python3 -B "$J/tally.py"
python3 -B "$J/screening.py" --decode
```

[tally.py](tally.py) 从正式动作与法术回执分开汇总同境词条实效。法体的实伤逐条取已扣气血，同一人被反复扫到时按编号只算一人。持械与法术可能登记同一次命中，整段另列预置对手的气血差。生效次数、碰触人数和实际伤损不能相加。

逐门片的交接时间、位置和来源记录保存在 `artifacts/scrolls/edited`。影集不依赖外部网站、播放器插件或游戏进程。合辑只把已有整段试招连起来，章回题签另排，静音保留原速。生成选映后再制一次影集目录，可从选映章节跳回原片。完整分辨率的影片与便携本分开存放。`compact.py` 加 `--pause 路径`，该文件出现后只完成已开工的片段。移除标记后用原命令续做，避免与不带录像的性能试验抢占计算资源。

[便携本分册](volumes.py)按转码后的实际大小整卷划分。首册收选映、前录、实地试招和群战，单人对决按对阵分组。给每一册填上本地入口后，用 `folio_book.py --layout` 输出分册，`--gather` 只归拢短片，保留每段的字节起止。用 `screening.py --portable` 和 `--books` 对照原片时轴、目录跳转和每段字节。逐格放大只改变观察范围，不改变动作速度。
