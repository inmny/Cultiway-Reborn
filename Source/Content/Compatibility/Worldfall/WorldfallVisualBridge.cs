using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Cultiway.Content.Combat;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Compatibility.Worldfall;

/// <summary>将共用空间快照追加到 Worldfall 0.9.8 的场景，不加载或分发其程序集。</summary>
internal static class WorldfallVisualBridge
{
    /// <summary>仅用于本模组可选显示接入的补丁编号。</summary>
    private const string HarmonyId = "Cultiway.Worldfall.SpatialVisuals";

    /// <summary>程序集加载通知只登记候选，在游戏主线程完成接入。</summary>
    private static Assembly pendingAssembly;

    /// <summary>已经核对过的外部结构。</summary>
    private static Binding binding;

    /// <summary>接触与显示读取同一实际水面，采集不要求打开镜头。</summary>
    private static WorldfallTerrainSource terrainSource;

    /// <summary>遇到外部结构不符后停止该次接入，避免逐帧重复报错。</summary>
    private static bool disabled;

    /// <summary>共用模型到外部模型的转换缓存。</summary>
    private static System.Runtime.CompilerServices.ConditionalWeakTable<SpatialVisualMesh, Dictionary<SpatialSurface, object>> models = new();

    /// <summary>复用外部实例，避免每帧重新分配模型和上传几何。</summary>
    private static readonly List<object> instances = new();

    /// <summary>同一场景收集内，身体相连的部件复用承托修正。</summary>
    private static readonly Dictionary<Actor, Vector3> bodyShifts = new();

    /// <summary>身体图片在外部坐标中的实际可见高度，只在首次使用该图片时读取。</summary>
    private static readonly Dictionary<Sprite, float> standingHeights = new();

    /// <summary>原版视角也可启动有限的图片准备，每帧只刷新一次外部原有预算。</summary>
    private static int spriteFrame = -1;

    /// <summary>只准备图片资料，不开启三维视角、不推进人物或动作。</summary>
    /// <param name="sprites">外部原有图片缓存。</param>
    internal static void PrepareSprites(object sprites)
    {
        if (spriteFrame == Time.frameCount) return;
        binding.SpriteBegin.Invoke(sprites, null);
        spriteFrame = Time.frameCount;
    }

    /// <summary>将已确认体高换成原身体图片的实际可见高度，不使用外部独立的体型追赶时钟。</summary>
    /// <param name="actor">提供站立图片的实际人物。</param><param name="height">共同姿态体高。</param>
    /// <param name="sprites">外部原有图片缓存。</param>
    /// <param name="value">实际显示高度；异步图片尚未就绪时返回零。</param>
    internal static bool TryBodyHeight(Actor actor, float height, object sprites, out float value)
    {
        var animation = actor.animation_container;
        Sprite sprite = animation?.has_idle == true && animation.idle.frames.Length > 0
            ? animation.idle.frames[0]
            : actor.getSpriteToRender();
        // 原版人形的头部另行拼接；测量同一站立帧的完整人物，不能只取没有头的身体图片。
        if (actor.hasColoredSprite() && animation.dict_frame_data.TryGetValue(sprite.name, out var standing))
            sprite = DynamicSpriteCreator.getSpriteUnit(standing, sprite, actor, actor.kingdom.getColor(),
                actor.data.phenotype_index, actor.data.phenotype_shade, actor.asset.texture_atlas);
        if (!standingHeights.TryGetValue(sprite, out float pixels))
        {
            object image = binding.SpriteGet.Invoke(sprites, new object[] { sprite });
            if (image == null)
            {
                value = 0f;
                return false;
            }

            pixels = (float)binding.ImageHeight.GetValue(image) * (float)binding.ImageVisible.GetValue(image);
            standingHeights.Add(sprite, pixels);
        }

        value = height * pixels * Mathf.Max(.03f, actor.actor_scale) / SpatialActorPose.Height(actor);
        return true;
    }

    /// <summary>本次场景收集使用的地表与图片，供身体及相连部件共用显示偏移。</summary>
    private static object sceneTerrain, sceneSprites;

    /// <summary>本次已绑定的地面取样入口。</summary>
    private static Func<float, float, float> sceneGround;

    /// <summary>收集上下文只对本次实际绘制帧有效。</summary>
    private static int sceneFrame = -1;

    /// <summary>实际身体和手部共用本次桥面、游泳及跳跃偏移，不推进动作。</summary>
    /// <param name="actor">本次实际身体。</param>
    internal static Vector3 BodyShift(Actor actor) => sceneFrame == Time.frameCount
        ? ResolveBodyShift(actor, sceneTerrain, sceneSprites, sceneGround)
        : Vector3.zero;

    /// <summary>当前活动区域的原模型桥面，面外返回负无穷。</summary>
    internal static Func<Vector2, float> DeckHeightAt;

    /// <summary>沿原模组的液体与栈桥规则确认当前是否游泳，不读取镜头缓存。</summary>
    /// <param name="actor">实际人物。</param>
    internal static bool IsSwimming(Actor actor) => actor.isAffectedByLiquid() && !actor.asset.is_boat &&
        (actor.position_height >= .3f || float.IsNegativeInfinity(DeckHeightAt(actor.current_position)));

    /// <summary>普通桥面在世界脚下采集时换算一次，保持原模组的站立高度规则。</summary>
    /// <param name="actor">实际人物。</param><param name="foot">已加入地表的原版逻辑根点。</param>
    /// <param name="ground">本轮同位置的地表高度。</param>
    internal static Vector3 StandingFoot(Actor actor, Vector3 foot, float ground)
    {
        if (actor.asset.is_boat || foot.z - ground >= .3f) return foot;
        float deck = DeckHeightAt(foot);
        if (!float.IsNegativeInfinity(deck) && deck > ground - .05f) foot.z += deck - ground;
        return foot;
    }

    /// <summary>世界脚下已经包含桥面，显示只加入原版悬浮和小跳偏移。</summary>
    /// <param name="actor">实际人物。</param><param name="foot">共同地表中的逻辑根点。</param>
    internal static Vector3 SurfaceRoot(Actor actor, Vector3 foot) =>
        foot + new Vector3(actor.move_jump_offset.x, 0f,
            binding.Hovers(actor) ? actor.move_jump_offset.y : 0f);

    /// <summary>把实际游泳图片对应的水面根点用于共同接触。</summary>
    /// <param name="actor">实际人物。</param><param name="foot">共同地表根点。</param>
    internal static Vector3 SwimmingRoot(Actor actor, Vector3 foot)
    {
        Sprite sprite = actor.getSpriteToRender();
        if (!standingHeights.TryGetValue(sprite, out float pixels))
        {
            // 新动画帧可能尚未进入外部图片预算；直接测量真实图片，不等待镜头上传。
            AssetManager.dynamic_sprites_library.checkDirty();
            Color32[] colors = CreatureAppearanceService.ReadPixels(sprite);
            int width = Mathf.RoundToInt(sprite.rect.width), height = Mathf.RoundToInt(sprite.rect.height);
            int bottom = height, top = 0;
            for (int y = 0; y < height; y++)
            for (int column = 0; column < width; column++)
                if (colors[y * width + column].a >= 128)
                {
                    bottom = Mathf.Min(bottom, y);
                    top = y + 1;
                    break;
                }
            pixels = (top > bottom ? top - bottom : height) /
                     (sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : 100f);
            standingHeights.Add(sprite, pixels);
        }
        float visibleHeight = pixels * Mathf.Abs(actor.current_scale.y);
        float x = foot.x + actor.move_jump_offset.x;
        return new Vector3(x, foot.y, terrainSource.LiquidSurface(x, foot.y) - visibleHeight * .4f);
    }

    /// <summary>供游戏验证读取的当前接入状态。</summary>
    internal static string Status { get; private set; } = "未加载 Worldfall";

    /// <summary>当前是否已有可用的三维消费者。</summary>
    internal static bool IsInstalled => binding != null && !disabled;

    /// <summary>最近一次实际提交的模型数量。</summary>
    internal static int LastMeshCount { get; private set; }

    /// <summary>最近一次转换与追加耗时，不含外部模组绘制。</summary>
    internal static double LastSubmitMilliseconds { get; private set; }

    /// <summary>最近实际收集场景的视点，用于共用声音定位。</summary>
    private static Vector3 listenerPosition, listenerRight;

    /// <summary>视点只在对应场景仍在绘制时有效。</summary>
    private static int listenerFrame = -10;

    /// <summary>三维视角启用时提供其真实视点；否则保留调用方的原版镜头。</summary>
    /// <param name="position">视点位置。</param>
    /// <param name="right">视点右侧方向。</param>
    internal static void TryGetListener(ref Vector3 position, ref Vector3 right)
    {
        if (!IsInstalled || Time.frameCount - listenerFrame > 2) return;
        position = listenerPosition;
        right = listenerRight;
    }

    /// <summary>发现已经加载或稍后加载的 Worldfall；不要求玩家安装它。</summary>
    internal static void Initialize()
    {
        SpatialCombatFeedback.AudioPosition = ToAudioPosition;
        AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoaded;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) Discover(assembly);
    }

    /// <summary>让游戏原有声音素材相对实际三维视点定位，沿用游戏已有音量与素材管理。</summary>
    /// <param name="position">真实作用的地图坐标。</param>
    private static Vector3 ToAudioPosition(Vector3 position)
    {
        if (!IsInstalled || Time.frameCount - listenerFrame > 2) return position;
        Vector3 delta = position - listenerPosition;
        delta.z = 0f;
        Vector3 camera = World.world.camera.transform.position;
        return new Vector3(camera.x + Vector3.Dot(delta, listenerRight),
            camera.y + Vector3.Dot(delta, Vector3.Cross(Vector3.forward, listenerRight)));
    }

    /// <summary>登记可选依赖，不在程序集加载线程操作 Unity 或安装补丁。</summary>
    /// <param name="sender">程序集加载通知来源。</param>
    /// <param name="args">刚加载的程序集。</param>
    private static void OnAssemblyLoaded(object sender, AssemblyLoadEventArgs args) => Discover(args.LoadedAssembly);

    /// <summary>通过实际入口类型识别包，而非依赖机器上的安装路径。</summary>
    /// <param name="assembly">当前已经加载的程序集。</param>
    private static void Discover(Assembly assembly)
    {
        if (assembly.GetType("FirstPerson.WorldBoxMod", false) != null) pendingAssembly = assembly;
    }

    /// <summary>只在主线程首次发现依赖时核对结构并安装场景收集后的追加入口。</summary>
    internal static void InstallIfNeeded()
    {
        if (disabled) return;
        if (binding != null)
        {
            FormWorldfallRenderer.ClearIfNative();
            return;
        }

        if (pendingAssembly == null) return;
        try
        {
            Binding candidate = new(pendingAssembly);
            terrainSource = new WorldfallTerrainSource(pendingAssembly);
            var bodyObstacles = new WorldfallBodyObstacles(pendingAssembly);
            new Harmony(HarmonyId).Patch(candidate.Collect,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeCollect)),
                postfix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(AfterCollect)));
            new Harmony(HarmonyId).Patch(candidate.PlaceItem,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforePlaceItem)));
            new Harmony(HarmonyId).Patch(candidate.PlaceArm,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforePlaceArm)));
            new Harmony(HarmonyId).Patch(candidate.PossessedStep,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforePossessedStep)));
            new Harmony(HarmonyId).Patch(candidate.CheckJump,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforePossessedJump)));
            new Harmony(HarmonyId).Patch(candidate.DodgeKey,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforePossessedDodge)));
            new Harmony(HarmonyId).Patch(candidate.KeepBodyClear,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeKeepBodyClear)));
            new Harmony(HarmonyId).Patch(candidate.StandOn,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeStandOn)));
            new Harmony(HarmonyId).Patch(candidate.Steer,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeSteer)));
            new Harmony(HarmonyId).Patch(candidate.DrawThrown,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeDrawThrown)));
            new Harmony(HarmonyId).Patch(candidate.DrawBuildingModel,
                prefix: new HarmonyMethod(typeof(WorldfallVisualBridge), nameof(BeforeDrawBuildingModel)));
            binding = candidate;
            ControlledCultivatorSkillControls.ReadFirstPersonAim = ReadSkillAim;
            FormWorldfallRenderer.Install(pendingAssembly);
            BodyWorldfallRenderer.Install(pendingAssembly);
            BodyOrganWorldfall.Install(pendingAssembly);
            terrainSource.Install();
            bodyObstacles.Install();
            Status = "已接入 Worldfall 0.9.8 共用空间战斗表现";
            ModClass.LogInfo(Status);
        }
        catch (Exception exception)
        {
            // 可选模组的结构和补丁入口是外部边界；接入失败不应中断原版战斗。
            Disable(exception);
        }
    }

    /// <summary>Worldfall 0.9.8只记首次朝水方向；岸线改变后让原入口重新采样，与实际阻挡一致。</summary>
    /// <param name="__0">外部当前建筑显示记录。</param><param name="__1">实际建筑。</param>
    private static void BeforeDrawBuildingModel(object __0, Building __1)
    {
        if (!disabled && binding != null && __1.asset.type == "type_docks")
            binding.DockHeading.SetValue(__0, float.NaN);
    }

    /// <summary>近战武器已交给真实运动体时，只隐藏第一人称重复的静态持物，不改变持有和攻击状态。</summary>
    private static bool BeforePlaceItem()
    {
        if (disabled || binding == null) return true;
        object root = binding.RootInstance.GetValue(null);
        Actor actor = root == null ? null : (Actor)binding.RootHost.GetValue(root);
        return root == null || !Skills.ConstructedAbilityService.IsWeaponBorrowed(actor);
    }

    /// <summary>按本轮已经发布的左右手分别替换第一人称手臂，预留但未接管的部位保持原显示。</summary>
    /// <param name="__3">是否为左臂。</param>
    private static bool BeforePlaceArm(bool __3)
    {
        if (disabled || binding == null) return true;
        object root = binding.RootInstance.GetValue(null);
        Actor actor = root == null ? null : (Actor)binding.RootHost.GetValue(root);
        return actor == null || !Skills.ConstructedAbilityService.TryGetBodyPose(actor.getID(),
            __3 ? Core.Skills.BodyOccupancy.LeftArm : Core.Skills.BodyOccupancy.RightArm, out _);
    }

    /// <summary>外部模组替换了原版受控移动，需在它实际使用的入口遵守同一动作占用。</summary>
    /// <param name="__0">当前受控人物。</param>
    /// <param name="__result">原地动作期间的主动移动量。</param>
    private static bool BeforePossessedStep(Actor __0, ref float __result)
    {
        if (disabled || !CombatWorldService.ShouldPauseMovement(__0)) return true;
        __result = 0f;
        return false;
    }

    /// <summary>第一人称跳跃使用外部自己的入口，在其取得高度前尊重该人物的站姿占用。</summary>
    private static bool BeforePossessedJump(Actor __1) => CanLeaveStance(__1);

    /// <summary>外部已装备的闪步从方向输入启动，和跳跃共用同一人物的站姿检查。</summary>
    private static bool BeforePossessedDodge(Actor __0) => CanLeaveStance(__0);

    private static bool CanLeaveStance(Actor actor) =>
        disabled || actor == null || !BodyControlState.HasControl(actor.id, BodyOccupancy.Stance);

    /// <summary>读取实际三维准星和地块。首次绘制尚未就绪时，仍由这一视角接管输入。</summary>
    private static (bool Active, Vector3? Point, BaseSimObject Target) ReadSkillAim(Actor actor)
    {
        object view = binding.RootInstance.GetValue(null);
        if (view == null || !(bool)binding.RootFirstPerson.GetValue(view)) return default;
        if (!ReferenceEquals(binding.RootHost.GetValue(view), actor) || !binding.AimReady(actor))
            return (true, null, null);

        object[] hit = { null, null, false };
        if (!(bool)binding.AimPoint.Invoke(null, hit)) return (true, null, null);
        float x = (float)binding.AimX.GetValue(hit[0]), y = (float)binding.AimY.GetValue(hit[0]);
        BaseSimObject target = (Actor)hit[1];
        if (target == null && binding.RootPicked.GetValue(view) is Building building &&
            World.world.GetTile(Mathf.FloorToInt(x), Mathf.FloorToInt(y))?.building == building)
            target = building;
        return (true, new Vector3(x, y, 0f), target);
    }

    /// <summary>共同动作、受力或模型承托期间不再按外部地面轮廓推离，避免把屋面人物推到屋外。</summary>
    /// <param name="__0">正在完成原地动作的人物。</param>
    private static bool BeforeKeepBodyClear(Actor __0) => disabled || __0 == null ||
                                                          !CombatWorldService.ShouldPauseMovement(__0) &&
                                                          !Skills.ConstructedActorImpulse.Owns(__0);

    /// <summary>保留实际动作或受力的高度，显示端不能再落地并清空同一人物的承托。</summary>
    /// <param name="__0">正在绘制的人物。</param><param name="__4">外部已有的跳过二次落地标志。</param>
    private static void BeforeStandOn(Actor __0, ref bool __4)
    {
        if (!disabled && __0 != null && (Cultiway.Core.Skills.BodyControlState.ControlsHeight(__0.id) ||
                                         Skills.ConstructedActorImpulse.Owns(__0))) __4 = true;
    }

    /// <summary>周围人物的绘制避让同样遵守实际受力、停顿及身体占用，不在绘制时改写这些运动。</summary>
    /// <param name="__0">正在被绘制的人物。</param><param name="__result">暂停避让时没有位置变化。</param>
    private static bool BeforeSteer(Actor __0, ref bool __result)
    {
        if (disabled || __0 == null || !CombatWorldService.ShouldPauseMovement(__0) &&
            !Skills.ConstructedActorImpulse.Owns(__0)) return true;
        __result = false;
        return false;
    }

    /// <summary>御器代理弹道已由真实投射物快照显示，避免外部按未知编号再叠一张平面图片。</summary>
    /// <param name="__0">正在绘制的实际原版投射物。</param><param name="__result">是否已经提供绘制。</param>
    private static bool BeforeDrawThrown(Projectile __0, ref bool __result)
    {
        if (disabled || !NativeProjectileFlights.UsesSpatialVisual(__0)) return true;
        __result = true;
        return false;
    }

    /// <summary>身体开始收集前绑定本次地面，身体与随后追加的手部使用同一显示偏移。</summary>
    /// <param name="__3">本次地面包装。</param><param name="__4">本次人物图片缓存。</param>
    private static void BeforeCollect(object __3, object __4)
    {
        if (disabled || binding == null) return;
        sceneTerrain = binding.SamplerCache.GetValue(__3);
        sceneSprites = __4;
        sceneGround = (Func<float, float, float>)Delegate.CreateDelegate(
            typeof(Func<float, float, float>), sceneTerrain, binding.SampleHeight);
        sceneFrame = Time.frameCount;
        bodyShifts.Clear();
        BodyOrganWorldfall.BeginScene();
    }

    /// <summary>读取同一份快照；此回调可能为多个视角执行，绝不推进状态或产生玩法作用。</summary>
    /// <param name="__instance">外部场景收集器。</param>
    /// <param name="__0">该次绘制的视点。</param>
    /// <param name="__1">该次可见范围。</param>
    /// <param name="__3">外部地面采样包装。</param>
    /// <param name="__4">本次场景使用的原版人物图片缓存。</param>
    private static void AfterCollect(object __instance, object __0, float __1, object __3, object __4)
    {
        if (disabled || binding == null) return;
        Stopwatch watch = Stopwatch.StartNew();
        try
        {
            object terrain = sceneTerrain;
            Func<float, float, float> ground = sceneGround;
            float eyeX = (float)binding.ViewX.GetValue(__0);
            float eyeY = (float)binding.ViewY.GetValue(__0);
            float yaw = (float)binding.ViewYaw.GetValue(__0);
            FormWorldfallRenderer.Prepare(ground, id =>
            {
                Actor actor = World.world.units.get(id);
                return actor == null ? Vector3.zero : ResolveBodyShift(actor, terrain, __4, ground);
            });
            BodyOrganWorldfall.AppendScene();
            IList targetMeshes = (IList)binding.SceneMeshes.GetValue(__instance);
            listenerPosition = new Vector3(eyeX, eyeY);
            listenerRight = new Vector3(Mathf.Sin(yaw), -Mathf.Cos(yaw));
            listenerFrame = Time.frameCount;
            SpatialVisualEffects.SetView(new Vector2(eyeX, eyeY), __1);
            LastMeshCount = 0;
            for (int i = 0; i < CombatSpatialVisualSystem.Meshes.Count; i++)
            {
                SpatialVisualMeshInstance draw = CombatSpatialVisualSystem.Meshes[i];
                if (Vector2.Distance(draw.TransformPoint(draw.Model.Bounds.center), new Vector2(eyeX, eyeY)) >
                    __1 + Vector3.Scale(draw.Model.Bounds.extents, draw.Scale).magnitude) continue;
                Dictionary<SpatialSurface, object> variants = models.GetOrCreateValue(draw.Model);
                if (!variants.TryGetValue(draw.Surface, out object model))
                {
                    model = ConvertModel(draw.Model, draw.Surface, draw.PixelFx);
                    variants.Add(draw.Surface, model);
                }

                if (LastMeshCount == instances.Count) instances.Add(Activator.CreateInstance(binding.Instance.Type));
                object instance = instances[LastMeshCount++];
                binding.Instance.Set(instance, "Model", model);
                Vector3 shift = draw.GroundActor == null
                    ? Vector3.zero
                    : ResolveBodyShift(draw.GroundActor, terrain, __4, ground);
                float baseHeight = draw.AbsoluteHeight ? 0 : ground(draw.GroundAnchor.x, draw.GroundAnchor.y);
                Vector3 position = draw.Position + shift + Vector3.forward * baseHeight;
                binding.Instance.Set(instance, "Position", binding.Vector(position.x, position.y, position.z));
                Quaternion rotation = draw.Billboard
                    ? Core.PixelFx.PixelFxMeshView.Rotation(listenerRight, Vector3.forward)
                    : draw.Rotation;
                Vector3 scale = draw.Scale;
                if (draw.Model == SpatialVisualGeometry.Rod)
                {
                    Vector3 end = draw.TransformPoint(Vector3.forward) + shift;
                    end.z += draw.GroundActor == null ? ground(end.x, end.y) : baseHeight;
                    Vector3 delta = end - position;
                    rotation = Quaternion.FromToRotation(Vector3.forward, delta);
                    scale.z = delta.magnitude;
                }

                binding.Instance.Set(instance, "Basis", binding.Matrix(rotation, scale));
                binding.Instance.Set(instance, "Multiply", Pack(draw.Tint));
                binding.Instance.Set(instance, "Fade", draw.Tint.a);
                bool lit = draw.Surface is SpatialSurface.Stone or SpatialSurface.Water or SpatialSurface.Ice
                    or SpatialSurface.Foliage or SpatialSurface.Wood or SpatialSurface.Metal;
                binding.Instance.Set(instance, "Emissive", draw.Emissive && !lit);
                binding.Instance.Set(instance, "Tag", -2);
                binding.Instance.Set(instance, "KeepSmall", true);
                targetMeshes.Add(instance);
            }
        }
        catch (Exception exception)
        {
            // 外部绘制资料可能随版本变化；在唯一显示边界报告并停用接入，不干预玩法实体。
            Disable(exception);
        }

        LastSubmitMilliseconds = watch.Elapsed.TotalMilliseconds;
    }

    /// <summary>与外部模组实际身体使用同一水面、栈桥和跳起规则，不改变二维位置与玩法高度。</summary>
    /// <param name="actor">实际身体。</param><param name="terrain">本帧地形缓存。</param>
    /// <param name="sprites">本帧图片缓存。</param><param name="ground">已绑定的地表采样。</param>
    private static Vector3 ResolveBodyShift(Actor actor, object terrain, object sprites,
        Func<float, float, float> ground)
    {
        if (bodyShifts.TryGetValue(actor, out Vector3 cached)) return cached;
        bool controlled = Skills.ConstructedAbilityService.TryGetBodyRoot(actor.id, out var pose, out Vector3 root);
        if (!controlled) root = SpatialActorPose.Foot(actor);
        float x = root.x + actor.move_jump_offset.x;
        float y = root.y;
        float groundHeight = ground(x, y);
        bool swimming = binding.IsSwimming(actor);
        if (root.z < .3f && !actor.asset.is_boat && binding.DeckHeight(x, y, out float deck) &&
            deck > groundHeight - .05f)
        {
            groundHeight = deck;
            swimming = false;
        }

        float foot = groundHeight + root.z + (binding.Hovers(actor) ? actor.move_jump_offset.y : 0f);
        if (swimming)
        {
            object image = binding.SpriteGet.Invoke(sprites, new object[] { actor.getSpriteToRender() });
            if (image != null)
            {
                float visibleHeight = (float)binding.ImageHeight.GetValue(image) * Mathf.Abs(actor.current_scale.y) *
                                      (float)binding.ImageVisible.GetValue(image);
                if (controlled) visibleHeight *= pose.Height / SpatialActorPose.Height(actor);
                foot = (float)binding.LiquidSurface.Invoke(terrain, new object[] { x, y }) - visibleHeight * .4f;
            }
        }

        Vector3 shift = new(actor.move_jump_offset.x, 0f,
            foot - ground(root.x, y) - root.z);
        bodyShifts.Add(actor, shift);
        return shift;
    }

    /// <summary>一次转换局部顶点、面色和三角形，后续帧只更新姿态。</summary>
    /// <param name="mesh">不含外部绘制句柄的共用模型。</param>
    /// <param name="surface">本次组合选用的材料。</param>
    private static object ConvertModel(SpatialVisualMesh mesh, SpatialSurface surface, bool pixelFx)
    {
        Dictionary<uint, byte> palette = new();
        List<uint> orderedColors = new();
        byte[] slots = new byte[mesh.Colors.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            Color32 source = mesh.Colors[i];
            uint color = Pack(source);
            if (pixelFx) color = (color & 0xFFFFFFu) | (uint)source.a << 24;
            if (!palette.TryGetValue(color, out byte slot))
            {
                slot = orderedColors.Count < 256 ? (byte)orderedColors.Count : ClosestSlot(color, orderedColors);
                if (orderedColors.Count < 256) orderedColors.Add(color);
                palette.Add(color, slot);
            }

            slots[i] = slot;
        }

        object part = Activator.CreateInstance(binding.Part.Type);
        binding.Part.Set(part, "Name", "body");
        binding.Part.Set(part, "Parent", -1);
        binding.Part.Set(part, "Pos", Flatten(mesh.Vertices));
        binding.Part.Set(part, "Nrm", Flatten(mesh.Normals));
        binding.Part.Set(part, "Tri", mesh.Triangles);
        binding.Part.Set(part, "Slot", slots);
        binding.Part.Set(part, "Axis", new byte[slots.Length]);
        Array parts = Array.CreateInstance(binding.Part.Type, 1);
        parts.SetValue(part, 0);
        object model = Activator.CreateInstance(binding.Model.Type);
        binding.Model.Set(model, "Name", "Cultiway/" + mesh.Name);
        binding.Model.Set(model, "Parts", parts);
        binding.Model.Set(model, "SlotNames", orderedColors.Select((_, i) => "material_" + i).ToArray());
        // 已核对 Worldfall 0.9.8 的 MeshKind 与 MeshSlotFlags，使用它自己的火、玻璃、岩石和叶面质感。
        byte kind = surface switch
        {
            SpatialSurface.Flame => 11,
            SpatialSurface.Water or SpatialSurface.Ice or SpatialSurface.Energy => 12,
            SpatialSurface.Stone => 14,
            SpatialSurface.Foliage => 1,
            SpatialSurface.Mist => 7,
            SpatialSurface.Wood => 2,
            SpatialSurface.Metal => 10,
            _ => 0
        };
        byte flags = surface switch
        {
            SpatialSurface.Flame => 1,
            SpatialSurface.Water or SpatialSurface.Ice => 24,
            SpatialSurface.Energy => 40,
            SpatialSurface.Mist => 8,
            SpatialSurface.Metal => 16,
            _ => 0
        };
        if (pixelFx) flags = 8;
        binding.Model.Set(model, "SlotKind", Enumerable.Repeat(kind, orderedColors.Count).ToArray());
        binding.Model.Set(model, "SlotFlags", Enumerable.Repeat(flags, orderedColors.Count).ToArray());
        binding.Model.Set(model, "SlotColor", orderedColors.ToArray());
        Vector3 min = mesh.Vertices[0];
        Vector3 max = min;
        foreach (Vector3 vertex in mesh.Vertices)
        {
            min = Vector3.Min(min, vertex);
            max = Vector3.Max(max, vertex);
        }

        binding.Model.Set(model, "Min", binding.Vector(min.x, min.y, min.z));
        binding.Model.Set(model, "Max", binding.Vector(max.x, max.y, max.z));
        return model;
    }

    /// <summary>外部网格的颜色槽是一个字节，超出时保留最接近的颜色和透明度。</summary>
    private static byte ClosestSlot(uint color, List<uint> colors)
    {
        int bestDistance = int.MaxValue;
        byte best = 0;
        for (int index = 0; index < colors.Count; index++)
        {
            int distance = 0;
            for (int shift = 0; shift <= 24; shift += 8)
            {
                int delta = (byte)(color >> shift) - (byte)(colors[index] >> shift);
                distance += delta * delta;
            }
            if (distance >= bestDistance) continue;
            best = (byte)index;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>将显式顶点数组展开为外部绘制所需的浮点资料。</summary>
    /// <param name="values">需要展开的向量数组。</param>
    private static float[] Flatten(Vector3[] values)
    {
        float[] result = new float[values.Length * 3];
        for (int i = 0; i < values.Length; i++)
        {
            result[i * 3] = values[i].x;
            result[i * 3 + 1] = values[i].y;
            result[i * 3 + 2] = values[i].z;
        }

        return result;
    }

    /// <summary>外部颜色按红、绿、蓝、透明度排列。</summary>
    /// <param name="color">待转换颜色。</param>
    private static uint Pack(Color color)
    {
        Color32 value = color;
        return (uint)(value.r | value.g << 8 | value.b << 16) | 0xFF000000u;
    }

    /// <summary>唯一故障出口，保留具体原因并停止本次可选显示接入。</summary>
    /// <param name="exception">外部显示边界的具体故障。</param>
    private static void Disable(Exception exception)
    {
        disabled = true;
        ControlledCultivatorSkillControls.ReadFirstPersonAim = null;
        Skills.ConstructedAbilityService.GroundProvider = null;
        Skills.ConstructedAbilityService.BodyWallHeights = null;
        Skills.ConstructedAbilityService.CaptureBodyObstacles = null;
        Skills.ConstructedAbilityService.BodyEnvironmentProvider = null;
        Skills.ConstructedAbilityService.StandingFootProvider = null;
        Skills.BodyLocomotion.ObstacleAllowed = null;
        Skills.BodyLocomotion.DestinationAllowed = null;
        Skills.BodyLocomotion.SurfaceHeight = null;
        Skills.BodyLocomotion.SurfaceContact = null;
        Skills.BodyLocomotion.SavedSurface = null;
        Skills.BodyLocomotion.CeilingHeight = null;
        Skills.BodyActionBinding.FitProvider = null;
        Skills.BodyActionBinding.SourceStateValid = null;
        Status = "Worldfall 空间显示接入已停用：" + exception.Message;
        ModClass.LogError(Status + "\n" + exception);
    }

    /// <summary>世界切换时释放外部模型引用；已安装的入口继续等待新世界快照。</summary>
    internal static void ClearWorldState()
    {
        FormWorldfallRenderer.Clear();
        BodyWorldfallRenderer.Clear();
        BodyOrganWorldfall.Clear();
        OrganWorldfallRenderer.Clear();
        models = new();
        instances.Clear();
        bodyShifts.Clear();
        sceneTerrain = sceneSprites = null;
        sceneGround = null;
        sceneFrame = -1;
        standingHeights.Clear();
        spriteFrame = -1;
        LastMeshCount = 0;
        listenerFrame = -10;
    }

    /// <summary>在接入边界一次核对所需外部字段，不把外部类型泄漏给核心框架。</summary>
    private sealed class Shape
    {
        /// <summary>外部资料类型。</summary>
        internal readonly Type Type;

        /// <summary>已经核对的字段。</summary>
        private readonly Dictionary<string, FieldInfo> fields = new();

        /// <summary>显式列出当前版本实际需要的字段，缺失时接入失败。</summary>
        /// <param name="assembly">可选模组的已加载程序集。</param>
        /// <param name="name">外部资料类型的短名称。</param>
        /// <param name="names">当前适配实际使用的字段名。</param>
        internal Shape(Assembly assembly, string name, params string[] names)
        {
            Type = assembly.GetType("FirstPerson.Core." + name, true);
            foreach (string field in names)
                fields.Add(field, Type.GetField(field) ??
                                  throw new MissingFieldException(Type.FullName, field));
        }

        /// <summary>写入已经核对的显示字段。</summary>
        /// <param name="target">外部资料实例。</param>
        /// <param name="field">已经核对的字段名。</param>
        /// <param name="value">待写入的显示资料。</param>
        internal void Set(object target, string field, object value) => fields[field].SetValue(target, value);
    }

    /// <summary>当前参考版本的最小结构；所有反射查找在安装时完成。</summary>
    private sealed class Binding
    {
        /// <summary>外部栈桥给出的承托高度。</summary>
        internal delegate bool DeckHeightResolver(float x, float y, out float height);

        /// <summary>外部实际身体的水面、跳起和栈桥查询。</summary>
        internal readonly Func<Actor, bool> IsSwimming, Hovers;

        /// <summary>栈桥高度查询。</summary>
        internal readonly DeckHeightResolver DeckHeight;

        /// <summary>水面及图片查询，复用外部本帧已经使用的数据。</summary>
        internal readonly MethodInfo LiquidSurface, SpriteGet, SpriteBegin;

        /// <summary>原版人物图片的真实高度与有效像素比例。</summary>
        internal readonly FieldInfo ImageHeight;

        /// <summary>可见身体的高度比例。</summary>
        internal readonly PropertyInfo ImageVisible;

        /// <summary>场景收集入口。</summary>
        internal readonly MethodInfo Collect;

        /// <summary>未知原版投射物的平面回退入口，仅接管本模组的御器代理。</summary>
        internal readonly MethodInfo DrawThrown;

        /// <summary>第一人称持物绘制入口，仅处理重复的静态武器。</summary>
        internal readonly MethodInfo PlaceItem;

        /// <summary>第一人称手臂入口，掌击时让共用手臂代替右臂。</summary>
        internal readonly MethodInfo PlaceArm;

        /// <summary>外部模组替换后的受控移动、跳闪及近处重叠修正。</summary>
        internal readonly MethodInfo PossessedStep, CheckJump, DodgeKey, KeepBodyClear, StandOn;

        /// <summary>场景绘制对周围人物执行的避让移动。</summary>
        internal readonly MethodInfo Steer;

        /// <summary>实际建筑模型入口；施工模型也由此分派。</summary>
        internal readonly MethodInfo DrawBuildingModel;

        /// <summary>外部船坞显示方向，仅清除过期缓存，不修改世界事实。</summary>
        internal readonly FieldInfo DockHeading;

        /// <summary>外部视角的实例、真实宿主和准星当前拾取对象。</summary>
        internal readonly PropertyInfo RootInstance, RootHost, RootFirstPerson, RootPicked;

        /// <summary>复用外部实际的准星检测，并将落点读为地图坐标。</summary>
        internal readonly Func<Actor, bool> AimReady;
        internal readonly MethodInfo AimPoint;
        internal readonly FieldInfo AimX, AimY;

        /// <summary>场景模型列表。</summary>
        internal readonly FieldInfo SceneMeshes;

        /// <summary>地表采样资料。</summary>
        internal readonly FieldInfo SamplerCache;

        /// <summary>地表高度方法。</summary>
        internal readonly MethodInfo SampleHeight;

        /// <summary>视点三维坐标及平面朝向。</summary>
        internal readonly FieldInfo ViewX, ViewY, ViewZ, ViewYaw;

        /// <summary>局部模型、部件和实例所需字段。</summary>
        internal readonly Shape Model, Part, Instance;

        /// <summary>外部向量构造方法。</summary>
        private readonly ConstructorInfo vector;

        /// <summary>外部变换基构造方法。</summary>
        private readonly ConstructorInfo matrix;

        /// <summary>只核对确实使用的场景与绘制资料。</summary>
        /// <param name="assembly">可选模组的已加载程序集。</param>
        internal Binding(Assembly assembly)
        {
            Type root = assembly.GetType("FirstPerson.WorldBoxMod", true);
            RootInstance = root.GetProperty("Instance") ?? throw new MissingMemberException(root.FullName, "Instance");
            RootHost = root.GetProperty("Host") ?? throw new MissingMemberException(root.FullName, "Host");
            RootFirstPerson = root.GetProperty("IsFirstPerson") ?? throw new MissingMemberException(root.FullName, "IsFirstPerson");
            RootPicked = root.GetProperty("Picked") ?? throw new MissingMemberException(root.FullName, "Picked");
            KeepBodyClear = root.GetMethod("KeepBodyClear", BindingFlags.Instance | BindingFlags.NonPublic) ??
                            throw new MissingMethodException(root.FullName, "KeepBodyClear");
            StandOn = root.GetMethod("StandOn", BindingFlags.Instance | BindingFlags.NonPublic) ??
                      throw new MissingMethodException(root.FullName, "StandOn");
            Type steering = assembly.GetType("FirstPerson.Steering", true);
            Steer = steering.GetMethod("Steer", new[] { typeof(Actor), typeof(float) }) ??
                    throw new MissingMethodException(steering.FullName, "Steer");
            Type possession = assembly.GetType("FirstPerson.PossessionHooks", true);
            PossessedStep = possession.GetMethod("PossessedStep", BindingFlags.Static | BindingFlags.NonPublic) ??
                            throw new MissingMethodException(possession.FullName, "PossessedStep");
            DodgeKey = possession.GetMethod("DodgeKey", BindingFlags.Static | BindingFlags.NonPublic) ??
                       throw new MissingMethodException(possession.FullName, "DodgeKey");
            Type jumps = assembly.GetType("FirstPerson.Jumps", true);
            CheckJump = jumps.GetMethod("CheckJump", BindingFlags.Static | BindingFlags.NonPublic) ??
                        throw new MissingMethodException(jumps.FullName, "CheckJump");
            Type hands = assembly.GetType("FirstPerson.Core.Hands", true);
            PlaceItem = hands.GetMethod("PlaceItem", BindingFlags.Instance | BindingFlags.NonPublic) ??
                        throw new MissingMethodException(hands.FullName, "PlaceItem");
            PlaceArm = hands.GetMethod("PlaceArm", BindingFlags.Instance | BindingFlags.NonPublic) ??
                       throw new MissingMethodException(hands.FullName, "PlaceArm");
            Type scene = assembly.GetType("FirstPerson.SceneCollector", true);
            DrawBuildingModel = scene.GetMethod("DrawBuildingModel", BindingFlags.Instance | BindingFlags.NonPublic) ??
                                throw new MissingMethodException(scene.FullName, "DrawBuildingModel");
            DockHeading = scene.GetNestedType("NearBuilding", BindingFlags.NonPublic).GetField("DockHeading") ??
                          throw new MissingFieldException("NearBuilding", "DockHeading");
            IsSwimming =
                (Func<Actor, bool>)Delegate.CreateDelegate(typeof(Func<Actor, bool>), scene.GetMethod("IsSwimming"));
            Hovers = (Func<Actor, bool>)Delegate.CreateDelegate(typeof(Func<Actor, bool>),
                scene.GetMethod("Hovers", BindingFlags.Static | BindingFlags.NonPublic));
            DeckHeight = (DeckHeightResolver)Delegate.CreateDelegate(typeof(DeckHeightResolver),
                assembly.GetType("FirstPerson.DockDecks", true).GetMethod("HeightAt"));
            SpriteGet = assembly.GetType("FirstPerson.SpriteCache", true).GetMethod("Get", new[] { typeof(Sprite) });
            SpriteBegin = assembly.GetType("FirstPerson.SpriteCache", true).GetMethod("BeginFrame");
            Type spriteImage = assembly.GetType("FirstPerson.Core.SpriteImage", true);
            ImageHeight = spriteImage.GetField("UnitHeight");
            ImageVisible = spriteImage.GetProperty("VisibleFraction");
            Collect = scene.GetMethod("Collect") ?? throw new MissingMethodException(scene.FullName, "Collect");
            DrawThrown = scene.GetMethod("DrawThrown", BindingFlags.Instance | BindingFlags.NonPublic) ??
                         throw new MissingMethodException(scene.FullName, "DrawThrown");
            SceneMeshes = scene.GetField("Meshes") ?? throw new MissingFieldException(scene.FullName, "Meshes");
            SamplerCache = assembly.GetType("FirstPerson.WorldSampler", true).GetField("Cache") ??
                           throw new MissingFieldException("FirstPerson.WorldSampler", "Cache");
            SampleHeight = SamplerCache.FieldType.GetMethod("SampleHeight", new[] { typeof(float), typeof(float) }) ??
                           throw new MissingMethodException(SamplerCache.FieldType.FullName, "SampleHeight");
            LiquidSurface = SamplerCache.FieldType.GetMethod("LiquidSurface", new[] { typeof(float), typeof(float) });
            Type view = assembly.GetType("FirstPerson.Core.ViewState", true);
            ViewX = view.GetField("X") ?? throw new MissingFieldException(view.FullName, "X");
            ViewY = view.GetField("Y") ?? throw new MissingFieldException(view.FullName, "Y");
            ViewZ = view.GetField("Z") ?? throw new MissingFieldException(view.FullName, "Z");
            ViewYaw = view.GetField("Yaw") ?? throw new MissingFieldException(view.FullName, "Yaw");
            Model = new Shape(assembly, "MeshModel", "Name", "Parts", "SlotNames", "SlotKind", "SlotFlags", "SlotColor",
                "Min", "Max");
            Part = new Shape(assembly, "MeshPart", "Name", "Parent", "Pos", "Nrm", "Tri", "Slot", "Axis");
            Instance = new Shape(assembly, "MeshInstance", "Model", "Position", "Basis", "Multiply", "Fade", "Emissive",
                "Tag", "KeepSmall");
            Type vec = assembly.GetType("FirstPerson.Core.Vec3", true);
            Type aim = assembly.GetType("FirstPerson.FirstPersonAim", true);
            AimReady = (Func<Actor, bool>)Delegate.CreateDelegate(typeof(Func<Actor, bool>),
                aim.GetMethod("Ready", new[] { typeof(Actor) }));
            AimPoint = aim.GetMethod("Point", new[] { vec.MakeByRefType(), typeof(Actor).MakeByRefType(), typeof(bool) }) ??
                       throw new MissingMethodException(aim.FullName, "Point");
            AimX = vec.GetField("X") ?? throw new MissingFieldException(vec.FullName, "X");
            AimY = vec.GetField("Y") ?? throw new MissingFieldException(vec.FullName, "Y");
            vector = vec.GetConstructor(new[] { typeof(float), typeof(float), typeof(float) }) ??
                     throw new MissingMethodException(vec.FullName, ".ctor");
            matrix = assembly.GetType("FirstPerson.Core.Mat3", true).GetConstructor(new[] { vec, vec, vec }) ??
                     throw new MissingMethodException("FirstPerson.Core.Mat3", ".ctor");
        }

        /// <summary>构造一个已经拆开平面与高度的外部向量。</summary>
        /// <param name="x">地图横向位置。</param>
        /// <param name="y">地图纵向位置。</param>
        /// <param name="z">独立高度。</param>
        internal object Vector(float x, float y, float z) => vector.Invoke(new object[] { x, y, z });

        /// <summary>完整传递三个局部方向，避免三维模型退化为朝向镜头的图片。</summary>
        /// <param name="rotation">完整空间旋转。</param>
        /// <param name="scale">三个局部方向的显示缩放。</param>
        internal object Matrix(Quaternion rotation, Vector3 scale)
        {
            Vector3 x = rotation * Vector3.right * scale.x;
            Vector3 y = rotation * Vector3.up * scale.y;
            Vector3 z = rotation * Vector3.forward * scale.z;
            return matrix.Invoke(new[] { Vector(x.x, x.y, x.z), Vector(y.x, y.y, y.z), Vector(z.x, z.y, z.z) });
        }
    }
}
