---
name: pixelfx-authoring
description: 为 Cultiway 或同接口的模组用 C# 制作像素特效、组合现有画法、把动画接到实战事实，或在原版中核对并导出技能画面。
---

# 制作 PixelFX 特效

先确定实际动作与用途，再决定画法。可以复用色板、像素块、分叉、残影和光层。正式演出应主动登记画法，避免根据形体名称猜测。先看实录和关键帧，再调整节奏、重心与收尾。见[原版动作与特效重构](../../../Doc/PixelFX%20重构/原版动作与特效重构.md)。

- 用 `PixelFX/Lib/PixelSurface.cs` 画少量有层次的像素色块，再保存为只读图像。用 `PixelFX/Lib/PixelMotion.cs` 的时间和种子函数驱动动作。把长方向、宽度、高度、主色和亮面交给实例，飞石和飞冰可以使用同一个轮廓。
- 需要复用透明画布逐帧绘图时，使用 Lib 的 `PixelRaster`，由 Cultiway 的 `PixelWorldCanvas` 提交到原版画层。五招的专属动作可参考 `PixelWorldCast`，它统一时钟、事实、整身姿态和资源回收。
- 要让修士自主组合新画法，在 `IPixelFxModule.Register` 内调用 `registry.Compositions.Register`，提供带版本的稳定编号，以及主体或细节算法。算法只读色板、种子和动画相位。后续创法机会会纳入该算法，已受理请求按保存的编号和种子继续。示例及验收见 [Cultiway 共用算法与自主创作](../../../Doc/PixelFX%20重构/Cultiway共用算法与自主创作.md)。
- 连续的主体由 `EffectRegistry.AddPainter` 登记。画法消费 `EffectPose`，用实际中心、方向、尺寸和成形进度生成 `PixelDraw`。留出亮沿、暗面和实体轮廓，让剪影缩小后仍可辨认。沿地表的结构、随方向摆放的主体、面向镜头的小粒子使用不同摆放方式。
- 用 `EffectRegistry.Add` 登记有寿命与状态的效果。实现 `EffectInstance` 的 `OnEvent`、`Update`、`Draw` 和 `Completed`。出手、接触、反射、伤害分别取对应的确认时点。持续挂点和碰撞由游戏提供，画法只读这些输入。
- 工厂收到的 `EffectStart.Playback` 能启动已登记效果或刚定义的 C# 工厂。需要留在接触点自行消退的部件用 `independent: true`。各部件按世界秒采样并在结束时报告完成，换世界会清除所有实例。
- 第三方项目引用 `PixelFx.Lib` 和 `PixelFx.Runtime`，实现公开的 `IPixelFxModule`，让 `Register` 登记效果。连续画法可按旧稳定形体编号覆盖，正式能力实例用 `cast:` 加能力编号。法宝和符箓的独立事实用 `event:` 加能力或法术编号，`EffectStart.Event.Marker` 带实际动作名称。内置示例位于 `PixelFX/Effects/Cultiway/`。
- 命中表现先用实际事件点核对。还要试一次挥空，确保没有触发命中特效。屏障分别看成形、真实阻挡和失效。用原版实战确认高度、画层和挂点，再通过游戏中的导出入口保留录像与事件帧。

接入细节见 [运行时与玩法接入](../../../Doc/PixelFX%20重构/运行时与玩法接入.md) 和 [原版地图的显示与导出](../../../Doc/PixelFX%20重构/原版地图的显示与导出.md)。
