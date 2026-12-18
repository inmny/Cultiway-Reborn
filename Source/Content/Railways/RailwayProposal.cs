using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.Railways;

/// <summary>一项铁路谋划只占用两端城主，互不相干的城市可同时筹建。</summary>
internal static class RailwayProposal
{
    /// <summary>交给谋划结算和界面共用的失败原因。</summary>
    internal const string FailureKey = "cw.railway.failure";

    /// <summary>先查两端资格，再按断线优先、距离从近到远试选。只有真正发起才做全程寻路。</summary>
    /// <param name="actor">发起城主。</param>
    /// <param name="plan">是否验证整段路线。</param>
    /// <param name="target">第一个可合作的城市。</param>
    internal static string Find(Actor actor, bool plan, out City target)
    {
        target = null;
        var city = actor?.city;
        if (city == null) return "BuildBlocked.NoCity";
        if (city.leader != actor) return "TrackLeader";
        if (actor.plot?.getAsset() == Plots.BuildTrainTrack && actor.plot.isActive()) return "TrackBusy";
        var source = city.getBuildingOfType(Buildings.TrainStation.type);
        if (source == null || !source.isNormal()) return "StationGone";
        var interrupted = new HashSet<long>(TrainTrackRepairSystem.InterruptedNeighbours(source.id));
        var candidates = city.neighbours_cities.Concat(interrupted.Select(id => World.world.buildings.get(id)?.city))
            .Where(c => c != null && c != city).Distinct()
            .Select(c => c.getBuildingOfType(Buildings.TrainStation.type))
            .Where(b => b != null && b.isNormal() && b.city != null)
            .OrderBy(b => !interrupted.Contains(b.id))
            .ThenBy(b => Toolbox.SquaredDistTile(source.current_tile, b.current_tile)).ThenBy(b => b.city.id);
        string reason = "TrackNeighbour";
        foreach (var station in candidates)
        {
            if (!RailTrackRoutePlanner.HasPermission(city.kingdom, station.kingdom))
            {
                if (reason == "TrackNeighbour") reason = "NoPermission";
                continue;
            }
            if (TrainTrackRepairSystem.HasProjectOrConnection(source.id, station.id))
            {
                if (reason is "TrackNeighbour" or "NoPermission") reason = "TrackExists";
                continue;
            }
            var leader = station.city.leader;
            if (leader == null || !leader.isAlive() || leader.hasPlot())
            {
                if (reason != "TerrainBlocked") reason = "TrackBusy";
                continue;
            }
            if (plan && RailTrackRoutePlanner.BuildPath(source, station).Count < 2)
            {
                reason = "TerrainBlocked";
                continue;
            }
            target = station.city;
            return null;
        }
        return reason;
    }

    /// <summary>路线可行后才创建谋划，不替另一位城主取消正在做的事。</summary>
    /// <param name="actor">发起人。</param>
    /// <param name="asset">铁路谋划。</param>
    /// <param name="force">是否由玩家发起。</param>
    internal static bool Start(Actor actor, PlotAsset asset, bool force)
    {
        if (Find(actor, true, out var target) != null) return false;
        var plot = World.world.plots.newPlot(actor, asset, force);
        plot.target_city = target;
        target.leader.setPlot(plot);
        return true;
    }

    /// <summary>发起人和对方城主都必须仍在任且参与这条线路。</summary>
    /// <param name="actor">本次推进谋划的参与人。</param>
    internal static bool CanContinue(Actor actor)
    {
        var plot = actor.plot;
        var author = plot.getAuthor();
        var city = author?.city;
        var target = plot.target_city ?? plot.units.FirstOrDefault(p => p != author)?.city;
        string error = null;
        if (city == null || city.leader != author || author.plot != plot || target?.leader?.plot != plot ||
            target == city) error = "TrackLost";
        else if (!city.hasBuildingType(Buildings.TrainStation.type) ||
                 !target.hasBuildingType(Buildings.TrainStation.type)) error = "StationGone";
        else if (!RailTrackRoutePlanner.HasPermission(city.kingdom, target.kingdom)) error = "NoPermission";
        if (error == null)
        {
            plot.target_city = target;
            return true;
        }
        plot.data.set(FailureKey, error);
        World.world.plots.cancelPlot(plot);
        return false;
    }

    /// <summary>以发起城为准，按结算时的实际地图重新核对工程。</summary>
    /// <param name="actor">最后推进进度的参与人，可能是另一端城主。</param>
    internal static bool Finish(Actor actor)
    {
        var plot = actor.plot;
        var source = plot.getAuthor()?.city;
        string error = TrainTrackRepairSystem.StartConstruction(
            source?.getBuildingOfType(Buildings.TrainStation.type),
            plot.target_city?.getBuildingOfType(Buildings.TrainStation.type), source);
        if (error != null) plot.data.set(FailureKey, error);
        return error == null;
    }
}
