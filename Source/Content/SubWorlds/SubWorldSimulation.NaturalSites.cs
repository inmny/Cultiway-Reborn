using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

/// <summary>主世界生成观察用生态实例和门址，修士只会接附近已知的定点采集差事。</summary>
internal sealed partial class SubWorldSimulation
{
    /// <summary>首版每张地图各生成一处，读取已有世界时继续用存档中的实例。</summary>
    private static void PopulateWorld(SubWorldManager worlds)
    {
        int x = MapBox.width / 2;
        int y = MapBox.height / 2;
        if (!worlds.Worlds.Any(world => world.Automatic && world.Purpose == SubWorldPurpose.Ecology))
        {
            worlds.Create(SubWorldTemplates.NaturalWorld.id, new SubWorldAnchor(x, y), SiteSeed(17),
                new SubWorldCreationParameters(48, 48), SubWorldPurpose.Ecology, automatic: true);
        }
        if (worlds.Worlds.Any(world => world.Automatic && world.Purpose == SubWorldPurpose.Ruins)) return;

        BuildingAsset asset = AssetManager.buildings.get("statue");
        var random = new Random(SiteSeed(29));
        // 有宗门时优先选其附近，初始空世界则在可步行的大陆上生成固定入口。
        WorldTile nearby = WorldboxGame.I.Sects.Select(sect => sect.GetResidenceTile())
            .FirstOrDefault(tile => tile != null);
        for (int attempt = 0; attempt < 96; attempt++)
        {
            WorldTile point = nearby != null && attempt < 24
                ? World.world.GetTile(nearby.x + random.Next(-12, 13), nearby.y + random.Next(-12, 13))
                : World.world.GetTile(random.Next(MapBox.width), random.Next(MapBox.height));
            if (!CanPlaceEntrance(worlds, point, asset)) continue;
            Building entrance = World.world.buildings.addBuilding(asset, point, true);
            if (entrance == null) continue;
            long id = 0;
            try
            {
                id = worlds.Create(SubWorldTemplates.RuinedDaoGround.id, new SubWorldAnchor(point.x, point.y),
                    SiteSeed(point.x + point.y * MapBox.width), purpose: SubWorldPurpose.Ruins, automatic: true);
                if (worlds.TrySetEntrance(id, entrance)) return;
                worlds.Destroy(id);
                entrance.startDestroyBuilding();
            }
            catch
            {
                if (id > 0) worlds.Destroy(id);
                entrance.startDestroyBuilding();
                throw;
            }
        }
    }

    /// <summary>一次由一名附近的筑基修士去已知资源点，采完走原路返回。</summary>
    private void UpdateRuin(SubWorldManager worlds, SubWorldRuntime runtime)
    {
        bool occupied = false;
        foreach (var visitor in worlds.GetVisitors(runtime))
        {
            occupied = true;
            if (!runtime.Tasks.Owns(visitor.Local) && !runtime.Withdrawals.Contains(visitor.Actor.getID()))
                runtime.TryWithdraw(visitor.Local);
        }
        if (occupied || travelling.ContainsValue(runtime.InstanceId) || runtime.Clock.IsPaused) return;
        var gate = World.world.buildings.get(runtime.EntranceId);
        WorldTile point = SubWorldManager.EntranceApproach(gate);
        if (point == null || !gate.isUsable()) return;
        int target = runtime.Resources.Where(pair => !pair.Value.Depleted &&
                runtime.Tasks.GetClaimOwner(pair.Key) == 0).Select(pair => pair.Key).DefaultIfEmpty(0).Min();
        if (target == 0) return;

        Actor best = null;
        int distance = 17;
        foreach (Sect sect in WorldboxGame.I.Sects)
        foreach (Actor actor in sect.GetLivingMembers())
        {
            if (actor.current_tile == null) continue;
            int range = Distance(actor.current_tile, point);
            if (range > distance || range == distance && (best == null || actor.getID() > best.getID()) ||
                !CanTravel(worlds, actor, point)) continue;
            var cultivator = actor.GetExtend();
            if (!cultivator.HasCultisys<Xian>() || cultivator.GetCultisys<Xian>().CurrLevel < XianLevels.XianBase)
                continue;
            best = actor;
            distance = range;
        }
        if (best != null)
            SendVisitor(worlds, runtime, best, point, local =>
            {
                if (!runtime.TryGather(local, target)) runtime.TryWithdraw(local);
            });
    }
}
