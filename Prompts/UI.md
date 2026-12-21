# Cultiway UI 开发规范

本文规定 Cultiway 的 UI 分层、视觉语义、组件用法和验证要求。涉及窗口、弹层、列表、详情页、HUD、底栏按钮、Tooltip、滚动容器或原版 UI prefab 时，修改前必须阅读本文。

涉及新界面、视觉调整或旧窗口迁移时，先读[全模组界面设计与取舍](../Doc/系统/UI/整体设计.md)，再从[项目索引](../Doc/README.md)找到当前交互入口。关系图、流向和快照另见[待实施设计](../Doc/规划/关系流向与快照.md)。

## 一、核心原则

- 业务 UI 只负责数据绑定、交互编排和业务命令，基础控件、布局和公共视觉统一复用。
- 按游戏内的观察、经营、创造或战斗任务组织信息。先明确主体、玩家的第一个问题和主要操作，再选择布局与组件。
- 保留 WorldBox 原版窗口生命周期、输入、滚动、Tooltip、按钮动画、导航和历史返回行为。可见外观按整窗统一设计，见下文的游戏美术要求。
- 公共能力按项目级、功能族级和窗口级分层复用，不建立覆盖所有职责的巨型工厂。
- 公共 UI 层不得依赖 `Source/Content` 的具体玩法类型；Content 只能在上层组合和扩展公共控件。
- 修改范围应与当前功能一致，不为目录整齐进行跨功能批量移动或无关重做。

## 二、类型与所有权

开始实现前先确定 UI 类型：

| 类型 | 典型对象 | 实现方式 |
| --- | --- | --- |
| 代码构建窗口 | 万法阁、百宝阁、魔网、配置窗口 | Foundation + Controls + 功能族组件 |
| 原版 prefab 适配 | 宗门窗口、地理区域窗口、Mod 信息窗口 | 专用 Adapter 一次解析原版层级 |
| 重复动态条目 | 列表 Row、图标格、预览实体 | `APrefabPreview<T>` / `MonoObjPool<T>` |
| 生物信息页 | CreatureInfoPages | 页面负责领域数据，复用公共视觉与滚动结构 |
| HUD/世界覆盖层 | 附体界面、世界标记、选中信息 | 独立 Overlay，共用主题和资源，不套窗口结构 |
| 底栏与神力按钮 | `PowerButton`、Tab、能力入口 | 只注册并适配原版交互语义 |

按以下边界决定代码位置：

1. 两个不相关功能都需要，且视觉与行为语义相同：放入 `Foundation` 或 `Controls`。
2. 只在同一功能的多个窗口重复：做功能族组件。
3. 只在一个窗口出现：留在窗口内部，不为潜在复用提前抽象。
4. 依赖原版 prefab 固定节点：放入对应 Adapter 或该 prefab 的唯一拥有者。

注册职责必须保持单一：`Source/UI/Manager.cs` 初始化公共基础设施和窗口壳，`Source/Content/UI/Manager.cs` 注册具体玩法窗口、页面与神力按钮。

## 三、架构分层

```text
Source/UI/
  Foundation/  原子元素、布局、主题、资源、状态和 Tooltip
  Controls/    有完整结构与行为的复合控件
  Adapters/    原版 prefab 和原版控件的适配边界
  Prefab/      池化条目与可复用 prefab 组件
  ...          功能窗口与功能族组件
```

### 3.1 Foundation

- `UiTheme`：字体、尺寸阶梯和语义颜色的唯一入口。
- `UiResources` / `UiIcons`：原版公共 sprite、通用动作图标和 prefab 模板的唯一入口。
- `UiLayout`：`RectTransform`、固定尺寸、LayoutGroup 和清理子节点等纯布局操作。
- `UiElements`：文本、图片、按钮、输入框和 Toggle 等原子元素。
- `UiStateStyle`：统一应用 `Normal`、`Selected`、`Disabled`、`Destructive`、`Success`、`Warning`、`Error` 状态。
- `UiTooltip`：包装原版 `TipButton`，保留原版悬停和点击行为。

Foundation 不得引用 ECS 实体、法宝、宗门、法术或其他 Content 类型。

### 3.2 Controls

- `UiScrollPane`：统一滚动表面、Viewport 留白和原版滚动条槽位；使用 `WindowEmpty` 时必须调用 `SetWindowFrame()`，由控件自动避开边框。
- `UiWindowFrame`：统一 `WindowEmpty` 的 `Root` 外框与 `Content` 安全区；安全区根据 Sprite 九宫格 border 和主题最小间距计算。
- `UiSearchField`：统一搜索输入的结构和状态。
- `UiSegmentedTabs`：统一互斥选择及中性灰色选中态。
- `UiOptionMenu`：统一遮罩、搜索、自适应列数、最大可见行数、滚动区和关闭区。按钮复用，过长的名称用原版提示正文显示全名。关闭弹层会归还按钮并释放选项回调；父窗口关闭或换世界时调用 `Clear()`。`Show` 可传 `emptyText` 说明目录缺少哪种输入；搜索筛不到项目时仍使用默认空提示。
  配置的 `LocalizeLabels` 为true时，搜索提示、空状态和关闭文字填写本地化键，由原版文本组件跟随语言切换。
- `UiModal`：统一打开、关闭以及所属窗口 `CanvasGroup` 的恢复。
- `UiListRowChrome`：只管理 Row 表面、点击区域和语义状态。
- `UiEmptyState`：统一空内容提示。
- `UiWeightedSegmentBar`：按非负权重绘制连续分段比例条，领域层只提供权重与分段颜色。

复合控件应返回有类型对象并暴露稳定槽位，不应只返回一个需要调用方继续按名称查找的 `GameObject`。Options/Config 只描述尺寸、行为和语义 Variant，不携带任意共享颜色或任意公共 sprite 路径。

### 3.3 Adapters

- 固定节点和组件只在 Adapter 边界解析、验证一次，错误信息应包含 prefab 与节点路径。
- 先在 `.GameSource/Assets` 核对真实层级和组件类型，不能根据节点名称猜测 LayoutGroup。
- Adapter 对外提供有类型引用，业务代码不得继续散落 `transform.Find(...)`。
- 不在调用链各层重复添加相同的 `null` 兜底。
- 必须包装并保留 `ScrollWindow`、`TipButton`、`PowerButton` 的原版行为，不能另写近似实现。

宽窗口需要避开小分辨率及原版工具栏时，使用 `UiWideWindowFit.Attach()`，按实际背景、画布比例和工具栏宽度调整整个窗口，不改写原版开关动画。

代码构建窗口使用 `UiWindowContext.Bind()` 获取原版滚动条模板，并按实际尺寸校正 `windows/empty` 的返回按钮。基于 `windows/settings` 的页面实现 `IUiTabbedPage` 并交给 `UiTabbedWindowAdapter`。底栏配置按钮通过 `UiPowerButtonAdapter` 调整表面。

### 3.4 功能 UI

功能窗口只承担以下职责：

- 将领域数据转换为展示数据。
- 组合公共控件和本功能组件。
- 绑定事件并在统一的 `Refresh()` 中刷新状态。
- 将用户命令交给对应 Manager、Service 或 System。

同一功能多个窗口共享的详情头、目录 Row、工具栏等应做成功能族组件，但不得下沉为带有玩法类型的公共控件。

## 四、组件使用规则

- 原子控件使用 `UiElements`，布局使用 `UiLayout`，公共资源从 `UiTheme`、`UiResources` 和 `UiIcons` 获取。
- 滚动区、搜索、Tab、选项菜单、模态面板、空状态和 Row 状态优先使用对应 Controls。
- 离散筛选条件和排序方式使用 `UiOptionMenu` 直接选择，不允许按钮逐次循环候选项。
- 候选项可能增长时必须支持搜索；触发按钮始终显示当前选择。
- 二元设置使用 Toggle；互斥页面使用 `UiSegmentedTabs`；数值设置使用输入框、步进器或滑块。
- 图标按钮使用熟悉图标并配置 Tooltip；只有清晰命令才使用图标加文字。
- 可滚动列表条目的根节点和背景禁止绑定 `TipButton`/`UiTooltip`；说明信息只能绑定到固定尺寸的图标、按钮或字段，避免整行悬停区域阻断滚轮。
- 模态框必须有四向内边距，正文和底部动作按钮不得贴住容器边缘。
- `WindowEmpty` 是带可见边框的窗口框架，不是普通背景。采用该框架的手工面板必须使用 `UiWindowFrame`，并且所有标题、正文、列表和按钮只能放到 `frame.Content`，不得直接挂到 `frame.Root`。
- 需要固定外部尺寸时使用 `UiWindowFrame.CreateOuterSize()`；需要保持既有内容尺寸时使用 `CreateContentSize()`。不得从外框总尺寸手算一组重复 padding。
- 滚动容器需要 `WindowEmpty` 时只调用 `UiScrollPane.SetWindowFrame()`；`SetSurface()` 只接受没有独立内容边界的普通表面。

下例适用于使用原版可见边框的面板。自绘主题已经提供外壳时，不再叠加原版装饰边框。

```csharp
UiWindowContext context = UiWindowContext.Bind(BackgroundTransform);
UiScrollPane catalog = UiScrollPane.CreateVertical(parent, "Catalog", 318f, 284f);
catalog.AttachOriginalScrollbar(context.ScrollbarTemplate);
catalog.SetWindowFrame(UiTheme.Current.Metrics.SpacingMd);

UiWindowFrame frame = UiWindowFrame.CreateContentSize(parent, "Inspector", 300f, 180f);
BuildInspector(frame.Content); // 业务元素只进入 Content，不进入带边框的 Root
```

## 五、视觉规范

### 游戏美术与整窗一致性

- 采用 WorldBox 像素语言和东方修仙专属美术，人物、法术、器身、地图或实际活动构成视觉主体。按内容选择材质和图像，统一像素尺度、明暗、文字层级、交互位置和反馈含义。
- 避免套用 Tailwind 等前端框架常见的默认网页风格。不要把后台式侧栏、等重矩形卡片、圆角胶囊、阴影、密集分割线和常驻筛选工具条当作所有游戏界面的默认布局。表格适用于批量比较，搜索、勾选和批量动作按任务出现。
- 一个窗口只呈现一套外壳。原版外观的扩展沿用完整原版视觉。模组主题从外框、题签、返回、关闭到正文、页签、滚动条、弹层统一设计。禁止把原版窗口外框与另一套自绘内框拼在一起。仅改标题颜色、叠框或局部遮盖无法满足验收。
- 原版装饰的换图或显隐统一交给适配层，限定在目标实例。不得为更换外观停用承载原版交互的节点。保留命中区域、裁切、安全区、焦点与返回历史。
- 主题和控件可复用，构图按六类场景选择。三栏人物志只适合需要同时展示对象和详情的窗口，经营、编辑、地图与战斗不强制套用。

### 5.1 主题与资源

- 共享字体、颜色、间距、尺寸和 sprite 路径只能从主题或资源入口读取。
- 领域颜色可以留在功能内，例如五行色、品质色和图表色；普通文本、选中、成功、警告和错误颜色必须统一。
- 通用动作图标只保留一份；器形、法术等领域图标由所属功能维护。
- 先核对 `.GameSource/Assets` 的原版资源。已有美术符合整窗主题时复用，外观不匹配或缺失时统一设计模组像素资源并登记用途。
- 间距使用 `UiTheme.Current.Metrics` 的 `2/4/6/8/12` 档位，控件高度使用 `22/24/28` 档位，不在业务窗口散落近似数值。

### 5.2 表面与状态

- `UiSurface.WindowInner`（`windowInnerSliced`）：菜单、筛选区、紧凑控制区和普通滚动容器。
- `WindowEmpty`（`windowEmptyFrame`）：大面积目录、工作区和空白预览区的带边框框架。它不属于 `UiSurface`，只能通过 `UiWindowFrame` 或 `UiScrollPane.SetWindowFrame()` 使用；通用 `ApplySurface()` 不接受它。
- 原版样式的普通按钮和分段标签沿用中性灰选中态。模组主题的按钮由主题统一提供选中轮廓、明暗与局部亮边，保留相同的状态含义。
- 禁用、警告、错误和破坏性操作必须使用对应语义状态，不能靠调用点临时改色。
- Row 左侧不得添加没有状态含义的装饰竖条。品质、选中或警告标记必须具有明确且一致的语义。

### 5.3 间距与滚动区

- 窗口内容、面板内容、菜单内容和动作区都必须保留四向内边距。
- `WindowEmpty` 的 Sprite border 占用真实布局空间；`UiWindowFrame.Insets` 已包含该边界和最小呼吸间距，业务代码不得用 `Root.rect` 作为内容区域，也不得把 `Content` 再拉伸回边框。
- 滚动框与外层背景之间必须保留外边距，不能横向撑满并紧贴边框。
- 滚动条位于独立右侧槽位，其左缘邻接滚动框右缘，不得覆盖内容或放进框内左侧。
- Viewport 必须预留滚动条宽度；滚动条显隐时正文左侧位置不得跳动。
- Row 图标与左边缘保持统一距离；图标、正文和右侧动作区使用稳定列宽。
- 空列表、单项、一页边界和超长列表必须保持相同留白。

### 5.4 信息层级

- 标题、摘要、正文、提示和状态使用固定字号与颜色层级；紧凑工具窗口不使用超大标题。
- 详情面板默认采用左上角正方形预览、右侧名称与摘要、下方详细内容的结构。
- 不嵌套卡片，不用大量无意义边框；优先通过留白、标题和单层表面划分区域。
- 动态文本不得挤动按钮、越过边界或遮挡其他内容。
- 所有可见文本和 Tooltip 必须本地化，并验证中文、英文和长文本。

## 六、生命周期与刷新

- 构造或 `Build()` 阶段只创建节点、绑定事件并缓存组件引用。
- `Bind()` 负责更换对象，`Refresh()` 负责一次性刷新文本、图标、可见性、交互态和语义状态。
- 不在多个回调中零散修改同一控件的颜色、文本和 `interactable`。
- 重复条目优先使用 `APrefabPreview<T>` 或 `MonoObjPool<T>`；只有少量、短生命周期菜单项可以销毁重建。
- 关闭窗口或销毁组件时解除外部事件订阅，避免重复打开后多次触发。
- 动态布局只在必要根节点重建，不在每个条目刷新时重建整个窗口。
- 世界工具的一次执行应使用打开或开始时冻结的数据快照，UI 不在结算过程中改变该次操作的语义。

## 七、扩展规则

- 新增公共能力前先确认现有 Foundation、Controls 和功能族组件无法表达该语义。
- 新的公共控件应至少有两个确实具有相同行为的调用方；否则先留在功能内部。
- 需要新视觉差异时先定义语义 Variant，再扩展主题或控件，不能在调用点临时形成隐含风格。
- 新增原版资源路径前检查 `.GameSource/Assets`，新增固定节点查找时放入 Adapter 或唯一拥有者。
- 扩展公共 API 后同步更新本文，并迁移实际调用方。
- 不恢复 `WanfaUiFactory`、`BaibaoUiFactory`、`UIUtils`，也不新增功能专属的通用 `FooUiFactory`。

神力 Tab 分类内的按钮必须先通过 `Manager.AddSection` 声明分区，再使用带 `sectionId`、`order` 和 `stableId` 的 `AddButton`、`AddButtonPair` 或 `AddSeparator` 注册。初始化先后不能承担排序语义；反射或资产库生成的按钮使用资产 ID 作为稳定 ID。上下具有固定组合语义的工具使用 `AddButtonPair`，视觉分组边界使用显式 `AddSeparator`，不得通过空节点手工补位。动态条目通过 `SetEntryActive` 控制显隐，并在不再使用时通过 `RemoveEntry` 删除。

## 八、检查清单

新增或修改 UI 时依次检查：

1. 明确 UI 类型、所有者和复用范围，并找到最相近的现有实现。
2. 核对 `.GameSource/Assets` 中的原版 prefab、组件、sprite 和资源路径。
3. 使用现有公共控件或功能族组件，没有建立重复工厂。
4. 共享颜色、尺寸、字体、图标和 sprite 路径没有写在业务窗口中。
5. 四周留白、滚动条槽、Row 图标左间距和右侧动作区稳定；所有 `WindowEmpty` 子内容位于 `UiWindowFrame.Content` 或 `SetWindowFrame()` 管理的 Viewport 内。
6. 普通、悬停、选中、禁用、空状态和模态关闭行为完整。
7. 所有文本和 Tooltip 已本地化，长文本不会覆盖控件。
8. 重复列表使用对象池，事件只绑定一次，关闭后无残留订阅。
9. 运行 `dotnet build Cultiway.csproj -c Debug`。
10. 在游戏内验证空列表、单项、一页边界、超长列表、所有 Tab、模态开关、重复开关窗口以及较小分辨率。
11. 美术调整须查看带地图、四角、题签、返回和关闭按钮的完整实机画面，检查开关动画与弹层，确保没有第二套外壳露出。暂时遮住文字，检查题材、视觉主体和选中位置是否仍清楚。

涉及 UI 的提交或 PR 应附截图或 GIF，并说明新增资源和手动验证路径。

## 九、禁止事项

- 禁止新增覆盖多个职责的巨型静态 UI 工厂。
- 禁止从业务窗口直接依赖另一个不相关功能的 UI 工具。
- 禁止在功能代码中重复硬编码公共 sprite 路径、颜色和控件尺寸。
- 禁止为了统一外观重写 `TipButton`、`PowerButton` 或 `ScrollWindow` 的原版行为。
- 禁止在每层调用链重复添加同一组 `null` 兜底。
- 禁止把玩法数据、ECS 查询或 Content 类型放入 Foundation/Controls。
- 禁止给列表 Row 的根节点或背景添加 Tooltip；公共 `UiListRowChrome` 会标记根节点并由 `UiTooltip` 拒绝此类绑定。
- 禁止在公共类型尚未实现时，根据本文创建局部同名替代品。
- 禁止直接加载 `ui/special/windowEmptyFrame`、直接给 `Image` 赋该 Sprite，或把业务子元素挂在 `UiWindowFrame.Root`；这些路径都会绕过可见边框的内容安全区。

## 十、卷册主题与详情窗口

独立窗口复用 `UiInkVolume`。人物、演武、图鉴和对开国策用 `UiInk.Size` 注册。参数窗口和经营单页用 `UiMapSheet.Management`，克隆的名录和详情用 `UiNativeBook`。各类卷册沿用 `UiWindowContext` 的真实按钮与 `UiWideWindowFit`。浅色正文从 `UiTheme.Current.Ink` 取色，复用件由 `UiJournal` 解析所在窗口的纸面。切页在绑定结束后调用 `UiInkVolume.Turn`，禁止在每次刷新时重复播放。轴头和按键按 `ink/sprites.json` 的切片保护端饰，山水按原比例裁切。复用卷册时按[整窗视觉验收](../Doc/系统/UI/人物志与图鉴.md#整窗视觉验收)检查开关动画、四角、题签和点击区。

- 从 `UiTheme.Current.Journal` 取墨底、玉色、铜边、资源条和文字的语义色。字号、分栏宽度、主导航行距和每排页签数在 `UiJournalStyle` 统一调整。原版字体跟随当前语言。
- 通过 `UiWindowContext.Bind` 取得原版窗口节点，用 `UiWideWindowFit.Attach` 适配尺寸。`ApplyJournalFrame` 就地换题签、返回和关闭的图件，保留原版按钮、历史、窗口动画和滚动条模板。
- 可变宽的签条、姓名底纹和资源槽在图件同目录的 `sprites.json` 中声明 `BorderL/R/B/T`，让加载器把边界写进 `Sprite`。`UiJournal.Art` 对有边界的图使用 `Image.Type.Sliced`。选中、普通两态都要配置，文字留白按切片宽度换算。验收时比较一、二、三栏的端饰。带居中玉钉的图件按设计尺寸使用，需要伸缩时先把玉钉独立出来。
- `UiJournal` 负责左侧导航、中间展示、右侧详情三栏。坐标按各栏左上角计算。只需局部样式时可单用 `Tab`、`Label`、`Rule` 和 `UiResourceMeter`。列表在预制体创建时调用 `UiListRowChrome.Attach`，实例初始化时调用 `From`，由所在卷册决定行底纹。
- 卷册列表和对照行共用 `UiJournal.SetRowSurface` 的墨色云纹与选中玉扣，复用为图格时清除行底图。行内操作用 `SetKeySurface`，导航和筛选用 `SetTabSurface`，输入用 `StyleSearch`。`UiScrollPane` 按原版滑动比例绘制切片轨道与玉滑块，居中握扣保持固定尺寸，避开指针检测。
- 编辑窗口参照[创法与炼器](../Doc/系统/UI/人物志与图鉴.md#创法与炼器)。宽参数页使用 `UiJournalEditor` 固定预览和确认区，术式推演复用 `JournalInspection.ShowDraft`。可选项和校验交给玩法规则，明确确认后才写回。
- 右侧多页内容用 `UiJournalChapters`。按当前实体筛选可用页，将切页回调与标题解析器交给控件。内容插入 `Content`，只为访问过的页实例化一次。页面保存世界引用或悬停回调时实现 `IWorldBoundCreatureInfoPage`，归还池化条目时清理回调。
- 人物扩展页面在玩法登记处用 `RegisterPage(CreatureInfoSection, ...)` 声明所属分组。首屏数据通过 `ActorProfileReader` 读取。新玩法不应在导航层增加按页面名称判断的分支。
- 人物志跨页查看使用 `WindowNewCreatureInfo.VisitChapter`，跨人物用 `Visit`，显示人物从 `ViewedActor` 读取。`ActorJournalPage` 分页绑定能力，关系图与生平采用 `CreaturePageLayout.Spread`、`JournalSpread` 及 `IJournalReading`，年表沿用 `UiJournal.Entry`。展示能力时使用 `ActiveAbilityService.Inspect`，会写入角色状态的提供方另行实现 `IAbilityInspection`。
- 卷册内的图标与摘要行可用 `UiJournal.Entry`。使用 `JournalInspection.Build` 为每本卷册创建一份查看页，保留原列表的选择和滚动位置。预览只绑定当前对象，关闭窗口和换世界时调用 `Close`。查看与使用物品分开，操作前重新核实所属关系和可用条件。
- 卷册图鉴使用 `UiJournalCatalog<T>` 的分页、搜索和对照行。业务层提供稳定标识和可见格子的资料，完整器身和演武在 `JournalInspection.SelectEntry` 中绑定。切换视图沿用当前演示，选择失效、关窗或清世界时归还画面。
- 经营窗口的主区域优先展示真实地块、编组或当前制度场景。名称与主要读数用 10 至 11 号字，次要说明用 9 号字，长说明可放在提示里。选项、当前生效状态和确认区分开，改动在确认前可撤回。
- 经营图标优先复用游戏像素帧和 `CivicArt`。新增小图以 20×20 透明像素格、深色外轮廓和分层明暗制作，按原比例显示。在实际窗口大小下检查轮廓和选中状态。制度插画用于解释用途，库存、人数、田块与线路必须读当前世界。
- 地点之间的导航、取景和地图投影参照[山河志](../Doc/系统/UI/地图与附体.md#实现约定)。选择行和地图图钉共用回调，主地图和小世界分别取各自的真实坐标。经营参数页复用 `UiMapSheet.Management`。多页村务和铁路信息共用 `CivicBook` 的对象卷首、左侧目录、右侧滚动区和底部操作栏。对象图使用现有地物、人物、车辆的实际帧，装饰图与实际读数分开。
- 需要临时选择菜单时，可将 `UiOptionMenuConfig.JournalDetails` 指向右栏。原版控件保留滚动、搜索和输入行为。法体演示范围、器身投影和仅展示资料的情况见[共用详情](../Doc/系统/UI/演武与详情.md#玩家入口)。
- 列表筛选、编辑器、地图浮层可以沿用卷册的字体、语义色和按钮状态，布局按主要操作选择。窗口底画由各自的展示组件管理，避免把人物图像资源加载到每个窗口。

### 交互和实机验收

- 原版窗口和输入入口见[界面交互与验证](../Doc/系统/UI/输入与导航.md)。共用目录条目用稳定键绑定 `UiBoundPress`。按下、松开和提交时核对对象、归属和操作条件。批量命令写清筛选后被隐藏的选中数量。
- 视口拖动、滚轮、触点归属用 `UiViewportInput`。世界选点用 `UiMapTool`，禁止在地图上接收由窗口开始的点击。跨窗口阅读位置通过 `UiJournal.Remember` 和原版历史恢复，人物章节实现 `IJournalReading`。回到有效对象才恢复状态。
- 长目录复用 `UiVirtualRows`。选择项的多级目录用 `UiOptionMenuOption.Groups`，分组明细用 `UiGroupedTable`。复用行时清理旧图标、焦点、提示和回调。组名、排序方向和折叠状态分开表达。
- 输入相关改动至少覆盖真实点击、拖动取消、关闭后恢复。桌面输入回归见[触点与回归范围](../Doc/系统/UI/输入与导航.md#触点与回归范围)。同存档回归应明确当前对象、旧记录和跨世界引用的边界。
