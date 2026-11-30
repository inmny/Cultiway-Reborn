using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片低位影钩合拢时，只剪掉点选敌人原有的一份疾行。</summary>
/// <param name="order">已经受理的点选请求。</param>
/// <param name="recipient">受理时选中的人物。</param>
/// <param name="haste">受理时选中的疾行实体。</param>
/// <param name="scale">两片的展开尺度。收窄时用更快的行程和更小的合口范围。</param>
/// <param name="appearance">影膜的外观尺度和成形时间。</param>
internal sealed class ShadowShearsCast(ActiveAbilityTarget order, Actor recipient, Entity haste, float scale,
    SpellAppearance appearance) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShadowShears", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#a7b0e8")
        {
            Release = Gather,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, _) => Create(input, target, part.Slot.Scale, look)
        },
    };

    /// <summary>供基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.shadow_shears";

    /// <summary>一次受理消耗的灵力和可点选的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>起势、送影和收势的世界秒数，以及合口开始和脚边接触的尺度。</summary>
    internal const float Gather = .12f, Travel = .28f, Settle = .20f, CloseFrom = .78f, FootReach = .11f;

    /// <summary>较窄的送影少绕一段，落在正在撤步的目标上时更依赖瞄点。</summary>
    private readonly float travel = Travel * Mathf.Lerp(.6f, 1f, scale);

    /// <summary>巨相合口后留出一拍，让两侧折膜落到地面再退场。</summary>
    private readonly float settle = appearance.Target > 1f ? .44f : Settle;

    /// <summary>原版的人物数据和编号，避免人物回收后改中另一人。</summary>
    private readonly ActorData identity = recipient.data;
    private readonly long recipientId = recipient.data.id;

    /// <summary>出手脚位、固定瞄点、上次采样的目标脚点以及两片的真实尖端。</summary>
    private Vector3 origin, aim, previousFoot, lead, follow;

    /// <summary>两人脚位决定的出手方向。</summary>
    private Vector2 axis;

    /// <summary>世界时钟、实际出手时点、当前飞行进度和收势起点。</summary>
    private float time, releasedAt = -1f, progress, resolvedAt = -1f;

    /// <summary>收势的实际位置以及是否确实剪掉一份疾行。</summary>
    private Vector3 stop;
    private bool removed;

    /// <summary>随本次施放回收的贴地画层。</summary>
    private ShadowShearsDrawing drawing;

    /// <summary>支付前确认目标可达、确实敌对且已经持有疾行。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TrySelect(source, target, out _);

    /// <summary>由正式施放入口锁定点选者身上当时的那份疾行。</summary>
    /// <param name="input">世界施放入口提供的实际施术者。</param>
    /// <param name="target">已受理的点选请求。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default);

    /// <summary>阵位仍要锁定一名符合原术条件的敌人与原有疾行。</summary>
    /// <param name="input">世界施放入口提供的实际施术者。</param>
    /// <param name="target">该阵位选中的目标。</param>
    /// <param name="scale">该阵位的展开尺度。</param>
    /// <param name="appearance">该阵位的影膜外观。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float scale,
        SpellAppearance appearance) => TrySelect(input.Source, target, out Entity active)
        ? new ShadowShearsCast(target, (Actor)target.Object, active, scale, appearance) : null;

    /// <summary>只接受站在可达陆地、仍带有效疾行的活敌人。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选请求。</param>
    /// <param name="active">受理时选中的原状态。</param>
    private static bool TrySelect(Actor source, in ActiveAbilityTarget target, out Entity active)
    {
        active = default;
        return target.Object is Actor actor && CanReach(source, actor, target) &&
            actor.current_tile.Type is { block: false, wall: false } && actor.current_tile.top_type?.wall != true &&
            StatusEffects.HasteBlessing != null && CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.HasteBlessing, out active);
    }

    /// <summary>按当前关系、距离和实脚高度确认仍能碰到原目标。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">点选的受术者。</param>
    /// <param name="target">本次施放的阵营与地图许可。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor?.data != null &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .03f &&
        !actor.isAffectedByLiquid() && !actor.asset.is_boat &&
        actor.current_tile is { Type: { ground: true, liquid: false } } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>从原版脚位起影，两名人物仍使用原版绘制。</summary>
    /// <param name="input">本次施放的世界输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        axis = input.Right ? Vector2.right : Vector2.left;
        AimFromFeet();
        drawing = Own(new ShadowShearsDrawing(Root, appearance.Target > 1f));
        Note("影剪起势", origin, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>保持原目标和原状态，按实际飞过的一段接触或空收。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float step = elapsed - time;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (recipient.data != identity || identity.id != recipientId || !CanReach(Source, recipient, order) ||
                !HasOriginalHaste())
                Resolve((lead + follow) * .5f, false);
            else if (releasedAt < 0f)
            {
                AimFromFeet();
                if (time >= Gather)
                {
                    releasedAt = time;
                    Note("影剪送出", origin, EffectEventKind.Released);
                }
            }
            else Sweep(step);
        }

        if (resolvedAt >= 0f && time - resolvedAt >= settle)
        {
            Note("影剪收尽", stop, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前更新双方的脚点，出手后保留这一瞄点。</summary>
    private void AimFromFeet()
    {
        origin = SpatialActorPose.Foot(Source);
        aim = previousFoot = SpatialActorPose.Foot(recipient);
        Vector2 offset = (Vector2)(aim - origin);
        if (offset.sqrMagnitude > .0001f) axis = offset.normalized;
        lead = Tip(0f, false);
        follow = Tip(0f, true);
    }

    /// <summary>两片沿同一送影方向运动，先到的一片提前向内扣合。</summary>
    /// <param name="amount">当前飞行的进度。</param>
    /// <param name="late">是否为稍晚合拢的一片。</param>
    private Vector3 Tip(float amount, bool late) =>
        Tip(Vector3.Lerp(origin, aim, amount), axis, amount, late, scale);

    internal static Vector3 Tip(Vector3 centre, Vector2 axis, float amount, bool late, float scale)
    {
        float fold = late ? Mathf.InverseLerp(.46f, 1f, amount) : Mathf.InverseLerp(.27f, .86f, amount);
        float opening = (.28f + .52f * Mathf.Sin(Mathf.PI * amount)) * (1f - fold * fold);
        Vector3 side = new(-axis.y, axis.x, 0f);
        return centre + side * ((late ? opening : -opening) * scale) +
            Vector3.forward * (.07f * Mathf.Sin(Mathf.PI * amount));
    }

    /// <summary>比较两片的挡点与稍晚一片合口时实际碰到的脚点。</summary>
    /// <param name="step">自上次取样经过的世界秒数。</param>
    private void Sweep(float step)
    {
        float next = Mathf.Clamp01((time - releasedAt) / travel);
        Vector3 nextLead = Tip(next, false), nextFollow = Tip(next, true);
        Vector3 foot = Vector3.Lerp(previousFoot, SpatialActorPose.Foot(recipient),
            Mathf.Clamp01((next - progress) * travel / step));
        float block = float.PositiveInfinity;
        Vector3 blockedAt = default;
        FindBlock(lead, nextLead, ref block, ref blockedAt);
        FindBlock(follow, nextFollow, ref block, ref blockedAt);

        if (next >= CloseFrom)
        {
            float start = Mathf.InverseLerp(progress, next, CloseFrom);
            var from = Point(Vector3.Lerp(follow, nextFollow, start));
            var to = Point(nextFollow);
            if (AbilityPairSweep.Find(from, to, Point(Vector3.Lerp(previousFoot, foot, start), FootReach * scale),
                    Point(foot, FootReach * scale), out float at, out _, out _) &&
                Mathf.Lerp(start, 1f, at) < block)
            {
                at = Mathf.Lerp(start, 1f, at);
                AdvanceTips(nextLead, nextFollow, next, at);
                Resolve(Vector3.Lerp(previousFoot, foot, at), true);
                return;
            }
        }

        AdvanceTips(nextLead, nextFollow, next, Mathf.Min(1f, block));
        previousFoot = foot;
        if (block <= 1f)
        {
            Note("影剪受阻", blockedAt, EffectEventKind.Clash);
            Resolve(blockedAt, false);
        }
        else if (next >= 1f) Resolve((lead + follow) * .5f, false);
    }

    /// <summary>只把画面推进到本段真正到达的位置。</summary>
    /// <param name="nextLead">先片的预计尖端。</param>
    /// <param name="nextFollow">后片的预计尖端。</param>
    /// <param name="next">完整一拍的飞行进度。</param>
    /// <param name="fraction">实际走过这一拍的比例。</param>
    private void AdvanceTips(Vector3 nextLead, Vector3 nextFollow, float next, float fraction)
    {
        lead = Vector3.Lerp(lead, nextLead, fraction);
        follow = Vector3.Lerp(follow, nextFollow, fraction);
        progress = Mathf.Lerp(progress, next, fraction);
    }

    /// <summary>在当前走过的一段查询原版墙格和正式屏障，保留最早的实际挡点。</summary>
    /// <param name="from">上一帧的尖端。</param>
    /// <param name="to">这一帧未受阻的尖端。</param>
    /// <param name="first">到目前为止最早的阻挡比例。</param>
    /// <param name="point">最早的实际挡点。</param>
    private void FindBlock(Vector3 from, Vector3 to, ref float first, ref Vector3 point) =>
        FindBlock(Map, from, to, order.AttackKingdom ?? Source.kingdom, Source.id,
            tile => order.WorldScope?.Allows(AbilityId, tile) != false, ref first, ref point);

    internal static void FindBlock(MapBox map, Vector3 from, Vector3 to, Kingdom kingdom, long source,
        Func<WorldTile, bool> allows, ref float first, ref Vector3 point)
    {
        AbilityCapsule start = Point(from), end = Point(to);
        Bounds swept = AbilityContactIndex.Swept(start, end);
        for (int row = Mathf.CeilToInt(swept.min.y) - 1; row <= Mathf.FloorToInt(swept.max.y); row++)
        for (int column = Mathf.CeilToInt(swept.min.x) - 1; column <= Mathf.FloorToInt(swept.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                allows(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, swept.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, swept.extents.z + .01f));
            if (!AbilityPairSweep.Find(start, end, cell, cell, out float at, out Vector3 surface, out _) ||
                at >= first) continue;
            first = at;
            point = surface;
        }

        if (!ConstructedAbilityService.TryClipDampenRay(start, end, kingdom,
                source, out float shieldAt, out Vector3 shield) || shieldAt >= first) return;
        first = shieldAt;
        point = shield;
    }

    /// <summary>把刃尖和脚点交给共用的连续碰触判断。</summary>
    /// <param name="point">这一帧的真实位置。</param>
    /// <param name="radius">脚点附近的接触范围。</param>
    internal static AbilityCapsule Point(Vector3 point, float radius = 0f) => new(0, point, point, radius, null);

    /// <summary>核对受理时那份疾行仍有效并且还挂在原目标身上。</summary>
    private bool HasOriginalHaste() => HasOriginalHaste(recipient, haste);

    internal static bool HasOriginalHaste(Actor recipient, Entity haste)
    {
        if (haste.IsNull || haste.Tags.Has<TagRecycle>() ||
            haste.GetComponent<StatusComponent>().Type != StatusEffects.HasteBlessing ||
            haste.TryGetComponent(out AliveTimeLimit limit) && haste.GetComponent<AliveTimer>().value >= limit.value)
            return false;

        foreach (var relation in recipient.GetExtend().E.GetRelations<StatusRelation>())
            if (relation.status == haste) return true;
        return false;
    }

    /// <summary>进入收势，只有确认触脚才解除原目标的原疾行。</summary>
    /// <param name="point">采样到的真实脚点或空收位置。</param>
    /// <param name="touched">本次是否实际合口触脚。</param>
    private void Resolve(Vector3 point, bool touched)
    {
        resolvedAt = time;
        stop = point;
        if (touched)
        {
            Note("影剪触脚", point, EffectEventKind.Contact);
            recipient.GetExtend().RemoveSharedStatus(haste);
            if (haste.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(haste.Id);
            removed = true;
        }
        Note(removed ? "影剪剪除疾行" : "影剪空收", point, EffectEventKind.WorldResult, removed ? 1f : 0f);
        if (removed) ReportResult(SpellResultKind.GroundContact, point, axis, recipientId, 1f, height: point.z);
    }

    /// <summary>用两条实际轨迹和收势结果更新画层。</summary>
    private void Draw() => drawing.Draw(lead, follow, axis, progress,
        releasedAt < 0f ? Mathf.Clamp01((resolvedAt < 0f ? time : resolvedAt) / Gather) : 1f,
        resolvedAt < 0f ? 0f : Mathf.Clamp01((time - resolvedAt) / settle), removed, stop, scale,
        appearance.Target > 1f ? appearance.At(resolvedAt < 0f ? time : resolvedAt, appearance.Seconds) : 1f);

    /// <summary>仍在原世界时记录中止，画层交由共用入口收回。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("影剪中止", (lead + follow) * .5f, EffectEventKind.Interrupted);
    }

    /// <summary>记录该事件对应的人物、世界位置、实际高度和清除份数。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="point">发生事件的位置。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="strength">实际移除的疾行份数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, axis, recipientId, kind: kind, strength: strength, height: point.z);
}
