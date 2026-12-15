using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>水弹的出手点、抛物线、飞行接触和落地水伤。</summary>
internal static class WaterOrbV4
{
    /// <summary>地图边界与挡面分别结束飞行；途中经过人物不会伤人。</summary>
    private const SpellEventKind FlightStops = SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.Blocked;

    /// <summary>每一发在离手时固定自己的伤害和敌我资料。</summary>
    private static readonly ConditionalWeakTable<SpellInstance, Launch> launches = new();

    /// <summary>默认聚水后朝一个锁定的地面点抛出一发。</summary>
    internal static SpellRecipe Recipe { get; } = new(new OrbShape())
    {
        Origin = Origin,
        BlastRadius = static _ => WaterOrbCast.Radius,
        Count = 1,
        Windup = WaterOrbCast.GatherTime,
        Duration = WaterOrbCast.FlightTime,
        Trajectory = Fly,
        Contact = new ContactRule(FlightStops, FlightStops, force: WaterOrbCast.Damage),
        ContactEvents =
        [
            new(SpellEventKind.Released, RememberLaunch, SpellRepeat.OncePerPart),
            new(SpellEventKind.Ground, SpellOperations.Bind(CollectSplashContacts, SpellOperations.Touch), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.WaterReached),
        ],
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(SplashDamage, SpellOperations.Damage(WaterOrbCast.Damage, Cultiway.Core.ElementComposition.Static.Water)), SpellRepeat.OncePerTarget, emits: SpellEventKind.Damage)],
    };

    /// <summary>沿用原起点规则的水弹在聚水时跟随人物，保留已经锁定的阵位。</summary>
    /// <param name="world">本次施放所属世界。</param>
    /// <param name="part">仍在蓄势的一发水弹。</param>
    /// <param name="step">以人物此刻的位置为准重新算出的出手资料。</param>
    private static bool TryUpdateLaunch(WorldSpellCast world, SpellInstance part, out CastStep step)
    {
        step = part.Step;
        if (part.Released || part.IsFollowUp || part.Recipe.Origin != (OriginRule)Origin)
            return false;

        Actor caster = world.Caster;
        Vector2 feet = caster.current_position;
        Vector2 offset = (Vector2)step.Aim - feet;
        Vector2 direction = offset.sqrMagnitude > .0001f ? offset.normalized :
            caster.flip ? Vector2.right : Vector2.left;
        Vector2 foot = WaterOrbCast.LaunchFoot(feet, step.Aim);
        Vector3 origin = new(foot.x, foot.y, Mathf.Max(0f, caster.position_height) + WaterOrbCast.ThrowHeight);
        step = new CastStep(origin, step.Aim, direction, step.Start, step.Index,
            step.TargetId, step.Shape, step.IsFollowUp);
        return true;
    }

    /// <summary>按这一发的瞄点在脚边取出手点，离地高度沿用水弹原值。</summary>
    /// <param name="aim">本次施放的来源和瞄准资料。</param>
    /// <param name="slot">这一发实际分到的瞄点。</param>
    private static Vector3 Origin(in CastAim aim, Vector3 slot)
    {
        Vector2 foot = WaterOrbCast.LaunchFoot(aim.Source, slot);
        return new Vector3(foot.x, foot.y, Mathf.Max(0f, aim.Source.z) + WaterOrbCast.ThrowHeight);
    }

    /// <summary>离手后的水团以滴尖着地，空中的碰撞形体在滴尖上方。</summary>
    /// <param name="step">这一发锁定的出手点和实际瞄点。</param>
    /// <param name="age">离手后的世界秒数。</param>
    private static Vector3 Fly(in CastStep step, float age) =>
        WaterOrbCast.TipAt(step.Origin, step.Aim, Mathf.Clamp01(age / WaterOrbCast.FlightTime));

    /// <summary>保存离手当时的敌我和水伤，屏障容量和触地结算都读取同一份值。</summary>
    /// <param name="effect">执行器确认的离手事件。</param>
    private static void RememberLaunch(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        if (world.Local != null) return;
        Actor caster = world.Caster;
        var payload = CombatDamageEffects.PrepareDamage(caster, WaterOrbCast.Damage * world.EffectScale,
            ElementComposition.Static.Water, damageOrigin: world.OriginFor(effect.Part));
        launches.Add(effect.Part, new Launch(caster.id, world.Order.AttackKingdom ?? caster.kingdom,
            effect.Part.Step.TargetId, payload));
    }

    /// <summary>水弹按真实球体和原地图墙面扫掠，其余接触仍由世界统一查询。</summary>
    /// <param name="world">本次施放所属世界。</param>
    /// <param name="part">正在扫掠的一发水弹。</param>
    /// <param name="next">当前步预计到达的位置。</param>
    /// <param name="contacts">交给执行器按先后确认的触点。</param>
    /// <returns>仍需使用通用查询的事件。</returns>
    private static SpellEventKind CollectFlightContacts(WorldSpellCast world, SpellInstance part,
        in SpellFrame next, List<SpellContact> contacts)
    {
        SpellEventKind query = part.Queries;
        const SpellEventKind sweep = SpellEventKind.Obstacle | SpellEventKind.Blocked;
        if ((query & sweep) == 0) return query;
        SpellEventKind remaining = query & ~sweep;
        if (next.Age <= part.Frame.Age || !launches.TryGetValue(part, out Launch launch))
            return remaining & ~SpellEventKind.Blocked;

        float start = part.Frame.Age;
        float duration = next.Age - start;
        Vector3 from = part.Frame.Position;
        float radius = Mathf.Max(part.Volume.Half.x, part.Volume.Half.y);
        Vector3 rise = Vector3.forward * radius;
        Func<Vector2, bool> allows = world.Allows;
        while (start < next.Age)
        {
            float end = Mathf.Min(start + WaterOrbCast.FlightTime * WaterOrbCast.FlightStep, next.Age);
            Vector3 to = end == next.Age ? next.Position : part.PlannedAt(end);
            float first = WaterOrbCast.FirstTileStop(World.world, allows, from, to, radius,
                out bool outside, out Vector3 point);
            SpellEventKind kind = outside ? SpellEventKind.Obstacle : SpellEventKind.Blocked;
            if ((query & kind) == 0) first = float.PositiveInfinity;
            Action confirm = null;
            if ((query & SpellEventKind.Blocked) != 0 &&
                ConstructedAbilityService.FindFlightBarrier(from + rise, to + rise, radius, launch.Kingdom,
                    launch.Source, launch.Damage.Damage, first, out float barrierAt, out Vector3 hit, out confirm))
            {
                first = barrierAt;
                point = hit;
                kind = SpellEventKind.Blocked;
            }

            if (first <= 1f)
            {
                float fraction = (Mathf.Lerp(start, end, first) - part.Frame.Age) / duration;
                contacts.Add(new SpellContact(fraction, new SpellEvent(kind, point), confirm));
                break;
            }
            from = to;
            start = end;
        }
        return remaining;
    }

    /// <summary>只在真实触地时采集一次贴地敌人及浅水触水结果。</summary>
    /// <param name="effect">执行器确认的触地事件。</param>
    private static void CollectSplashContacts(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        if (!launches.TryGetValue(effect.Part, out Launch launch) || !world.Allows(effect.Result.Point)) return;

        Vector2 centre = effect.Result.Point;
        float radius = effect.Result.Ground?.Volume.Half.x ?? WaterOrbCast.Radius;
        foreach (Actor target in CombatTargeting.EnemiesAround(centre, radius, launch.Enemies).Distinct())
        {
            Vector2 foot = target.current_position;
            float height = target.position_height;
            if (height <= WaterOrbCast.GroundReach && !target.isInAir() && world.Allows(foot) &&
                (effect.Result.Ground is not { } area || WorldSpellEffects.IncludesGround(area, foot)))
                effect.Emit(new SpellEvent(SpellEventKind.Actor, new Vector3(foot.x, foot.y, height), target.id,
                    ground: effect.Result.Ground));
        }
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.y));
        if (WaterOrbCast.ReachesShallowWater(tile))
            effect.Emit(new SpellEvent(SpellEventKind.WaterReached, effect.Result.Point));
    }

    /// <summary>对真实溅到的敌人提交水伤，等标准结算确认扣血。</summary>
    /// <param name="effect">落地时采集的单个敌人触点。</param>
    private static void SplashDamage(SpellEffectContext effect)
    {
        if (!launches.TryGetValue(effect.Part, out Launch launch)) return;
        SpellEvent contact = effect.Result;
        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(launch.Damage, contact.Target,
            contact.Point, 1f, result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost, ground: contact.Ground)
                : default)));
    }

    /// <summary>冻结一发水弹离手时的来源和伤害。</summary>
    /// <param name="source">施术者编号。</param>
    /// <param name="kingdom">本次施放判敌时使用的阵营。</param>
    /// <param name="named">正式指定的对象编号。</param>
    /// <param name="damage">走标准战斗系统的水伤资料。</param>
    private sealed class Launch(long source, Kingdom kingdom, long named, GetHitEvent damage)
    {
        /// <summary>供屏障查询识别水弹从谁手上飞出。</summary>
        internal long Source { get; } = source;

        /// <summary>飞行与落地共同使用的敌我资料。</summary>
        internal Kingdom Kingdom { get; } = kingdom;

        /// <summary>落地时用当时的敌意和离手资料筛选。</summary>
        internal CombatTargeting.CastEnemies Enemies { get; } = new(source, kingdom, named);

        /// <summary>离手时记录的水伤也决定撞屏障时消耗的容量。</summary>
        internal GetHitEvent Damage { get; } = damage;
    }

    /// <summary>滴尖位置、空中球体和原来的聚水、投影与水花画法。</summary>
    private sealed class OrbShape : SpellShape, IWorldSpellContacts, IWorldSpellLaunch, IWorldSpellDirectionalFollow
    {
        /// <summary>水弹查询原版墙面和旧屏障，返回公用执行器还需查询的触点类型。</summary>
        /// <param name="cast">本次施放所属世界。</param>
        /// <param name="part">正在飞行的这一发。</param>
        /// <param name="next">本步预计到达的位置。</param>
        /// <param name="contacts">交给执行器确认的触点。</param>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts) => CollectFlightContacts(cast, part, next, contacts);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (TryUpdateLaunch(cast, part, out CastStep step)) part.MoveOrigin(step.Origin, step.Forward);
        }

        /// <summary>从水团滴尖和当前尺寸求实际碰撞球体。</summary>
        /// <param name="frame">这一发的当前位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = frame.Size * WaterOrbCast.BodyRadius;
            return new(frame.Position + Vector3.forward * half.z, half, frame.Forward, true);
        }

        /// <summary>聚水时显示正式瞄点和出手位置。</summary>
        /// <param name="frame">本发蓄势的画面资料。</param>
        /// <param name="brush">世界画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(frame, world).Airborne(frame.Position, frame.Position.z, frame.Forward, frame.Progress, 0f, frame.Age);
        }

        /// <summary>按执行器给出的位置和飞行进度画空中的水弹。</summary>
        /// <param name="frame">本发飞行的画面资料。</param>
        /// <param name="brush">世界画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(frame, world).Airborne(frame.Position, frame.Position.z, frame.Forward, 1f,
                    Mathf.Clamp(frame.Progress, 0f, .9999f), frame.Age + WaterOrbCast.GatherTime);
        }

        /// <summary>触地画水花，受墙或屏障阻挡时在真实触点画碎滴。</summary>
        /// <param name="frame">这一发在事件发生时的画面资料。</param>
        /// <param name="result">执行器确认的事件。</param>
        /// <param name="brush">世界画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            Vector2 direction = frame.Forward;
            Vector3 point = result.Point;
            switch (result.Kind)
            {
                case SpellEventKind.Released:
                    Art(frame, world).RememberLaunch(frame.Position);
                    break;
                case SpellEventKind.Ground:
                    WaterOrbDrawing splash = Art(frame, world);
                    splash.PlaceSplash(point, result.Ground);
                    float elapsed = frame.Age + WaterOrbCast.GatherTime;
                    world.KeepArt(frame.Seed, WaterOrbCast.SplashTime,
                        age => splash.Landed(age, direction, elapsed + age));
                    break;
                case SpellEventKind.Blocked:
                    WaterOrbDrawing broken = Art(frame, world);
                    world.KeepArt(frame.Seed, WaterOrbCast.BlockedTail,
                        age => broken.Blocked(point, direction, age / WaterOrbCast.BlockedTail));
                    break;
            }
        }

        /// <summary>每一发在蓄势、飞行与退场使用同一份原画层。</summary>
        /// <param name="frame">这一发的正式阵位和瞄点。</param>
        /// <param name="world">持有该次施放画层的世界画笔。</param>
        private static WaterOrbDrawing Art(in SpellFrame frame, WorldSpellBrush world)
        {
            Vector2 aim = frame.Aim;
            int seed = frame.Seed;
            return world.UseArt(seed, root => new WaterOrbDrawing(root, aim,
                unchecked((int)world.Cast.Id + seed), world.Cast.Allows, WaterOrbCast.Radius, default, default));
        }
    }
}
