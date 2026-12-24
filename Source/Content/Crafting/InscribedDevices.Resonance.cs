using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Crafting;

/// <summary>一次已确认的地面作用或传导。持续作用每拍按当前位置重取对象。</summary>
internal sealed class ArrayEcho(string material, Vector2 from, Vector2 point, float radius, double now,
    float duration, float power = 0, bool burst = false)
{
    /// <summary>材质和真实作用范围，线形作用由起点和终点确定。</summary>
    internal readonly string Material = material;
    internal readonly Vector2 From = from, Point = point;
    internal readonly float Radius = radius, Power = power;
    internal readonly bool Burst = burst;
    /// <summary>时间按本场的世界秒记录。</summary>
    internal readonly double Begin = now, End = now + duration;
    internal double Next = now + .5;
}

internal static partial class InscribedDevices
{
    /// <summary>蓄势时先锁主目标，再选射程内的不同敌人。后续每发仍按原术复核。</summary>
    private static void LockTargets(ref InscribedDevice d, Actor owner, Actor first, float rangeSquared)
    {
        var field = d.Field;
        var device = d;
        d.Locks = CombatTargeting.EnemiesAround(field.Points[0], field.Extent + 1,
                new CombatTargeting.CastEnemies(owner.id, owner.kingdom))
            .Where(a => a != first && InDomain(device, a.current_position) && !ModClass.I.SubWorldManager.IsAway(a) &&
                field.Ring.Any(i => (field.Points[i] - a.current_position).sqrMagnitude < rangeSquared))
            .OrderBy(a => (a.current_position - first.current_position).sqrMagnitude)
            .Select(a => a.id).Prepend(first.id).Distinct().Take(d.Pattern.Targets).ToArray();
    }

    /// <summary>只处理同一阵器同一批中的连续命中。受阻、错序或超时要重新开始。</summary>
    private static void Respond(Entity item, InscribedDevice shot, int outlet, SpellEvent result, Vector2 direction)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice d) || d.Owner != shot.Owner ||
            d.Revision != shot.Revision || d.Field != shot.Field || d.Deployment != shot.Deployment ||
            !Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        Actor owner = World.world.units.get(d.Owner);
        if (owner == null || owner.isRekt() || !Usable(owner.GetExtend(), item)) return;
        RefreshNetwork(ref d);
        Vector2 at = result.RecipientFoot ?? (Vector2)result.Point;
        if (d.Field.Sources == 0 || !InDomain(d, at)) return;
        var plan = d.Pattern;
        int beat = plan.Spells == null ? plan.Waves - Mathf.Max(1, shot.Remaining) + 1 : outlet;
        double now = SimulationTime.Now;
        if (beat != d.NextBeat || now > d.Expires) d.Momentum = 0;
        if (beat == 1 || d.Momentum > 0) d.Momentum++;
        d.Expires = now + 4;
        d.NextBeat = beat + 1;
        d.Reactions++;
        string material = d.Colors?[outlet - 1] ?? d.Material;
        float power = Mathf.Clamp(result.Amount, 8, 48) * d.Conductor(outlet).Conduction;
        var field = d.Field;
        var echoes = field.Echoes;
        // 只用已支付的命中带动下一环，额外作用不能再给本阵累积命中。
        float radius = 2.5f + .45f * d.Momentum;
        if (material == Ink.Lightning)
        {
            var last = at;
            long previous = result.Target;
            for (int n = 0; n < 2; n++)
            {
                var other = Nearby(owner, d, last, 8).Where(a => a.id != result.Target && a.id != previous)
                    .OrderBy(a => (a.current_position - last).sqrMagnitude).FirstOrDefault();
                if (other == null) break;
                echoes.Add(new ArrayEcho(material, last, other.current_position, 0, now, .46f));
                CombatDamageEffects.DealReactionDamage(owner, other, power * (.55f - n * .15f), ElementComposition.Static.Lightning);
                last = other.current_position;
                previous = other.id;
            }
        }
        else
        {
            // 已成的藤区留下燃料。引燃后原藤区退场，火区独立逐拍检查敌人。
            if (material == Ink.Fire)
                for (int i = echoes.Count - 1; i >= 0; i--)
                {
                    var growth = echoes[i];
                    if (growth.Material != Ink.Wood || growth.End <= now || d.Momentum < 2) continue;
                    echoes.RemoveAt(i);
                    Ignite(owner, d, growth.Point, growth.Radius, now, power);
                }
            if (material == Ink.Fire) Ignite(owner, d, at, radius, now, power);
            else
            {
                float life = material == Ink.Wood ? 3.6f : material == Ink.Earth ? 2.4f : 1.35f;
                bool line = material == Ink.Metal;
                Vector2 tip = line ? at + direction.normalized * radius : at;
                var echo = new ArrayEcho(material, at, tip, line ? .9f : radius, now, life, power);
                echoes.Add(echo);
                ApplyEcho(owner, d, echo);
            }
        }
        // 满势只在最后一次真实命中处结算一次。小范围集中，大范围分摊威力。
        bool burst = d.Momentum >= plan.Steps;
        if (burst)
        {
            d.Momentum = d.NextBeat = 0;
            d.Bursts++;
            float reach = plan.BurstRadius;
            float hit = power * plan.Steps * Mathf.Clamp(3f / reach, .45f, 1);
            var element = plan.Spells == null ? material : null;
            var composition = element == Ink.Lightning ? ElementComposition.Static.Lightning :
                new ElementComposition(1, 1, 1, 1, 1, normalize: true);
            echoes.Add(new ArrayEcho(element ?? Ink.Chaos, at, at, reach, now, 1.24f, burst: true));
            foreach (var unit in Nearby(owner, d, at, reach))
                CombatDamageEffects.DealReactionDamage(owner, unit, hit, composition);
        }
        item.Set(d);
        // 与普通范围术共用地表材质与断面。画面只读此次已确认的合击，不能改变结算。
        if (burst && SpatialVisualEffects.IsRelevant(at, plan.BurstRadius))
            GroundImpactDrawing.Play(new SpellEvent(SpellEventKind.Ground, at, direction: direction),
                Vector2.one * plan.BurstRadius, GroundImpactMarks.Wave | GroundImpactMarks.Fractures |
                GroundImpactMarks.Debris | GroundImpactMarks.Dust | GroundImpactMarks.Sparks, d.Released,
                point => InDomain(d, point));
    }

    /// <summary>每片余焰使用与初次触发相同的接触规则。</summary>
    private static void Ignite(Actor owner, InscribedDevice d, Vector2 point, float radius, double now, float power)
    {
        var echo = new ArrayEcho(Ink.Fire, point, point, radius, now, 2.5f, power);
        d.Field.Echoes.Add(echo);
        ApplyEcho(owner, d, echo);
    }

    /// <summary>去掉墙后、阵外、其他世界的人物。结算前固定名单，避免连锁反应改变枚举。</summary>
    private static Actor[] Nearby(Actor owner, InscribedDevice d, Vector2 point, float radius) =>
        CombatTargeting.EnemiesAround(point, radius, new CombatTargeting.CastEnemies(owner.id, owner.kingdom))
            .Where(a => !ModClass.I.SubWorldManager.IsAway(a) && InDomain(d, a.current_position) &&
                GroundCoverageV4.Clear(null, point, a.current_position)).ToArray();

    /// <summary>按原术材质响应，本次接触不读取阵图名称。</summary>
    private static void ApplyEcho(Actor owner, InscribedDevice d, ArrayEcho echo)
    {
        Vector2 axis = echo.Point - echo.From;
        if (echo.Material == Ink.Water && WorldInfluence.Allows(WorldImpact.Wet))
        {
            int side = Mathf.CeilToInt(echo.Radius);
            for (int x = -side; x <= side; x++)
            for (int y = -side; y <= side; y++)
            {
                if (x*x + y*y > echo.Radius * echo.Radius) continue;
                var p = echo.Point + new Vector2(x, y);
                var tile = GroundCoverageV4.At(p);
                if (GroundCoverageV4.OpenGround(tile) && InDomain(d, p) && GroundCoverageV4.Clear(null, echo.Point, p))
                    WetSurface.Mark(World.world, tile);
            }
        }
        foreach (var unit in Nearby(owner, d, echo.From, echo.Radius + axis.magnitude))
        {
            switch (echo.Material)
            {
                case Ink.Metal:
                    Vector2 delta = unit.current_position - echo.From;
                    float along = Mathf.Clamp01(Vector2.Dot(delta, axis) / Mathf.Max(.01f, axis.sqrMagnitude));
                    if ((delta - along * axis).magnitude > echo.Radius) continue;
                    CombatStatusEffects.TryApplyStatus(unit, StatusEffects.ArmorBreak, 5, owner);
                    CombatDamageEffects.DealReactionDamage(owner, unit, echo.Power * .55f, ElementComposition.Static.Iron);
                    break;
                case Ink.Water:
                    CombatStatusEffects.TryApplyStatus(unit, StatusEffects.Slow, 3, owner);
                    break;
                case Ink.Wood:
                    CombatStatusEffects.TryApplyStatus(unit, StatusEffects.Bound,
                        WetSurface.Contains(World.world, unit.current_tile) ? 3.5f : 2f, owner);
                    break;
                case Ink.Fire:
                    CombatDamageEffects.DealReactionDamage(owner, unit, echo.Power * .27f, ElementComposition.Static.Fire);
                    break;
                case Ink.Earth:
                    if (!CombatStatusEffects.HasStatus(unit, StatusEffects.Bound))
                        CombatStatusEffects.TryApplyStatus(unit, StatusEffects.Bound, .7f, owner);
                    break;
            }
        }
    }

    /// <summary>持续阵域每半个世界秒查一次，撤阵或离场时不补算。</summary>
    internal static void Sustain(ref InscribedDevice d, Entity item, double now)
    {
        var echoes = d.Field.Echoes;

        for (int i = echoes.Count - 1; i >= 0; i--)
        {
            var echo = echoes[i];
            if (now >= echo.End) { echoes.RemoveAt(i); continue; }
            if (now < echo.Next || echo.Burst || echo.Material is not (Ink.Fire or Ink.Earth)) continue;
            echo.Next = now + .5;
            var owner = World.world.units.get(d.Owner);
            if (owner == null || owner.isRekt() || !Usable(owner.GetExtend(), item) ||
                !Cultiway.Const.GeneralSettings.EnableSkillSystems) continue;
            RefreshNetwork(ref d);
            if (echoes.Count == 0) break;
            ApplyEcho(owner, d, echo);
        }
    }
}
