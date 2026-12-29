using System;
using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>三种用途都用相同的本地角色、建筑和任务执行器。</summary>
internal sealed partial class SubWorldRuntime
{
    /// <summary>当值结束后弟子的休息时间。</summary>
    private const int DutyRestSeconds = 10;
    /// <summary>动物在出生格附近能活动的距离。</summary>
    internal const int AnimalRange = 8;

    /// <summary>可选自然空间的当地结构与各个出入口。</summary>
    internal SubWorldLayer Layer { get; set; }

    /// <summary>内景所有取灵行为共用当地余量，未发生战斗也可取用。</summary>
    internal float WithdrawClean(float limit)
    {
        if (Layer == null || limit <= 0f) return 0f;
        float used = UnityEngine.Mathf.Clamp(Layer.Available, 0f, limit);
        Layer.Available -= used;
        return used;
    }

    /// <summary>实例创建时选择的用途与驻点所属宗门。</summary>
    internal SubWorldPurpose Purpose { get; set; }
    internal long SectId { get; set; }
    /// <summary>首个宗门的编号可以为零。只有正式洞天或仍被占据的驻点拥有宗门归属。</summary>
    internal bool HasSectOwner => Settlement != null || Outpost?.Claimed == true;
    internal bool AllowsVisitors => Purpose != SubWorldPurpose.Ecology;
    internal bool AllowsBuilding => Outpost != null || Purpose is SubWorldPurpose.Station or SubWorldPurpose.Sandbox or SubWorldPurpose.SectDomain;
    /// <summary>正式实例的行为由世界自行安排。</summary>
    internal bool Automatic { get; set; }
    /// <summary>正式宗门洞天的本地位置与存档数据。</summary>
    internal SubWorldSettlement Settlement { get; set; }
    /// <summary>只有已规划的局部工地才需要建立驻点。</summary>
    internal SubWorldSettlement Outpost { get; set; }
    /// <summary>供养更新后改变本地植被外观与栖息范围。</summary>
    internal int HabitatStage { get; set; }

    /// <summary>以本地建筑编号登记岗位和遗迹材料。</summary>
    internal HashSet<int> DutyPosts { get; } = new();
    internal Dictionary<int, SubWorldResourceState> Resources { get; } = new();
    internal Func<long, SubWorldResourceState, bool> GiveResource { get; set; }

    /// <summary>用本地角色编号登记轮休时间、动物活动和撤离状态。</summary>
    internal Dictionary<long, double> DutyRoster { get; } = new();
    internal Dictionary<long, SubWorldAnimalActivity> Animals { get; } = new();
    internal Dictionary<long, string> WithdrawalFailures { get; } = new();
    internal Queue<long> Withdrawals { get; } = new();
    /// <summary>面向选中角色显示任务结束或失败的原因。</summary>
    internal Action<long, string> TaskFeedback { get; set; }

    /// <summary>等岗位、名单、道路或轮休变化时再计算安排。</summary>
    private double nextDutyCheck;
    private readonly Dictionary<(long Actor, int Post), (int ActorTile, int UseTile, long Revision)> blockedPosts = new();

    /// <summary>驻点入口只接纳所属宗门的弟子。</summary>
    internal bool AllowsMember(Actor actor) =>
        Purpose is not (SubWorldPurpose.Station or SubWorldPurpose.SectDomain) ||
        actor.GetExtend().sect?.getID() == SectId && WorldboxGame.I.Sects.get(SectId)?.isRekt() == false;

    /// <summary>切换某座本地建筑是否发布值守工作。</summary>
    internal bool ToggleDutyPost(int id)
    {
        if (Purpose != SubWorldPurpose.Station) return false;
        if (DutyPosts.Remove(id)) Tasks.RemoveTarget(id);
        else if (TryGetUseTile(id, out _)) DutyPosts.Add(id);
        else return false;
        nextDutyCheck = 0;
        return true;
    }

    /// <summary>切换选中弟子的轮值资格。</summary>
    internal bool ToggleDutyMember(long id)
    {
        if (Purpose != SubWorldPurpose.Station || !TryGetActor(id, out Entity entity) ||
            World.world.units.get(entity.GetComponent<SubWorldActor>().SourceActorId) is not Actor actor ||
            !AllowsMember(actor)) return false;
        if (DutyRoster.Remove(id))
        {
            if (Tasks.IsRunning(id, ActorTaskPlan.FacilityDuty)) Tasks.Cancel(id);
        }
        else DutyRoster.Add(id, Clock.LocalTime);
        nextDutyCheck = 0;
        return true;
    }

    /// <summary>派发指定资源点，只允许真实访客采集。</summary>
    internal bool TryGather(long actor, int target) =>
        Resources.TryGetValue(target, out var resource) && resource.AvailableAt(Clock.LocalTime) &&
        TryGetActor(actor, out Entity entity) && entity.GetComponent<SubWorldActor>().SourceActorId > 0 &&
        !Tasks.IsRunning(actor, ActorTaskPlan.Withdraw) && !WithdrawalFailures.ContainsKey(actor) &&
        Tasks.TryStart(ActorTaskPlan.Gather, actor, target);

    /// <summary>出发和到达都核对开放通道，防止途中断路后从旧出口穿过。</summary>
    internal bool TryExitTile(long source, out int tile)
    {
        if (Layer?.Parent > 0)
        {
            tile = ModClass.I.SubWorldManager.ReturnGate(this, source)?.Tile ?? -1;
            return tile >= 0;
        }
        return SpawnPoints.TryGet(SubWorldSpawnPointNames.Exit, out tile);
    }

    /// <summary>结束旧任务并让本地访客前往出口。</summary>
    internal bool TryWithdraw(long actor)
    {
        if (!AllowsVisitors || !TryGetActor(actor, out Entity entity) ||
            entity.GetComponent<SubWorldActor>().SourceActorId <= 0 ||
            !TryExitTile(entity.GetComponent<SubWorldActor>().SourceActorId, out int exit)) return false;
        CancelTask(actor);
        movementSystem.Stop(entity);
        return Tasks.TryStart(ActorTaskPlan.Withdraw, actor, exit, int.MaxValue);
    }

    /// <summary>清除当前动作及等待重试的撤离状态。</summary>
    internal void CancelTask(long actor)
    {
        WithdrawalFailures.Remove(actor);
        Tasks.Cancel(actor);
        nextDutyCheck = 0;
    }

    /// <summary>查询到达这个格子的所有安全步行位置，供初始布置和野生动物使用。</summary>
    internal List<int> ReachableGround(int origin, int radius = int.MaxValue) => GroundRoutes(origin, radius).Tiles;

    /// <summary>记录最短步行路中每格的来路，供选址检查和铺石径使用。</summary>
    internal (List<int> Tiles, Dictionary<int, int> Previous) GroundRoutes(int origin,
        int radius = int.MaxValue, SubWorldBuildingBounds? reserved = null)
    {
        var tiles = new List<int>();
        var previous = new Dictionary<int, int>();
        int x = Grid.GetX(origin);
        int y = Grid.GetY(origin);
        Add(x, y, -1);
        for (int i = 0; i < tiles.Count; i++)
        {
            int px = Grid.GetX(tiles[i]);
            int py = Grid.GetY(tiles[i]);
            Add(px + 1, py, tiles[i]);
            Add(px - 1, py, tiles[i]);
            Add(px, py + 1, tiles[i]);
            Add(px, py - 1, tiles[i]);
        }
        return (tiles, previous);

        void Add(int px, int py, int from)
        {
            if (!Grid.Contains(px, py) || Math.Abs(px - x) + Math.Abs(py - y) > radius) return;
            if (reserved is { } block && px >= block.MinX && px <= block.MaxX &&
                py >= block.MinY && py <= block.MaxY) return;
            int tile = Grid.GetIndex(px, py);
            if (previous.ContainsKey(tile)) return;
            var terrain = Grid.GetTerrainType(tile);
            if (terrain.ground && !terrain.damage_units && Navigation.IsTerrainPassable(tile) &&
                !Buildings.TryGetAtTile(tile, out _))
            {
                previous.Add(tile, from);
                tiles.Add(tile);
            }
        }
    }

    /// <summary>使用现有步长推进本世界产生的任务。</summary>
    private void TickPurpose(double time)
    {
        RetireResources(time);
        if (Settlement != null) RechargeSpring();
        if (Purpose is (SubWorldPurpose.Station or SubWorldPurpose.SectDomain) && time >= nextDutyCheck) AssignDuty(time);
        if (Animals.Count > 0) AssignRoaming(time);
    }

    /// <summary>准备空岗和角色位置，按角色分块计算建议，再依序登记占位。</summary>
    private void AssignDuty(double time)
    {
        nextDutyCheck = double.PositiveInfinity;
        var posts = new List<(int Id, int Tile, int X, int Y)>();
        foreach (int id in DutyPosts)
            if (Tasks.GetClaimOwner(id) == 0 && TryGetUseTile(id, out int tile))
                posts.Add((id, tile, Grid.GetX(tile), Grid.GetY(tile)));
        if (posts.Count == 0) return;

        var candidates = new List<(long Id, double Since, int Tile, int X, int Y)>();
        foreach (var member in DutyRoster)
        {
            if (Tasks.Owns(member.Key) || WithdrawalFailures.ContainsKey(member.Key)) continue;
            if (member.Value > time)
            {
                nextDutyCheck = Math.Min(nextDutyCheck, member.Value);
                continue;
            }
            if (!TryGetActor(member.Key, out Entity entity)) continue;
            var movement = entity.GetComponent<SubWorldMovement>();
            if (movement.TargetTileIndex >= 0 || movement.NextTileIndex >= 0) continue;
            if (World.world.units.get(entity.GetComponent<SubWorldActor>().SourceActorId) is not Actor actor ||
                !actor.isAlive() || !AllowsMember(actor) || Activities.Occupied(actor.id)) continue;
            int tile = movement.CurrentTileIndex;
            candidates.Add((member.Key, member.Value, tile, Grid.GetX(tile), Grid.GetY(tile)));
        }
        candidates.Sort((left, right) => left.Since == right.Since
            ? left.Id.CompareTo(right.Id) : left.Since.CompareTo(right.Since));
        if (candidates.Count == 0) return;

        long mapRevision = MapRevision;
        var choices = new int[candidates.Count];
        Tasks.ComputeRanges(candidates.Count, (start, end) =>
        {
            for (int i = start; i < end; i++)
            {
                var member = candidates[i];
                int bestDistance = int.MaxValue;
                foreach (var post in posts)
                {
                    if (blockedPosts.TryGetValue((member.Id, post.Id), out var blocked) &&
                        blocked.ActorTile == member.Tile && blocked.UseTile == post.Tile && blocked.Revision == mapRevision)
                        continue;
                    int distance = Math.Abs(post.X - member.X) + Math.Abs(post.Y - member.Y);
                    if (distance > bestDistance || distance == bestDistance && post.Id >= choices[i]) continue;
                    bestDistance = distance;
                    choices[i] = post.Id;
                }
            }
        });
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i] == 0) continue;
            if (!Tasks.TryStart(ActorTaskPlan.FacilityDuty, candidates[i].Id, choices[i], reserve: true))
                nextDutyCheck = 0;
        }
    }

    /// <summary>每只动物按自己的节奏选格。候选只来自它的一小片栖息地。</summary>
    private void AssignRoaming(double time)
    {
        foreach (var pair in Animals)
        {
            SubWorldAnimalActivity activity = pair.Value;
            if (Combat?.Engaged(pair.Key) == true || time < activity.NextAt || Tasks.Owns(pair.Key) || !TryGetActor(pair.Key, out Entity entity)) continue;
            int current = entity.GetComponent<SubWorldMovement>().CurrentTileIndex;
            var tiles = ReachableGround(activity.Home, AnimalRange - HabitatStage * 2);
            tiles.Remove(current);
            var random = new Random(unchecked(Seed * 397 ^ (int)pair.Key * 31 ^ ++activity.Sequence));
            // 落点在栖息地内。移动失败时，下一轮仍按计划唤醒。
            activity.NextAt = time + random.Next(2, 6) + HabitatStage * 2;
            if (tiles.Count > 0) Tasks.TryStart(ActorTaskPlan.Roam, pair.Key, tiles[random.Next(tiles.Count)]);
        }
    }

    /// <summary>材料入背包后才将当前资源点记为采尽。</summary>
    private bool GatherResource(long actor, long target)
    {
        if (!Resources.TryGetValue((int)target, out var resource) || !resource.AvailableAt(Clock.NextLocalTime) ||
            !TryGetActor(actor, out Entity entity) ||
            GiveResource?.Invoke(entity.GetComponent<SubWorldActor>().SourceActorId, resource) != true)
            return false;
        if (resource.RelicNode > 0 && Layer != null)
        {
            var node = Layer.Layout.Composition.Nodes[resource.RelicNode - 1];
            node.Integrity = 0;
            node.Removed = true;
        }
        if (Connections != null && Connections.Travellers.Contains(entity.GetComponent<SubWorldActor>().SourceActorId))
        {
            long source = entity.GetComponent<SubWorldActor>().SourceActorId;
            var person = World.world.units.get(source);
            Content.OpportunityWorld.Current.Evolution.Imports++;
            Content.SubWorlds.SubWorldSimulation.Spread(this, person);
            if (Chronicles.WorldChronicle.CanWrite(person))
            {
                var form = new Content.Crafting.NaturalForm(resource.Form);
                Chronicles.WorldChronicle.Book.Append(new Chronicles.Fact(Chronicles.WorldChronicle.Stamp(person),
                    "Gather", new[] { Chronicles.WorldChronicle.ActorRef(person), Chronicles.WorldChronicle.Place(InstanceId) },
                    form.Valid ? form.Name : resource.Material, 1, $"visit/{source}/{InstanceId}"));
            }
        }
        resource.Depleted = true;
        resource.Harvests++;
        resource.Progress = 0;
        return true;
    }

    /// <summary>结束任务后启动轮休、动物停留，或登记需要在逻辑步之后处理的撤离。</summary>
    private void OnTaskFinished(long actor, long target, ActorTaskPlan plan, ActorTaskResult result)
    {
        nextDutyCheck = 0;
        if (plan == ActorTaskPlan.FacilityDuty && DutyRoster.ContainsKey(actor))
        {
            if (result == ActorTaskResult.MoveFailed && TryGetActor(actor, out Entity entity) &&
                TryGetUseTile(target, out int useTile))
                blockedPosts[(actor, (int)target)] =
                    (entity.GetComponent<SubWorldMovement>().CurrentTileIndex, useTile, MapRevision);
            else DutyRoster[actor] = Clock.NextLocalTime + DutyRestSeconds;
        }
        else if (plan == ActorTaskPlan.MoveIn && result == ActorTaskResult.Completed)
            Settlement?.MovedIn.Add(actor);
        else if (plan == ActorTaskPlan.Withdraw)
        {
            if (result == ActorTaskResult.Completed && TryGetActor(actor, out Entity entity))
                Withdrawals.Enqueue(entity.GetComponent<SubWorldActor>().SourceActorId);
            else if (result == ActorTaskResult.MoveFailed) FailWithdrawal(actor, "NoExitPath");
        }
        else if (plan == ActorTaskPlan.Gather && result != ActorTaskResult.Cancelled)
        {
            if (Automatic)
            {
                bool more = false;
                if (!Evacuating && Connections != null && TryGetActor(actor, out var visitor))
                {
                    var person = World.world.units.get(visitor.GetComponent<SubWorldActor>().SourceActorId);
                    if (person?.isAlive() == true && !Connections.Travellers.Contains(person.id))
                        more = Content.SubWorlds.SubWorldSimulation.ContinueVisit(ModClass.I.SubWorldManager,
                            this, person, actor, afterHarvest: true);
                }
                if (!more) TryWithdraw(actor);
            }
            TaskFeedback?.Invoke(actor, result == ActorTaskResult.Completed ? "Gathered" :
                Resources.TryGetValue((int)target, out var resource) && resource.Depleted ? "Depleted" : "GatherFailed");
        }
        else if (plan == ActorTaskPlan.Roam && Animals.TryGetValue(actor, out var activity))
        {
            var random = new Random(unchecked(Seed ^ (int)actor * 397 ^ activity.Sequence));
            activity.NextAt = Clock.NextLocalTime + random.Next(2, 6);
        }
    }

    /// <summary>将撤离失败留给玩家重试，并反馈当前原因。</summary>
    internal void FailWithdrawal(long actor, string reason)
    {
        WithdrawalFailures[actor] = reason;
        TaskFeedback?.Invoke(actor, reason);
    }
}
