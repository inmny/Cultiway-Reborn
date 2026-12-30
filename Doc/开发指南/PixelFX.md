# PixelFX 与世界画层


地图特效共用 [WorldEffects.shader](../../Content/ShaderSources/WorldEffects.shader)。画布按世界中的遮挡顺序和混合方式提交，同层法术、贴身状态和像素素材可以进入同一个批次。着色器按复用的画法引用源码文件，每个引用文件都进入同一个渲染通道。

| 要找什么 | 从哪里看 |
| --- | --- |
| 状态动画 | [状态画面系统](../../Source/Content/Visuals/Status/RenderStatusAnimationSystem.cs)汇总同一人物的中毒、灼烧等状态，计算出现、反馈和结束时点。[中毒画法](../../Source/Content/Visuals/Status/StatusMotion.Materials.cs)和[其他状态的像素动作](../../Source/Content/Visuals/Status/StatusMotion.cs)集中在同一个目录。 |
| 招式的一次演出 | [毒矢画法](../../Source/Content/Combat/BasicSpells/VenomDartDrawing.cs)负责出手、飞行和触点。[毒矢玩法](../../Source/Content/Combat/SkillV4/VenomDartV4.cs)在确认伤害后才应用中毒，由状态画面接手。 |
| 合批 | [地图画布](../../Source/Core/Visuals/WorldEffects/PixelWorldCanvas.cs)记录位置和形状。[共用画层](../../Source/Core/Visuals/WorldEffects/PixelWorldSharedLayers.cs)汇总相同世界节点、排序层和顺序的画布。像素轮廓、材质和裁边由显卡计算。 |
| 修仙地图效果 | [突破演出](../../Source/Content/Visuals/BreakthroughDrawing.cs)从共用进阶入口读取仙道、魔法、骑士和妖修的成功结果，并按各自进度成形和退场。[常驻境界](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.cs)直接读取角色拥有的全部体系与灵根。[共用像素素材](../../Source/Content/Visuals/CultivationInk.cs)也用于闭关、灵根雨、飞行与灵穴征兆。 |
| 万法阁 | [内置画法](../../Source/Content/Visuals/PixelFx/PixelFxPresentation.cs)与[创法组合](../../Source/Core/PixelFx/PixelComposition.cs)随模组编译。[形体预览](../../Source/Core/Visuals/Forms/FormVisualScene.cs)复用世界着色器。 |
| 活动组合模型 | [显卡投影](../规划/机缘道统/组合模型的显卡投影.md)使用 [FormProjection](../../Source/Core/Visuals/Forms/FormProjection.cs) 记录原始表面与数值色板，[图集批次](../../Source/Core/Visuals/Forms/FormDrawBatch.Projection.cs) 提交姿态，再由同一世界画层采样。需要真实像素的静态图鉴继续使用原光栅器。 |
| 可复用的材料 | [毒滴和毒斑](../../Content/ShaderSources/WorldEffectVenom.cginc)共用轮廓和明暗。火、雷、地表和天气画法由同一个着色器入口引用。 |

世界规则负责时点、位置和接触结果。画法专注于从这些资料生成演出。新增效果先看现有形状、噪声、裁边和颜色写法能否组合，每种真实遮挡顺序保留自己需要的画层。


## 用形体和材质组合画面

同一术由人物、符箓或器身发出时，先从本次施放读取出口、朝向和真实尺寸。画法不查人物境界，也不另算聚势和分化。沿用每格 12 个世界像素和 0.83 的高度投影。主图和洞天分别用自己的原点，演武使用独立窗口。

1. 在形态的准备、主体或已确认反馈中，取同一拍的轮廓、运动或触点。持续接触所需的上一次位置、已命中对象、拦截订阅归[战斗动作](../../Source/Content/Combat/SkillV4/WorldSpellCast.Motion.cs)或身体控制器。结束阵位时归还，不能寄存在画稿里。
2. 用 [InkPose](../../Source/Content/Visuals/PixelFx/SpellInk.cs) 交付投影后的中心与两条轴、时间、动作进度、材质尺度和种子。轴已经带实际大小。动态纹理用实例种子和本场时间取样。
3. 从 [WorldSpellBrush](../../Source/Content/Combat/SkillV4/WorldSpellBrush.Ink.cs) 的 `Paint` 组合笔法与色阶。`After` 留下短时反馈，传入本场持续秒数和足以覆盖飞散范围的边距。需要新材质时先用已有形状换色阶或叠层。形态不同才加新取样方法。
4. 新笔法只写数值笔画。不能访问人物、场地、摄像机、可变全局缓存或共用随机数。薄膜、尘土和地光可放人物后方，实体、亮缘和真实触点放前方。

| 画面 | 资料和挂点 | 生命周期和观察方法 |
| --- | --- | --- |
| [薄膜与金属边](../../Source/Content/Visuals/PixelFx/InkPatterns.Surfaces.cs) | 以实际挡面的水平和竖向半轴定椭圆，两层分开选色 | 翻立至收镜。侧视仍有薄边，反射闪光沿实际出射方向 |
| 岩面、扬尘与碎块 | 半径以已滚过的距离和当前法体半径中较小者为准，地影留在脚点 | 观察初生、滚动和停下后的碎石，切面转动时受光方向稳定 |
| [分支与喷流](../../Source/Content/Visuals/PixelFx/InkPatterns.Flows.cs) | 雷路用实际出口和命中点，喷流取扫掠棱柱的尖端和中段宽度 | 跳闪从上一触点开始，断焰从根部退出，落空不播扣血火星 |
| [运动中的火核与爆开](../../Source/Content/Visuals/PixelFx/InkPatterns.Heat.cs) | 火核取真实半径，尾长由投影速度和离手时间共同限制。火舌从根部翻卷，前缘消散后露出目标 | 看起手、小火球、斜射和绕身。遇障或被挡只在真实触点散开 |
| [相生](../../Source/Content/Combat/SkillV4/SpellSourceRuntime.Focus.cs)与[合束](../../Source/Content/Combat/SkillV4/SpellSourceRuntime.Ray.cs) | 旗阵和人物各取自己的供力点、光路和半宽。交接、收束与贯穿沿用同一组色阶，后一行沿前一行的余光展开 | 未供力的阵位不提前点亮。锁定后两侧边界保留至放行，回流跨过出手时刻仍与原阵位相接 |
| [汇聚、波纹与火星](../../Source/Content/Visuals/PixelFx/InkPatterns.cs) | 准备读出口，反馈读已确认事件，亮芯约一个基准像素起 | 对照相邻画格看发力和回暗，检查同一笔法换色阶后的效果 |

[场地批次](../../Source/Content/Combat/CombatCastBatch.cs)在确认接触后收集可见画稿。每次推进不超过八份时顺序计算，更多时由共用工作池按八份分段，同步汇合后按登记顺序写回画布。镜头外不生成新笔画，远景和高负载优先减少支线、碎片和表面细纹。按场地复用最多 128 份常态输出缓冲，超出的当拍用完释放。队列在每次推进结束时清空，关场同时释放缓冲。名册居民没有新增逐人数据，短时笔画不写存档。

[实机验证脚本](../../Scripts/UiTests/verify_spell_ink.script)同时开两个演武场，逐拍比较开启与关闭新笔法时的事件、出手、扣血、移动和拦截，再检查符箓预付、齐发和中途关闭。主图录像另按同一场景、境界和世界秒比较，角色外观可随世界生成变化。

### 载体与画面分级

载体给出[出口运动](../../Source/Content/Visuals/PixelFx/InkPatterns.Outlet.cs)和实际挂点。配方给出材质和法体，战斗回执决定是否出手和命中。新增载体优先从掌边、纸边、绕心、固定阵位、活动关节、由内向外中选择。新增配方无需登记载体与法术的组合。准备光只跟随首拍，释放后按确认位置回卷，不重新查询投送器、不延长动作。符纸的持有与消耗仍由预付流程负责。

通常从配方材质取起手色。若法术先后动用多种材料，形体可通过 [IOpeningInk](../../Source/Content/Combat/SkillV4/SpellSkin.cs) 给出第一拍的颜色。聚力与离手共同读取它，原配方的元素、伤害和接续条件照旧。例如五色神光从金行的银白色起势，水行以回卷显示牵引，木行分流，火行增亮，土行以琥珀色固定边界。

[画面批次](../../Source/Content/Visuals/PixelFx/SpellInk.cs)每个战场每次推进至多读取一次主镜头。局部场地先扣除场地偏移，演武直接使用独立画框。远景按投影大小减掉细纹，交锋密集时再按同拍形体数和投影轴长降低碎屑密度。画稿只由实际施放产生，名册和未入场人口不登记出口任务。

- 只用于点缀的画面调用 `Paint` 时传 `decoration: true`。每五格见方最多十份，每场每拍最多六十四份，附加笔画总计最多 1536 笔。超额以整份为单位舍弃。主体、真实触点和预警单独保留。该限额不代表整场所有画面的总笔数或帧率。
- 人物、相机、画层只由主线程接触。工作线程只读本拍姿态与色阶。核对模式用同一份输入串行重算，比较点位、顺序、颜色、宽度、透明度和前后层。平时关闭。暂停不推进，快进按本场时钟，换场清空样本和临时计数。
- [目录检查](../../Scripts/SpellDemos/README.md#法术画面目录)将实际演武的前后层分开采样。批量筛查后，按同机位查看可疑条目的起手、受力和收势。遮挡提示仍需结合实际地形、人物与法术作用判断。

[演武画框](../../Source/Content/Combat/SkillV4/SpellRehearsal.cs)给贴地作用留足下沿。定向场域按供力范围和完整射程取景。演武的[前后画层](../../Source/Core/Visuals/WorldEffects/PixelPreviewViewport.cs)各自保留一组图形缓冲，防止前景在显卡处理地面之前覆盖其多边形数据。排查矩形色块时，可在同一拍分别提交完整画面和单独地面，两次地面输出应一致。

检查遮挡时，把前景与实际脚点、身高和接触时刻一起看。命中、格挡和连续落雷会在多个离散时刻重合。持续遮住目标的水面、暗核、地火和砂层优先放到人物背后，翻起的水唇、火星、飞砂和真实受力放在前景。

### 旧术怎样接入

[施放执行器](../../Source/Core/Skills/Spells/SpellRunner.cs)在准备和主体绘制时调用[材质画笔](../../Source/Content/Combat/SkillV4/WorldSpellBrush.Scale.cs)。[材质选择](../../Source/Content/Combat/SkillV4/SpellSkin.cs)从配方读取材质，沿用施法源的已有色阶，为同一材料配上表面纹理和接触散落两种运动。按作用部位决定挂点，同一配方交给阵位或符箓后不用重新登记画法。

| 已有资料 | 取样方式 | 观察重点 |
| --- | --- | --- |
| 既有动作、分件模型、投射物 | 保留主体，用本拍半轴放置[材料纹理](../../Source/Content/Visuals/PixelFx/InkPatterns.Materials.cs)，准备时只点亮出口 | 看瞄点到落点、分片、飞行中断与恢复 |
| 移动、近战、附身 | 身法取脚点与实际速度，受力锋面只在通过遮挡检查的边段展开，贴身控制在身体附近 | 快速转向后不留错误连线。瞬发状态按回执起落 |
| 地表、场地作业 | 每拍最多抽八个已确认地格。地表的原绘制仍负责按格裁边。阵务只在实际交付后取落点 | 封闭地块、空目标不产生成功提示 |
| 自行给出精确形体的术 | 用 `IInkBody` 标出已提交主体，避开重复外接体。复用[屏面](../../Source/Content/Visuals/PixelFx/InkPatterns.Panels.cs)与[立体形状](../../Source/Content/Visuals/PixelFx/InkPatterns.Bodies.cs) | 砂螺用锥尖和锥长，升棱用六个投影顶点。水、冰、灵力屏障共用真实地面挡线 |
| 受击与退场 | [接触反馈](../../Source/Content/Combat/SkillV4/WorldSpellBrush.Impacts.cs)按受力方向、已确认的格挡、扣血或状态变化选画法 | 水珠、散叶、冰屑、火星的运动有区别，普通落空保留消散 |

装饰密度归当前战场的本次推进，互不使用其他世界的相机帧号或人物编号。规模增加时，纹理数量有上限。没有按全人口逐人登记的画面任务。自带碰撞或控制资料的原画稿仍按原时序维护，不得仅为镜头裁剪而释放。关闭组合画法只影响新画笔，不会停掉已有主体动画。

[目录验证](../../Scripts/UiTests/verify_spell_ink_catalog.script)按登记资料分出可演武和只在主图执行的配方。可演武的同一套输入开关新画笔逐拍对比，同时检查真实出手和收尾。[阵务验证](../../Scripts/UiTests/verify_spell_ink_fields.script)只在独立调试副本运行，分别准备有浊灵的地格、未成熟灵植、可解除的负面状态、未受控敌人、正在准备施法的敌人、有预留药材的未完成炉次。空放与未发生作用不能用来验收成功反馈。

## 从哪里取事件

[四代施放](../../Source/Content/Combat/SkillV4/WorldSpellCast.cs)按真实法体和回执绘制。专属施放由 [PixelWorldCast](../../Source/Content/Visuals/PixelFx/PixelWorldCast.cs) 管理自己的画稿。构造动作、接触、延迟伤害和收尾由 [PixelFxPresentation](../../Source/Content/Visuals/PixelFx/PixelFxPresentation.cs) 对接。内置效果随源码编译，运行中的实例由[效果运行时](../../Source/Core/PixelFx/EffectRuntime.cs)管理。

- 多帧主体只在位置或姿态变化时更新对应资料。地表与空中按遮挡关系分别提交，真实器身和持物保留清楚的轮廓。
- 出手读实际放出点，伤害反馈等扣血确认，阻挡读真实交点。持续状态从有效实例恢复。暂停、换图、读档和对象回收要覆盖挂点失效和结束后的余势。
- 像素制作细节见[像素动画](../../.agents/skills/pixelfx-authoring/references/pixel-animation.md)，录制见[接入与验收](../../.agents/skills/pixelfx-authoring/references/integration.md)。

## 战斗地影

原版地图、洞天和演武场在各自的地面画层绘制。用形体的世界坐标 `x、y` 作为垂足，离地高度 `z` 控制边缘和浓淡。垂足跟随实际朝向和位移。爆炸半径、落点预警、地面材质和拖尾各有自己的绘制时机，均不扩大投影。地影只参与显示。

| 画面来源 | 接入方式 |
|---|---|
| 常规离地法体 | [施放实例](../../Source/Core/Skills/Spells/SpellRunner.cs)把蓄势和出手时的同一帧交给[四代画笔](../../Source/Content/Combat/SkillV4/WorldSpellBrush.Shadows.cs)。默认由 `Measure` 的半轴和方向确定圆影或长影，纯地表、落区和穿戴另由原画稿表现。 |
| 自己有投影的画稿 | 形态声明 `ISpellShadowArt`，让原画稿控制从成形到碎裂的投影，避免重复。冰棱、水弹保留已有轮廓。[飞剑](../../Source/Content/Combat/SkillV4/SpiritBladeV4.cs)同拍读取剑柄和剑尖，使用带护手的刃影。 |
| 天云、法阵、虚门和法相 | [施法源](../../Source/Content/Combat/SkillV4/SpellSourceRuntime.cs)按实际出口位置投影。整片云的中心和地面位置沿同一时间线移动。独立投送头和已经离手的法体各自投影。 |
| 器物、构造和战技 | [地面画布](../../Source/Core/Visuals/WorldEffects/PixelWorldCanvas.cs)提供 `Shadow`、`ShadowEdge`、`ShadowModel`。分别传半长与半宽、同拍首尾、三个世界半轴。构造模型的绝对高度先减去地形高度。原版箭保留已有箭影，演武来箭从飞行位置补影。 |

[轮廓素材](../../Source/Core/Visuals/WorldEffects/PixelShadow.cs)共用四张 48 × 24 的像素图。地图画层按视口剔除，在同一个[渲染批次](../../Source/Core/Visuals/WorldEffects/PixelWorldBatch.cs)内限制相近垂足的累计浓度。每份可见投影送出一个四边形，沿用 `WorldEffects` 的图像采样和透明混合。新投影服从原版 `Config.shadows_active`。老画稿里与地面读招合绘的暗沿和落点仍由原画稿控制。

已有地面画布可直接提交世界坐标。独立的地影画布使用 `ShadowPlane`，在 `Clear` 之后写入，本帧用 `PublishShadows` 提交，随施放或世界一起释放。主图和演武场分别持有画布，只共用只读轮廓。用[地影实机检查](../../Scripts/UiTests/verify_combat_shadows.script)验证开关、移动、收势和手绘地影去重，再用[演武目录检查](../../Scripts/UiTests/verify_duel_world.script)验证正常施放、挡实与清场。

## 地面、空间和前景

| 画面 | 如何落笔 | 遮挡 |
| --- | --- | --- |
| 影子、法阵、突破落印、风眼 | 地面画布或 `MapSpriteEffects(…, ground: true)` | 地面在人物、建筑下方 |
| 技能、符箓、器影、器灵、魂体 | 由 [战斗画面](../../Source/Content/Combat/CombatSpatialVisualSystem.cs) 提交空间快照。人物来源带上 `depthOwner`，无主画片属于主图 | 与原版人物、建筑、模型逐像素比较深度 |
| 常驻境界、行功和异业余势 | [共用笔画](../../Source/Content/Visuals/PixelFx/WorldInkLayer.cs) 以每组实际脚点区分身前身后 | 近旁建筑仍能遮挡，两侧沿用原有姿态 |
| 灵根、冠印、升境纹样、退云 | [空间画片](../../Source/Core/Visuals/WorldEffects/WorldEffectBatch.cs) 用完整位置和两轴。旧的地图印记可用 `Elevate` 指明已加到纵坐标的高度，画完归零 | 轨道前后、离地高度分别保留，地图缩略图不变 |
| 头顶身份标记、地图提示 | 已投影的 [地图贴图](../../Source/Content/Visuals/MapSpriteEffects.cs) | 沿用明确的前景顺序 |

[画布](../../Source/Core/Visuals/WorldEffects/PixelWorldCanvas.cs) 的局部前景默认以放置点立起。物件层沿用地面顺序 `GroundOrder`，该顺序及其下方的画布贴地，更高的局部物件按支点背面处理。掌握落脚位置时，用 `Bind` 指定[落脚线](../../Source/Core/Visuals/WorldEffects/WorldPlane.cs)。竖立笔画用 `Upright`，飞行光束和拖尾用 `Along` 传入实际两端及原有高度比例，后续笔画沿用到下一次绑定或清空。跨场地大画布传 `spatial: true`，未绑定的笔画默认贴地。旧画布只提供整体中心时，局部深浅是近似值。画布使用原有密度、像素采样和裁边。演武画框仍按自己的镜头绘制。

[场景相机](../../Source/Core/Visuals/Forms/FormNativeScenePass.cs) 先取景，再把入镜的画片、笔画和实体映射到同一深度范围。画面纵坐标为地面纵坐标加投影高度，深度为地面纵坐标减投影高度。人物和墙面从脚点反推深度。实心像素写入深度，透明空隙不写。[画片与笔画](../../Content/ShaderSources/WorldDepth.shader) 和[模型](../../Content/ShaderSources/SpatialDepth.shader) 共用形体的透明合成。每个像素按透明度与远近累加颜色，透射率相乘，最后叠加纯亮光。交叉时两侧可以同时有不同的前后关系。多层透色是加权近似，不能当作按每层准确折射的玻璃。纯亮光受实色遮挡。两张临时纹理共用，按相机像素约 10 字节一像素，随该次合成释放。无需为每一层再拷贝屏幕。

一个来源复用一个画稿。主线程在同次更新内调用 `Begin(原点, 世界编号)`、`Image` 或 `Append`、`Publish`。位置相对原点，两个轴为完整边长。已有洞天地图坐标的快照沿用地图根，只加一次偏移。主图编号为零。空稿或退场用 `Clear`，换图撤下全部来源，读档重新取景。只对入镜画片整理同位笔顺，三角面无需按中心排序。工作线程处理数值采样，不读游戏对象，主线程取材与提交。内存按可见高峰复用，不遍历人口名册，不增加存档字段。复现实验见[实机脚本说明](../../Scripts/Experiments/README.md#世界画层与遮挡)。

## 百艺的常驻与实作

茶修、灵厨都从饮食悟道，育蜂师、灵植师都照料生灵。选外观时看正在修的工课，境界和修法大类仍沿用原有数据。同一个人走动时炉随步移，正式开炉时由随身炉接手，收丹后随身炉回位。画面取自手艺已经发生的事情，不会因为出现一枚丹影就往背包里放药。

| 需要改什么 | 位置与规则 |
| --- | --- |
| 本命物、辅件、五境与工序 | [工课画稿](../../Source/Content/Visuals/PracticeArt.Work.cs)的每一行登记一个行当。由[工课](../../Source/Content/CultivateMethods.cs)持有。两门同源修法可以用不同的画稿。地图和人物志从[常驻组合](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.Looks.cs)取同一套部件 |
| 手绘随身物 | 二十四门统一用[分件动画](../../Source/Content/Visuals/PixelFx/InkReel.cs)。[色板](../../Source/Content/Visuals/PixelFx/ArtTiles.cs)从上往下读像素行，空点透明。引用其他原画的组合在[部件登记](../../Source/Content/Visuals/PixelFx/ArtTiles.Catalog.cs)中最后组装。配件与活动主体均能放进工序 |
| 十九门道印 | 在[道印画稿](../../Source/Content/Visuals/PixelFx/ArtTiles.Realms.cs)登记印记和化神背景，在工课表与本命物配对。[五境演化](../../Source/Content/Visuals/PixelFx/ArtSeal.cs)按同一行取图。炼气掌边显印，筑基本命物显形，金丹三印绕丹，元婴托印，化神月轮映印。七种动态背景按意象共用，行艺时淡出 |
| 授法、交物与失手 | 师承和论道读取所授功法，书卷落到受者身旁。器物交原件，照料和庇护移交印记。工坊交印与旁学分别落全印和半印。应验时聚印，确认失手才裂印。候火、缺料等待和未到回访日都不算失败。画面不授予实绩、不复制原件 |
| 找到画稿 | [炉与符](../../Source/Content/Visuals/PixelFx/ArtTiles.Incense.cs)、[灵枝与狐](../../Source/Content/Visuals/PixelFx/ArtTiles.Grove.cs)、[画卷与星宿](../../Source/Content/Visuals/PixelFx/ArtTiles.Heavens.cs)、[医药和饮食](../../Source/Content/Visuals/PixelFx/ArtTiles.Vessels.cs)、[工艺、阵法与育蜂](../../Source/Content/Visuals/PixelFx/ArtTiles.Tools.cs)、[天机、文艺与行脚](../../Source/Content/Visuals/PixelFx/ArtTiles.Studies.cs)和[小配件](../../Source/Content/Visuals/PixelFx/ArtTiles.Fittings.cs) |
| 挂点与交接 | 把随身画稿和行艺主体装进同一份 `InkReel`。用 `Pin` 挂静物，用 `Cycle` 轮换姿态，用 `Bind` 组织遮挡顺序。`Strip` 的首个落点从第 0 秒开始，末点留在周期内，最后一段自动回到起点。位置、角度和透明度渐变，翻面和前后层在落点切换。行艺时随身物退场，正式工序取用同一套部件 |
| 时钟与精度 | 背景人物不分配动画状态。镜头内的分件读取本界时间与人物动作，低精度先省略烟、花瓣和飞鸟。主图夜幕读取原版时代标记，洞天不套主图夜幕。小件只保存原画与动作落点，远处不分配额外视角。画稿不持有人物或世界，不写入存档 |
| 位置与动势 | [动作组合](../../Source/Content/Visuals/PixelFx/ArtMotion.cs)用落点、起止相位、弧高、旋转、伸展和往复次数安排动作。行医的悬丝和传器读取实际双方位置。棋局仍走合法落子，书修的笔尖和墨迹使用同一组笔顺 |
| 练习、完工和交接 | [结果画稿](../../Source/Content/Visuals/ResultArt.cs)按本人所在世界的时间计算。工课收气只交练习稿，同拍有实作时优先显示实作。交接以受者为落点，交出方为来源。验收未过、回访未愈、改修失败分别使用本次结果。造物引发的异象从手上操作的上方展开，不改变地表波及范围、产量和结算。[入包提示](../../Source/Content/Visuals/SpecialItemIconVfx.cs)按物品原图的长边换算大小，正在交接时让出画面 |
| 场地与开销 | 近景和行艺分别沿用 48 人、每界 64 条短时记录的上限。工作线程只读部件和数值，主线程取人物位置、组装画布、提交显卡。同图同批上传一次，一个活动部件只占一笔。同一组笔画在不超过 0.032 格的前后范围内保留笔顺。收势、换界和读档清空临时画面，不增加个人存档字段 |

扩展时先复用器物、曲线和笔法，再登记本行当的实际动作。只有正式结果才交给 [PracticeArt](../../Source/Content/Visuals/PracticeArt.cs)，不可借别的行业的成品动作代替。参见[同机位和真实回执实验](../../Scripts/Experiments/README.md#百艺画稿与回执)。

## 角色投影和修炼能力

[角色投影](../../Source/Content/Visuals/PixelFx/ActorProjection.cs)读取原版整身帧。首次请求可用本人着色的待机帧，进入可见列表后取人物动作、器官、持物、握点和朝向。法相施法源锁定整阵起手方向，真身随本人转向，幻身和被法幡带走的魂影只保留离体时的样子。元神节点用自己的位置和存续时间。普通分念继续用原指示图。

[状态显示](../../Source/Content/Visuals/Status/RenderStatusAnimationSystem.Projection.cs)按状态关系展示真身、剑胎、灵台和五行。真身仅在实际截去超额伤害时亮起，反震的飞屑从确实发生推移的目标处飞出。随身剑胎与追击剑气、环绕法球与命中时的元素球各用同一份[像素图案](../../Source/Content/Visuals/PixelFx/FormationInk.cs)。龙相与阴阳领域按[接触球的直径](../../Source/Content/Skills/FormationAreaConstruction.cs)绘制，退场时缩减亮度，作用期由接触节点单独控制。

纯像素节点可在 `pivot` 上指定 `PixelPainter`。它以局部单位盒为画幅，`Scale` 决定尺寸，`ActiveUntil` 至 `DisappearAt` 是余势。子节点仍可单独负责接触。空支点只负责组织。没有画法的纯数值部位只参与动作与碰撞。不会再从形体名生成像素贴片。

## 人物近景与移动

[万法同修](../系统/修炼/境界与成长.md#万法同修)在原境界主形旁只交一印。主形由实际主路选出，旁形优先看主路本人印证过的搭档。没有合力经历时可以看出另一体系的身份，但没有连线。当前已卸下的辅篇不能再显相。书画与百艺直接取随身分件，四系、双丹、次婴与魔修诸派使用[同一组肩侧原画](../../Source/Content/Visuals/PixelFx/ArtTiles.Ways.cs)。

[肩侧笔画](../../Source/Content/Visuals/WaySign.cs)跟随同一个伸手、受力和拖尾状态。相辅以后接线，合流后双线共振，缺少依托时垂下，伤脉时裂光。原画进入本场近景预算后才收掉重复的头顶标记，散开排列剩余的路、实际丹体和破境信号。地图与人物志共用选择和笔画，卷内只走窗口时间。临时回报沿用 `ResultArt`，只在本界生效且不重播。新增本命物可直接登记工课的原画和本领，不必逐对配图。

[境界显示](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.cs)在主图和当前小世界分别取实际脚点与当地时间。近景开启气息显示时，[人物画稿](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.Presence.cs)组合主形、色阶和可省略的细节。[七种轮廓](../../Source/Content/Visuals/PixelFx/InkPatterns.Presence.cs)共用身体高度、上一拍的运动方向、稳定的个人相位和发力程度。比如云气、血珠和飞剑都能配环身飘带，魂影、斗气与兽尾共用上浮碎芒。更换色阶和已有笔法只改组合，新的轮廓才需要新画法。行功时形体外展，旧练习印记收在脚边。人物仍按原规则修炼。

近景按[境界画稿表](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.Looks.cs)选取主形。先看[当前实际运转的修法](../系统/修炼/境界与成长.md#八派与仙道五境)。独立寄念可单独成形，也能作为其他主形的可裁减细节。没有特殊修法时按各体系的五档显示强度择高，同档沿登记顺序。选定体系后直接用原等级查画稿。魔法、骑士十级各有自己的组合，仙道、妖修各五境。未登记的等级退回通用画面。兼修标志、真实金丹和妖丹仍由原有指示层读取，近景元婴用随身虚影表达。这一选择只服务于画面。

[星轨与组合](../../Source/Content/Visuals/PixelFx/InkPatterns.Orders.cs)提供按序叠画、换尺寸与支点、连接多边形和倾斜轨道的画法。[甲片与法相](../../Source/Content/Visuals/PixelFx/InkPatterns.Figures.cs)提供双侧羽片、旗面、曲线和有明暗层次的像素形体。登记时生成组合与像素行段，工作线程只读。比如斗翼配上现有双剑和冠冕可表示传奇骑士。高阶仙道可以把云台换成血珠、青魂或剑锋，保留丹轮、元婴和法相。加一级时只在对应表里选色阶、主形与细节。细节会被裁减，辨认境界所需的形体应列入主形。

[关节与动作](../../Source/Content/Visuals/PixelFx/InkPatterns.Joints.cs)按人物所在世界的时间取样。待机时保留个人相位，发力时分别按经过的秒数和强度取姿态。相同强度下，起势和收势可以不同。剪裁和缩放组合时保留同一发力时点。肩、肘、腕和末梢按顺序延迟，衣袖与拳甲共用手臂，斗翼和蛾翅共用支点，花瓣和羽片共用有明暗两面的曲线。加一套翼形只需选择片数、肩高、翼展和翅眼。

[随身双剑](../../Source/Content/Visuals/PixelFx/InkPatterns.Presence.cs)从同一条轨迹取剑格和朝向，向前回看一小段时间就能画出剑光和剑穗。魂袖和蛊翅也从所在队形回看一小段来路。每拍只对入镜者计算，远处减少曲线分段。每份临时画稿携带发力秒数和本拍姿态，沿用已有的近景轨迹与工作池。花瓣、羽片、虫影不各自建立实体，不留逐帧历史，也不进存档。离镜、回册或切换场地后不补播。

[动作衔接](../../Source/Content/Visuals/PixelFx/InkMotion.cs)在游戏线程上为每名入镜者保留五个强度值和三条二维方向。以本场时间差平滑推进，根部跟手，剑穗、羽尖和衣袖稍晚跟上。主图读[整身动作](../../Source/Core/Visuals/ActorActions/ActorActions.cs)与实际受力，局部交锋读[当地参战者](../../Source/Core/SubWorlds/Runtime/SubWorldCombat.cs)。两处共用[动作分段](../../Source/Core/Visuals/ActorActions/ActorActionClips.cs)。蓄势只收拢，进入出手或接触才向前送力，时长与方向来自实际动作。持有攻击目标只影响戒备。取消时沿原方向卸力，不增发动作或命中。没有发布整身动作的法术只画本身已有的效果。

[破境异象](../../Source/Content/Systems/Render/BreakthroughVisualSystem.cs)按本人所在场地的时间扣除剩余秒数，读档和换界先对时。原有的主图大景仍限主图。近景只响应主形同体系、同境界的成功演出。连续入镜时保存上一境序号，异象最初的 8.5% 收拢旧形，随后 16% 展开新形，后半段退去额外亮势。中途入镜直接显示真实境界。旧形和新形每拍只画其一，沿用每场 48 人上限和远景裁减，城册不推进关节。

每个仙道流派在境界画稿表登记一次色阶、主体、细节和法相，可选初相。五境由同一个构造过程预先组合。新书版沿用同一用途时无需新增画法。承载内的辅修沿用功法运转的判断，只在主篇没有主形且存在辅修时查询。[环身与随肩](../../Source/Content/Visuals/PixelFx/InkPatterns.Retinue.cs)复用应招的青魂、起骨的朱符和出巢的蛊翅。[星涡与法相](../../Source/Content/Visuals/PixelFx/InkPatterns.Portents.cs)复用星位、曲线、行段和色阶。挂点只取当前场地的实际脚点，数量是构图参数，不能回写玩法。

每格至少约 18 个屏幕像素才尝试完整近景。每片区域取一名完整人物、至多一名简化人物，镜头内最多 48 份完整轨迹。只留上一次取景的编号、位置、场地、运动与发力时刻。离镜、转场和传送不拖尾，城册和无身份的原生生灵不建立轨迹。镜头拉远后沿用境界法印，继续拉远再依次隐藏灵根、法印和标记。现有[法术笔画](../../Source/Content/Visuals/PixelFx/SpellInk.cs)负责并行计算。[前后画层](../../Source/Content/Visuals/PixelFx/WorldInkLayer.cs)同时供常驻和短时画面复用，各自提交，不占用对方的限额。复验见[人物常驻样片](../../Scripts/Experiments/README.md#人物常驻样片)。

## 结算后的短时画面

[ResultArt](../../Source/Content/Visuals/ResultArt.cs)接收已经发生的结果。调用时给出画稿、承受者和可选的另一方或遗留。无来源时保留起脚点，适合短距离后撤。两人分界、退入城册或失效时清除关联，间距超过十二格时收回长线。重载不恢复短时画面。

[修法画稿](../../Source/Content/Visuals/PracticeArt.cs)组合时长、色阶、主形和可省略的细节。同一份[牵引和旋转](../../Source/Content/Visuals/PixelFx/InkPatterns.Transfers.cs)配合不同的[花瓣、残兵、环绕物和星斗](../../Source/Content/Visuals/PixelFx/InkPatterns.Emblems.cs)，可表现给付、抽取、收纳或排斥。新增书版沿用相同条款时无需改绘制。新结果在实际成功处选画稿，不按书名或人物种族推断。

每个有余势的场地最多记最近 64 条。每条只存画稿引用、时间、身份号与起点。主线程按当地时钟取当前脚点，只有当前镜头提交前后两层，每五格见方最多三道。沿用法术画稿的取景、细节预算和工作池，工作线程只读冻结的姿态和色阶，写入各自笔画。全部汇合后由主线程依次提交。无现场事件时不扫描人口，不写存档。

## 从录像追查画面来源

[录制器](../../Source/Content/Visuals/PixelFx/PixelFxExport.cs)在原版实录的 `record.json` 写入 `drawings`。先按世界时刻筛 `First` 和 `Last`，再通过 `Actor`、`Cast`、`Ability` 对照 `events`。`Cast` 为零的持续状态与器影可结合角色、状态编号或画法定位。`Form` 和 `Painter` 标明形体与出图入口，`Fallback` 标明指定画法缺失或执行失败后走了替代路径。主动返回空画面仍然有效。

同一来源和画法按时间范围汇总，重复显现之间可能有空档。`Point` 与 `Size` 以格为单位，记录最大一片的中心及三轴跨度。`spell:volume` 记录四代作用体的尺寸，`model` 记录模型的包围范围。需要判断某人是否中招时，查实际接触或扣血记录。多人重叠、后招和余势都可能超出单片的显示范围。

## 构造接触和挂点



Cultiway 接入放在 `Source/Content/Visuals/PixelFx/`。已有动作事件提供部位、动作轮次和实际位置，接触、交锋、世界作用和原版延迟伤害也各有确认入口。接入层转换这些数据，同时提供当前姿态、实际作用轮廓与进度。单位使用地块和世界秒数。

| 游戏发生的事 | 映射数据 | 特效处理 |
| --- | --- | --- |
| 施放受理、蓄势、出手、有效区间、收势 | 施放编号、动作、部位、阶段、世界时点、手部或部位位置 | 开始或结束相应图层。命中图层有独立触发条件 |
| 人物接触、抵挡、反射、实际受击 | 接触点、法线、参与部位、实际受力和伤害结果、反射后的朝向与归属 | 先画接触反馈，排队伤害确认后才画受伤。格挡火花、屏障破碎和反射余势各读自己的实际结果 |
| 地块受影响、范围传播、恢复或净化 | 已确认的区域、推进方向、实际发生变化的位置 | 预警层用将要生效的实际边界，生效层用确认后的轮廓。亮点贴到真正得到恢复或净化的目标 |
| 部位持续、并存、来源失效 | 实际实例、范围、地表及仍存在的部件 | 各次施放独立取样。独立飞掌可继续，依赖来源的部件按结束原因收尾 |
| 取消、结束、世界卸载 | 施放编号、是否取消、世界代次 | 播放对应收尾。卸载时退出旧世界的显示和待处理任务 |

接入层为每个确认事实保留稳定身份，用世界代次、施放、部位、动作轮次及实际结果编号识别。属于同一次接触的动作事件和结算事件关联后只生成一份接触反馈。后续扣血、反射和再次接触按各自身份交付。剑阵里的不同剑、同一敌人被多次击中以及反射后再次接触均能独立播放。

复用 `CastStarted`、`ActionConfirmed`、`ContactConfirmed`、`QueuedDamageConfirmed`、`ClashConfirmed`、`ReflectionConfirmed`、`WorldContactConfirmed` 和 `CastEnded`。法宝、符箓和阵法保留各自的来源和触发规则，转换后走同一播放入口。 [动作事件](../../Source/Content/Skills/ActionSimulation.ActionEvents.cs) · [接触记录](../../Source/Content/Skills/ConstructedContact.cs) · [延迟伤害](../../Source/Content/Skills/ActionSimulation.QueuedDamage.cs)

## 挂点、时间和生命周期

挂点取实际手、刀尖、发射体、来源、目标、两点连接、接触法线或地表区域。绑定可跟随，也可取样后固定。掌沿跟手，飞剑跟实际位置，接触火花在命中处固定。挂点缺失时执行定义里的收尾，独立部件可显式声明来源结束后继续播放。

游戏内试演和实战都采用世界时间。导出网页的播放进度对应录制区间。接触时允许局部表现短停，游戏世界照常推进。主线程收集正式事实和姿态，同帧的只读数据可交给独立工作队列做 C# 采样和绘制准备。同一实例每次只由一个任务推进，跨实例状态不共享可变缓冲。提交和释放 Unity 绘制资源在主线程完成。小规模场景共用图集和指令缓冲，城域和世界级画面按可见区域拆开。粒子密度可随远近变化，实际碰撞和受击时间由玩法提供。
