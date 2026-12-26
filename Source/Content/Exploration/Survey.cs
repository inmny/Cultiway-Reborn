using System;
using System.Collections.Generic;
using ai;
using ai.behaviours;
using Cultiway.Content.VillageDuties;

namespace Cultiway.Content.Exploration;

/// <summary>一国同时派一名居民前往已知边界，抵达前不揭开目的地。</summary>
internal sealed class Survey
{
    /// <summary>实际出发的居民编号。</summary>
    internal long Scout;
    /// <summary>本段行程终点。</summary>
    internal WorldTile Target;
    /// <summary>暂时绕过到不了的边界。</summary>
    private readonly Dictionary<int, double> blocked = new();
    /// <summary>下次选派时刻。</summary>
    private double retry;
    /// <summary>连续没有进展时解除任务。</summary>
    private double deadline;
    /// <summary>防止连续提交相同寻路。</summary>
    private double nextMove;
    /// <summary>上次观察到的位置。</summary>
    private int lastTile;
    /// <summary>轮换居民，避免总派同一个人。</summary>
    private int cursor;

    /// <summary>玩家可改变优先探索的方向，不会直接移动居民。</summary>
    /// <param name="map">指定国家地图。</param>
    /// <param name="id">区域编号，负数恢复自动。</param>
    internal void Direct(WarMap map, int id)
    {
        map.Focus = id;
        if (Scout != 0 && World.world.units.get(Scout) is { } actor &&
            actor.ai.job?.id == ActorJobs.Survey.id && VillageDutyService.CanChangeAssignment(actor))
            actor.cancelAllBeh();
        Scout = 0; Target = null; retry = 0;
    }

    /// <summary>优先保障生存、战斗、运输、玩家命令和现有协同行动。</summary>
    private static bool Free(Actor a) => VillageDutyService.IsResident(a) && a.current_tile != null &&
        a.ai.job != ActorJobs.SettleDistrict && !Administration.DistrictGrowth.IsChief(a) &&
        a.asset != Actors.Wagon && a.isAdult() && !a.isWarrior() && !a.isKing() && !a.isCityLeader() &&
        !a.isHungry() && !a.is_ai_frozen && !a.is_unconscious && !a.city.isInDanger() &&
        a.ai.job?.id != ActorJobs.CoordinatedActivity.id && VillageDutyService.CanChangeAssignment(a);

    /// <summary>从已知且可落脚的边界选择观察点，玩家指定时按离目标的距离排序。</summary>
    private WorldTile Choose(Actor actor, WarMap map, double now)
    {
        var grid = World.world.zone_calculator;
        var origin = actor.current_tile;
        var focus = map.Focus >= 0 ? grid.getZoneByID(map.Focus) : origin.zone;
        WorldTile best = null;
        int score = int.MaxValue;
        foreach (int id in map.Frontier)
        {
            if (blocked.TryGetValue(id, out double until) && now < until) continue;
            var z = grid.getZoneByID(id);
            int distance = Math.Abs(z.x - focus.x) + Math.Abs(z.y - focus.y);
            if (distance >= score) continue;
            foreach (var tile in z.tiles)
            {
                if (tile?.Type == null || !tile.Type.ground || tile.Type.block || tile.Type.lava ||
                    tile.Type.liquid || tile.Type.damage_units || tile.isOnFire() ||
                    tile.region?.island == null || tile.region.island != origin.region?.island) continue;
                best = tile; score = distance; break;
            }
        }
        return best;
    }

    /// <summary>先检查人员是否仍在执行，再分批找空闲居民出发。</summary>
    internal void Update(Kingdom country, WarMap map, double now)
    {
        if (Scout != 0)
        {
            var actor = World.world.units.get(Scout);
            if (actor?.kingdom == country && actor.isAlive() && actor.ai.job?.id == ActorJobs.Survey.id &&
                actor.current_tile != null && Free(actor))
            {
                if (actor.current_tile.tile_id != lastTile)
                {
                    lastTile = actor.current_tile.tile_id;
                    deadline = now + 12;
                }
                if (actor.current_tile.zone != Target.zone && map.IsFrontier(Target.zone.id) && now < deadline) return;
                if (now >= deadline) blocked[Target.zone.id] = now + 90;
                actor.cancelAllBeh();
            }
            Scout = 0; Target = null; retry = now + 3;
        }
        if (now < retry || country.units.Count == 0) return;
        retry = now + 5;
        map.Frontier.RemoveWhere(id => !map.IsFrontier(id));
        if (blocked.Count > 0)
        {
            using var expired = new ListPool<int>();
            foreach (var pair in blocked)
                if (now >= pair.Value || !map.Frontier.Contains(pair.Key)) expired.Add(pair.Key);
            foreach (int id in expired) blocked.Remove(id);
        }
        if (map.Frontier.Count == 0) return;
        int budget = Math.Min(country.units.Count, 24);
        while (budget-- > 0)
        {
            if (cursor >= country.units.Count) cursor = 0;
            var a = country.units[cursor++];
            if (a?.kingdom != country || !Free(a) || a.timer_action > 0 ||
                VillageDutyService.Classify(a) != VillageResidentKind.Worker) continue;
            Target = Choose(a, map, now);
            if (Target == null) return;
            Scout = a.id; deadline = now + 12; nextMove = now; lastTile = a.current_tile.tile_id;
            a.cancelAllBeh(); a.ai.setJob(ActorJobs.Survey.id);
            return;
        }
    }

    /// <summary>只在未移动时申请寻路，视野完全由实际位置提供。</summary>
    internal bool Walk(Actor actor)
    {
        if (actor.id != Scout || Target == null || !Free(actor) || actor.current_tile.zone == Target.zone) return false;
        double now = Core.Performance.SimulationTime.Now;
        if (now < nextMove || actor.is_moving || actor.isUsingPath()) return true;
        nextMove = now + 2;
        if (actor.goTo(Target) != ExecuteEvent.False) return true;
        blocked[Target.zone.id] = now + 90;
        return false;
    }
}

/// <summary>原版任务结束后归还居民，遇敌允许原版战斗行为接管。</summary>
internal sealed class BehSurvey : BehaviourActionActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor actor) =>
        actor.kingdom?.isCiv() == true && SightSystem.For(actor.kingdom).Expedition.Walk(actor)
            ? BehResult.RepeatStep : BehResult.Continue;
}
