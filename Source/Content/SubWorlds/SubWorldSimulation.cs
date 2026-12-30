using System;
using Cultiway.Content.Extensions;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

/// <summary>在世界更新边界安排开辟、进出和把正在运行的差事接起来。</summary>
internal sealed partial class SubWorldSimulation
{
    /// <summary>赴门或运功结束后，等到主世界逻辑步结束再改变人物归属。</summary>
    private readonly Queue<Action> arrivals = new();
    /// <summary>登记正在走向同一洞天或遗迹的人。</summary>
    private readonly Dictionary<long, long> travelling = new();
    /// <summary>同一宗门同时只准备一次开辟。</summary>
    private readonly HashSet<long> opening = new();
    /// <summary>本轮数据所属地图，换图后重新评估所有差事。</summary>
    private int generation = -1;
    /// <summary>低频检查日期，按世界逻辑时间推进。</summary>
    private double nextVisit;
    private double nextCreation;

    /// <summary>世界切换和读档时忘掉主世界正在筹备的临时差事。</summary>
    internal void Clear()
    {
        arrivals.Clear();
        travelling.Clear();
        opening.Clear();
        nextVisit = nextCreation = 0;
    }

    /// <summary>玩家是否在看小世界不影响各个实例的事务推进。</summary>
    internal void Update(SubWorldManager worlds)
    {
        if (generation != SimulationTime.Generation)
        {
            Clear();
            generation = SimulationTime.Generation;
        }
        while (arrivals.Count > 0) arrivals.Dequeue()();
        double time = SimulationTime.Now;
        Organizations.Registry.Current.Tick(time);
        if (time < nextVisit) return;
        nextVisit = time + 1;
        OpportunityWorld.Current.ReconcileWorks(worlds);
        OpportunityWorld.Current.Retire(worlds, time);
        OpportunityWorld.Current.Seek(time);

        foreach (SubWorldRuntime runtime in worlds.Worlds.ToArray())
        {
            if (runtime.Evacuating) continue;
            if (runtime.Port != null)
            {
                if (!runtime.Clock.IsPaused) ServicePort(worlds, runtime);
                continue;
            }
            // 本地没有移动体时允许停表。主图仍然可以发现入口，首次进入会唤醒原实例。
            if (runtime.Dormant && time < nextCreation) continue;
            if (runtime.Settlement != null)
            {
                UpdateDomain(worlds, runtime, WorldboxGame.I.Sects.get(runtime.SectId));
            }
            else if (runtime.Automatic && (runtime.Resources.Count > 0 || runtime.Connections?.Doors.Count > 0))
                UpdateRuin(worlds, runtime);
        }
        if (time < nextCreation || WorldboxGame.I.SpiritVeins?.IsReady != true) return;
        nextCreation = time + 8;
        OpportunityWorld.Current.OpenReady(worlds, time);
        if (!OpportunityWorld.Current.CanExpand(worlds, 96)) return;
        PopulateWorld(worlds);
        var occupied = new HashSet<long>();
        foreach (var room in worlds.Worlds)
            if (room.HasSectOwner) occupied.Add(room.SectId);
        foreach (Sect sect in WorldboxGame.I.Sects)
        {
            long id = sect.getID();
            if (!OpportunityWorld.Current.RestingSects.ContainsKey(id) && !occupied.Contains(id) && !opening.Contains(id))
                ConsiderOpening(worlds, sect);
        }
    }

    /// <summary>修士按差事走到门前，真正到场才进入小世界。</summary>
    private bool SendVisitor(SubWorldManager worlds, SubWorldRuntime runtime, Actor actor, WorldTile point,
        Action<long> entered = null)
    {
        long id = actor.getID();
        long route = runtime.Port?.Revision ?? 0;
        if (travelling.ContainsKey(id) || !MainWorldActorTasks.Instance.TryJourney(actor, point, false, result =>
            arrivals.Enqueue(() =>
            {
                travelling.Remove(id);
                if ((runtime.Port?.Revision ?? 0) == route && result == ActorTaskResult.Completed && worlds.TryEnter(runtime.InstanceId, actor) &&
                    worlds.TryGetVisitor(id, out _, out long local)) entered?.Invoke(local);
            }))) return false;
        travelling.Add(id, runtime.InstanceId);
        return true;
    }

    /// <summary>寻找处于主世界、可以领取远行差事的真实人物。</summary>
    internal static bool CanTravel(SubWorldManager worlds, Actor actor, WorldTile point) =>
        CanDepart(worlds, actor) && actor.current_tile.region != null && point?.region != null &&
        actor.current_tile.isSameIsland(point);

    /// <summary>先检查人物能否出发，选址另按实际可达地面判断。</summary>
    private static bool CanDepart(SubWorldManager worlds, Actor actor) =>
        actor?.current_tile != null &&
        actor.asset.has_sprite_renderer && actor.isAlive() && actor.isAdult() &&
        !worlds.IsAway(actor) && !actor.has_attack_target && !actor.isInsideSomething() &&
        !ControllableUnit.isControllingUnit(actor) && !MainWorldActorTasks.Instance.Owns(actor);

    /// <summary>在 3×3 安全落脚台和无占用的门基上放石门。</summary>
    private static bool CanPlaceEntrance(SubWorldManager worlds, WorldTile center, BuildingAsset asset)
    {
        if (center == null || asset?.fundament == null) return false;
        var baseShape = asset.fundament;
        for (int y = center.y - Math.Max(2, baseShape.bottom); y <= center.y + baseShape.top; y++)
            for (int x = center.x - Math.Max(1, baseShape.left); x <= center.x + Math.Max(1, baseShape.right); x++)
            {
                WorldTile tile = World.world.GetTile(x, y);
                if (tile == null || !tile.Type.ground || tile.Type.block || tile.Type.damage_units || tile.hasBuilding() ||
                    worlds.IsProtectedEntranceTile(tile)) return false;
            }
        return World.world.buildings.canBuildFrom(center, asset, null);
    }

    /// <summary>根据主世界和地点得到可重现的地图种子。</summary>
    private static int SiteSeed(long key) => unchecked((int)(World.world.map_stats.life_dna ^ key * 397L));

    /// <summary>计算主世界两点的直角距离，用于筛选少量候选。</summary>
    private static int Distance(WorldTile left, WorldTile right) =>
        Math.Abs(left.x - right.x) + Math.Abs(left.y - right.y);

    /// <summary>洞天灵气结算仍写入原人物的真元资料。</summary>
    internal static float Cultivate(Actor actor, float amount)
    {
        ActorExtend member = actor.GetExtend();
        if (!member.HasCultisys<Xian>()) return 0;
        var method = CultivateMethods.Standard;
        var main = CultivateMethods.Active(member);
        var volume=member.GetMainCultibook();
        if(volume!=null && member.TryGetComponent(out ActorCultibookState manuals) && manuals.Notes?.Aids is {Length:>0} ids)
        {
            volume=Ways.Turn(member,volume,ids);
            main=volume.GetCultivateMethod();
        }
        int localSource = 1;
        var worlds = ModClass.I.SubWorldManager;
        float rate = 1;
        // 泉水只承担可由净灵驱动且无额外地表作用的途径。没有当地来源时照常走基础法。
        if (main?.EnvironmentRule is { } rule && rule.Landscape != 0 &&
            rule.Resource == CultivationResources.WorldWakan && rule.AfterSettlement == null &&
            worlds.TryGetVisitor(actor.id, out long id, out long local) && worlds.TryGet(id, out var room) &&
            room.TryGetActor(local, out var body))
        {
            int tile = body.GetComponent<SubWorldMovement>().CurrentTileIndex;
            float quality = CultivationField.LocalQuality(room.Grid, tile, rule.Landscape);
            float strength = rule.GetMultiplier(member, quality);
            localSource = quality > 0 ? 2 : 1;
            if (strength >= 1 || main.Course != null)
            {
                method = main;
                rate = strength;
            }
        }
        if (main.Course != null && method != main) return 0;
        if (method.Course is { } course)
            amount = Math.Min(amount, course.Available(member) * Math.Max(1, WakanResourceService.ResolveMaximum(member)) / 180);
        if (amount <= 0) return 0;
        float received = WakanResourceService.Gain(member, ref member.GetCultisys<Xian>(), amount);
        if (received > 0)
        {
            CultivateMethods.RecordExternal(member, method, received);
            // 洞天只交付灵泉已提供的份额，不从停放角色脚下的主图格取第二份。
            float months = received / Math.Max(1, WakanResourceService.ResolveMaximum(member)) * 6;
            rate *= Ways.Rate(member, Cultisyses.Xian);
            if (method.Course is { } rhythm)
            {
                // 灵泉按实付份额折算行功时长。快慢只影响心得，不改变泉水的交割量。
                float days = months * 30;
                months *= rate * rhythm.Window(member, method.id, days);
                using (new Ways.Lesson(member,method))
                    rhythm.Receive(member, method, days, received, localSource);
                CultivateMethods.RecordPractice(member, method, months, volume);
            }
            else if (member.GetMainCultibook() != null)
                ManualTraining.Practice(member, months * rate, method);
            else Ways.Practised(member, Cultisyses.Xian, months * rate);
            Crafting.Refining.Try(member, Crafting.RefiningMode.Meditate);
        }
        return received;
    }
}
