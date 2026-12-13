# PixelFX 与世界画层


地图特效共用 [WorldEffects.shader](../../Content/ShaderSources/WorldEffects.shader)。画布按世界中的遮挡顺序和混合方式提交，同层法术、贴身状态和像素素材可以进入同一个批次。着色器按复用的画法引用源码文件，每个引用文件都进入同一个渲染通道。

| 要找什么 | 从哪里看 |
| --- | --- |
| 状态动画 | [状态画面系统](../../Source/Content/Visuals/Status/RenderStatusAnimationSystem.cs)汇总同一人物的中毒、灼烧等状态，计算出现、反馈和结束时点。[中毒画法](../../Source/Content/Visuals/Status/StatusMotion.Materials.cs)和[其他状态的像素动作](../../Source/Content/Visuals/Status/StatusMotion.cs)集中在同一个目录。 |
| 招式的一次演出 | [毒矢画法](../../Source/Content/Combat/BasicSpells/VenomDartDrawing.cs)负责出手、飞行和触点。[毒矢玩法](../../Source/Content/Combat/SkillV4/VenomDartV4.cs)在确认伤害后才应用中毒，由状态画面接手。 |
| 合批 | [地图画布](../../Source/Core/Visuals/WorldEffects/PixelWorldCanvas.cs)记录位置和形状。[共用画层](../../Source/Core/Visuals/WorldEffects/PixelWorldSharedLayers.cs)汇总相同世界节点、排序层和顺序的画布。像素轮廓、材质和裁边由显卡计算。 |
| 修仙地图效果 | [突破演出](../../Source/Content/Visuals/BreakthroughDrawing.cs)从共用进阶入口读取仙道、魔法、骑士和妖修的成功结果，并按各自进度成形和退场。[常驻境界](../../Source/Content/Systems/Render/RealmDisplayRenderSystem.cs)直接读取角色拥有的全部体系与灵根。[共用像素素材](../../Source/Content/Visuals/CultivationInk.cs)也用于闭关、灵根雨、飞行与灵穴征兆。 |
| 万法阁 | [内置画法](../../Source/Content/Visuals/PixelFx/Painters/OfficialEffects.cs)与[创法组合](../../Source/Core/PixelFx/PixelComposition.cs)随模组编译。[形体预览](../../Source/Core/Visuals/Forms/FormPreviewViewport.cs)复用世界着色器。 |
| 可复用的材料 | [毒滴和毒斑](../../Content/ShaderSources/WorldEffectVenom.cginc)共用轮廓和明暗。火、雷、地表和天气画法由同一个着色器入口引用。 |

世界规则负责时点、位置和接触结果。画法专注于从这些资料生成演出。新增效果先看现有形状、噪声、裁边和颜色写法能否组合，每种真实遮挡顺序保留自己需要的画层。


## 从哪里取事件

[四代施放](../../Source/Content/Combat/SkillV4/WorldSpellCast.cs)按真实法体和回执绘制。专属施放由 [PixelWorldCast](../../Source/Content/Visuals/PixelFx/PixelWorldCast.cs) 管理自己的画稿。构造动作、接触、延迟伤害和收尾由 [PixelFxPresentation](../../Source/Content/Visuals/PixelFx/PixelFxPresentation.cs) 对接。内置效果随源码编译，运行中的实例由[效果运行时](../../Source/Core/PixelFx/EffectRuntime.cs)管理。

- 多帧主体只在位置或姿态变化时更新对应资料。地表与空中按遮挡关系分别提交，真实器身和持物保留清楚的轮廓。
- 出手读实际放出点，伤害反馈等扣血确认，阻挡读真实交点。持续状态从有效实例恢复。暂停、换图、读档和对象回收要覆盖挂点失效和结束后的余势。
- 像素制作细节见[像素动画](../../.agents/skills/pixelfx-authoring/references/pixel-animation.md)，录制见[接入与验收](../../.agents/skills/pixelfx-authoring/references/integration.md)。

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

复用 `CastStarted`、`ActionConfirmed`、`ContactConfirmed`、`QueuedDamageConfirmed`、`ClashConfirmed`、`ReflectionConfirmed`、`WorldContactConfirmed` 和 `CastEnded`。法宝、符箓和阵法保留各自的来源和触发规则，转换后走同一播放入口。 [动作事件](../../Source/Content/Skills/ConstructedAbilityActionEvents.cs) · [接触记录](../../Source/Content/Skills/ConstructedContact.cs) · [延迟伤害](../../Source/Content/Skills/ConstructedAbilityQueuedDamage.cs)

## 挂点、时间和生命周期

挂点取实际手、刀尖、发射体、来源、目标、两点连接、接触法线或地表区域。绑定可跟随，也可取样后固定。掌沿跟手，飞剑跟实际位置，接触火花在命中处固定。挂点缺失时执行定义里的收尾，独立部件可显式声明来源结束后继续播放。

游戏内试演和实战都采用世界时间。导出网页的播放进度对应录制区间。接触时允许局部表现短停，游戏世界照常推进。主线程收集正式事实和姿态，同帧的只读数据可交给独立工作队列做 C# 采样和绘制准备。同一实例每次只由一个任务推进，跨实例状态不共享可变缓冲。提交和释放 Unity 绘制资源在主线程完成。小规模场景共用图集和指令缓冲，城域和世界级画面按可见区域拆开。粒子密度可随远近变化，实际碰撞和受击时间由玩法提供。
