using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片硬木芽尖沿侧弧送向瞄点，第一次实触后停止。</summary>
/// <param name="order">正式入口提供的施放归属、倍率和地图许可。</param>
/// <param name="appearance">离手后随弯路长出的木冠。</param>
/// <param name="targets">阵内已被其他木芽触及的目标。</param>
internal sealed partial class CurvedTwigCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CurvedTwig", "element_root/wood",
        Cost, Range, 0f,
        target => new CurvedTwigCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#acc471")
        {
            Release = ReleaseAt,
            Sequential = true,
            AimAtEnemies = true,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived],
            Create = (_, aim, _, look, shared) => new CurvedTwigCast(aim, look, shared),
        },
    };

    /// <summary>用于基础法术登记的编号。</summary>
    internal const string AbilityId = "basic.curved_twig";

    /// <summary>灵力花费、最远瞄准距离和减伤前的普通木伤。</summary>
    internal const float Cost = 4f, Range = 3.4f, BaseDamage = 16f;

    /// <summary>蓄势、飞行、折断和落地收尾的世界秒数。</summary>
    internal const float ReleaseAt = .11f, FlightTime = .39f, BreakTime = .20f, LandTime = .16f;

    /// <summary>巨相木冠需要更长的行进和折落时间。</summary>
    private bool HasCanopy => appearance.Target > 1f;
    private float TravelTime => HasCanopy ? .94f : FlightTime;
    private float SettleTime => HasCanopy ? .62f : ending == End.Land ? LandTime : BreakTime;

    /// <summary>停止接触的原因。</summary>
    internal enum End
    {
        Flying,
        Enemy,
        Wall,
        Barrier,
        Land
    }

    /// <summary>从脚下起算的固定路线、横向弯幅和左右镜像。</summary>
    private Vector3 foot;
    private Vector2 forward, side;
    private float reach, bend, mirror;

    /// <summary>起手站姿、敌我归属和待提交的一笔伤害。</summary>
    private BodyControlLease stance;
    private long casterId;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>当前进度、实际触点以及正式伤害的结算状态。</summary>
    private double began;
    private float time, progress, stoppedAt;
    private Vector3 stopPoint, stopNormal;
    private End ending;
    private bool released, awaitingDamage, cancelled;
    private CurvedTwigDrawing picture;

    /// <summary>硬木已经离手时可以走完本次弯路。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>固定点选方向，准备木伤、画层和第一帧人物位置。</summary>
    /// <param name="input">施放者、实际点选位置和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        began = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        Vector2 aim = input.Target - (Vector2)foot;
        forward = aim.sqrMagnitude > .00001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        mirror = forward.x < 0f ? -1f : 1f;
        side = Across(forward);
        reach = Mathf.Clamp(aim.magnitude, 1.15f, Range);
        bend = Mathf.Min(.8f, (reach - StartAt) * .29f);
        casterId = Source.id;
        stance = BodyControlState.TryAcquire(casterId, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        picture = Own(new CurvedTwigDrawing(Root, appearance));
        picture.Place((Vector2)foot + forward * ((StartAt + reach) * .5f) + side * (bend * .5f), forward);
        CaptureBodies();
        RememberBodies();
        Note("弯枝起势", PoseAt(0f).Center, 0f, EffectEventKind.Preparing);
    }

    /// <summary>先放出芽尖并前推实物，停止后只绘制落地或折断的余势。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if ((!released && (stance?.IsHeld != true || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .0225f)) ||
            (ending == End.Flying && order.WorldScope?.IsValid() == false))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (ending == End.Flying)
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt)
            {
                if (!released)
                {
                    released = true;
                    stance.Dispose();
                    Note("弯枝出手", PoseAt(0f).Center, ReleaseAt, EffectEventKind.Released);
                }
                Fly(elapsed);
            }
            if (ending == End.Flying) RememberBodies();
        }

        time = elapsed;
        if (ending != End.Flying && elapsed >= stoppedAt + SettleTime && !awaitingDamage)
        {
            Note("弯枝散尽", stopPoint, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        picture.Draw(elapsed, progress, ending, stoppedAt, stopPoint, stopNormal, SettleTime, TravelTime, PoseAt,
            Across);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) => actor == Source && stance?.IsHeld == true &&
        CurvedTwigDrawing.PaintPose(actor, renderer, forward, PoseAt(0f).Direction, time / ReleaseAt);

    /// <summary>沿固定曲线切成小段，确保慢帧也会依次检查整条弯路。</summary>
    /// <param name="elapsed">本帧结束的施放时点。</param>
    private void Fly(float elapsed)
    {
        float wanted = Mathf.Clamp01((elapsed - ReleaseAt) / TravelTime);
        while (progress < wanted)
        {
            float next = Mathf.Min(wanted, progress + 1f / 24f);
            Contact contact = Sweep(progress, next, elapsed);
            if (contact.Result != End.Flying)
            {
                progress = Mathf.Lerp(progress, next, contact.Fraction);
                Stop(contact);
                return;
            }
            progress = next;
        }
        if (progress >= 1f)
        {
            Vector3 point = PoseAt(1f).Center - Vector3.forward * HalfDepth;
            Stop(new Contact(End.Land, 1f, point, Vector3.zero, 0));
        }
    }

    /// <summary>把唯一的停止触点交给画面和观察记录，触敌时提交一笔木伤。</summary>
    /// <param name="contact">沿实物轨迹找到的第一个接触或自然落点。</param>
    private void Stop(Contact contact)
    {
        ending = contact.Result;
        stoppedAt = ReleaseAt + progress * TravelTime;
        stopPoint = contact.Point;
        stopNormal = contact.Normal;
        switch (ending)
        {
            case End.Enemy:
                Note("弯枝触敌", stopPoint, stoppedAt, EffectEventKind.Contact, contact.Target);
                awaitingDamage = CombatDamageEffects.QueueContact(damage, contact.Target, stopPoint, 1f,
                    result => Settle(contact.Target, result));
                if (awaitingDamage)
                    targets?.Mark(contact.Target);
                else
                    Note("弯枝未结算", stopPoint, stoppedAt, EffectEventKind.WorldResult, contact.Target);
                break;
            case End.Wall:
                Note("弯枝墙挡", stopPoint, stoppedAt, EffectEventKind.Clash);
                break;
            case End.Barrier:
                Note("弯枝屏障挡", stopPoint, stoppedAt, EffectEventKind.Clash);
                break;
            case End.Land:
                Note("弯枝落地", stopPoint, stoppedAt, EffectEventKind.Recovering);
                ReportResult(SpellResultKind.Arrived, stopPoint, PoseAt(progress).Direction);
                break;
        }
    }

    /// <summary>从受击队列读取实际扣血或护盾吸收量。</summary>
    /// <param name="target">首次触及的敌人编号。</param>
    /// <param name="result">普通伤害流程返回的实际结果。</param>
    private void Settle(long target, DamageSettlement result)
    {
        awaitingDamage = false;
        if (cancelled || Map != World.world) return;
        float settledAt = (float)(Map.getCurWorldTime() - began);
        bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
        Vector2 direction = PoseAt(progress).Direction;
        if (hurt) ReportResult(SpellResultKind.Damage, stopPoint, direction, target, result.HealthLost, height: stopPoint.z);
        string phase = hurt ? "弯枝木伤" : shielded ? "弯枝护盾吸收" :
            result.SettledCount == 0 ? "弯枝未结算" : "弯枝触而未伤";
        Report(phase, stopPoint, settledAt, direction, target, result.HealthLost,
            result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash :
            EffectEventKind.WorldResult, strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: stopPoint.z);
    }

    /// <summary>写出接触位置、离地高度和该处木芽的实际来向。</summary>
    /// <param name="phase">事件名称。</param>
    /// <param name="point">真实位置。</param>
    /// <param name="at">从施放开始量取的时点。</param>
    /// <param name="kind">记录的事件类别。</param>
    /// <param name="target">触及的人物编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, PoseAt(progress).Direction, target, kind: kind, height: point.z);

    /// <summary>提前退出时记录最后位置，由共用施放回收控制和画层。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && picture != null && Map == World.world)
            Note("弯枝中断", ending == End.Flying ? PoseAt(progress).Center : stopPoint, time, EffectEventKind.Interrupted);
    }
}
