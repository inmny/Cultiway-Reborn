using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Content.Semantics;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Utils.Extension;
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
                UnitVisualDefinition definition = GetDefinition(actor.ActorAssetId);
                Sprite[] frames = definition.Idle;
                float speed = definition.IdleSpeed;
                if (movement.NextTileIndex >= 0 && definition.Walk.Length > 0)
                {
                    frames = definition.Walk;
                    speed = definition.WalkSpeed;
                }
                int frame = (int)(runtime.Clock.LocalTime * speed % frames.Length);
                Sprite sprite = frames[frame];
                if (actor.SourceActorId > 0 && World.world.units.get(actor.SourceActorId) is Actor source)
                {
                    // 用原人物的头部、肤色与体型生成画面，原版模板帧只用于选动作。
                    var animation = source.animation_container;
                    if (animation != null && source.kingdom != null)
                    {
                        var sourceFrames = movement.NextTileIndex >= 0 && animation.walking?.frames is { Length: > 0 }
                            ? animation.walking.frames : animation.idle?.frames;
                        if (sourceFrames is { Length: > 0 })
                            sprite = DynamicActorSpriteCreatorUI.getUnitSpriteForUI(source,
                                sourceFrames[frame % sourceFrames.Length]);
                    }
                }
                bool dragon = false;
                if (actor.SourceActorId > 0 && World.world.units.get(actor.SourceActorId) is Actor beast &&
                    beast.TryGetExtend(out var owner) && owner.TryGetComponent(out CreaturePhenotype body) &&
                    body.IsValid && body.BodyPlanId == "yao.dragon")
                {
                    int code = OrganMaterial.BodyCode(owner, body);
                    var model = NaturalPictures.Composed(("animal", code), () => new NaturalModel(code & 65535,
                        (code >> 23) & 7, (code >> 16) & 63, false, false), 13, 80);
                    if (model != null) { sprite = model; dragon = true; }
                }
                if (sprite == null) return;
                GroupSpriteObject view = unitPool.GetNext();
                view.setSprite(sprite);
                Vector3 renderPosition = position.value;
                view.setPosOnly(ref renderPosition);
                Vector3 scale = new(definition.Scale, definition.Scale, 1f);
                if (runtime.Layer != null && actor.SourceActorId > 0)
                {
                    if (runtime.Animals.ContainsKey(actor.LocalId)) scale *= 1.45f;
                    if (actor.SourceActorId == runtime.Layer.ImpactAt)
                    {
                        float blink = Mathf.Clamp01(1 - (float)(runtime.Clock.LocalTime - runtime.Layer.LastImpact) * 4);
                        scale.y *= 1 - .26f * blink;
                        scale.x *= 1 + .18f * blink;
                    }
                }
                if (dragon) scale = Vector3.one;
                if (runtime.Animals.TryGetValue(actor.LocalId, out var age) && age.AgeMonths < 24)
                    scale *= Mathf.Lerp(.52f, 1f, age.AgeMonths / 24f);
                if (movement.NextTileIndex >= 0 && runtime.Grid.GetX(movement.NextTileIndex) > runtime.Grid.GetX(movement.CurrentTileIndex))
                    scale.x = -scale.x;
                view.setScale(ref scale);
            });
            if (runtime.Settlement?.Households > 0)
                foreach (var person in Content.Autonomy.PopulationRegister.Settlers(runtime))
                {
                    var view = unitPool.GetNext();
                    view.setSprite(person.Frame);
                    var position = person.Point;
                    view.setPosOnly(ref position);
                    var size = new Vector3(person.Right ? -.1f : .1f, .1f, 1f);
                    view.setScale(ref size);
                }
        }
        unitPool.ClearUnsed();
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
