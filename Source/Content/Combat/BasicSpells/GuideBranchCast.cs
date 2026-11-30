using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把短木枝搭到一名同阵营人物身侧，只拉一次，随后从真实停点收枝。</summary>
internal sealed class GuideBranchCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GuideBranch", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#C49961")
        {
            Sequential = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = PrepareTime,
            Effect = PrepareTime + ReachTime,
            Results = [SpellResultKind.PullFinished],
            Create = (input, aim, part, look, _) =>
                CanTarget(input.Source, aim) ? new GuideBranchCast(aim, look, part.Slot.Index) : null,
        },
    };

    /// <summary>基础法术表使用的编号、灵力消耗和选取距离。</summary>
    internal const string AbilityId = "basic.guide_branch";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>起枝、搭枝、拉动和松枝的时长，单位为世界秒。</summary>
    internal const float PrepareTime = .10f, ReachTime = .20f, PullTime = .17f, RecoverTime = .29f;

    /// <summary>默认作用量的短拉上限、两人留空、挡面留空和能辨认的最小位移，单位为格。</summary>
    internal const float MaxPull = 1f, BodyGap = .55f, StopGap = .04f, MinPull = .02f;

    /// <summary>点选的人物及当时的身份与权限。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>枝条两端、搭枝方向以及接触后固定的身侧挂点。</summary>
    private Vector3 hand, tip, sideContact;
    private Vector2 forward;

    /// <summary>接触时和收势时的脚点、计划的终点，以及唯一一次贴地受力的速度。</summary>
    private Vector2 pullStart, pullGoal, stop;
    private Vector3 pullVelocity;
    private float requestedPull;

    /// <summary>以实际世界时点推进各阶段，负值表示尚未进入该阶段。</summary>
    private float time, releasedAt = -1f, contactedAt = -1f, recoveredAt = -1f;
    private bool blocked, settled;

    /// <summary>只在正在短拉时取得站姿，画层由本次施放统一回收。</summary>
    private BodyControlLease stance;
    private GuideBranchDrawing drawing;

    /// <summary>仅在巨相配方中使用的树冠和贴地根影。</summary>
    private readonly SpellAppearance appearance;
    private readonly int branchIndex;
    private GuideBranchGrandDrawing grand;

    /// <summary>固定正式入口选中的人物，避免原版对象复用后换人。</summary>
    /// <param name="order">已校验的人物与世界许可。</param>
    /// <param name="appearance">每拍的巨相外观倍率和生长时长。</param>
    /// <param name="branchIndex">按阵位改变树冠的偏向和枝节。</param>
    private GuideBranchCast(ActiveAbilityTarget order, SpellAppearance appearance = default, int branchIndex = 0)
    {
        this.order = order;
        this.appearance = appearance;
        this.branchIndex = branchIndex;
        recipient = (Actor)order.Object;
        recipientData = recipient.data;
        recipientId = recipient.id;
    }

    /// <summary>从正式基础法术表创建。无效选取返回空，让共用入口撤销支付。</summary>
    /// <param name="input">共用入口确认的施术者。</param>
    /// <param name="target">点选的人物及世界许可。</param>
    internal static GuideBranchCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new GuideBranchCast(target) : null;

    /// <summary>只接受同国、非自身、近处且能够站稳的单一人物。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式入口提交的点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        World.world is { } map && target.Object is Actor ally && ally != source &&
        WindStepCast.CanStartGroundStep(source) && WindStepCast.CanStartGroundStep(ally) &&
        !ally.isAiFrozen() && ally.asset.can_be_moved_by_powers && !ConstructedActorImpulse.Owns(ally) &&
        !BodyControlState.IsBusy(ally.id, BodyOccupancy.Stance) && !IsBusy(ally) &&
        SameSide(source, ally) && target.WorldScope?.IsValid() != false &&
        (ally.current_position - source.current_position).sqrMagnitude is > BodyGap * BodyGap and <= Range * Range &&
        Standable(map, ally.current_position, target.WorldScope);

    /// <summary>以实际阵营为准，同时沿用游戏的个人敌意判定。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="ally">点选的友方。</param>
    internal static bool SameSide(Actor source, Actor ally) =>
        source.kingdom == ally.kingdom && SkillTargetRelationResolver.IsFriendly(source, ally);

    /// <summary>原人物仍在使用受理时的身份。</summary>
    private bool RecipientAlive => recipient.data == recipientData && recipient.data.id == recipientId &&
        !recipient.isRekt() && recipient.isAlive();

    /// <summary>只处理本次发出的、仍由原有贴地受力入口持有的短拉。</summary>
    private bool OwnsPull => RecipientAlive && stance?.IsHeld == true && ConstructedActorImpulse.Owns(recipient) &&
        ConstructedActorImpulse.Velocity(recipient).Equals(pullVelocity);

    /// <summary>在面向友方的身前露出第一截木芯，人物沿用原版整身。</summary>
    /// <param name="input">共用施放入口交付的人物。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Aim();
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .05f)
            Source.setFlip(forward.x > 0f);
        tip = hand + (Vector3)(forward * .14f) + Vector3.forward * .03f;
        drawing = Own(new GuideBranchDrawing(Root));
        if (appearance.Target > 1f)
            grand = Own(new GuideBranchGrandDrawing(Root, appearance, branchIndex));
        Note("引枝起枝", tip, forward, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>跟住点选人物搭枝，接触时只开始一次拉动，读回停点后松枝。</summary>
    /// <param name="elapsed">本次施放已经过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (recoveredAt >= 0f)
        {
            if (time - recoveredAt >= RecoverTime)
            {
                Note("引枝收尽", settled ? (Vector3)stop : tip, -forward, EffectEventKind.Completed);
                Complete();
                return;
            }
        }
        else if (stance != null)
            ReadPull();
        else if (!RecipientAlive || !CanTarget(Source, order))
        {
            Note("引枝空收", tip, forward, EffectEventKind.Interrupted);
            Recover();
        }
        else
            Extend();
        Draw();
    }

    /// <summary>从施术者身前朝友方的近侧搭枝，接触前跟住人物的实际脚点。</summary>
    private void Aim()
    {
        forward = (recipient.current_position - Source.current_position).normalized;
        sideContact = SidePoint(recipient, forward);
        hand = CasterHand();
    }

    internal static Vector3 SidePoint(Actor actor, Vector2 forward)
    {
        Vector2 side = new(forward.y, -forward.x);
        if (side.y > 0f) side = -side;
        return (Vector3)(-forward * .16f + side * .12f) +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .32f, .14f, .32f);
    }

    /// <summary>就着原版整身的位置取施术者身前的低挂点。</summary>
    private Vector3 CasterHand() => CasterHand(Source, forward);

    internal static Vector3 CasterHand(Actor actor, Vector2 forward) => SpatialActorPose.Foot(actor) +
        (Vector3)(forward * .23f) + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .45f, .22f, .55f);

    /// <summary>先从掌前露出枝梢，再由浅弧抵达当时的真实身侧。</summary>
    private void Extend()
    {
        Aim();
        Vector3 bud = hand + (Vector3)(forward * .14f) + Vector3.forward * .03f;
        if (releasedAt < 0f)
        {
            tip = bud + Vector3.forward * (.08f * Mathf.Clamp01(time / PrepareTime));
            if (time < PrepareTime) return;
            releasedAt = time;
            Note("引枝伸出", hand, forward, EffectEventKind.Released);
            return;
        }

        float reach = Mathf.SmoothStep(0f, 1f, (time - releasedAt) / ReachTime);
        tip = Vector3.Lerp(bud + Vector3.forward * .08f, SpatialActorPose.Foot(recipient) + sideContact, reach) +
            Vector3.forward * (.18f * Mathf.Sin(reach * Mathf.PI));
        if (reach >= 1f) StartPull();
    }

    /// <summary>记录真实搭枝位置，算出挡面前停点，再交给原有贴地受力入口一次。</summary>
    private void StartPull()
    {
        contactedAt = time;
        pullStart = stop = recipient.current_position;
        Note("引枝搭住", tip, forward, EffectEventKind.Contact);
        Vector2 toward = Source.current_position - pullStart;
        float reach = MaxPull * order.RuntimeData.ResolveEffectScale();
        requestedPull = Mathf.Min(toward.magnitude - BodyGap,
            reach * Mathf.Clamp01(recipient.GetExtend().ForceResponseScale(Source)));
        if (requestedPull < MinPull)
        {
            Note("引枝未拉动", stop, -forward, EffectEventKind.WorldResult, 0f);
            Recover();
            return;
        }

        float distance = ClearDistance(pullStart, toward.normalized, requestedPull);
        blocked = distance < requestedPull;
        if (distance < MinPull)
        {
            settled = true;
            Note("引枝受阻", stop, -forward, EffectEventKind.Clash);
            Recover();
            return;
        }

        stance = BodyControlState.TryAcquire(recipientId, BodyOccupancy.Stance);
        if (stance == null)
        {
            Note("引枝空收", tip, -forward, EffectEventKind.Interrupted);
            Recover();
            return;
        }

        pullGoal = pullStart + toward.normalized * distance;
        pullVelocity = (pullGoal - pullStart) / PullTime;
        PathFinder.Instance.Cancel(recipient);
        ConstructedActorImpulse.BeginDirected(recipient, pullVelocity, PullTime, ConstructedAbilityService.BodyTerrain);
    }

    /// <summary>读取真实短拉与停止位置，立刻归还控制，再播放独立的收枝动作。</summary>
    private void ReadPull()
    {
        bool valid = RecipientAlive && SameSide(Source, recipient) && order.WorldScope?.IsValid() != false &&
            recipient.position_height == 0f && !recipient.isInAir() && !recipient.isInsideSomething() &&
            !recipient.is_unconscious && !recipient.isAiFrozen();
        if (OwnsPull)
        {
            if (valid && PathOpen(recipient.current_position, pullGoal))
            {
                tip = SpatialActorPose.Foot(recipient) + sideContact;
                return;
            }

            ConstructedActorImpulse.HoldHorizontal(recipient);
            blocked |= valid;
        }

        Vector2 inward = -forward;
        if (RecipientAlive)
        {
            stop = recipient.current_position;
            Vector2 moved = stop - pullStart;
            float distance = Vector2.Dot(moved, inward);
            settled = valid && !recipient.under_forces && stance.IsHeld &&
                distance >= -MinPull && distance <= requestedPull + MinPull &&
                (moved - inward * distance).sqrMagnitude <= MinPull * MinPull;
            if (settled)
            {
                tip = SpatialActorPose.Foot(recipient) + sideContact;
                if (distance >= MinPull)
                {
                    Note("引枝短拉", stop, inward, EffectEventKind.WorldResult, moved.magnitude);
                    ReportResult(SpellResultKind.PullFinished, stop, inward, recipientId, moved.magnitude);
                }
                blocked |= distance < requestedPull - MinPull;
                if (blocked) Note("引枝受阻", stop, inward, EffectEventKind.Clash);
            }
        }

        if (!settled) Note("引枝拉动中止", tip, inward, EffectEventKind.Interrupted);
        stance.Dispose();
        stance = null;
        Note("引枝归还控制", settled ? (Vector3)stop : tip, inward, EffectEventKind.Active);
        Recover();
    }

    /// <summary>把身侧枝梢固定在当前点，收枝期间不再牵着人物走。</summary>
    private void Recover()
    {
        recoveredAt = time;
        Note("引枝松枝", settled ? (Vector3)stop : tip, -forward, EffectEventKind.Recovering);
    }

    /// <summary>绘制真实枝梢、落在地面的贴点和已经确认的止点。</summary>
    private void Draw()
    {
        if (releasedAt >= 0f) hand = CasterHand();
        float contactAge = contactedAt < 0f ? -1f : time - contactedAt;
        float recovery = recoveredAt < 0f ? -1f : (time - recoveredAt) / RecoverTime;
        grand?.Draw(hand, tip, forward, releasedAt < 0f ? 0f : time - releasedAt,
            contactAge, recovery, pullStart, stop, settled);
        drawing.Draw(hand, tip, forward, time, contactAge, recovery, stop, settled, blocked);
    }

    /// <summary>换世界或施放中断时，归还仍由本招持有的身体控制。</summary>
    protected override void OnCancel()
    {
        if (stance != null)
        {
            if (Map == World.world && OwnsPull) ConstructedActorImpulse.HoldHorizontal(recipient);
            stance.Dispose();
            stance = null;
        }
        if (!Finished && drawing != null && Map == World.world)
            Note("引枝中止", tip, -forward, EffectEventKind.Interrupted);
    }

    /// <summary>把当前阶段和真实地图坐标交给共用实录。</summary>
    /// <param name="phase">显示在实录中的阶段名。</param>
    /// <param name="point">实际作用位置和高度。</param>
    /// <param name="direction">该阶段的运动方向。</param>
    /// <param name="kind">实录的阶段类型。</param>
    /// <param name="strength">实际拉距，单位为格。</param>
    private void Note(string phase, Vector3 point, Vector2 direction, EffectEventKind kind, float? strength = null) =>
        Report(phase, point, time, direction, recipientId, kind: kind, strength: strength, height: point.z);

    /// <summary>沿用原有地面路线检查，遇挡时在同一条短直线上找最远的安全停点。</summary>
    /// <param name="start">人物此刻的脚点。</param>
    /// <param name="direction">从友方指回施术者的方向。</param>
    /// <param name="wanted">本次希望走的距离。</param>
    private float ClearDistance(Vector2 start, Vector2 direction, float wanted) =>
        ClearDistance(recipient, Map, start, direction, wanted, order.WorldScope);

    internal static float ClearDistance(Actor actor, MapBox map, Vector2 start, Vector2 direction, float wanted,
        ConstructionWorldScope scope)
    {
        if (PathOpen(actor, map, start, start + direction * wanted, scope)) return wanted;
        float clear = 0f, blockedAt = wanted;
        for (int check = 0; check < 8; check++)
        {
            float probe = (clear + blockedAt) * .5f;
            if (PathOpen(actor, map, start, start + direction * probe, scope)) clear = probe;
            else blockedAt = probe;
        }
        return Mathf.Max(0f, clear - StopGap);
    }

    /// <summary>检查脚点、地块边角、真实模型和会挡人的屏障。</summary>
    /// <param name="from">已经站稳的脚点。</param>
    /// <param name="to">本次计划的脚点。</param>
    private bool PathOpen(Vector2 from, Vector2 to) => PathOpen(recipient, Map, from, to, order.WorldScope);

    internal static bool PathOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope)
    {
        if (!Standable(map, from, scope) || !Standable(map, to, scope) ||
            !WindStepCast.GroundStepPathIsOpen(actor, map, from, to, scope, AbilityId))
            return false;
        Vector3 foot = to;
        foot.z = ConstructedAbilityService.NativeBodyGround(foot);
        return BodyLocomotion.DestinationAllowed?.Invoke(foot, SpatialActorPose.Height(actor)) != false;
    }

    /// <summary>过滤水、墙、山、火和其他不能站稳的脚下地块。</summary>
    /// <param name="map">实际施放所在的地图。</param>
    /// <param name="foot">要检查的真实脚点。</param>
    /// <param name="scope">可选的任务地块许可。</param>
    private static bool Standable(MapBox map, Vector2 foot, ConstructionWorldScope scope)
    {
        WorldTile tile = map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
        return tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
            !tile.isOnFire() && scope?.Allows(AbilityId, tile) != false;
    }
}
