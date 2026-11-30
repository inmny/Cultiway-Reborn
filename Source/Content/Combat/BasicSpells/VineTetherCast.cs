using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿出手方向甩出一条短藤，藤梢触及点选人物才沿地轻拉一次。</summary>
/// <param name="order">点选的人物、敌对阵营及任务地块许可。</param>
/// <param name="appearance">本索的外观大小与生长时间。</param>
internal sealed partial class VineTetherCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VineTether", "element_root/wood",
        Cost, Range, 0f, target => new VineTetherCast(target), ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#94b458")
        {
            Release = Windup,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.PullFinished],
            Create = (_, aim, _, look, _) => new VineTetherCast(aim, look),
        },
    };

    /// <summary>基础法术表使用的编号、灵力和点选距离。</summary>
    internal const string AbilityId = "basic.vine_tether";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>聚藤、甩出、贴地拉动和回卷的世界秒数。</summary>
    internal const float Windup = .13f, FlightTime = .19f, SlideTime = .12f, RecoilTime = .29f;

    /// <summary>藤尖实际接触半径、拉距上限、身前留空及有效位移误差，单位是格。</summary>
    internal const float TipRadius = .20f;
    internal const float MaxPull = .90f, BodyGap = .28f, StopGap = .018f;

    /// <summary>点选的人物及其原身份，防止对象池换人后仍能接触。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;
    private long targetId;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>固定的甩出路线、当前藤尖及接触相对人物脚下的偏移。</summary>
    private Vector3 launch, aim, tip, touch, contactOffset;
    private Vector2 forward, inward, pullStart;
    private AbilityCapsule previousBody;

    /// <summary>本次的画层、阶段时点和贴地移动状态。</summary>
    private VineTetherDrawing drawing;
    private float time, releasedAt = -1f, contactedAt = -1f, returningAt = -1f, requestedPull;
    private bool sliding, clipped;

    /// <summary>在支付前核对单一地面人物、敌对关系、距离和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">技能栏提交的对象和任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        World.world is { } map && source?.data != null && request.Object is Actor receiver &&
        OnGround(receiver) && SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false &&
        TileAllows(TileAt(map, receiver.current_position), request.WorldScope);

    /// <summary>跟随原版人物的位置，在掌前露出尚未甩出的藤尖。</summary>
    /// <param name="input">共用施放入口确认的位置与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        if (!CanTarget(Source, order))
        {
            Report("藤索目标无效", input.Target, 0f, Vector2.zero, kind: EffectEventKind.Interrupted);
            return;
        }

        targetData = target.data;
        targetId = target.id;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom, targetId);
        forward = (target.current_position - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        tip = WindingTip(0f);
        drawing = Own(new VineTetherDrawing(Root, appearance.Target > 1f));
        Report("藤索蓄势", tip, 0f, forward, targetId, kind: EffectEventKind.Preparing, height: tip.z);
        Draw();
    }

    /// <summary>依次推进出手、触身、一次拉动和从实际停点开始的回卷。</summary>
    /// <param name="elapsed">本次受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null)
        {
            Complete();
            return;
        }

        if (elapsed <= time) return;
        float previousTime = time;
        time = elapsed;
        if (returningAt < 0f)
        {
            if (sliding)
                ReadPull();
            else if (!TargetReady)
                Miss();
            else if (releasedAt < 0f)
            {
                Vector2 toward = (target.current_position - Source.current_position).normalized;
                if (toward != Vector2.zero) forward = toward;
                tip = WindingTip(Mathf.Clamp01(time / Windup));
                if (time >= Windup) Release();
            }
            else
                Sweep(previousTime);
        }

        if (returningAt >= 0f && time - returningAt >= RecoilTime)
        {
            Vector3 hand = Hand();
            Report("藤索收尽", hand, time, -forward, targetId, kind: EffectEventKind.Completed, height: hand.z);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>仍是点选时同一个人物，且还在实际选敌许可、地面和射程内。</summary>
    private bool TargetReady => TargetAlive && OnGround(target) && enemies.Matches(target) &&
        (target.current_position - Source.current_position).sqrMagnitude <= Range * Range &&
        order.WorldScope?.IsValid() != false && TileAllows(TileAt(Map, target.current_position), order.WorldScope);

    /// <summary>同一份人物资料仍在使用，且人物存活。</summary>
    private bool TargetAlive => target.data == targetData && !target.isRekt() && target.id == targetId && target.isAlive();

    /// <summary>只允许站在地面的人物参与；飞行、落地中和搭乘中的人物都不贴地。</summary>
    /// <param name="actor">实际被点中的人物。</param>
    private static bool OnGround(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.isInAir() && !actor.isFlying() &&
        actor.position_height == 0f && !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    /// <summary>在原版人物前方取短藤出手点，保持原版整身绘制。</summary>
    private Vector3 Hand() => Hand(Source, forward);

    internal static Vector3 Hand(Actor source, Vector2 forward) =>
        SpatialActorPose.Foot(source) + (Vector3)(forward * .16f) + Vector3.forward * (SpatialActorPose.Height(source) * .50f);

    /// <summary>让藤尖先从掌边翻起，蓄势末帧与实际甩出起点相接。</summary>
    /// <param name="progress">聚藤进度。</param>
    private Vector3 WindingTip(float progress) => WindingTip(Hand(), forward, progress);

    internal static Vector3 WindingTip(Vector3 hand, Vector2 forward, float progress)
    {
        Vector2 side = new(-forward.y, forward.x);
        return hand + (Vector3)(forward * Mathf.Lerp(.06f, .28f, progress) +
            side * (.18f * Mathf.Sin(progress * Mathf.PI))) + Vector3.forward * (.12f * progress);
    }

    /// <summary>固定这一甩的出发点和瞄准点，并取得点选人物的初始身体边界。</summary>
    private void Release()
    {
        releasedAt = time;
        launch = tip;
        aim = SpatialActorPose.Foot(target) + Vector3.forward * (SpatialActorPose.Height(target) * .40f);
        previousBody = TargetBody();
        Report("藤索出手", launch, time, forward, targetId, kind: EffectEventKind.Released, strength: Range, height: launch.z);
    }

    /// <summary>在本帧两者各自的运动之间求首次接触，甩出后允许目标侧步躲开。</summary>
    /// <param name="previousTime">上一帧的实际世界时点。</param>
    private void Sweep(float previousTime)
    {
        AbilityCapsule currentBody = TargetBody();
        float end = Mathf.Min(time, releasedAt + FlightTime);
        Vector3 next = Vector3.Lerp(launch, aim, (end - releasedAt) / FlightTime);
        var from = new AbilityCapsule(0, tip, tip, TipRadius, null);
        var to = new AbilityCapsule(0, next, next, TipRadius, null);
        var endBody = previousBody.At(currentBody, Mathf.InverseLerp(previousTime, time, end));
        if (AbilityPairSweep.Find(from, to, previousBody, endBody, out float fraction, out Vector3 point, out _))
        {
            Vector3 bodyCentre = Vector3.Lerp(previousBody.A, endBody.A, fraction);
            bodyCentre.z = 0f;
            contactOffset = Vector3.Lerp(tip, next, fraction) - bodyCentre;
            touch = point;
            contactedAt = time;
            tip = SpatialActorPose.Foot(target) + contactOffset;
            Report("藤索贴身", point, Mathf.Lerp(previousTime, end, fraction), forward, targetId,
                kind: EffectEventKind.Contact, height: point.z);
            Pull();
            return;
        }

        tip = next;
        previousBody = currentBody;
        if (end < time || time - releasedAt >= FlightTime) Miss();
    }

    /// <summary>用项目共用的边界取得这一帧的真实身体。</summary>
    private AbilityCapsule TargetBody() =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(target), SpatialActorPose.Height(target), Vector3.zero);

    /// <summary>按绊流的地面规则截短路线，只发出一次排空掌使用的原有贴地受力。</summary>
    private void Pull()
    {
        pullStart = target.current_position;
        Vector2 offset = Source.current_position - pullStart;
        inward = offset.normalized;
        if (!CanPull(target))
        {
            Report("藤索拉不动", pullStart, time, inward, targetId, kind: EffectEventKind.Clash, strength: 0f);
            Recoil();
            return;
        }

        requestedPull = Mathf.Min(offset.magnitude - BodyGap,
            MaxPull * Mathf.Clamp01(target.GetExtend().ForceResponseScale(Source)));
        if (requestedPull < StopGap)
        {
            Report("藤索拉不动", pullStart, time, inward, targetId, kind: EffectEventKind.Clash, strength: 0f);
            Recoil();
            return;
        }

        float distance = PullDistance(requestedPull);
        clipped = distance < requestedPull;
        if (distance < StopGap)
        {
            Report("藤索受阻", pullStart, time, inward, targetId, kind: EffectEventKind.Clash, strength: 0f);
            Recoil();
            return;
        }

        ConstructedActorImpulse.BeginDirected(target, inward * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        sliding = true;
    }

    internal static bool CanPull(Actor target) => !target.under_forces && !ConstructedActorImpulse.Owns(target) &&
        !target.isImmovable() && target.asset.can_be_moved_by_powers &&
        !BodyControlState.IsBusy(target.id, BodyOccupancy.Stance);

    /// <summary>在原有受力结束时读取实际停点，记录位移，再从同一处收藤。</summary>
    private void ReadPull()
    {
        if (TargetAlive)
        {
            tip = SpatialActorPose.Foot(target) + contactOffset;
            if (target.under_forces && ConstructedActorImpulse.Owns(target)) return;
            Vector2 stop = target.current_position;
            Vector2 change = stop - pullStart;
            float moved = Vector2.Dot(change, inward);
            if (target.under_forces || change.sqrMagnitude > (requestedPull + StopGap) * (requestedPull + StopGap))
                Report("藤索拉动中断", stop, time, inward, targetId, kind: EffectEventKind.Interrupted);
            else
            {
                if (moved >= StopGap)
                {
                    Report("藤索拉动", stop, time, inward, targetId, kind: EffectEventKind.WorldResult,
                        strength: change.magnitude);
                    ReportResult(SpellResultKind.PullFinished, stop, change, targetId, moved);
                }
                if (clipped || moved < requestedPull - StopGap)
                    Report("藤索受阻", stop, time, inward, targetId, kind: EffectEventKind.Clash, strength: 0f);
            }
        }
        else
            Report("藤索拉动中断", tip, time, inward, targetId, kind: EffectEventKind.Interrupted, height: tip.z);
        Recoil();
    }

    /// <summary>从最后到达的藤尖位置空收，不换目标。</summary>
    private void Miss()
    {
        Report("藤索落空", tip, time, forward, height: tip.z);
        Recoil();
    }

    /// <summary>从这一拍起固定回卷起点，余下阶段不再读取被拉人物的位置。</summary>
    private void Recoil()
    {
        returningAt = time;
        Report("藤索回卷", tip, time, contactedAt >= 0f ? inward : -forward, targetId,
            kind: EffectEventKind.Recovering, height: tip.z);
    }

    /// <summary>只提交当前实际藤尖、触点和阶段，画层本身不改变游戏状态。</summary>
    private void Draw() => drawing.Draw(Hand(), tip, forward,
        releasedAt < 0f ? Mathf.Clamp01(time / Windup) : 1f,
        releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / FlightTime),
        contactedAt < 0f ? -1f : time - contactedAt, touch,
        returningAt < 0f ? -1f : (time - returningAt) / RecoilTime,
        appearance.Target > 1f ? appearance.At(time, appearance.Seconds) : 1f);

    /// <summary>来源离场时由共用施放入口退出，记录中断并回收画面。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Report("藤索中断", tip, time, forward, targetId, kind: EffectEventKind.Interrupted, height: tip.z);
    }
}
