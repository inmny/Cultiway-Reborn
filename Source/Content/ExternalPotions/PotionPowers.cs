using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>主世界、洞天和附身预览共用同一个作用范围及人数上限。</summary>
internal static partial class PotionEffects
{
    /// <summary>首目标占用一个名额，锥形从施术者朝落点开口。</summary>
    internal record struct Area(float Radius, int Limit = 6, float Cone = -1, bool Burst = false);

    /// <summary>附身与自动选招读取相同的足迹。</summary>
    internal static Area Pattern(string key) => PotionArts.Find(key)?.Area ?? default;

    /// <summary>两个战场使用同样的投影和开角。只有当前战场提供的脚点可以参与。</summary>
    private static bool Covers(Area area, Vector2 source, Vector2 center, Vector2 point)
    {
        var volume = new SpellVolume(center, new Vector3(area.Radius, area.Radius, .1f), Vector2.right, true);
        return GroundCoverageV4.Contains(volume, point, 0) &&
            (area.Cone < 0 || Vector2.Dot((center - source).normalized, (point - source).normalized) >= area.Cone);
    }

    /// <summary>先按真实半径、夹角和阵营取候选，再按距离与编号打破平局。</summary>
    internal static Actor[] Contacts(Actor actor, Actor other, string key)
    {
        var art = PotionArts.Find(key);
        if (art == null) return Array.Empty<Actor>();
        var area = art.Area;
        var center = other.current_position;
        bool allies = art.Friendly;
        return CombatTargeting.CandidateChunks(center, area.Radius)
            .Where(t => t != other && PotionWorld.Present(t) &&
                Covers(area, actor.current_position, center, t.current_position) &&
                (allies ? SkillTargetRelationResolver.IsFriendly(actor, t) : SkillTargetRelationResolver.IsHostile(actor, t)))
            .OrderBy(t => (t.current_position - center).sqrMagnitude).ThenBy(t => t.id)
            .Take(area.Limit - 1).Prepend(other).ToArray();
    }

    /// <summary>在当前战场调动守卫，召唤物不进入特性分配和血脉统计。</summary>
    internal static bool Summoning { get; private set; }

    /// <summary>每人限一名临时随从，到期离场。</summary>
    internal static bool Guard(Actor a, Actor t, string species)
    {
        if (a.kingdom == null || !PotionWorld.Present(a) || PotionWorld.Book.Guards.ContainsKey(a.id)) return false;
        Actor guard;
        Summoning = true;
        try { guard = World.world.units.createNewUnit(species, a.current_tile, pSpawnWithItems: false, pAdultAge: true); }
        finally { Summoning = false; }
        if (guard == null) return false;
        guard.setKingdom(a.kingdom);
        PotionWorld.Book.Guards[a.id] = new PotionGuard { Unit = guard.id, Until = PotionWorld.Now + 15 };
        if (species == "wolf") PotionRivalry.Assist(a, guard, t);
        else guard.setAttackTarget(t);
        return true;
    }

    /// <summary>只投递已核实的身体或生长点。每个触点保留原来路和高度。</summary>
    /// <param name="a">施术者。</param>
    /// <param name="art">当前取得使用权的术式。</param>
    /// <param name="order">来自玩家或自主行动的目标。</param>
    /// <param name="power">本次锁定的威力。</param>
    /// <param name="batch">是否接受附身者选定的作物集合。</param>
    internal static IEnumerable<SpellEvent> Touch(Actor a, PotionArt art, ActiveAbilityTarget order, int power, bool batch)
    {
        var area = art.Area;
        var start = order.Space?.Source.Foot ?? SpatialActorPose.Foot(a);
        SpellEvent Contact(long id, Vector3 point, bool first, bool crop = false)
        {
            var direction = ((Vector2)(point - start)).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector2.right;
            return new SpellEvent(crop ? SpellEventKind.ObjectContact : SpellEventKind.Actor, point, id,
                first ? power : area.Burst ? power / 2 : power * 2 / 3, direction, from: start);
        }

        if (order.Space is { } site)
        {
            var primary = site.Target;
            var point = primary.Foot;
            var others = area.Radius <= 0 ? null : site.Scene.Fighters
                .Where(f => f != primary && f.Alive && !site.Source.Allied(f) && Covers(area, start, point, f.Foot))
                .OrderBy(f => (f.Foot - point).sqrMagnitude).ThenBy(f => f.Id).Take(area.Limit - 1).ToArray();
            yield return Contact(primary.Id, point, true);
            if (others == null) yield break;
            foreach (var f in others)
            {
                if (!site.Source.Alive || !site.Scene.Owns(site.Source)) yield break;
                if (site.Scene.Owns(f) && f.Alive && !site.Source.Allied(f)) yield return Contact(f.Id, f.Foot, false);
            }
            yield break;
        }
        if (art.Aim == PotionAim.Crop)
        {
            var selected = batch ? order.ExplicitTargets : null;
            for (int i = 0; i < (selected?.Count ?? 1); i++)
            {
                var crop = selected == null ? Tile(order.Position)?.building : selected[i] as Building;
                if (crop == null || crop.isRekt() || crop.current_tile is not { } t || t.building != crop ||
                    !CanGrow(a, t) || !WithinReach(a, t, art.Range)) continue;
                yield return Contact(crop.id, new Vector3(t.x + .5f, t.y + .5f), true, true);
            }
            yield break;
        }
        var other = order.Object.a;
        var people = area.Radius > 0 ? Contacts(a, other, art.Key) : null;
        yield return Contact(other.id, SpatialActorPose.Foot(other), true);
        if (people == null) yield break;
        for (int i = 1; i < people.Length; i++)
        {
            if (!PotionWorld.Present(a)) yield break;
            var t = people[i];
            if (!PotionWorld.Present(t) || !(art.Friendly ? SkillTargetRelationResolver.IsFriendly(a, t)
                : SkillTargetRelationResolver.IsHostile(a, t))) continue;
            yield return Contact(t.id, SpatialActorPose.Foot(t), false);
        }
    }
}
