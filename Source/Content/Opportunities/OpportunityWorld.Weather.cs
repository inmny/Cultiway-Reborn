using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>宽域作用按脉段和活跃地区更新，地表逐点的天气与灾害仍由 Fall 确认。</summary>
    private void Weather(Sky sky, float u)
    {
        var rule = sky.Rule;
        foreach (var segment in WorldboxGame.I.SpiritVeins.Sections)
        {
            var point = World.world.tiles_list[segment.CenterTileId];
            float strength = sky.Influence(u, new Vector2(point.x + .5f, point.y + .5f));
            if (strength <= 0) continue;
            float before = segment.Purity, amount = segment.CurrentAmount;
            float dose = strength / sky.Steps;
            if (rule.Has(Gift.Clean | Gift.Wet))
            {
                segment.Purity = Mathf.Min(1, segment.Purity + dose * .08f);
                if (Regions.TryGetValue(Cell(point), out var local))
                    local.Exhaustion = Math.Max(0, local.Exhaustion - dose * .08);
            }
            if (rule.Has(Gift.Dirty)) segment.Purity = Mathf.Max(0, segment.Purity - dose * .09f);
            if (rule.Has(Gift.Hot)) segment.CurrentAmount = Mathf.Max(0, segment.CurrentAmount - dose * segment.Capacity * .12f);
            if (sky?.Receipt != null)
            {
                sky.Receipt.Purity += segment.Purity - before;
                sky.Receipt.Drained += amount - segment.CurrentAmount;
            }
        }
        if (rule.Has(Gift.Opening))
        {
            foreach (var site in Sites.Values)
                if (!site.Prepared && !site.Closed && !site.Published)
                    site.Charge = Math.Min(1, site.Charge + .08 * sky.Strength(u, new Vector2(site.Ground.x + .5f, site.Ground.y + .5f)));
            if (sky.Pulses == sky.Steps / 2)
            {
                long prior = Evolution.OpenedLinks;
                SubWorlds.SubWorldSimulation.ConnectRifts(ModClass.I.SubWorldManager, room =>
                    sky.Strength(u, new Vector2(room.Anchor.X + .5f, room.Anchor.Y + .5f)) > 0, room =>
                    {
                        var at = World.world.GetTile(room.Anchor.X, room.Anchor.Y);
                        if (at != null) Remember(sky, at, Trace.Joined);
                    });
                if (Evolution.OpenedLinks != prior)
                    Notify(WorldLogs.LogPhenomenon, "Rift", sky.Origin, null, null);
            }
        }
        // 只为即将经过的地带派发有限个机会。正在交战、执行命令或跨界者沿用原任务。
        int next = Math.Min(sky.Count - 1, (int)(u * sky.Count));
        var effects = sky.EffectsAt(next);
        bool danger = (effects & (Gift.Hot | Gift.Impact | Gift.Bolt)) != 0;
        if (!danger && (effects & (Gift.Growth | Gift.Insight | Gift.Wild)) == 0) return;
        var where = sky.Point(next);
        var tile = World.world.GetTile((int)where.x, (int)where.y);
        if (tile == null) return;
        Respond(tile, where, sky.Direction, danger, effects, sky);
    }

    /// <summary>迁徙按真实落脚点通知。避险借用已有天气应对，仍须具备行动资格。</summary>
    internal void ArriveWild(Actor actor, WorldTile tile)
    {
        if (!actor.isAlive() || tile == null) return;
        Evolution.Migrated++;
        if (YaoBeasts.SpiritBond.Bound(actor) || SubWorlds.Habitat.Cost(actor.asset) < 4) return;
        Announce("Migration", tile);
        Respond(tile, new Vector2(tile.x, tile.y), Vector2.right, true, default);
    }

    private void Respond(WorldTile tile, Vector2 where, Vector2 direction, bool danger, Gift effects, Sky sky = null)
    {
        int accepted = 0;
        foreach (var actor in Finder.getUnitsFromChunk(tile, 2, 17).Take(48))
        {
            if (actor?.data == null || actor.asset == Actors.Plant ||
                !SubWorlds.SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, actor, tile) ||
                ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _)) continue;
            if (!danger && (actor.asset.civ ? !actor.TryReadExtend(out var owner) || !owner.HasCultisys<Xian>() :
                (effects & Gift.Wild) == 0)) continue;
            WorldTile aim = tile;
            if (danger)
            {
                var d = (actor.current_position - where).normalized;
                if (d.sqrMagnitude < .1f) d = -direction;
                var end = actor.current_position + d * 9;
                aim = World.world.GetTile((int)end.x, (int)end.y);
            }
            if (aim == null || !aim.Type.ground || aim.Type.block || aim.Type.damage_units || aim.isOnFire() ||
                !SubWorlds.SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, actor, aim)) continue;
            if (!MainWorldActorTasks.Instance.Travel(actor, aim, danger ? ActorTaskPlan.Evacuate : ActorTaskPlan.PrepareAtSite, _ => { })) continue;
            if (danger) Evolution.Escapes++; else Evolution.Visits++;
            if (sky?.Receipt != null)
            {
                if (danger) sky.Receipt.Escapes++; else sky.Receipt.Visits++;
            }
            if (++accepted >= 4) break;
        }
    }
}
