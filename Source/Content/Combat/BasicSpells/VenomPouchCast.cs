using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一团浓毒抛到近处。只有碰到开放地面的一拍能给敌人上毒。</summary>
/// <param name="order">正式施放受理的目标、敌我归属及地图许可。</param>
/// <param name="appearance">本次浓滴外层的大小与增长时间。</param>
internal sealed partial class VenomPouchCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VenomPouch", "skill_modifiers/poison",
        Cost, Range, Radius, target => new VenomPouchCast(target))
    {
        Pattern = new("#9D62B8")
        {
            Release = ReleaseAt,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, target, _, look, _) => new VenomPouchCast(target, look),
        },
    };

    /// <summary>登记用的编号、灵力消耗、点选距离与落地半径。</summary>
    internal const string AbilityId = "basic.venom_pouch";
    internal const float Cost = 4f, Range = 4f, Radius = .90f;

    /// <summary>浓滴腹部半径，也是查找实际挡面和地面时使用的半径。</summary>
    internal const float DropRadius = .29f;

    /// <summary>起手、碰撞步长和溅滴收尾的世界秒数。</summary>
    internal const float ReleaseAt = .12f, SweepStep = .0125f, SplashTime = .34f;

    /// <summary>普通毒的标称秒数、基础每秒伤害与允许上毒的脚下高度。</summary>
    private const float PoisonDuration = 2.5f, PoisonPerSecond = 2f;
    internal const float GroundReach = .16f;

    /// <summary>同一批敌人前后两帧的脚点，用于还原落地那一拍的位置。</summary>
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();

    /// <summary>固定瞄准点、出手朝向、浓滴的出手位置和计划落地时的滴心。</summary>
    private Vector2 aim, direction;
    private Vector3 launch, landing;

    /// <summary>已受理的敌我规则和来源境界。</summary>
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;

    /// <summary>本次画层、轨迹时钟及首次接触结果。</summary>
    private VenomPouchDrawing drawing;
    /// <summary>远景下沿着浓滴运动的厚液外层。</summary>
    private VenomPouchGrandDrawing grand;
    private float SpreadTime => grand == null ? SplashTime : VenomPouchGrandDrawing.SpreadTime;
    private float flightTime, time, impactAt = -1f;
    private Impact impact;
    private bool released;

    /// <summary>离开手之后，本次浓滴可以自行落下并收尾。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定地面点，读取原版持物位置和敌我关系。</summary>
    /// <param name="input">正式入口交付的施术人、目标点和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        sourcePower = Source.GetExtend().GetPowerLevel();
        terrain = ConstructedAbilityService.BodyTerrain;
        ReadLaunch();
        CaptureFeet();
        drawing = Own(new VenomPouchDrawing(Root, unchecked((int)Id)));
        if (appearance.Target > 1f) grand = Own(new VenomPouchGrandDrawing(Root, unchecked((int)Id)));
        Report("毒囊锁点", aim, 0f, direction, kind: EffectEventKind.Preparing, strength: Radius);
        Draw(0f);
    }

    /// <summary>离手后沿实际短弧查询首次触点。碰到地面时结算一次，此后只画余滴。</summary>
    /// <param name="elapsed">从正式受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            terrain = ConstructedAbilityService.BodyTerrain;
            CaptureFeet();
            if (!released)
            {
                ReadLaunch();
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    Report("毒囊离手", launch, ReleaseAt, direction, kind: EffectEventKind.Released,
                        height: launch.z - GroundAt(launch));
                }
            }

            if (released)
            {
                float planned = ReleaseAt + flightTime;
                for (float start = Mathf.Max(time, ReleaseAt); start < elapsed && impactAt < 0f;)
                {
                    float end = Mathf.Min(start + SweepStep, elapsed);
                    if (start < planned) end = Mathf.Min(end, planned);
                    Sweep(start, end, elapsed);
                    start = end;
                }
            }
        }

        time = elapsed;
        if (impactAt >= 0f && time >= impactAt + SpreadTime)
        {
            Report("毒囊散尽", impact.Point, impactAt + SpreadTime, direction, kind: EffectEventKind.Completed,
                height: impact.Point.z - GroundAt(impact.Point));
            Complete();
            return;
        }
        Draw(elapsed);
    }

    /// <summary>从原版当前人物帧的持物挂点出手，世界平面与离地高度分开记录。</summary>
    private void ReadLaunch()
    {
        Vector3 feet = SpatialActorPose.Foot(Source);
        Vector2 toward = aim - (Vector2)feet;
        direction = toward.sqrMagnitude > .0001f ? toward.normalized :
            Source.flip ? Vector2.right : Vector2.left;
        launch = ReadHand(Source, direction, GroundAt(feet));
        landing = new Vector3(aim.x, aim.y, GroundAt(aim) + DropRadius);
        flightTime = TimeFor(toward.magnitude);
        Vector2 travel = aim - (Vector2)launch;
        if (travel.sqrMagnitude > .0001f) direction = travel.normalized;
    }

    internal static Vector3 ReadHand(Actor actor, Vector2 direction, float floor)
    {
        Vector3 hand = SpatialActorPose.Foot(actor);
        if (actor.getAnimationFrameData() is { } frame)
        {
            hand.x += frame.pos_item.x * actor.current_scale.x;
            hand.z += frame.pos_item.y * actor.current_scale.y;
        }
        else hand = SpatialActorPose.Hand(actor, direction, .13f);
        hand.z = Mathf.Max(DropRadius + .04f, hand.z) + floor;
        return hand;
    }

    internal static float TimeFor(float distance) => Mathf.Lerp(.17f, .28f, Mathf.Clamp01(distance / Range));

    /// <summary>从挂点沿短弧落下。若地面在飞行中降低，滴心在选点正上方继续下落。</summary>
    /// <param name="at">本次施放内的时间。</param>
    private Vector3 CentreAt(float at)
    {
        float progress = (at - ReleaseAt) / flightTime;
        return DropPoint(launch, landing, progress);
    }

    internal static Vector3 DropPoint(Vector3 hand, Vector3 landing, float progress)
    {
        Vector3 centre = Vector3.Lerp(hand, landing, progress);
        centre.z = Mathf.LerpUnclamped(hand.z, landing.z, progress) + 1.70f * progress * (1f - progress);
        return centre;
    }

    /// <summary>在求触点前先采集脚下位置，跳跃和悬空保留自己的高度。</summary>
    private void CaptureFeet()
    {
        (previousFeet, currentFeet) = (currentFeet, previousFeet);
        currentFeet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(aim, Range + Radius + 1f, enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (actor.isInAir()) foot.z = Mathf.Max(1f, foot.z);
            currentFeet[actor.id] = foot;
        }
    }

    /// <summary>按实际落地时点检验圆内的脚点与通路，每个敌人至多给一次普通毒。</summary>
    /// <param name="elapsed">刚采集脚点的实际帧时间。</param>
    private int Splash(float elapsed)
    {
        Vector2 centre = impact.Point;
        float framePart = Mathf.InverseLerp(time, elapsed, impactAt);
        Actor owner = SourceAlive ? Source : null;
        bool touched = false;
        int poisoned = 0;
        foreach (var enemy in currentFeet)
        {
            Vector3 foot = previousFeet.TryGetValue(enemy.Key, out Vector3 previous)
                ? Vector3.Lerp(previous, enemy.Value, framePart) : enemy.Value;
            Vector2 offset = (Vector2)foot - centre;
            if (offset.sqrMagnitude > Radius * Radius || foot.z > GroundReach || !OnSplashSurface(foot)) continue;
            Actor target = Map.units.get(enemy.Key);
            if (!enemies.Matches(target)) continue;

            touched = true;
            Report("毒囊溅及", foot, impactAt, offset.normalized, enemy.Key, kind: EffectEventKind.Contact, height: foot.z);
            float duration = PutPoison(target, owner, sourcePower, order.RuntimeData.ResolveEffectScale());
            if (duration <= 0f) continue;
            poisoned++;
            Report("毒囊中毒", foot, impactAt, offset.normalized, enemy.Key, kind: EffectEventKind.WorldResult,
                strength: duration, height: foot.z);
        }
        if (!touched) Report("毒囊落空", centre, impactAt, direction, kind: EffectEventKind.Marker);
        return poisoned;
    }

    internal static float PutPoison(Actor target, Actor owner, float power, float scale)
    {
        if (target.hasTrait(S_Trait.poison_immune) ||
            CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _)) return 0f;
        var poison = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Poison, PoisonDuration, owner, power);
        if (poison.IsNull || !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out var active) ||
            active != poison) return 0f;
        ref var tick = ref poison.GetComponent<StatusTickState>();
        tick.Timer = 0f;
        tick.Value = PoisonPerSecond * scale;
        tick.Element = ElementComposition.Static.Poison;
        return poison.GetComponent<AliveTimeLimit>().value;
    }

    /// <summary>出手前跟随挂点，飞行中画同一条轨迹，触地或遇阻后在实际接触部位收势。</summary>
    /// <param name="elapsed">画面取样的世界时点。</param>
    private void Draw(float elapsed)
    {
        if (impactAt >= 0f)
        {
            drawing.Spread(elapsed - impactAt);
            grand?.Spread(impact.Point, direction, elapsed - impactAt, impactLook,
                impact.Kind == Surface.Ground, OnSplashSurface);
            return;
        }

        float progress = released ? Mathf.Max(0f, (elapsed - ReleaseAt) / flightTime) : 0f;
        Vector3 centre = released ? CentreAt(elapsed) : launch;
        float rise = landing.z - launch.z + 1.70f * (1f - 2f * progress);
        Vector2 travel = (Vector2)(landing - launch) + Vector2.up * rise;
        Vector2 axis = travel.sqrMagnitude > .0001f && released ? travel.normalized :
            new Vector2(direction.x, .30f + direction.y).normalized;
        if (axis == Vector2.zero) axis = Vector2.right;
        drawing.Airborne(centre, centre.z - GroundAt(centre), axis, progress, Mathf.Clamp01(elapsed / ReleaseAt));
        grand?.Fly(centre, centre.z - GroundAt(centre), axis, direction,
            appearance.At(elapsed, appearance.Seconds), progress);
    }

    /// <summary>中断记录最后的真实位置，共用生命周期负责撤下图层。</summary>
    protected override void OnCancel()
    {
        if (Finished || Map != World.world || drawing == null) return;
        Vector3 point = impactAt >= 0f ? impact.Point : released ? CentreAt(time) : launch;
        Report("毒囊中止", point, time, direction, kind: EffectEventKind.Interrupted, height: point.z - GroundAt(point));
    }
}
