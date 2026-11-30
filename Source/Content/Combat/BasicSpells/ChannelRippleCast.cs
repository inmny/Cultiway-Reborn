using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版浅水送出一次水脉，在最先触到的敌人脚边收束。</summary>
/// <param name="order">正式入口提供的选点和任务许可。</param>
/// <param name="appearance">巨相潮翼和卷脊的外观规模与增长时间。</param>
internal sealed class ChannelRippleCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChannelRipple", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#73cadf")
        {
            Power = true,
            Release = 0f,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.WaterReached, SpellResultKind.Damage],
            Create = (input, target, _, look, _) =>
                CanAim(input.Source, target) ? new ChannelRippleCast(target, look) : null,
        },
    };

    /// <summary>基础法术编号、灵力费用、直行格数和减伤前的水伤。</summary>
    internal const string AbilityId = "basic.channel_ripple";
    internal const float Cost = 4f, Range = 4f, BaseDamage = 16f;

    /// <summary>水脉每世界秒走过的格数及散沫时长。</summary>
    internal const float Speed = 8f, Fade = .34f;

    /// <summary>本次实际水路、画层、敌我范围以及正常伤害资料。</summary>
    private ChannelRipplePath path;
    private ChannelRippleDrawing drawing;
    private ChannelRippleGrandDrawing grand;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>相邻两拍的低脚点，用于检查人物和水脉之间的连续接触。</summary>
    private Dictionary<long, Vector3> priorFeet = new(), currentFeet = new();

    /// <summary>出手时钟、已推进的距离，以及实际收束的位置和时点。</summary>
    private double started;
    private float advancedAt, distance, stoppedAt = -1f;
    private Vector2 stop;
    private long hitTarget;
    private bool brokeAtEdge, waitingForDamage, cancelled;

    /// <summary>支付前验证低脚点确实在浅水里，选点在地图内并给出明确方向，允许向岸边出手。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">用于定向的选点与地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            WetFoot(source).z > ChannelRipplePath.FootHeight ||
            target.Object != null || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 aim = target.Position;
        float lengthSquared = (aim - source.current_position).sqrMagnitude;
        if (!(lengthSquared > .000001f && lengthSquared <= Range * Range)) return false;
        WorldTile aimTile = ChannelRipplePath.TileAt(map, aim);
        return aimTile != null && target.WorldScope?.Allows(AbilityId, aimTile) != false &&
            ChannelRipplePath.Boundary(ChannelRipplePath.TileAt(map, source.current_position), target.WorldScope) ==
            ChannelRipplePath.Edge.None;
    }

    /// <summary>正式基础法术登记的创建入口，也核对需要在支付前判断的条件。</summary>
    /// <param name="input">正式入口交付的施术者、方向和攻击阵营。</param>
    /// <param name="target">正式选点资料。</param>
    internal static ChannelRippleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new ChannelRippleCast(target) : null;

    /// <summary>已经送出去的水脉沿自己的水路收束。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>冻结真实出水脚点和朝向，在原版人物背后铺水面画层。</summary>
    /// <param name="input">本次受理交付的施术者和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 origin = Source.current_position;
        Vector2 direction = ((Vector2)order.Position - origin).normalized;
        path = new ChannelRipplePath(Map, order.WorldScope, origin, direction);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        started = Map.getCurWorldTime();
        drawing = Own(new ChannelRippleDrawing(Root, path, unchecked((int)Id)));
        if (appearance.Target > 1f)
            grand = Own(new ChannelRippleGrandDrawing(Root, path, appearance));
        CaptureFeet(priorFeet);
        Report("水脉出手", origin, 0f, direction, kind: EffectEventKind.Released);
        drawing.Draw(0f, 0f, -1f, origin, false, false);
    }

    /// <summary>先截出确实走得通的一段，再比对其内的首次足点接触，最后按实际触点散沫。</summary>
    /// <param name="elapsed">自出手以来的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= advancedAt && stoppedAt < 0f) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }
            Propagate(elapsed);
        }

        float after = stoppedAt < 0f ? -1f : elapsed - stoppedAt;
        if (after >= (grand == null ? Fade : ChannelRippleGrandDrawing.Fade) && !waitingForDamage)
        {
            Report("水脉散尽", stop, elapsed, path.Direction, kind: EffectEventKind.Completed, strength: distance);
            Complete();
            return;
        }
        drawing.Draw(distance, elapsed, after, stop, brokeAtEdge, hitTarget != 0);
        grand?.Draw(distance, elapsed, after, stop, brokeAtEdge || hitTarget != 0);
    }

    /// <summary>沿同一方向推进，地块边界优先于同一时点的脚点。</summary>
    /// <param name="elapsed">当前世界经过时间。</param>
    private void Propagate(float elapsed)
    {
        float travel = (elapsed - advancedAt) * Speed;
        float end = Mathf.Min(Range, distance + travel);
        ChannelRipplePath.Edge edge = path.FirstEdge(path.At(distance), path.At(end), out float edgeFraction);
        float last = Mathf.Min(1f, (end - distance) / travel) * edgeFraction;
        CaptureFeet(currentFeet);
        Vector2 contact = default;
        foreach (var foot in currentFeet)
        {
            Vector3 previous = priorFeet.TryGetValue(foot.Key, out Vector3 prior) ? prior : foot.Value;
            if (!path.TryTouch(previous, foot.Value, distance, travel, last, out float fraction) ||
                fraction == last && (hitTarget == 0 ? edge != ChannelRipplePath.Edge.None : foot.Key >= hitTarget))
                continue;
            hitTarget = foot.Key;
            last = fraction;
            contact = Vector3.Lerp(previous, foot.Value, fraction);
        }

        float at = Mathf.Lerp(advancedAt, elapsed, last);
        distance = hitTarget == 0 ? Mathf.Lerp(distance, end, edgeFraction) : Mathf.Min(Range, distance + travel * last);
        (priorFeet, currentFeet) = (currentFeet, priorFeet);
        advancedAt = elapsed;
        if (hitTarget != 0)
        {
            stoppedAt = at;
            stop = contact;
            Report("水脉触足", stop, at, path.Direction, hitTarget, kind: EffectEventKind.Contact);
            waitingForDamage = CombatDamageEffects.QueueContact(damage, hitTarget, stop, 1f, Resolve);
            if (!waitingForDamage) Resolve(default);
            return;
        }
        if (edge == ChannelRipplePath.Edge.None && end < Range) return;

        stoppedAt = at;
        stop = path.At(distance);
        brokeAtEdge = edge != ChannelRipplePath.Edge.None;
        string phase = edge switch
        {
            ChannelRipplePath.Edge.Bank => "水脉触岸",
            ChannelRipplePath.Edge.DeepWater => "水脉离开浅水",
            ChannelRipplePath.Edge.Map => "水脉触地图边界",
            ChannelRipplePath.Edge.Scope => "水脉触许可边界",
            _ => "水脉到达最远"
        };
        Report(phase, stop, at, path.Direction, kind: EffectEventKind.WorldResult, strength: distance);
        if (edge == ChannelRipplePath.Edge.Bank && distance > 0f)
        {
            Vector2 approach = path.At(Mathf.Max(0f, distance - .01f));
            if (ChannelRipplePath.Boundary(ChannelRipplePath.TileAt(Map, approach), order.WorldScope) ==
                ChannelRipplePath.Edge.None)
                ReportResult(SpellResultKind.WaterReached, approach, path.Direction, amount: distance);
        }
    }

    /// <summary>采集附近当前可攻击人物的脚点，船只和飞行人物没有可碰的水面低脚点。</summary>
    /// <param name="feet">保存本拍脚点的容器。</param>
    private void CaptureFeet(Dictionary<long, Vector3> feet)
    {
        feet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(path.Origin, Range + 1f, enemies))
            if (HasFeet(actor)) feet[actor.id] = WetFoot(actor);
    }

    /// <summary>取得实际平面脚点，并计入原版跳跃或离地高度。</summary>
    /// <param name="actor">实际人物。</param>
    internal static Vector3 WetFoot(Actor actor)
    {
        Vector3 point = SpatialActorPose.Foot(actor);
        point.z = Mathf.Max(0f, point.z) + Mathf.Max(0f, actor.move_jump_offset.y);
        return point;
    }

    /// <summary>排除没有可接触脚点的载具、乘员和离水飞行者。</summary>
    /// <param name="actor">本次要核对脚点的原版人物。</param>
    internal static bool HasFeet(Actor actor) =>
        !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir();

    /// <summary>按正式受击回执记录实际扣血或护盾吸收。</summary>
    /// <param name="settlement">正常伤害流程交回的实际结算。</param>
    private void Resolve(DamageSettlement settlement)
    {
        if (cancelled || Map != World.world) return;
        waitingForDamage = false;
        float at = (float)(Map.getCurWorldTime() - started);
        if (settlement.HealthLost > 0)
        {
            Report("水脉受伤", stop, at, path.Direction, hitTarget, settlement.HealthLost,
                settlement.ShieldAbsorbed, EffectEventKind.Damage);
            ReportResult(SpellResultKind.Damage, stop, path.Direction, hitTarget, settlement.HealthLost);
        }
        else if (settlement.ShieldAbsorbed > 0f)
            Report("水脉护盾吸收", stop, at, path.Direction, hitTarget, shield: settlement.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: settlement.ShieldAbsorbed);
        else
            Report(settlement.SettledCount > 0 ? "水脉触而未伤" : "水脉未结算", stop, at, path.Direction,
                hitTarget, kind: EffectEventKind.WorldResult);
    }

    /// <summary>中断时保留已知的实际位置，由共用宿主收回画层。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("水脉中断", stoppedAt < 0f ? path.At(distance) : stop, (float)(Map.getCurWorldTime() - started),
                path.Direction, kind: EffectEventKind.Interrupted);
    }
}
