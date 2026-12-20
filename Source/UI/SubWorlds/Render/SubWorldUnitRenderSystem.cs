using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Combat;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Model;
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
    private readonly Dictionary<string, UnitVisualDefinition> definitions = new();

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
        units.SetActive(false);
    }

    void IWorldStateClearable.ClearWorldState()
    {
        unitPool.Clear();
        definitions.Clear();
    }

    protected override void OnUpdate()
    {
        if (unitsRoot.gameObject.activeSelf != state.GameplayVisible)
            unitsRoot.gameObject.SetActive(state.GameplayVisible);
        unitPool.ResetToStart();
        if (state.GameplayVisible)
        {
            Query.ForEachEntity((ref Position position, ref SubWorldActor actor, ref SubWorldVisual visual,
                ref SubWorldMovement movement, Entity _) =>
            {
                if (visual.State != SubWorldVisualState.Default)
                    throw new InvalidOperationException($"Actor 不支持当前视觉阶段: {visual.State}");
                Actor source = actor.SourceActorId > 0 ? World.world.units.get(actor.SourceActorId) : null;
                var body = runtime.Combat?.ReadBody(actor.LocalId);
                bool moving = movement.NextTileIndex >= 0;
                double now = runtime.Clock.LocalTime;
                var pose = body?.Pose(now, body.Weapon?.Motion ?? body.Motion, body.MotionDuration,
                    (float)(now - body.MotionStart), runtime.Combat.Engaged(actor.LocalId)) ?? new ActorActionPose(0, 1, 1);
                bool right = body?.Weapon?.ActionDirection is { } aim
                    ? Content.Visuals.ActorActionDisplay.ResolveFacing(aim, movement.FacingRight) : movement.FacingRight;
                Sprite sprite = null;
                float size = source?.actor_scale ?? 0;
                Vector2 grip = Vector2.zero;
                if (source != null && source.asset.has_avatar_prefab)
                {
                    sprite = movement.Animation?.Frame ?? source.getSpriteAnimation()?.currentSpriteGraphic;
                    if (movement.Animation is { Vertical: false }) right = !right;
                }
                if (sprite == null)
                {
                    var definition = GetDefinition(actor.ActorAssetId);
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
                    sprite = raw;
                    if (source != null && raw != null && animation != null)
                    {
                        if (source.hasColoredSprite() && source.kingdom != null)
                            sprite = source.calculateColoredSprite(raw) ?? raw;
                        if (animation.dict_frame_data.TryGetValue(raw.name, out var info)) grip = info.pos_item;
                        sprite = CreatureAppearanceService.ComposeActorFrame(source, sprite, raw)?.Sprite ?? sprite;
                    }
                }
                if (sprite == null || size <= 0) return;
                if (body != null) body.Frame = sprite;
                if (runtime.Animals.TryGetValue(actor.LocalId, out var age) && age.AgeMonths < 24)
                    size *= Mathf.Lerp(.52f, 1f, age.AgeMonths / 24f);
                float sign = right ? -1 : 1;
                var foot = position.value;
                if (source != null && (!source.asset.has_avatar_prefab || movement.Flying))
                {
                    var shadow = SpriteTextureLoader.getSprite("shadows/" + source.asset.shadow_texture);
                    if (shadow != null) Draw(shadow, new Vector3(foot.x, foot.y, .04f), new Vector2(size, size), 0,
                        new Color(0, 0, 0, .32f));
                }
                Vector3 centre = Project(foot);
                if (movement.Animation?.BeamFrame is { } beam)
                    Draw(beam, centre + Vector3.forward * .02f, new Vector2(size, size), 0, Color.white);
                centre.x -= sign * pose.Reach * sprite.bounds.size.y * size;
                Color color = body == null ? Color.white : now - body.LastHit < .13 ? new Color32(255, 132, 104, 255) :
                    now - body.LastHeal < .2 ? new Color32(175, 255, 177, 255) : body.Has("poison", now) ?
                        new Color32(185, 235, 128, 255) : body.Has("slow", now) ? new Color32(150, 218, 255, 255) : Color.white;
                Draw(sprite, centre, new Vector2(sign * size * pose.Scale.x, size * pose.Scale.y), sign * pose.Lean, color);
                var item = source?.getWeapon()?.getAsset();
                if (item == null || !source.asset.use_tool_items ||
                    ((IHandRenderer)item).getSprites() is not { Length: > 0 }) return;
                Sprite weapon = EquippedWeaponVisualService.ResolveSprite(source, item);
                if (weapon == null) return;
                Vector3 held = centre + Quaternion.Euler(0, 0, sign * pose.Lean) * new Vector3(sign * grip.x * size, grip.y * size);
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
            });
            if (runtime.Settlement?.Households > 0)
                foreach (var person in Content.Autonomy.PopulationRegister.Settlers(runtime))
                {
                    Draw(person.Frame, person.Point, new Vector2(person.Right ? -.1f : .1f, .1f), 0, Color.white);
                }
        }
        unitPool.ClearUnsed();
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
        if (idle == null || idle.Length == 0) idle = [actorAsset.getSpriteIcon()];
        if (runtime.Purpose == SubWorldPurpose.Ecology && actorAsset.use_phenotypes && idle[0] != null)
        {
            var color = WildKingdomsManager.neutral.getColor();
            int phenotype = actorAsset.getDefaultPhenotypeAsset().phenotype_index;
            Sprite Resolve(Sprite frame) => DynamicActorSpriteCreatorUI.getUnitSpriteForUI(
                actorAsset, frame, animation, true, default, phenotype, 0, color, 0L, 0);
            idle = Array.ConvertAll(idle, Resolve);
            walk = Array.ConvertAll(walk, Resolve);
        }
        definition = new UnitVisualDefinition(idle, walk, actorAsset.animation_idle_speed,
            actorAsset.animation_walk_speed, actorAsset.base_stats["scale"]);
        definitions.Add(actorAssetId, definition);
        return definition;
    }

    private sealed class UnitVisualDefinition(Sprite[] idle, Sprite[] walk, float idleSpeed, float walkSpeed, float scale)
    {
        internal Sprite[] Idle { get; } = idle;
        internal Sprite[] Walk { get; } = walk;
        internal float IdleSpeed { get; } = idleSpeed;
        internal float WalkSpeed { get; } = walkSpeed;
        internal float Scale { get; } = scale;
    }
}
