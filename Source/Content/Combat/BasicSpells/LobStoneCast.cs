using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从手上抛出一块厚岩，第一次碰到敌人、挡物或地面时碎开。</summary>
/// <param name="order">正式受理给出的伤害倍率、敌我归属和任务许可。</param>
/// <param name="appearance">词条选出的岩片云尺度和成形速度。</param>
internal sealed partial class LobStoneCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LobStone", "element_root/earth",
        Cost, Range, 0f, target => new LobStoneCast(target));

    /// <summary>沿用正式飞岩的准入，将实际扣血、触地和岩片云交给编排。</summary>
    internal static BasicSpellDefinition PatternRegistration
    {
        get
        {
            var spell = Registration;
            spell.Pattern = new("#c7a58b")
            {
                Release = ReleaseAt,
                Power = true,
                Jump = true,
                AimAtEnemies = true,
                GroundContact = true,
                VisualScale = true,
                VisualGrowth = true,
                Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
                Create = (_, aim, _, look, _) => new LobStoneCast(aim, look)
            };
            return spell;
        }
    }

    /// <summary>登记编号、灵力费用与最大瞄准距离。</summary>
    internal const string AbilityId = "basic.lob_stone";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>岩石实际接触半径，同时作为石身画法的尺寸依据。</summary>
    internal const float Radius = .42f;

    /// <summary>交给普通伤害结算的基础土伤。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>出手、身体回正、碎屑退尽和飞行扫掠的小步时长，均为世界秒数。</summary>
    internal const float ReleaseAt = .18f;
    internal const float DebrisTime = .48f;
    private const float RecoverAt = .38f, SweepStep = .02f;

    /// <summary>出手时固定的选点和方向，以及实际飞行两端的世界位置。</summary>
    private Vector2 aim, forward, flightDirection;
    private Vector3 launch, landing;

    /// <summary>当前帧地表，以及实际飞行时长和抛物线的抬升量。</summary>
    private AbilityHeightField terrain;
    private float flightTime, lift, apexAt;

    /// <summary>出手时冻结的敌我资料和常规伤害请求。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId;
    private GetHitEvent damage;

    /// <summary>本帧时间、结束飞行的时点及其真实触点。</summary>
    private float time, impactAt = -1f;
    private Contact impact;
    private Vector3 impactCentre;
    private bool released, waitingForDamage, cancelled;

    /// <summary>飞岩一旦离手便可以独立飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定受理时的目标点，并跟随原版人物摆出起手动作。</summary>
    /// <param name="input">来源、固定瞄准位置和本次敌我规则。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        sourceId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        terrain = ConstructedAbilityService.BodyTerrain;
        ReadThrow(0f);
        drawing = Own(new LobStoneDrawing(Root, unchecked((int)Id), appearance));
        CaptureBodies();
        RememberBodies();
        Note("飞岩起手", launch, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>离手前取真实手势，离手后沿同一条抛物线扫掠，找到触点后只播放余屑。</summary>
    /// <param name="elapsed">自正式受理算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        terrain = ConstructedAbilityService.BodyTerrain;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                ReadThrow(elapsed);
                if (elapsed >= ReleaseAt)
                {
                    flightDirection = ((Vector2)(landing - launch)).normalized;
                    if (flightDirection == Vector2.zero) flightDirection = forward;
                    apexAt = ReleaseAt + flightTime * Mathf.Clamp01(.5f + (landing.z - launch.z) / (8f * lift));
                    released = true;
                    Note("飞岩离手", launch, ReleaseAt, EffectEventKind.Released);
                }
            }

            CaptureBodies();
            if (released)
            {
                float plannedEnd = ReleaseAt + flightTime;
                for (float start = Mathf.Max(time, ReleaseAt); start < elapsed && impactAt < 0f;)
                {
                    float next = Mathf.Min(start + SweepStep, elapsed);
                    if (start < plannedEnd) next = Mathf.Min(next, plannedEnd);
                    Sweep(start, next, elapsed);
                    start = next;
                }
            }

            if (impactAt < 0f) RememberBodies();
        }

        time = elapsed;
        if (impactAt >= 0f && time >= impactAt + DebrisTime && !waitingForDamage)
        {
            Note("飞岩散尽", impact.Point, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>取手前的位置和点选落地处；近投时收小前伸和横摆，石头仍从身上送出。</summary>
    /// <param name="at">用来计算手势的世界时点。</param>
    private void ReadThrow(float at)
    {
        Vector2 feet = Source.current_position;
        Vector2 offset = Vector2.ClampMagnitude(aim - feet, Range);
        float distance = offset.magnitude;
        forward = distance > .0001f ? offset / distance : Source.flip ? Vector2.right : Vector2.left;
        launch = HandAt(Source, forward, distance, at, GroundAt(feet));

        Vector2 end = feet + offset;
        landing = new Vector3(end.x, end.y, GroundAt(end) + Radius);
        flightTime = Mathf.Lerp(.30f, .54f, distance / Range);
        lift = Mathf.Lerp(.33f, .95f, distance / Range);
    }

    internal static Vector3 HandAt(Actor source, Vector2 forward, float distance, float at, float floor)
    {
        Vector2 feet = source.current_position;
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.075f, ReleaseAt, at));
        Vector3 hand = SpatialActorPose.Hand(source, forward, Mathf.Lerp(-.10f, Mathf.Min(.48f, distance * .5f), drive));
        float sideScale = Mathf.Clamp01(distance / 1.1f);
        Vector2 side = new(-forward.y, forward.x);
        hand += (Vector3)(side * (Vector2.Dot(feet - (Vector2)hand, side) * (1f - sideScale)));
        hand.z = Mathf.Max(Radius + .08f, hand.z + Mathf.Lerp(-.08f, .20f, drive));
        hand.z += floor;
        return hand;
    }

    /// <summary>岩心沿固定抛物线前进。若飞行中地面变低，到达瞄准点后在原地继续下落。</summary>
    /// <param name="at">本次施放内的实际时点。</param>
    private Vector3 CentreAt(float at)
    {
        float progress = Mathf.Max(0f, (at - ReleaseAt) / flightTime);
        Vector3 centre = Vector3.Lerp(launch, landing, progress);
        centre.z = Mathf.LerpUnclamped(launch.z, landing.z, progress) + 4f * lift * progress * (1f - progress);
        return centre;
    }

    /// <summary>读取同一份共用地表。原版平面没有额外高度。</summary>
    /// <param name="point">地图平面位置。</param>
    private float GroundAt(Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>锁定第一次触点，只有触敌才交付一份普通土伤。</summary>
    /// <param name="at">第一次接触的时点。</param>
    /// <param name="centre">同一接触时点的岩心坐标。</param>
    /// <param name="hit">实际表面点、外侧法线和接触种类。</param>
    private void Break(float at, Vector3 centre, Contact hit)
    {
        impactAt = at;
        impact = hit;
        impactCentre = centre;
        switch (hit.Kind)
        {
            case Ending.Enemy:
                Note("飞岩触敌", hit.Point, at, EffectEventKind.Contact, hit.Target);
                waitingForDamage = CombatDamageEffects.QueueContact(damage, hit.Target, hit.Point, 1f, SettleDamage);
                break;
            case Ending.Ground:
                Note("飞岩触地", hit.Point, at, EffectEventKind.Contact);
                ReportResult(SpellResultKind.GroundContact, hit.Point, flightDirection);
                break;
            default:
                Note("飞岩撞挡面", hit.Point, at, EffectEventKind.Clash);
                break;
        }
    }

    /// <summary>从共用受击队列记录真实扣血或护盾吸收。</summary>
    /// <param name="result">本次唯一一次受击回报。</param>
    private void SettleDamage(DamageSettlement result)
    {
        waitingForDamage = false;
        if (cancelled || Map != World.world || result.SettledCount == 0) return;
        float height = impact.Point.z - GroundAt(impact.Point);
        if (result.HealthLost > 0)
        {
            Report("飞岩受伤", impact.Point, impactAt, flightDirection, impact.Target, result.HealthLost, result.ShieldAbsorbed,
                EffectEventKind.Damage, height: height);
            ReportResult(SpellResultKind.Damage, impact.Point, flightDirection, impact.Target, result.HealthLost, height: height);
        }
        else if (result.ShieldAbsorbed > 0f)
            Report("飞岩护盾吸收", impact.Point, impactAt, flightDirection, impact.Target, shield: result.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
    }

    /// <summary>实录同时保留实际地图点与该处的原版离地高度。</summary>
    /// <param name="phase">发生的动作。</param>
    /// <param name="point">共同世界中的真实位置。</param>
    /// <param name="at">施放内的实际时点。</param>
    /// <param name="kind">实录用的事件种类。</param>
    /// <param name="target">接触的人物编号，没有人物时为零。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, released ? flightDirection : forward, target, kind: kind, height: point.z - GroundAt(point));

    /// <summary>共用生命周期负责归还画层；停止后忽略迟到的受击回报。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (Finished || Map != World.world || drawing == null) return;
        Vector3 point = impactAt >= 0f ? impact.Point : released ? CentreAt(time) : launch;
        Note("飞岩中止", point, time, EffectEventKind.Interrupted);
    }
}
