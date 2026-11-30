using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定一名敌人，首击确实扣血后才尝试向附近另一名敌人放电。</summary>
/// <param name="order">正式受理的敌人对象、作用倍率与任务边界。</param>
/// <param name="jumpEnabled">本次首击扣血后是否允许跳闪。</param>
/// <param name="sharedTargets">已由同一阵势预留或命中的人物。</param>
/// <param name="relayOrigin">外来接续的实际发端。</param>
/// <param name="appearance">只控制放电画面的尺度和增长。</param>
internal sealed class LightningLinkCast(ActiveAbilityTarget order, bool jumpEnabled = true,
    SpellPatternTargets sharedTargets = null, Vector3? relayOrigin = null, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LightningLink", "artifact_atoms/thunder_pattern",
        6f, Range, 0f, target => new LightningLinkCast(target), ActiveAbilityTargetMode.Object)
    {
        Pattern = new("#a5b9ff")
        {
            Release = ChargeTime,
            Effect = ChargeTime,
            Power = true,
            Once = true,
            Jump = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>供正式能力登记与实战记录共用的编号。</summary>
    internal const string AbilityId = "basic.lightning_link";

    /// <summary>从施术者到首名敌人的最大距离，单位为地块。</summary>
    internal const float Range = 8f;

    /// <summary>从首击触点到第二名敌人的最大距离，单位为地块。</summary>
    internal const float JumpRange = 4f;

    /// <summary>蓄势时长、首击结算到跳闪的间隔，以及施术者出手后的回正时间，单位为世界秒。</summary>
    internal const float ChargeTime = .20f;
    internal const float JumpDelay = .07f, RecoveryTime = .16f;

    /// <summary>首击基础雷伤和第二段保留的伤害比例。</summary>
    internal const float BaseDamage = 18f, JumpScale = .65f;

    /// <summary>受理时的世界时间及指定首名敌人的编号。</summary>
    private double startedAt;
    private long firstTarget;

    /// <summary>本次施放沿用的敌我判定和标准受击资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>实际出手方向及掌前坐标。出手后两者均固定。</summary>
    private Vector2 forward;
    private Vector3 hand;

    /// <summary>当前动作、首段放电、可选跳闪和最后一层余光的时点。</summary>
    private float time, releasedAt = -1f, jumpAt = -1f, finishAt;

    /// <summary>首段与可选的第二段电弧，以及当前受击队列的等待状态。</summary>
    private Discharge first, second;
    private bool awaitingDamage, stopped;
    private LightningLinkDrawing picture;

    /// <summary>离手后，已发出的电弧沿记录的接触位置走完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>沿用上游指定的人物，建立掌前蓄势画层并冻结伤害归属。</summary>
    /// <param name="input">正式施放的瞄准点和敌我关系。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        firstTarget = order.Object?.isActor() == true ? order.Object.getID() : 0L;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom, firstTarget);
        damage = CombatDamageEffects.PrepareEffect(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin,
            useElementMastery: !relayOrigin.HasValue);
        forward = Source.flip ? Vector2.right : Vector2.left;
        Face(input.Target);
        UpdateHand();
        picture = Own(new LightningLinkDrawing(Root, unchecked((int)Id), appearance));
        Report("牵雷蓄势", hand, 0f, forward, kind: EffectEventKind.Preparing, height: hand.z);
        Draw();
    }

    /// <summary>短蓄后确认首击，等待扣血回执再选第二人，随后收尽余光。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (releasedAt < 0f)
        {
            Actor target = firstTarget == 0L ? null : Map.units.get(firstTarget);
            if (enemies.Matches(target)) Face(target.current_position);
            if (time >= (relayOrigin.HasValue ? JumpDelay : ChargeTime)) releasedAt = time;
            UpdateHand();
            if (releasedAt >= 0f) Release(target);
        }

        if (jumpAt >= 0f && time >= jumpAt)
        {
            jumpAt = -1f;
            Jump(first.To);
        }

        if (releasedAt >= 0f && time >= finishAt && !awaitingDamage && jumpAt < 0f)
        {
            Vector3 end = (second ?? first)?.To ?? hand;
            Report("牵雷收尽", end, time, forward, kind: EffectEventKind.Completed, height: end.z);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>沿施术者到当前目标的方向转身，重合时沿用已有方向。</summary>
    /// <param name="point">本次指定敌人的实际位置。</param>
    private void Face(Vector2 point)
    {
        Vector2 offset = point - (relayOrigin.HasValue ? (Vector2)relayOrigin.Value : (Vector2)Source.current_position);
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
    }

    /// <summary>依据原版人物的脚位和体型取掌前挂点，跟上整身送力。</summary>
    private void UpdateHand() =>
        hand = relayOrigin ?? SpatialActorPose.Hand(Source, forward, SpatialActorPose.Height(Source) * .34f) +
            BodyShift(Source, forward, time, releasedAt);

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        !relayOrigin.HasValue && actor == Source && SourceAlive && PaintPose(actor, renderer, forward, time, releasedAt);

    private void Draw()
    {
        picture.DrawCharge(hand, forward, time, releasedAt, first != null);
        if (first != null) picture.DrawArc(first, time);
        if (second != null) picture.DrawArc(second, time);
    }

    /// <summary>只尝试指定首名敌人，出手时超距、失效或已转为友方都会使电势在掌前散开。</summary>
    /// <param name="target">按受理时编号取得的当前人物。</param>
    private void Release(Actor target)
    {
        finishAt = time + RecoveryTime;
        Report("牵雷放电", hand, time, forward, kind: EffectEventKind.Released, height: hand.z);
        float reach = relayOrigin.HasValue ? JumpRange : Range;
        Vector2 origin = relayOrigin.HasValue ? (Vector2)relayOrigin.Value : (Vector2)Source.current_position;
        if (enemies.Matches(target) &&
            (target.current_position - origin).sqrMagnitude <= reach * reach && Allows(target))
            first = Strike(hand, target, relayOrigin.HasValue);

        if (first == null) Report("牵雷落空", hand, time, forward, height: hand.z);
    }

    /// <summary>从冻结的首击伤处选最近的有效敌人，等距时按人物编号排序。</summary>
    /// <param name="origin">首击用于标准受击结算的实际触点。</param>
    private void Jump(Vector3 origin)
    {
        Vector2 centre = origin;
        Actor target = CombatTargeting.EnemiesAround(centre, JumpRange, enemies)
            .Where(actor => actor.id != firstTarget && Allows(actor) && sharedTargets?.CanAffect(actor.id, true) != false)
            .OrderBy(actor => (actor.current_position - centre).sqrMagnitude)
            .ThenBy(actor => actor.id)
            .FirstOrDefault();
        if (target != null) second = Strike(origin, target, true);
    }

    /// <summary>判断人物当前所在的地块是否仍允许本次世界作用。</summary>
    /// <param name="actor">即将受到电击的人物。</param>
    private bool Allows(Actor actor) => actor.current_tile != null &&
        (order.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, actor.current_tile));

    /// <summary>从实际起点到人物躯干只提交一次受击，画面和结算共用终点。</summary>
    /// <param name="origin">施术者掌前或首击伤处。</param>
    /// <param name="target">本段实际接触的人物。</param>
    /// <param name="jump">该段是否为首次伤害确认后的跳闪。</param>
    private Discharge Strike(Vector3 origin, Actor target, bool jump)
    {
        if (sharedTargets?.CanAffect(target.id, jump) == false) return null;
        Vector3 point = SpatialActorPose.Foot(target) + Vector3.forward * (.54f * SpatialActorPose.Height(target));
        var arc = new Discharge(origin, point, target.id, time, jump);
        if (!CombatDamageEffects.QueueContact(damage, arc.Target, arc.To, jump ? JumpScale : 1f,
            result => Settle(arc, result))) return null;

        sharedTargets?.Mark(target.id);
        awaitingDamage = true;
        finishAt = Mathf.Max(finishAt, time + (picture.HasGrandArc ? GrandArcTime : ArcTime));
        picture.CreateArc(arc);
        if (picture.HasGrandArc)
            Report("牵雷巨弧展开", arc.From, time, arc.Direction, kind: EffectEventKind.Active, height: arc.From.z);
        if (jump)
            Report("牵雷跳闪", arc.From, time, arc.Direction, kind: EffectEventKind.Active, height: arc.From.z);
        Report(jump ? "牵雷跳触" : "牵雷首触", arc.To, time, arc.Direction, arc.Target,
            kind: EffectEventKind.Contact, height: arc.To.z);
        return arc;
    }

    /// <summary>只按实际扣血或护盾吸收画接触反馈，只有首击扣血能安排后续。</summary>
    /// <param name="arc">本次回执对应的电弧。</param>
    /// <param name="result">标准受击队列返回的结算结果。</param>
    private void Settle(Discharge arc, DamageSettlement result)
    {
        awaitingDamage = false;
        if (stopped || Map != World.world || result.SettledCount == 0) return;
        bool hurt = result.HealthLost > 0;
        if (!hurt && result.ShieldAbsorbed <= 0f) return;

        arc.ImpactAt = (float)(Map.getCurWorldTime() - startedAt);
        arc.Hurt = hurt;
        finishAt = Mathf.Max(finishAt, arc.ImpactAt + ImpactTime);
        Report(hurt ? "牵雷受伤" : "牵雷护盾吸收", arc.To, arc.ImpactAt, arc.Direction,
            arc.Target, result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.Clash,
            strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: arc.To.z);
        if (hurt)
        {
            ReportResult(SpellResultKind.Damage, arc.To, arc.Direction, arc.Target, result.HealthLost, height: arc.To.z);
            if (jumpEnabled && !arc.Jump) jumpAt = arc.ImpactAt + JumpDelay;
        }
    }

    /// <summary>回收画层后忽略还在队列中的回执。</summary>
    protected override void OnCancel() => stopped = true;

    /// <summary>一段电弧的实际端点、时点和对应的像素画层。</summary>
    /// <param name="from">实际发力点。</param>
    /// <param name="to">交给受击队列的触点。</param>
    /// <param name="target">本段唯一受击的人物编号。</param>
    /// <param name="at">电弧开始的施放秒数。</param>
    /// <param name="jump">是否为二段跳闪。</param>
    internal sealed class Discharge(Vector3 from, Vector3 to, long target, float at, bool jump)
    {
        /// <summary>两个实际世界点及其沿地图的方向。</summary>
        internal readonly Vector3 From = from, To = to;
        internal readonly Vector2 Direction = ((Vector2)(to - from)).normalized;

        /// <summary>唯一受击人物、放电时点及是否为二段跳闪。</summary>
        internal readonly long Target = target;
        internal readonly float At = at;
        internal readonly bool Jump = jump;

        /// <summary>标准结算确认的接触反馈时点及扣血结果。</summary>
        internal float ImpactAt = -1f;
        internal bool Hurt;

        /// <summary>这个放电段的原版画层和两端在其中的像素坐标。</summary>
        internal PixelWorldCanvas Canvas, Ground;
        internal Vector2 StartPixel, EndPixel;
    }
}
