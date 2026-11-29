using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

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

    /// <summary>触地以后的推移和水花寿命，按世界秒数计。</summary>
    private const float SlideTime = .16f, SplashTime = .42f;

    /// <summary>无抗力时的推距上限，以及挡点前留出的间隔。</summary>
    private const float PushDistance = .82f, StopGap = .02f;

    /// <summary>一经起势就固定的地面落点、水平来向和敌我关系。</summary>
    private Vector2 aim, forward;
    private CombatTargeting.CastEnemies enemies;
    private WaterPressDrawing drawing;

    /// <summary>独立的巨相画法。普通水楔沿用原画层。</summary>
    private WaterPressGrandDrawing grand;

    /// <summary>预告和实际选敌共用的脚点半径。</summary>
    private float LandingRadius => Radius * radiusScale;

    /// <summary>触地时记下的同一人物、实际脚点和未截短的推距。</summary>
    private Actor pushed;
    private ActorData pushedData;
    private Vector2 pushStart;
    private float requestedPush;
    private bool clipped;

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
        target.WorldScope?.IsValid() != false && AllowsGround(World.world, point, target);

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
            if (order.WorldScope?.IsValid() == false || !AllowsGround(Map, aim, order))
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

        Actor chosen = null;
        float nearest = float.PositiveInfinity;
        float push = 0f;
        foreach (Actor actor in CombatTargeting.EnemiesAround(aim, LandingRadius, enemies))
        {
            if (selectedId != 0 && actor.id != selectedId || targets?.CanAffect(actor.id) == false) continue;
            Vector2 foot = SpatialActorPose.Foot(actor);
            float distance = (foot - aim).sqrMagnitude;
            if (distance > nearest || distance == nearest && actor.id >= chosen.id || !CanTouch(actor, foot)) continue;
            float candidatePush = PushDistance * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(Source));
            if (candidatePush < StopGap) continue;
            chosen = actor;
            pushStart = foot;
            nearest = distance;
            push = candidatePush;
        }

        if (chosen == null)
        {
            Report("压浪空拍", aim, time, forward, kind: EffectEventKind.WorldResult, strength: 0f);
            if (selectedId != 0)
                Report("压浪锁点落空", aim, time, forward, selectedId, kind: EffectEventKind.WorldResult, strength: 0f);
            return;
        }

        Report("压浪触脚", pushStart, time, forward, chosen.id, kind: EffectEventKind.Contact);
        float open = OpenDistance(chosen, push);
        if (open < StopGap)
        {
            Report("压浪止步", pushStart, time, forward, chosen.id, kind: EffectEventKind.Clash, strength: 0f);
            return;
        }

        pushed = chosen;
        pushedData = chosen.data;
        requestedPush = push;
        clipped = open < push;
        ConstructedActorImpulse.BeginDirected(chosen, forward * (open / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        targets?.Mark(chosen.id);
    }

    /// <summary>只碰到站稳且从水楔落点能够抵达的敌人。</summary>
    /// <param name="actor">半径内的敌人。</param>
    /// <param name="foot">触地这一拍读到的实际脚点。</param>
    private bool CanTouch(Actor actor, Vector2 foot) =>
        WindStepCast.CanStartGroundStep(actor) && actor.move_jump_offset.y == 0f &&
        actor.asset.can_be_moved_by_powers && !ConstructedActorImpulse.Owns(actor) &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance) && AllowsGround(Map, foot, order) &&
        GroundPath(actor, aim, foot);

    /// <summary>遇到墙时截短预定推距，共用受力仍会检查实际推进时的阻挡。</summary>
    /// <param name="actor">将被推动的人物。</param>
    /// <param name="distance">按人物抗力缩放的预定推距。</param>
    private float OpenDistance(Actor actor, float distance)
    {
        if (GroundPath(actor, pushStart, pushStart + forward * distance)) return distance;
        float open = 0f, closed = distance;
        for (int check = 0; check < 8; check++)
        {
            float middle = (open + closed) * .5f;
            if (GroundPath(actor, pushStart, pushStart + forward * middle)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    /// <summary>用已有路面与真实屏障判定，检查接触线和推移线。</summary>
    /// <param name="actor">用于判定体型和敌我的人物。</param>
    /// <param name="from">地面线段起点。</param>
    /// <param name="to">地面线段终点。</param>
    private bool GroundPath(Actor actor, Vector2 from, Vector2 to) =>
        WindStepCast.GroundStepPathIsOpen(actor, Map, from, to, order.WorldScope, AbilityId);

    /// <summary>读取共用受力实际留下的脚点。别的动作接手或人物失效时结束观察。</summary>
    /// <param name="age">实际触地后经过的世界秒数。</param>
    private void ReadPush(float age)
    {
        bool alive = pushed.data == pushedData && !pushed.isRekt() && pushed.isAlive();
        if (alive && ConstructedActorImpulse.Owns(pushed) && age < SplashTime) return;

        Vector3 foot = alive ? SpatialActorPose.Foot(pushed) : (Vector3)pushStart;
        Vector2 offset = (Vector2)foot - pushStart;
        float moved = Vector2.Dot(offset, forward);
        long actorId = pushedData.id;
        if (!alive || pushed.under_forces || foot.z > 0f ||
            offset.sqrMagnitude > (requestedPush + StopGap) * (requestedPush + StopGap))
            Report("压浪推移中断", foot, time, forward, actorId, kind: EffectEventKind.Interrupted, height: foot.z);
        else
        {
            if (moved >= StopGap)
            {
                Report("压浪推进", foot, time, forward, actorId, kind: EffectEventKind.WorldResult, strength: moved);
                if (!clipped && moved >= requestedPush - StopGap && !ConstructedActorImpulse.Owns(pushed))
                {
                    ReportResult(SpellResultKind.Arrived, foot, forward, actorId, moved, height: foot.z);
                    Report("压浪推抵", foot, time, forward, actorId, kind: EffectEventKind.WorldResult, strength: moved);
                    grand?.MarkArrival(foot);
                }
            }
            if (clipped || moved < requestedPush - StopGap)
                Report("压浪止步", foot, time, forward, actorId, kind: EffectEventKind.Clash, strength: Mathf.Max(0f, moved));
        }
        pushed = null;
    }

    /// <summary>用实际地块检查可站立的实地和本次许可。</summary>
    /// <param name="map">本次施放所属地图。</param>
    /// <param name="point">点选或人物脚下的坐标。</param>
    /// <param name="target">正式点选及本次地块许可。</param>
    private static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
            tile.building?.isAlive() != true && !tile.isOnFire() && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>触地前被取消时只留下中断记录，水楔和地影一同收回。</summary>
    protected override void OnCancel()
    {
        if (landedAt < 0f && Map == World.world)
            Report("压浪中断", aim, time, forward, kind: EffectEventKind.Interrupted);
    }
}
