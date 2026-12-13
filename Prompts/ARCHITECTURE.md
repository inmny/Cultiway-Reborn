# 架构总览

[项目索引](../Doc/README.md)提供各系统的当前入口。本文维护代码落点与依赖规则。写任何代码之前先读它，用来回答「这段代码该放哪、要接进哪些注册点」；写代码本身的风格约束读 [CODING.md](CODING.md)，做 UI 读 [UI.md](UI.md)，设计新系统读 [PLAN.md](PLAN.md)。

## 项目是什么

WorldBox 的修仙玩法模组「修仙[重制]」（mod id `CULTIWAY`）。技术底座：

- **NML（NeoModLoader）** 加载模组。NML 按约定反射找到 `Source/ModClass.cs` 的 `ModClass : BasicMod<ModClass>` 作为唯一入口。
- **双轨编译**：进游戏时 NML 自己把 `Source/` 编译成模组（产物在游戏目录 `StreamingAssets/mods/NML/CompiledMods/CULTIWAY.dll`）；`dotnet build Cultiway.csproj` 的产物只给 IDE 和静态检查用，游戏不加载它。改动源码后在[独立游戏环境](../Doc/开发指南/实机验证.md)重启验证。
- **Harmony** 补丁修改原版行为；**Friflo ECS** 承载模组自己的运行时实体；原版游戏源码与资源在 `.GameSource/`（本地参考，查 API 和资源命名用）。

## 模组生命周期（顺序即依赖）

按[生命周期](../Doc/架构/生命周期.md)核对加载顺序、世界切换与释放。内容系统在 `Source/Content/Manager.cs` 登记，核心系统在 `ModClass.OnModLoad` 登记。初始化顺序以实际调用为准。需要跨帧工作时读[性能与调度](../Doc/架构/性能与调度.md)。

## 目录地图

```
Source/
  ModClass.cs            唯一入口：生命周期、SystemRoot、每帧驱动、热重载
  WorldboxGame.cs        原版资产总库（反射发现下面的 Worldbox*.cs）
  Worldbox*.cs           每个文件扩展一种原版资产库（BaseStats/StatusEffects/PowerTabs...）
  Abstract/              自研框架基元：ExtendLibrary、ICanInit/ICanReload、
                         AssetId/GetOnly/CloneSource/Dependency 特性、ActorExtend 基类
  AbstractGame/          对游戏本体的薄壳（AGame）
  Core/                  模组通用框架（见下）
  Content/               玩法内容（修仙域，见下）；新玩法代码默认放这里
  Patch/                 全局 Harmony 补丁（PatchXxx 命名即自动安装）
  UI/                    公共 UI 基础设施与窗口壳（分层规范见 Prompts/UI.md）
  Utils/                 无状态工具与扩展方法（Extension/XxxTools.cs）
  Const/                 常量与枚举（含可调开关 GeneralSettings）
  Tables/                历史统计 SQLite 表定义
  LocaleKeys/            类型化本地化键树（遗留；主流做法是直接写 csv）
  Debug/                 Try.Start 包裹、断言、性能跑分

Source/Core/（通用框架，不含具体修仙玩法语义）
  Components/            ECS 组件（struct : IComponent）
  Systems/Logic|Render/  核心 ECS 系统
  EventSystem/           事件总线 EventSystemHub + 事件定义 + 处理系统
  Libraries/             模组自有资产库（XxxAsset + XxxLibrary 成对）+ Manager
  Persistence/           独立 JSON 存档（ModSaveManager + SaveDocumentDefinition + 迁移链）
  Skills/                技能资料、施法顺序、构造定义与运行
    ActiveAbilities/     主动能力的选择和使用
    Casting/             施法资源与支付
    Spells/              基础法术的配方、词条、形态和执行
    Wanfa/               万法阁及其存档
  Visuals/Forms/        共用模型、部件、挂点及原版显示；Worldfall接入在内容兼容层
                       资源按版本完整加载和验证；实例从所属资源取材质，重载保留旧施放，失去引用后主线程释放
  SubWorlds/ GeoLib/ Combat/ Performance/ Pathfinding/ Logging/ Localization/
  根级文件               ActorExtend（原版 Actor 的实体绑定）、Sect/GeoRegion 管理器等

Source/Content/（修仙玩法域）
  Manager.cs             内容入口：反射 Init 全部 ICanInit（含各 ExtendLibrary），
                         手工 Add 内容 ECS 系统，最后装内容补丁
  Actors/Buildings/StatusEffects/GodPowers/...cs   内容侧 ExtendLibrary 注册类
  Cultisyses.Xian.*.cs   按境界拆分的 partial（炼气/筑基/金丹/元婴/化神）
  Combat/SkillV4/        四代法术的配方、领悟和施放
  Components/            内容 ECS 组件；Systems/Logic|Render/  内容 ECS 系统
  Libraries/             内容自有资产库 + Manager
  Artifacts/             法宝全家（能力/原子/外观目录/编排/服务/百宝阁）
  SpiritVeins/ Sects/ KnightCombat/ Magic/   大系统各自成目录（服务+系统+数据）
  Behaviours/            AI 行为节点（Beh*.cs）与条件（Conditions/Cond*.cs）
  Combat/ Visuals/ MapModeVisuals/ UI/ Patch/ Events/ AIGC/ Const/ Extensions/
  Skills/               活动创法机会与有限请求、正式已学能力、支付、接触及世界保存接入

Content/                 【数据】代码显式加载的 JSON/CSV/OBJ/AssetBundle
GameResources/           【资源】NML 约定自动扫描的贴图/动画/皮肤（cultiway/ 是模组命名空间）
Locales/                 【文本】本地化 csv（key,cz 两列），自动加载
Assemblies/              随包分发的第三方 DLL（Friflo/MathNet/LibTessDotNet）
Scripts/                 Python/PowerShell 辅助脚本（生成器/数据转换/统计）
Doc/                     架构、系统、开发指南和规划（见 PLAN.md）
Prompts/                 AI 工作规约（本文件 + CODING/UI/PLAN）
.GameSource/             原版游戏源码与资源快照（gitignore，仅本地参考）
```

## 六个关键机制

### 1. ExtendLibrary——扩展原版资产库

给原版资产库（BaseStats、StatusEffects、PowerTabs、ActorTraits…）加内容，写一个 `Source/Worldbox<库名>.cs`（或内容侧 `Source/Content/<库名>.cs`）：

```csharp
public partial class WorldboxGame
{
    public class BaseStats : ExtendLibrary<BaseStatAsset, BaseStats>
    {
        [GetOnly("armor")] public static BaseStatAsset Armor { get; private set; }      // 引用原版
        [AssetId(nameof(IronArmor))] public static BaseStatAsset IronArmor { get; ... } // 新增（id 自动加前缀）
        protected override bool AutoRegisterAssets() => true;
        protected override void OnInit() { /* 配置属性 */ }
    }
}
```

注册是全自动的：`WorldboxGame` 反射发现全部嵌套库；`Content/Manager` 反射 Init 全部 `ICanInit`。初始化顺序有要求时标 `[Dependency(typeof(其他库))]`。`CloneSourceAttribute` 用于克隆原版资产改属性。

### 2. ECS——组件与系统

- 组件是 `struct : IComponent`，通用放 `Core/Components/`，玩法专属放 `Source/Content/Components/`；
- 系统继承 `QuerySystem<T1,T2...>`（逐实体）或 `BaseSystem`（全局），低频任务继承 `Core/ThrottledSystem.cs`；
- **没有自动扫描**：Core 级系统在 `ModClass.OnModLoad` 手工 `Add`；**玩法级系统一律在 `Source/Content/Manager.cs` 的 `Init()` 里 `ModClass.I.GeneralLogicSystems.Add(new XxxSystem())`**；
- 原版 Actor 与实体的绑定：组件里挂 `ActorBinder(actorId)`，访问经 `ActorExtendManager.Get(actor)`，全程锁 `EntityStoreLock.GlobalLock`；
- 事件走 `EventSystemHub.Publish`，处理系统继承 `GenericEventSystem<T>` 并加进 `LogicEventProcessSystemGroup`。

### 3. Harmony 补丁——命名即安装

新补丁只需：类名以 `Patch` 开头、放进 `Source/Patch/`（全局）或 `Source/Content/Patch/`（内容域）命名空间，两个 `Patch/Manager` 会反射自动 `CreateAndPatchAll`，无需任何注册。方法用 `[HarmonyPostfix, HarmonyPatch(typeof(T), nameof(T.M))]` 标注，Postfix 为主。安装后需要额外动作的类写 `public static void SpecialPatch()`。

### 4. 资源三轨

| 轨道 | 目录 | 加载方式 | 新增时要改代码吗 |
|---|---|---|---|
| 贴图/动画/皮肤 | `GameResources/` | NML 按约定自动扫描，代码用相对路径键引用（`SpriteTextureLoader.getSprite("cultiway/icons/xxx")`） | 纯补图不用；新路径键要改引用代码 |
| 数据/模型/着色器 | `Content/` | 代码显式加载，路径常量在对应 Setting/Loader 里（如 `ArtifactAppearanceCatalogLoader`） | 要（有加载器就加条目，没有就写） |
| 本地化 | `Locales/*.csv` | NML 自动加载（`key,cz` 两列） | 不用；代码里 `"key".Localize()` 或 `LocalizedText.setKeyAndUpdate` |

`GameResources/cultiway/` 是模组命名空间：`icons/`（分类图标）、`effect/<名>/<变体>/{appearance,runtime,dissipation}/`（特效序列帧 + `sprites.json`）、`special_effects/`（世界级贴图）。单位皮肤放 `actors/species/civs/<种族id>/<皮肤>/`（`male*/female*/warrior*` 前缀目录自动发现，`sprites.json` 用 `Specific` 逐帧 pivot；特效的 `sprites.json` 用 `Default 0.5` 中心）。新增资源前先在 `.GameSource/Assets` 核对原版同类资源的命名。

### 5. 持久化两轨

- **随原版存档走**：`ModClass.I.WorldSaves` 协调原版人物与世界的自定义资料，各玩法在 `Content/Persistence/WorldSaveContent` 登记自己的稳定编号、数据版本、转换和恢复。`ModClass.I.W` 只是内存；把管理器加入游戏更新列表，也不代表其数据已被原版保存。世界关系和物件仍须明确登记并验证；
- **独立 JSON 存档**（跨存档的全局数据）：`Core/Persistence/ModSaveManager` + `SaveDocumentDefinition<T>` + 版本迁移链，原子写双备份，参考 `Content/Artifacts/Baibao/Persistence/`。

两轨共用 `SaveDataVersioning` 的相邻版本转换。世界资料读取不回写原文件；转换或局部丢弃时保留原档和恢复报告。当前覆盖及未接入项目见 [存档与恢复](../Doc/架构/存档与恢复.md)。不要把运行时实体编号、资源对象和图片直接写入长期资料。

### 6. UI 分层

公共基础设施与窗口壳在 `Source/UI/`（`Foundation/Controls/Adapters/Prefab` 分层，窗口继承 `TabbedWindow` / `WindowMetaGeneric` 或克隆原版 prefab）；玩法窗口、神力按钮、生物信息页在 `Source/Content/UI/`。底栏按钮经 `UI.Manager.AddSection/AddButton` 注册。细节规范以 [UI.md](UI.md) 为准。

## 依赖方向

- `Content → Core` 是正规方向；`Source/UI` 的 Foundation 层**禁止**引用 Content（UI.md 红线）；
- `Core → Content` 存在历史遗留（宗门等），**新代码禁止再加**；感到需要反向引用时，把共享概念下沉到 Core 或把功能挪进 Content；
- 公共 UI 控件进 `UI/Controls/` 的门槛：至少有两个调用方。

## 新代码落点速查

| 要做什么 | 代码放哪 | 注册点 |
|---|---|---|
| 给原版资产库加内容（新状态/新属性/新神力Tab...） | `Source/Worldbox<库名>.cs` 或 `Source/Content/<库名>.cs` 的 ExtendLibrary | 无（自动发现） |
| 新玩法系统（灵脉/元神级别） | `Source/Content/<系统名>/` 目录：服务 + 数据；组件进 `Source/Content/Components/`；系统进 `Source/Content/Systems/` | `Source/Content/Manager.cs` Init：`GeneralLogicSystems.Add(...)` |
| 新状态效果 | `Source/Content/StatusEffects.cs` 加属性并配置 | 无（自动注册）；逻辑挂 `Content/Combat/` 或独立系统 |
| 新种族/怪物 | `Source/Content/Actors.<种族>.cs` + AI 节点 `Source/Content/Behaviours/` + 任务 `Source/Content/ActorTasks.cs` | 无；皮肤贴图按目录约定自动发现 |
| 新建筑 | `Source/Content/Buildings.cs`（或其 partial） | 无；贴图按 `buildings/<id>/` 约定 |
| 新 ECS 组件/系统/事件（框架级） | `Source/Core/` 下对应目录 | `ModClass.OnModLoad` 手工 Add |
| 新 Harmony 补丁 | `Source/Patch/Patch<功能>.cs` 或 `Source/Content/Patch/Patch<功能>.cs` | 无（类名即安装） |
| 新模组自有资产类型 | `Core/Libraries/XxxAsset.cs` + `XxxLibrary.cs`；数据进 `Source/Content/<资产集合>.cs` | `Core/Libraries/Manager.cs` 四处（字段/Init/LinkAssets/PostInit） |
| 新窗口/神力按钮 | 公共→`Source/UI/`；玩法→`Source/Content/UI/` | `UI.Manager.AddSection/AddButton`；先读 UI.md |
| 新本地化键 | `Locales/<域>.csv` 加一行 `Cultiway.<域>.<名>,中文` | 无 |
| 新独立存档文档 | `XxxSaveDefinition`（定义+迁移）放进使用它的服务目录 | 服务 Init 里 `ModClass.I.Persistence.Register(...)` |
| 新工具/扩展方法/常量 | `Source/Utils/`、`Source/Utils/Extension/`、`Source/Const/` | 无 |
| 新数据表/模型/着色器 | `Content/<域>/` | 对应 Setting/Loader 的路径常量 |
| 新贴图/特效/皮肤 | `GameResources/cultiway/...`（按第 4 节约定） | 见第 4 节表格 |
| 新辅助脚本 | `Scripts/`（动词开头命名；包用 `python -m Scripts.<名>`） | 无；产物不进 git |
| 新大子系统（小世界/技能库级别） | `Source/Core/<名>Lib/`（框架）+ `Source/Content/`（玩法数据） | 自带 Manager 挂 SystemGroup；`ModClass.OnModLoad` new 并 Init |

## 技能接入

先确认玩家、自主行为或物件从哪里获得使用权，谁支付、谁确认结果和谁收尾。四代基础术读[新增法术](../Doc/开发指南/新增法术.md)，武器招式读[新增战技](../Doc/开发指南/新增战技.md)，构造操作和可变形体读[构造操作](../Doc/开发指南/构造操作.md)，持续影响读[新增状态](../Doc/开发指南/新增状态.md)。视觉表现读取同一份接触与结算结果。

## 构建与发布

- 开发迭代按 [DEBUG.md](DEBUG.md) 选择独立环境，运行时资源重载与重新编译源码分开验证。
- IDE/静态检查：`dotnet build Cultiway.csproj -c Debug`（产物不被游戏加载）；
- 发布：`pack.ps1` 打包 `Source + Assemblies + Content + GameResources + Locales + mod.json + icon.png + default_config.json` 到 `artifacts/Cultiway-<版本>.zip`（Doc/Scripts/README 不进包）。
