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
        if (worlds.Worlds.Any(world => world.Automatic && world.TemplateId == SubWorldTemplates.RuinedDaoGround.id &&
            world.Purpose == SubWorldPurpose.Ruins)) return;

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
            if (point == null) continue;
            int seed = SiteSeed(point.x + point.y * MapBox.width);
            if (OpenNaturalSite(worlds, point, seed, asset, SubWorldTemplates.RuinedDaoGround.id) != 0) return;
        }
    }

    /// <summary>遗迹与自然奇观共用安全落脚点、空间创建、采集和撤离规则。</summary>
    internal static bool CanOpenNaturalSite(SubWorldManager worlds, WorldTile point, BuildingAsset gate)
    {
        if (!CanPlaceEntrance(worlds, point, gate)) return false;
        foreach (var existing in worlds.Worlds)
        {
            if (!existing.Automatic || existing.EntranceId <= 0) continue;
            if (Math.Max(Math.Abs(existing.Anchor.X - point.x), Math.Abs(existing.Anchor.Y - point.y)) < 20)
                return false;
        }
        return true;
    }

    /// <summary>先放门基，再绑定可进入的空间。开辟失败时撤回门基。</summary>
    internal static long OpenNaturalSite(SubWorldManager worlds, WorldTile point, int seed, BuildingAsset gate, string template)
    {
        if (!CanOpenNaturalSite(worlds, point, gate)) return 0;
        Building entrance = World.world.buildings.addBuilding(gate, point, true);
        if (entrance == null) return 0;
        long id = 0;
        bool bound = false;
        try
        {
            id = worlds.Create(template, new SubWorldAnchor(point.x, point.y),
                seed, purpose: SubWorldPurpose.Ruins, automatic: true);
            bound = worlds.TrySetEntrance(id, entrance);
            return bound ? entrance.getID() : 0;
        }
        finally
        {
            if (!bound)
            {
                if (id > 0) worlds.Destroy(id);
                entrance.startDestroyBuilding();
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
        // 支路会绕开云壑与熔岩，按实际通路而非摆放顺序派遣。
        int target = 0, fewestSteps = int.MaxValue;
        foreach (var pair in runtime.Resources)
        {
            if (pair.Value.Depleted || runtime.Tasks.GetClaimOwner(pair.Key) != 0 ||
                pair.Value.EntrySteps > fewestSteps || pair.Value.EntrySteps == fewestSteps && pair.Key >= target) continue;
            target = pair.Key;
            fewestSteps = pair.Value.EntrySteps;
        }
        if (target == 0) return;

        Actor best = null;
        int distance = 17;
        var candidates = runtime.TemplateId == SubWorldTemplates.RuinedDaoGround.id
            ? WorldboxGame.I.Sects.SelectMany(sect => sect.GetLivingMembers())
            : Finder.getUnitsFromChunk(point, 2, distance);
        foreach (Actor actor in candidates)
        {
            if (actor.current_tile == null) continue;
            int range = Distance(actor.current_tile, point);
            if (range > distance || range == distance && best != null && actor.getID() > best.getID() ||
                !CanTravel(worlds, actor, point)) continue;
            var cultivator = actor.GetExtend();
            if (!cultivator.HasCultisys<Xian>() || cultivator.GetCultisys<Xian>().CurrLevel < XianLevels.XianBase)
                continue;
            best = actor;
            distance = range;
        }
        if (best == null) return;
        void Gather(long local)
        {
            if (!runtime.TryGather(local, target)) runtime.TryWithdraw(local);
        }
        // 已在门前的访客可直接交接，避免重新寻路期间原版行为把人带离门口。
        if (best.current_tile != point) SendVisitor(worlds, runtime, best, point, Gather);
        else if (worlds.TryEnter(runtime.InstanceId, best) && worlds.TryGetVisitor(best.getID(), out _, out long local))
            Gather(local);
    }
}
