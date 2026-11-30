using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaterPressEffects;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处垂直压下一块水，只在触地时沿施术来向推一名近处敌人。</summary>
/// <param name="order">正式入口传来的点选和地块许可。</param>
/// <param name="radiusScale">该阵位选择敌人的地面半径倍率。</param>
/// <param name="appearance">水楔巨相外观和生长时间。</param>
/// <param name="targets">阵位共用的已推过人物名单。</param>
/// <param name="selectedId">寻敌词条为本阵位锁定的人物编号，普通点选为零。</param>
internal sealed class WaterPressCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null, long selectedId = 0) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterPress", "element_root/water",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#79d9eb")
        {
            Release = LandAt, Effect = LandAt, GroundContact = true, Scale = true, Once = true,
            VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Arrived],
            Create = (_, target, part, look, sharedTargets) =>
                new WaterPressCast(target, part.Slot.Scale, look, sharedTargets, part.Selected),
        },
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.water_press";

    /// <summary>灵力费用、点选距离和判定脚点的半径，距离按地格计。</summary>
    internal const float Cost = 5f, Range = 3.8f, Radius = .62f;

    /// <summary>从施放开始到水面成形、压到地面的世界秒数。</summary>
    internal const float GatherAt = .12f, LandAt = .44f;

    /// <summary>一经起势就固定的地面落点、水平来向和敌我关系。</summary>
    private Vector2 aim, forward;
    private CombatTargeting.CastEnemies enemies;
    private WaterPressDrawing drawing;

    /// <summary>独立的巨相画法。普通水楔沿用原画层。</summary>
    private WaterPressGrandDrawing grand;

    /// <summary>预告和实际选敌共用的脚点半径。</summary>
    private float LandingRadius => Radius * radiusScale;

    /// <summary>共用受力提交后，用来读取实际停点。</summary>
    private Push pushed;

    /// <summary>当前经过时间和真实触地时点。</summary>
    private float time, landedAt = -1f;

    /// <summary>已经触地的水花和共用受力可以自行收尾。</summary>
    protected override bool SurvivesSource => landedAt >= 0f;

    /// <summary>支付前检查是不是近处的实地，也允许点选无人空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选坐标及本次地块许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>用正式入口实际交付的坐标建立这次施放。</summary>
    /// <param name="input">实际施术者和瞄准点。</param>
    /// <param name="target">点选及本次地块许可。</param>
    internal static WaterPressCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new WaterPressCast(target) : null;

    /// <summary>检查来源、距离和这块地能不能承接水楔。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">将要落下水楔的地图坐标。</param>
    /// <param name="target">点选及本次地块许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(World.world, point, target.WorldScope, AbilityId);

    /// <summary>先在点选处放下影子，并记住从来源到落点的水平来向。</summary>
    /// <param name="input">正式施放时实际取到的来源、位置和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = (aim - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        if (appearance.Target > 1f)
        {
            grand = Own(new WaterPressGrandDrawing(Root, aim, forward, (int)Id, LandingRadius, appearance));
            grand.Fall(0f);
        }
        else
        {
            drawing = Own(new WaterPressDrawing(Root, aim, forward, (int)Id, LandingRadius));
            drawing.Fall(0f);
        }
        Report("压浪地影", aim, 0f, forward, kind: EffectEventKind.Preparing, strength: LandingRadius);
    }

    /// <summary>先推进垂落，触地时检查一次目标，之后只读停点和播放水花。</summary>
    /// <param name="elapsed">施放后已经经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (landedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !AllowsGround(Map, aim, order.WorldScope, AbilityId))
            {
                Cancel();
                return;
            }
            if (time < LandAt)
            {
                drawing?.Fall(time);
                grand?.Fall(time);
                return;
            }

            Land();
        }

        float age = time - landedAt;
        if (pushed != null) ReadPush(age);
        if (age < SplashTime)
        {
            drawing?.Splash(age, SplashTime);
            grand?.Splash(age, SplashTime);
        }
        else
        {
            Report("压浪散尽", aim, time, forward, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>落地时重查脚点和推移资格。点选取最近敌人，寻敌阵位只作用于已锁定的人。</summary>
    private void Land()
    {
        landedAt = time;
        ReportResult(SpellResultKind.GroundContact, aim, forward);
        Report("压浪落地", aim, time, forward, kind: EffectEventKind.Released, strength: LandingRadius);

        Actor chosen = FindTarget(Map, aim, LandingRadius, enemies, order.WorldScope, AbilityId, selectedId,
            actor => targets?.CanAffect(actor.id) != false && CanPush(actor) && Distance(actor, Source) >= StopGap,
            out Vector3 pushStart);
        if (chosen == null)
        {
            Report("压浪空拍", aim, time, forward, kind: EffectEventKind.WorldResult, strength: 0f);
            if (selectedId != 0)
                Report("压浪锁点落空", aim, time, forward, selectedId, kind: EffectEventKind.WorldResult, strength: 0f);
            return;
        }

        Report("压浪触脚", pushStart, time, forward, chosen.id, kind: EffectEventKind.Contact);
        pushed = BeginPush(chosen, Map, pushStart, forward, Distance(chosen, Source), order.WorldScope, AbilityId);
        if (pushed == null)
        {
            Report("压浪止步", pushStart, time, forward, chosen.id, kind: EffectEventKind.Clash, strength: 0f);
            return;
        }

        targets?.Mark(chosen.id);
    }

    /// <summary>读取共用受力实际留下的脚点。别的动作接手或人物失效时结束观察。</summary>
    /// <param name="age">实际触地后经过的世界秒数。</param>
    private void ReadPush(float age)
    {
        if (!pushed.TryRead(age, out PushResult result)) return;
        Vector3 foot = result.Foot;
        if (result.Interrupted)
            Report("压浪推移中断", foot, time, forward, result.Target, kind: EffectEventKind.Interrupted, height: foot.z);
        else
        {
            if (result.Moved >= StopGap)
            {
                Report("压浪推进", foot, time, forward, result.Target, kind: EffectEventKind.WorldResult, strength: result.Moved);
                if (result.Arrived)
                {
                    ReportResult(SpellResultKind.Arrived, foot, forward, result.Target, result.Moved, height: foot.z);
                    Report("压浪推抵", foot, time, forward, result.Target, kind: EffectEventKind.WorldResult, strength: result.Moved);
                    grand?.MarkArrival(foot);
                }
            }
            if (result.Stopped)
                Report("压浪止步", foot, time, forward, result.Target, kind: EffectEventKind.Clash, strength: Mathf.Max(0f, result.Moved));
        }
        pushed = null;
    }

    /// <summary>触地前被取消时只留下中断记录，水楔和地影一同收回。</summary>
    protected override void OnCancel()
    {
        if (landedAt < 0f && Map == World.world)
            Report("压浪中断", aim, time, forward, kind: EffectEventKind.Interrupted);
    }
}
