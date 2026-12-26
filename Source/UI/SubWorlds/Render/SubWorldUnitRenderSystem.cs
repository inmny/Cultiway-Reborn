using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Visuals;
using Cultiway.Content.Combat;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.UI.SubWorlds.Render;

/// <summary>查询 Actor 类别与共享视觉状态，并使用原版 UnitRenderer prefab 提交 Sprite。</summary>
internal sealed class SubWorldUnitRenderSystem : QuerySystem<Position, SubWorldActor, SubWorldVisual, SubWorldMovement>,
    IWorldStateClearable
{
    private const string UnitRendererPrefabPath = "prefabs/PrefabUnitRenderer";

    private readonly SubWorldRenderState state;
    /// <summary>动物动画跟随所属小世界的时间。</summary>
    private readonly SubWorldRuntime runtime;
    private readonly Transform unitsRoot;
    private readonly MonoObjPool<GroupSpriteObject> unitPool;
    /// <summary>地面影子和有高度的身体分别排序。</summary>
    private readonly MonoObjPool<SubWorldSpriteView> shadows;
    private readonly Dictionary<string, UnitVisualDefinition> definitions = new();
    /// <summary>本场本帧被骑乘的实体由同一对画面提交。</summary>
    private readonly HashSet<long> companions = new();

    internal SubWorldUnitRenderSystem(SubWorldRuntime runtime, SubWorldRenderState state, Transform parent)
    {
        this.runtime = runtime;
        this.state = state;
        GameObject creatures = new("Creatures");
        creatures.transform.SetParent(parent, false);
        GameObject units = new("Units");
        units.transform.SetParent(creatures.transform, false);
        unitsRoot = units.transform;
        GroupSpriteObject prefab = Resources.Load<GroupSpriteObject>(UnitRendererPrefabPath) ??
                                   throw new InvalidOperationException(
                                       $"原版 UnitRenderer prefab 未找到: {UnitRendererPrefabPath}");
        unitPool = new MonoObjPool<GroupSpriteObject>(prefab, unitsRoot);
        shadows = SubWorldSpriteView.CreateShadowPool(unitsRoot);
        units.SetActive(false);
    }

    void IWorldStateClearable.ClearWorldState()
    {
        unitPool.Clear();
        shadows.Clear();
        definitions.Clear();
    }

    protected override void OnUpdate()
    {
        if (unitsRoot.gameObject.activeSelf != state.GameplayVisible)
            unitsRoot.gameObject.SetActive(state.GameplayVisible);
        unitPool.ResetToStart();
        shadows.ResetToStart();
        if (state.GameplayVisible)
        {
            companions.Clear();
            if (runtime.Combat?.Scene is { } battle)
                foreach (var fighter in battle.Fighters)
                    if (fighter.Alive && fighter.Ride.Companion > 0 && battle.Time - fighter.Ride.Contact <= .55 &&
                        battle.FindPerson(fighter.Ride.Companion) is { Alive: true })
                        companions.Add(fighter.Ride.Companion);
            bool drawShadows = World.world.quality_changer.shouldRenderUnitShadows();
            Query.ForEachEntity((ref Position position, ref SubWorldActor actor, ref SubWorldVisual visual,
                ref SubWorldMovement movement, Entity _) =>
            {
                if (visual.State != SubWorldVisualState.Default)
                    throw new InvalidOperationException($"Actor 不支持当前视觉阶段: {visual.State}");
                Actor source = actor.SourceActorId > 0 ? World.world.units.get(actor.SourceActorId) : null;
                if (source != null && (companions.Contains(source.id) || Content.LocalRides.Carrying(runtime, source.id))) return;
                var body = runtime.Combat?.ReadBody(actor.LocalId);
                DrawUnit(actor.LocalId, actor.ActorAssetId, source, body, position.value, movement,
                    movement.FacingRight, movement.NextTileIndex >= 0);
            });
            if (runtime.Combat?.Scene is { } scene)
                foreach (var body in scene.Fighters)
                    if (body.Principal != null && body.Alive)
                        DrawUnit(-body.Id, body.Species, null, body, body.Foot, default,
                            body.FacingRight, body.Foot != body.PreviousFoot);

            void DrawUnit(long local, string species, Actor source, SubWorldCombat.Fighter body, Vector3 foot,
                in SubWorldMovement movement, bool facing, bool moving)
            {
                double now = runtime.Clock.LocalTime;
                var pose = body?.Pose(now, body.Weapon?.Motion ?? body.Motion, body.MotionDuration,
                    (float)(now - body.MotionStart), body.Principal != null || runtime.Combat.Engaged(local)) ?? new ActorActionPose(0, 1, 1);
                bool right = body?.Weapon?.ActionDirection is { } aim
                    ? Content.Visuals.ActorActionDisplay.ResolveFacing(aim, facing) : facing;
                ActorAsset asset = source?.asset;
                Sprite sprite = null;
                Sprite nativeFrame = null;
                float size = source?.actor_scale ?? 0;
                Vector2 grip = Vector2.zero;
                if (source != null && source.asset.has_avatar_prefab)
                {
                    sprite = movement.Animation?.Frame ?? source.getSpriteAnimation()?.currentSpriteGraphic;
                    if (movement.Animation is { Vertical: false }) right = !right;
                }
                if (sprite == null)
                {
                    var definition = GetDefinition(species);
                    asset ??= definition.Asset;
                    if (size <= 0) size = definition.Scale;
                    bool walk = pose.Frame == ActorActionFrame.Step || moving && pose.Frame != ActorActionFrame.Stand;
                    if (source != null && !source.asset.has_override_sprite) source.checkAnimationContainer();
                    var animation = source?.animation_container;
                    var frames = walk && definition.Walk.Length > 0 ? definition.Walk : definition.Idle;
                    if (animation != null)
                    {
                        if (walk && animation.walking?.frames is { Length: > 0 }) frames = animation.walking.frames;
                        else if (animation.idle?.frames is { Length: > 0 }) frames = animation.idle.frames;
                    }
                    int frame = (int)(now * (walk ? definition.WalkSpeed : definition.IdleSpeed) % frames.Length);
                    var raw = frames[frame];
                    nativeFrame = raw;
                    if (raw == null) return;
                    sprite = definition.ColorFrame(raw, source, runtime.Seed, local);
                    if (source != null && animation != null)
                    {
                        if (animation.dict_frame_data.TryGetValue(raw.name, out var info)) grip = info.pos_item;
                        sprite = CreatureAppearanceService.ComposeActorFrame(source, sprite, raw)?.Sprite ?? sprite;
                    }
                }
                if (sprite == null || size <= 0) return;
                if (body != null) body.Frame = sprite;
                bool young = runtime.Animals.TryGetValue(local, out var age) && age.AgeMonths < 24;
                if (young)
                    size *= Mathf.Lerp(.52f, 1f, age.AgeMonths / 24f);
                float sign = right ? -1 : 1;
                if (drawShadows && asset.shadow && (!asset.has_avatar_prefab || movement.Flying))
                {
                    var texture = source?.getTextureAsset() ?? asset.texture_asset;
                    DrawShadow(texture, foot, size, young || source?.isBaby() == true, source?.isEgg() == true);
                }
                Vector3 centre = Project(foot);
                if (movement.Animation?.BeamFrame is { } beam)
                    Draw(beam, centre + Vector3.forward * .02f, new Vector2(size, size), 0, Color.white);
                MountedArt.Picture pair = default;
                if (source != null && Content.LocalRides.Passenger(runtime, source.id, out var seat))
                    centre = Project(foot + seat);
                Content.Riding ride = body?.Ride ?? default;
                if (source != null && ride.Companion == 0) Content.LocalRides.Read(runtime, source.id, out ride);
                if (source != null && ride.Companion > 0 && World.world.units.get(ride.Companion) is { } animal &&
                    (companions.Contains(ride.Companion) || Content.LocalRides.Carrying(runtime, ride.Companion)))
                {
                    Vector2? hand = body?.Weapon == null ? null : (Vector2)(Project(body.Weapon.Hand) - centre) - Vector2.up * ride.Clearance;
                    right = ride.Facing(now, right);
                    sign = right ? -1 : 1;
                    pair = MountedArt.Compose(source, animal, sprite, nativeFrame, animal.calculateMainSprite(),
                        ride, now, right, pose, body?.Motion == ActorActionId.Meditate, hand);
                }
                if (pair.Sprite == null) centre.x -= sign * pose.Reach * sprite.bounds.size.y * size;
                Color color = body == null ? Color.white : now - body.LastHit < .13 ? new Color32(255, 132, 104, 255) :
                    now - body.LastHeal < .2 ? new Color32(175, 255, 177, 255) : body.Has("poison", now) ?
                        new Color32(185, 235, 128, 255) : body.Has("slow", now) ? new Color32(150, 218, 255, 255) : Color.white;
                if (pair.Sprite != null) centre.y += ride.Clearance;
                if (pair.Sprite != null) Draw(pair.Sprite, centre, new Vector2(sign * size, size), 0, color);
                else Draw(sprite, centre, new Vector2(sign * size * pose.Scale.x, size * pose.Scale.y), sign * pose.Lean, color);
                var item = source?.getWeapon()?.getAsset();
                if (item == null || !source.asset.use_tool_items ||
                    ((IHandRenderer)item).getSprites() is not { Length: > 0 }) return;
                Sprite weapon = EquippedWeaponVisualService.ResolveSprite(source, item);
                if (weapon == null) return;
                Vector3 held = centre + Quaternion.Euler(0, 0, sign * pose.Lean) * new Vector3(sign * grip.x * size, grip.y * size);
                if (pair.Sprite != null) held = centre + (Vector3)pair.Grip;
                float angle = sign * (pose.Lean + pose.ItemAngle);
                float scale = size;
                if (body?.Weapon is { } active)
                {
                    Vector3 hand = Project(active.Hand), tip = Project(active.Tip);
                    Vector2 line = tip - hand;
                    if (line.sqrMagnitude > .001f)
                    {
                        held = Vector3.Lerp(hand, tip, .42f);
                        angle = Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg + EquippedWeaponVisualService.ResolveSpriteAngle(weapon);
                        scale = line.magnitude * 1.4f / Mathf.Max(1f, weapon.bounds.size.magnitude);
                        sign = 1;
                    }
                }
                held.z = centre.z - .01f;
                Draw(weapon, held, new Vector2(scale * sign, scale), angle, Color.white);
            }
            if (runtime.Settlement?.Households > 0)
                foreach (var person in Content.Autonomy.PopulationRegister.Settlers(runtime))
                {
                    if (drawShadows && person.Asset.shadow)
                        DrawShadow(person.Asset.texture_asset, person.Point, .1f, person.Young, false);
                    Draw(person.Frame, person.Point, new Vector2(person.Right ? -.1f : .1f, .1f), 0, Color.white);
                }
        }
        unitPool.ClearUnsed();
        shadows.ClearUnsed();
    }

    /// <summary>用物种或变种已有的原版影子。只取脚点的平面位置，飞行、跳跃和持物不抬高影子。</summary>
    private void DrawShadow(ActorTextureSubAsset texture, Vector3 foot, float scale, bool young, bool egg)
    {
        if (texture == null || !texture.shadow) return;
        var sprite = egg ? texture.shadow_sprite_egg : young ? texture.shadow_sprite_baby : texture.shadow_sprite;
        if (sprite == null) return;
        var shadow = shadows.GetNext();
        shadow.Renderer.sprite = sprite;
        shadow.transform.localPosition = new Vector3(foot.x, foot.y, 0);
        shadow.transform.localScale = new Vector3(scale, scale, 1);
    }

    /// <summary>同一离地高度用于身体和持物，影子保留在地格。</summary>
    private static Vector3 Project(Vector3 point) => new(point.x, point.y + point.z, -point.z);

    /// <summary>各层共用现有对象池，每次覆盖上一个使用者的角度和染色。</summary>
    private void Draw(Sprite sprite, Vector3 point, Vector2 size, float tilt, Color color)
    {
        var view = unitPool.GetNext();
        view.setSprite(sprite);
        view.setPosOnly(ref point);
        view.setScale(size.x, size.y);
        Vector3 rotation = new(0, 0, tilt);
        view.setRotation(ref rotation);
        view.setColor(ref color);
    }

    private UnitVisualDefinition GetDefinition(string actorAssetId)
    {
        if (definitions.TryGetValue(actorAssetId, out UnitVisualDefinition definition)) return definition;
        ActorAsset actorAsset = AssetManager.actor_library.get(actorAssetId) ??
                                throw new InvalidOperationException(
                                    $"SubWorld 单位 Actor Asset 未注册: {actorAssetId}");
        AnimationContainerUnit animation = DynamicActorSpriteCreatorUI.getContainerForUI(
            actorAsset, true, actorAsset.texture_asset);
        // 飞行生灵可能只有行进、游泳或独立单帧。已启灵者随后由本人的表型接管。
        Sprite[] walk = animation?.walking?.frames ?? animation?.swimming?.frames ?? Array.Empty<Sprite>();
        Sprite[] idle = animation?.idle?.frames;
        if (idle == null || idle.Length == 0) idle = walk.Length > 0 ? walk : animation?.sprites.Values.ToArray();
        if (idle == null || idle.Length == 0)
        {
            idle = [actorAsset.getSpriteIcon()];
            animation = null;
        }
        definition = new UnitVisualDefinition(actorAsset, animation, idle, walk);
        definitions.Add(actorAssetId, definition);
        return definition;
    }

    /// <summary>保留原始动画。已取得身份的生灵和当地普通动物共用原版图集，各从原帧着色一次。</summary>
    private sealed class UnitVisualDefinition(ActorAsset asset, AnimationContainerUnit animation, Sprite[] idle, Sprite[] walk)
    {
        /// <summary>当地未启灵动物也从物种取得原版阴影。</summary>
        internal ActorAsset Asset => asset;
        internal Sprite[] Idle { get; } = idle;
        internal Sprite[] Walk { get; } = walk;
        internal float IdleSpeed { get; } = asset.animation_idle_speed;
        internal float WalkSpeed { get; } = asset.animation_walk_speed;
        internal float Scale { get; } = asset.base_stats["scale"];

        /// <summary>无身份时用存档已有的世界种子和当地编号固定毛色，不消耗世界随机数。</summary>
        internal Sprite ColorFrame(Sprite raw, Actor source, int seed, long local)
        {
            if (!asset.need_colored_sprite) return raw;
            if (source?.animation_container != null && source.kingdom != null)
                return source.calculateColoredSprite(raw) ?? raw;
            if (animation == null) return raw;
            int phenotype = source?.data?.phenotype_index ?? 0;
            int shade = source?.data?.phenotype_shade ?? 0;
            if (phenotype == 0 && asset.use_phenotypes && asset.phenotypes_list is { Count: > 0 } colors)
            {
                int variant = RegionLayout.Fork(seed, local.GetHashCode());
                phenotype = AssetManager.phenotype_library.get(colors[variant % colors.Count]).phenotype_index;
                shade = variant / colors.Count % 4;
            }
            return DynamicActorSpriteCreatorUI.getUnitSpriteForUI(asset, raw, animation, source?.isAdult() ?? true,
                source?.data?.sex ?? default, phenotype, shade, source?.kingdom?.getColor() ?? WildKingdomsManager.neutral.getColor(),
                source?.id ?? 0L, source?.data?.head ?? 0);
        }
    }
}
