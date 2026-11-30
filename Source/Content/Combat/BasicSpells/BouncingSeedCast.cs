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
using NumericsVector = System.Numerics.Vector3;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向固定点短抛种籽，只有在干地弹起之后才会伤到贴地敌人。</summary>
/// <param name="order">正式受理交来的敌我、伤害倍率和地块许可。</param>
/// <param name="appearance">本次巨相的大小与增长时间。</param>
/// <param name="targets">记录同一阵中已经受理伤害的人物。</param>
internal sealed partial class BouncingSeedCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BouncingSeed", "element_root/wood",
        Cost, Range, 0f, target => new BouncingSeedCast(target))
    {
        Pattern = new("#ABD45C")
        {
            Release = ReleaseAt,
            Power = true,
            Once = true,
            VisualScale = true, VisualGrowth = true,
            GroundContact = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (_, aim, _, look, shared) => new BouncingSeedCast(aim, look, shared),
        },
    };

    /// <summary>基础法术登记所用的编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.bouncing_seed";
    internal const float Cost = 5f, Range = 5f;

    /// <summary>种籽碰撞半径、基础木伤和向下的重力。</summary>
    internal const float Radius = .29f, BaseDamage = 17f, Gravity = 15f;

    /// <summary>离手、回正、压籽、第二段平地飞行、余屑和扫掠的世界秒数。</summary>
    internal const float ReleaseAt = .18f, RecoverAt = .40f, PressTime = .060f,
        HopTime = .36f, FinishTime = .24f, StepTime = .016f;

    /// <summary>瞄准与出手时锁定的方向，以及弹起后沿同方向前进的速度。</summary>
    private Vector2 aim, facing, direction;
    private float hopSpeed;

    /// <summary>当前飞行一段的起点、初速和起飞时刻，以及已经确认到达的种心。</summary>
    private Vector3 legOrigin, velocity, position;
    private float legAt, time;

    /// <summary>真实干地触点和最终接触，包括各自的世界时刻。</summary>
    private float bounceAt = -1f, endAt = -1f;
    private Vector3 bouncePoint;
    private Meeting ending;

    /// <summary>整身送籽时，手边种籽到达的第一个挡面。</summary>
    private Meeting handContact;

    /// <summary>本次的共同地表、敌我规则、普通伤害和专属画布。</summary>
    private AbilityHeightField terrain;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private BouncingSeedDrawing drawing;
    /// <summary>只在巨相词条生效时持有额外的木壳和根纹画层。</summary>
    private BouncingSeedGrandDrawing grand;
    private bool released, waitingForDamage;

    /// <summary>巨相的木壳碎片比原术余屑晚一些落尽。</summary>
    private float CloseDelay => grand == null ? FinishTime : .86f;

    /// <summary>种籽离手后在同一世界自己飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>记录固定瞄准位置并在人物身前开始出手。</summary>
    /// <param name="input">正式入口交来的施术者、敌对方和瞄准点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        terrain = ConstructedAbilityService.BodyTerrain;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        ReadHand(0f);
        drawing = Own(new BouncingSeedDrawing(Root, unchecked((int)Id)));
        if (appearance.Target > 1f) grand = Own(new BouncingSeedGrandDrawing(Root));
        Note("跳籽起手", position, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>离手前跟随人物，随后逐段检查接触，结束后只播放接触反馈。</summary>
    /// <param name="elapsed">从受理到原版当前帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        terrain = ConstructedAbilityService.BodyTerrain;
        if (endAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                ReadHand(elapsed);
                if (elapsed >= ReleaseAt) Release();
            }
            if (released && endAt < 0f)
            {
                CaptureBodies();
                for (float start = Mathf.Max(time, legAt); start < elapsed && endAt < 0f;)
                {
                    float next = Mathf.Min(start + StepTime, elapsed);
                    Sweep(start, next, elapsed);
                    start = Mathf.Max(next, legAt);
                }
            }
        }

        time = elapsed;
        if (endAt >= 0f && time >= endAt + CloseDelay && !waitingForDamage)
        {
            Note("跳籽收场", ending.Point, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>让原版身前的种籽随着收手和向前送出的动作一起移动。</summary>
    /// <param name="at">用来取样手势的当前时点。</param>
    private void ReadHand(float at)
    {
        Vector2 feet = Source.current_position;
        Vector2 delta = aim - feet;
        facing = delta.sqrMagnitude > .0001f ? delta.normalized : Source.flip ? Vector2.right : Vector2.left;
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.067f, ReleaseAt, at));
        Vector3 hand = SpatialActorPose.Hand(Source, facing, Mathf.Lerp(-.14f, .37f, drive));
        hand.z = Mathf.Max(Radius + .06f, hand.z + Mathf.Lerp(-.10f, .10f, drive)) + GroundAt(feet);
        Vector3 shoulder = new(feet.x, feet.y, hand.z);
        handContact = FindEnvironment(BodyAt(shoulder), BodyAt(hand), ground: false);
        position = Vector3.Lerp(shoulder, hand, Mathf.Min(1f, handContact.Fraction));
    }

    /// <summary>离手时固定方向。瞄准点定平地上的总路程，第一抛只走前半程。</summary>
    private void Release()
    {
        Vector2 feet = Source.current_position;
        float distance = Mathf.Clamp(Vector2.Distance(feet, aim), 1.7f, Range);
        Vector2 reach = feet + facing * distance;
        Vector2 travel = reach - (Vector2)position;
        direction = travel.normalized;
        released = true;
        Note("跳籽离手", position, ReleaseAt, EffectEventKind.Released);
        if (handContact.Fraction <= 1f)
        {
            Stop(ReleaseAt, handContact);
            return;
        }

        Vector2 firstLanding = (Vector2)position + travel * .56f;
        float tossTime = TossTime(distance);
        float rise = GroundAt(firstLanding) + Radius - position.z;
        velocity = (Vector3)(travel * (.56f / tossTime)) +
            Vector3.forward * (rise / tossTime + Gravity * tossTime * .5f);
        hopSpeed = travel.magnitude * .44f / HopTime;
        legOrigin = position;
        legAt = ReleaseAt;
    }

    internal static float TossTime(float distance) => Mathf.Lerp(.39f, .51f, Mathf.InverseLerp(1.7f, Range, distance));

    /// <summary>共用抛体计算中的第三轴始终是实际世界高度。</summary>
    /// <param name="at">本次施放内要取样的时点。</param>
    private Vector3 CentreAt(float at)
    {
        NumericsVector point = PixelMotion.Ballistic(new(legOrigin.x, legOrigin.y, legOrigin.z),
            new(velocity.x, velocity.y, velocity.z), -Gravity, Mathf.Max(0f, at - legAt));
        return new Vector3(point.X, point.Y, point.Z);
    }

    /// <summary>从干地触点原地压一下，随后以前进方向弹起低短的第二段。</summary>
    /// <param name="at">种籽首次碰到干地的时点。</param>
    /// <param name="point">扫掠确认的地面触点。</param>
    private void Bounce(float at, Vector3 point)
    {
        bounceAt = at;
        bouncePoint = point;
        legOrigin = position;
        velocity = (Vector3)(direction * hopSpeed) + Vector3.forward * (Gravity * HopTime * .5f);
        legAt = at + PressTime;
        Note("跳籽弹地", point, at, EffectEventKind.Reflected);
        ReportResult(SpellResultKind.GroundContact, point, direction);
    }

    /// <summary>固定最终触点，只有触敌时向共用队列提交一次普通木伤。</summary>
    /// <param name="at">结束飞行的实际时点。</param>
    /// <param name="hit">最后碰到的表面或人物。</param>
    private void Stop(float at, Meeting hit)
    {
        endAt = at;
        ending = hit;
        string phase = hit.Surface switch
        {
            Surface.Enemy => "跳籽触敌",
            Surface.Dry => "跳籽二次触地",
            Surface.Water => "跳籽入水",
            Surface.Wall => "跳籽撞墙",
            Surface.Other => "跳籽落止",
            _ => "跳籽遇界"
        };
        Note(phase, hit.Point, at, hit.Surface == Surface.Wall ? EffectEventKind.Clash : EffectEventKind.Contact,
            hit.Target);
        if (hit.Surface == Surface.Enemy)
        {
            waitingForDamage = CombatDamageEffects.QueueContact(damage, hit.Target, hit.Point, 1f, SettleDamage);
            if (waitingForDamage) targets?.Mark(hit.Target);
        }
    }

    /// <summary>伤害回报记录实际扣血或护盾吸收，和真正的触敌点共用坐标。</summary>
    /// <param name="result">共用受击队列的回报。</param>
    private void SettleDamage(DamageSettlement result)
    {
        if (!waitingForDamage) return;
        waitingForDamage = false;
        if (Map != World.world || result.SettledCount == 0) return;
        string phase = result.HealthLost > 0 ? "跳籽受伤" : result.ShieldAbsorbed > 0f ? "跳籽护盾吸收" : "跳籽无伤";
        EffectEventKind kind = result.HealthLost > 0 ? EffectEventKind.Damage :
            result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.Marker;
        float height = ending.Point.z - GroundAt(ending.Point);
        Report(phase, ending.Point, endAt, direction, ending.Target, result.HealthLost, result.ShieldAbsorbed, kind,
            height: height);
        if (result.HealthLost > 0)
            ReportResult(SpellResultKind.Damage, ending.Point, direction, ending.Target, result.HealthLost, height: height);
    }

    /// <summary>实录保存实际位置、来向和当地离地高度。</summary>
    /// <param name="phase">记录的游戏动作。</param><param name="point">实际世界点。</param>
    /// <param name="at">计算出的施放内时点。</param><param name="kind">实录事件类别。</param>
    /// <param name="target">触敌时的人物编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, released ? direction : facing, target, kind: kind, height: point.z - GroundAt(point));

    /// <summary>中止时归还原版人物画法和画布，并结束本招的伤害观测。</summary>
    protected override void OnCancel()
    {
        waitingForDamage = false;
        if (!Finished && Map == World.world) Note("跳籽中止", position, time, EffectEventKind.Interrupted);
    }
}
