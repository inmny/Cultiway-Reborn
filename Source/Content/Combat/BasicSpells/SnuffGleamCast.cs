using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>薄影前沿碰到点选敌人的上身时，结束受理时锁定的原版法术增益。</summary>
/// <param name="order">本次点选、敌我关系和世界范围。</param>
/// <param name="recipient">点选的原版人物。</param>
/// <param name="boost">受理时仍有效的原版增益。</param>
/// <param name="bent">主阵位是否让影带向右侧折出再切回。</param>
/// <param name="appearance">影带的外观大小和展开时间。</param>
internal sealed class SnuffGleamCast(ActiveAbilityTarget order, Actor recipient, Status boost, bool bent,
    SpellAppearance appearance) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SnuffGleam", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#abb5e6")
        {
            Release = Gather,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.StatusCleared],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Primary, appearance),
        },
    };

    /// <summary>集中登记使用的能力编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.snuff_gleam";
    internal const float Cost = 4f, Range = 3.7f;

    /// <summary>原版法术增益的编号。</summary>
    internal const string BoostId = "spell_boost";

    /// <summary>起折、行进和收势的世界秒数，以及影带尖端的半径。</summary>
    internal const float Gather = .11f, Travel = .29f, Recover = .24f, TipRadius = .07f;

    /// <summary>巨相成功触身后留足两折依次倒下的时间。</summary>
    private const float GrandRecover = .58f;

    /// <summary>主阵位多走一段路，给侧向回切留出时间。</summary>
    private const float BentTravel = .41f, BendWidth = 1.55f;

    /// <summary>记住人物与状态的原身份。原版刷新同一对象时会换到期时间。</summary>
    private readonly ActorData identity = recipient.data;
    private readonly long recipientId = recipient.id;
    private readonly StatusData boostData = boost.data;
    private readonly double deadline = World.world.getCurWorldTime() + boost.getRemainingTime();

    /// <summary>实际起点、固定瞄点、尖端及用于作画的原版显示偏移。</summary>
    private Vector3 origin, aim, tip, bend, heading;
    private Vector2 direction, sourceOffset, targetOffset, paintOffset;

    /// <summary>上一帧的上身边界，用于和移动中的目标连续判碰。</summary>
    private AbilityCapsule previousBody;

    /// <summary>实机经过的时间、出手和收势时点，以及已走过的路线比例。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f, progress;

    /// <summary>只有原版入口确认结束状态后才画出身侧折回的亮棱。</summary>
    private bool removed;
    private SnuffGleamDrawing drawing;
    private SnuffGleamGrandDrawing grand;

    /// <summary>普通影带及未解除增益的巨相沿用短收势。</summary>
    private float RecoveryTime => grand != null && removed ? GrandRecover : Recover;

    /// <summary>支付前检查点选的人物确有仍有效的原版法术增益。</summary>
    /// <param name="source">将要施法的人物。</param>
    /// <param name="target">正式入口的点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectBoost(source, target) != null;

    /// <summary>正式受理时固定人物和这一次原版增益。</summary>
    /// <param name="input">共用施放入口传来的实际来源。</param>
    /// <param name="target">本次点选请求。</param>
    internal static SnuffGleamCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, false, new SpellAppearance(1f, 0f));

    /// <summary>共用原有选人规则，主阵位可以改变出手路线。</summary>
    /// <param name="input">正式施放入口的来源。</param>
    /// <param name="target">本阵位选中的人物。</param>
    /// <param name="bent">是否沿两段折线路径施放。</param>
    /// <param name="appearance">影带的外观大小和展开时间。</param>
    private static SnuffGleamCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, bool bent,
        SpellAppearance appearance)
    {
        Status status = SelectBoost(input.Source, target);
        return status == null ? null : new SnuffGleamCast(target, (Actor)target.Object, status, bent, appearance);
    }

    /// <summary>从人物的原版状态表读取已登记、未结束且未到期的实例。</summary>
    internal static Status SelectBoost(Actor source, in ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(source, actor, target) &&
        actor.getStatusesDict().TryGetValue(BoostId, out Status status) &&
        !status.is_finished && status.getRemainingTime() > 0 &&
        ReferenceEquals(status.asset, AssetManager.status.get(BoostId)) ? status : null;

    /// <summary>人物必须是射程内接地的活敌人，且所在格允许施放。</summary>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor.data != null && !actor.isRekt() && actor.isAlive() &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .03f &&
        !actor.isAffectedByLiquid() && !actor.asset.is_boat &&
        actor.current_tile is { Type: { ground: true, liquid: false } } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>检查人物和状态都未换身份，且原版没有在途中刷新状态。</summary>
    private bool HoldsOriginalBoost() =>
        ReferenceEquals(recipient.data, identity) && recipient.id == recipientId &&
        ReferenceEquals(SelectBoost(Source, order), boost) && ReferenceEquals(boost.data, boostData) &&
        Math.Abs(Map.getCurWorldTime() + boost.getRemainingTime() - deadline) < .000001;

    /// <summary>在原版手部附近起折，保留人物本身的显示。</summary>
    /// <param name="input">实际施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = input.Right ? Vector2.right : Vector2.left;
        Aim();
        if (appearance.Target > 1f) grand = Own(new SnuffGleamGrandDrawing(Root));
        else drawing = Own(new SnuffGleamDrawing(Root));
        Note("断辉起折", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>核对原状态，逐帧推进实际前沿，最后从当前地点收住余形。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float step = elapsed - time;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (!HoldsOriginalBoost()) Resolve("断辉空收", EffectEventKind.WorldResult);
            else if (releasedAt < 0f)
            {
                Aim();
                if (time >= Gather)
                {
                    releasedAt = time;
                    Note("断辉送出", EffectEventKind.Released);
                    Sweep(0f);
                }
            }
            else Sweep(step);
        }

        if (resolvedAt >= 0f && time - resolvedAt >= RecoveryTime)
        {
            Note("断辉收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前依照两个人的真实脚点瞄向上身。</summary>
    private void Aim()
    {
        previousBody = UpperBody();
        aim = (previousBody.A + previousBody.B) * .5f;
        Vector2 separation = (Vector2)aim - Source.current_position;
        if (separation.sqrMagnitude > .0001f) direction = separation.normalized;
        origin = tip = SpatialActorPose.Hand(Source, direction, Mathf.Min(.24f, separation.magnitude * .22f));
        Vector2 side = new(direction.y, -direction.x);
        bend = (origin + aim) * .5f + (Vector3)(side * Mathf.Min(BendWidth, separation.magnitude * .48f));
        heading = (bent ? bend : aim) - origin;
        paintOffset = sourceOffset = Source.move_jump_offset + Source.shake_offset;
        targetOffset = recipient.move_jump_offset + recipient.shake_offset;
    }

    /// <summary>只取从上胸到额前的一小段身体，半径按原版站立体型缩放。</summary>
    private AbilityCapsule UpperBody() => UpperBody(recipient);

    internal static AbilityCapsule UpperBody(Actor actor)
    {
        Vector3 foot = SpatialActorPose.Foot(actor);
        float height = SpatialActorPose.Height(actor);
        return new AbilityCapsule(0, foot + Vector3.forward * (height * .68f),
            foot + Vector3.forward * (height * .86f), height * .15f, null);
    }

    /// <summary>比较同一拍的上身与真实障碍物，以最先触到的表面为准。</summary>
    /// <param name="step">距离上一拍经过的世界秒数。</param>
    private void Sweep(float step)
    {
        float travel = bent ? BentTravel : Travel;
        float next = Mathf.Clamp01((time - releasedAt) / travel);
        float fraction = step > 0f ? Mathf.Clamp01((next - progress) * travel / step) : 1f;
        AbilityCapsule body = previousBody.At(UpperBody(), fraction);
        Vector2 offset = Vector2.Lerp(targetOffset, recipient.move_jump_offset + recipient.shake_offset, fraction);

        // 一帧跨过折点时分别查两段，碰撞路线始终经过实际转向点。
        if (bent && progress < .5f && next > .5f)
        {
            float untilTurn = (.5f - progress) / (next - progress);
            SweepTo(bend, .5f, previousBody.At(body, untilTurn), Vector2.Lerp(targetOffset, offset, untilTurn));
            if (resolvedAt >= 0f) return;
        }

        Vector3 head = !bent ? Vector3.Lerp(origin, aim, next)
            : next <= .5f ? Vector3.Lerp(origin, bend, next * 2f)
            : Vector3.Lerp(bend, aim, next * 2f - 1f);
        SweepTo(head, next, body, offset);
    }

    /// <summary>用本段的真实尖端和人物上身检查最先发生的接触。</summary>
    /// <param name="head">本段的目标位置。</param>
    /// <param name="next">抵达该位置时的整条行程比例。</param>
    /// <param name="body">抵达时的人物上身范围。</param>
    /// <param name="offset">该时点人物的显示偏移。</param>
    private void SweepTo(Vector3 head, float next, AbilityCapsule body, Vector2 offset)
    {
        if (bent && (head - tip).sqrMagnitude > .000001f) heading = head - tip;
        var from = new AbilityCapsule(0, tip, tip, TipRadius, null);
        var to = new AbilityCapsule(0, head, head, TipRadius, null);
        float blocked = FirstBlock(from, to, out Vector3 wall, out string reason);
        if (AbilityPairSweep.FindWithin(from, to, previousBody, body, 0f, 1f, blocked,
                out float hit, out Vector3 touch, out _))
        {
            tip = touch;
            progress = Mathf.Lerp(progress, next, hit);
            paintOffset = Vector2.Lerp(targetOffset, offset, hit);
            Note("断辉触身", EffectEventKind.Contact);
            recipient.finishStatusEffect(BoostId);
            removed = boost.is_finished;
            if (removed)
                ReportResult(SpellResultKind.StatusCleared, tip, ((Vector2)heading).normalized,
                    recipientId, amount: 1f, height: tip.z);
            Resolve(removed ? "断辉解除法术增益" : "断辉空收", EffectEventKind.WorldResult);
            return;
        }

        if (blocked <= 1f)
        {
            tip = wall;
            progress = Mathf.Lerp(progress, next, blocked);
            paintOffset = Vector2.zero;
            Resolve(reason, EffectEventKind.Clash);
            return;
        }

        tip = head;
        progress = next;
        previousBody = body;
        targetOffset = offset;
        paintOffset = Vector2.Lerp(sourceOffset, targetOffset, progress);
        if (next >= 1f) Resolve("断辉空收", EffectEventKind.WorldResult);
    }

    /// <summary>取原版墙格、任务边界或正式屏障的第一个真实挡点。</summary>
    private float FirstBlock(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason) =>
        FirstBlock(Map, Source, order, AbilityId, from, to, out point, out reason);

    internal static float FirstBlock(MapBox map, Actor source, in ActiveAbilityTarget order, string ability,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        Bounds swept = AbilityContactIndex.Swept(from, to);
        Vector3 min = swept.min, max = swept.max;
        float first = float.PositiveInfinity;
        point = default;
        reason = null;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool outside = tile == null || order.WorldScope?.Allows(ability, tile) == false;
            float low = outside ? min.z - .01f : 0f;
            float high = outside ? max.z + .01f : Mathf.Max(WallHeight(tile.main_type), WallHeight(tile.top_type));
            if (high <= low || high < min.z || low > max.z) continue;

            Vector3 centre = new(column + .5f, row + .5f, (low + high) * .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) ||
                at >= first) continue;

            first = at;
            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            reason = outside ? "断辉止界" : "断辉墙挡";
        }

        if (!ConstructedAbilityService.TryClipDampenRay(from, to, order.AttackKingdom ?? source.kingdom,
                source.id, out float shieldAt, out Vector3 shield) || shieldAt >= first) return first;
        point = shield;
        reason = "断辉屏障挡";
        return shieldAt;
    }

    /// <summary>只取确实能挡路的原版格层高度。</summary>
    private static float WallHeight(TileTypeBase type) =>
        type is { wall: true } or { block: true } ? type.block_height : 0f;

    /// <summary>在当前尖端位置锁定收势，记录真实结果。</summary>
    private void Resolve(string phase, EffectEventKind kind)
    {
        resolvedAt = time;
        Note(phase, kind, removed ? 1f : 0f);
    }

    /// <summary>绘画只读取真实尖端、投影、来向和结算结果。</summary>
    private void Draw()
    {
        Vector2 projected = (Vector2)heading + Vector2.up * heading.z;
        float actionTime = resolvedAt < 0f ? time : resolvedAt;
        float gather = Mathf.Clamp01(actionTime / Gather);
        float after = resolvedAt < 0f ? 0f : Mathf.Clamp01((time - resolvedAt) / RecoveryTime);
        if (grand != null)
        {
            Vector2 along = (Vector2)heading;
            grand.Draw(tip, paintOffset, along.sqrMagnitude > .0001f ? along.normalized : direction,
                appearance.At(actionTime, appearance.Seconds), gather, progress, after, removed);
            return;
        }
        drawing.Draw(tip, paintOffset, projected.sqrMagnitude > .0001f ? projected.normalized : direction,
            gather, progress, after, removed);
    }

    /// <summary>在原世界记录提前退出，由共同入口回收画布。</summary>
    protected override void OnCancel()
    {
        if (!Finished && (drawing != null || grand != null) && Map == World.world)
            Note("断辉中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录实际尖端的平面位置、离地高度和原版目标编号。</summary>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, tip, time, direction, recipientId, kind: kind, strength: strength, height: tip.z);
}
