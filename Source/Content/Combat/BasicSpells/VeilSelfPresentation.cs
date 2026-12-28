using System;
using System.Collections.Generic;
using Cultiway.Core.Components;
using Cultiway.Core.Combat;
using Cultiway.Content.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让原版人物整身淡入暗影，读取真实隐匿的结束并在当前脚边回现。</summary>
internal sealed class VeilSelfPresentation : MonoBehaviour
{
    /// <summary>整身隐没、地面余影和回现经过的世界秒数。</summary>
    internal const float SinkTime = .27f, AshTime = .46f, ReturnTime = .22f;

    /// <summary>只为本法术正在演出的人物提供绘制数据。</summary>
    private static readonly Dictionary<Actor, VeilSelfPresentation> Playing = new();

    /// <summary>原身份和世界、画层及实录事件。</summary>
    private Actor actor;
    private Entity concealment;
    private ActorData identity;
    private MapBox map;
    private VeilSelfDrawing drawing;

    /// <summary>仅巨相分支持有的长幕画层。</summary>
    private VeilSelfGrandDrawing grand;

    /// <summary>回传真实隐没和回现时点。</summary>
    private Action<string, float, Vector3, EffectEventKind, float?> note;

    /// <summary>出手脚点与重新现身的实际落点。</summary>
    private Vector3 entryFoot, ashFoot, returnFoot;

    /// <summary>原版身体尺寸、消退进度及实际隐匿结束时点。</summary>
    private double started;
    private float height, returnAt = -1f, returnFrom;
    private bool sank, cleared;

    /// <summary>原版人物当前应使用的可见程度。</summary>
    internal float Opacity { get; private set; } = 1f;

    /// <summary>是否存在本招需要绘制的人物。</summary>
    internal static bool Any => Playing.Count != 0;

    /// <summary>取得当前人物的专属演出，防止原版对象换人后沿用旧数据。</summary>
    /// <param name="source">原版准备绘制的人物。</param>
    internal static VeilSelfPresentation Find(Actor source) =>
        Playing.TryGetValue(source, out var view) && view.identity == source.data && view.map == World.world
            ? view : null;

    /// <summary>在当前世界接管本次的起落画面，原版人物仍然自行行动。</summary>
    /// <param name="parent">共用世界画布根。</param>
    /// <param name="world">本次所属世界。</param>
    /// <param name="source">刚取得隐匿的人物。</param>
    /// <param name="report">记录真实阶段和脚点的回调。</param>
    /// <param name="appearance">远景影幕的尺寸和长成时间。</param>
    internal static VeilSelfPresentation Play(Transform parent, MapBox world, Actor source,
        Action<string, float, Vector3, EffectEventKind, float?> report, SpellAppearance appearance = default)
    {
        Find(source)?.Stop();
        var node = new GameObject("藏影");
        node.transform.SetParent(parent, false);
        var view = node.AddComponent<VeilSelfPresentation>();
        view.actor = source;
        view.concealment = StatusService.Find(source, StatusEffects.Concealed, source);
        view.identity = source.data;
        view.map = world;
        view.started = world.getCurWorldTime();
        view.entryFoot = view.ashFoot = SpatialActorPose.Foot(source);
        view.height = Mathf.Clamp(SpatialActorPose.Height(source), .55f, 2.3f);
        view.note = report;
        view.drawing = new VeilSelfDrawing(node.transform, source.id, view.height);
        if (appearance.Target > 1f)
            view.grand = new VeilSelfGrandDrawing(node.transform, view.entryFoot, appearance, unchecked((int)source.id));
        Playing[source] = view;
        return view;
    }

    /// <summary>接回存档里仍然有效的本法术隐匿，直接续上隐没后的画面。</summary>
    internal static void Restore()
    {
        MapBox world = World.world;
        var query = ModClass.I.W.Query<StatusComponent, AliveTimer, AliveTimeLimit>()
            .WithoutAnyTags(Tags.Get<TagPrefab, TagRecycle>());
        query.ForEachEntity((ref StatusComponent state, ref AliveTimer age, ref AliveTimeLimit limit, Entity entity) =>
        {
            if (state.Type != StatusEffects.Concealed || age.value >= limit.value ||
                !entity.HasComponent<VeilStatusAppearance>()) return;

            foreach (Entity owner in entity.GetIncomingLinks<StatusRelation>().Entities)
            {
                if (!owner.TryGetComponent(out ActorBinder binder)) continue;
                Actor source = binder.Actor;
                if (source?.data == null || !source.isAlive() || source.id != state.SourceActorId) continue;

                var view = Play(world.transform, world, source, null);
                view.sank = view.cleared = true;
                view.Opacity = 0f;
            }
        });
    }

    /// <summary>换世界前归还旧世界的全部藏影画面。</summary>
    internal static void Clear()
    {
        if (Playing.Count == 0) return;
        foreach (var view in new List<VeilSelfPresentation>(Playing.Values)) view.Stop();
    }

    /// <summary>先推进原版整身隐没，地面残色留在出手处。实际解除状态时才在当前位置回现。</summary>
    private void LateUpdate()
    {
        if (map != World.world || actor.data != identity || !actor.isAlive())
        {
            Stop();
            return;
        }

        float age = (float)(map.getCurWorldTime() - started);
        Vector3 foot = SpatialActorPose.Foot(actor);
        if (returnAt < 0f && (!StatusService.IsActive(concealment) ||
            !actor.GetExtend().E.TryGetRelation<StatusRelation, Entity>(concealment, out _)))
        {
            returnAt = age;
            returnFrom = Opacity;
            returnFoot = foot;
            note?.Invoke("藏影回现", age, foot, EffectEventKind.Recovering, null);
        }

        grand?.Draw(foot, age, returnAt);

        if (returnAt >= 0f)
        {
            float progress = Mathf.Clamp01((age - returnAt) / ReturnTime);
            Opacity = Mathf.SmoothStep(returnFrom, 1f, progress);
            if (age - returnAt >= (grand == null ? ReturnTime : VeilSelfGrandDrawing.FoldTime))
            {
                note?.Invoke("藏影收尽", age, foot, EffectEventKind.Completed, null);
                Stop();
            }
            else drawing.Reveal(returnFoot, progress);
            return;
        }

        if (!sank)
        {
            Opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, SinkTime, age));
            ashFoot = foot;
            if (age >= SinkTime)
            {
                sank = true;
                note?.Invoke("藏影隐没", age, foot, EffectEventKind.Released, null);
            }
        }
        if (!cleared)
        {
            if (age < AshTime)
                drawing.Sink(entryFoot, ashFoot, sank ? Vector2.zero : actor.move_jump_offset + actor.shake_offset, age);
            else
            {
                cleared = true;
                drawing.Clear();
            }
        }
    }

    /// <summary>立即归还原版人物绘制并关闭剩余画层。</summary>
    internal void Stop()
    {
        OnDestroy();
        Destroy(gameObject);
    }

    /// <summary>换世界时同时解绑人物和画布。</summary>
    private void OnDestroy()
    {
        if (Playing.TryGetValue(actor, out var view) && view == this) Playing.Remove(actor);
        drawing?.Dispose();
        drawing = null;
        grand?.Dispose();
        grand = null;
    }
}
