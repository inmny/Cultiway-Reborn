using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Content.SubWorlds;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>维持与退场随世界存档。储备以一次正常维持费为基准，进入撤离后不再接受新建设。</summary>
    internal sealed class Lifetime
    {
        public double Health = 1, Stock = 24, Received, Spent, Loss, Age;
        public long Last, Deadline, Idle;
        public int Stage, Scars;
        /// <summary>已绑定的实体门址连续消失月数。暂时不可用的建筑仍视为存在。</summary>
        public int MissingMonths;
        public bool Sealed;
    }

    public Dictionary<long, Lifetime> Lifetimes = new();
    public Dictionary<long, long> RestingSects = new();
    public long RuinsAfter, EcologyAfter;
    private double nextCheck;
    /// <summary>按格网与当前负载限制新展开，不影响存档载入和正在进行的世界。</summary>
    internal bool CanExpand(SubWorldManager manager, int size)
    {
        long used = size * size;
        int count = 0;
        foreach (var room in manager.Worlds)
        {
            used += (long)room.MapData.Width * room.MapData.Height + room.Animals.Count * 20L + room.Resources.Count * 8L +
                (room.Combat == null ? 0 : 4096);
            count++;
        }
        return count < 64 && used <= 393216;
    }

    /// <summary>退场标记在人物恢复后重新绑定。不得在还原入口的过程中拒绝原访客。</summary>
    private void RestoreLifetimes()
    {
        foreach (var room in ModClass.I.SubWorldManager.Worlds)
        {
            if (room.Automatic && room.EntranceId > 0)
                SubWorldSimulation.ValidateEntrance(World.world.buildings.get(room.EntranceId));
            if (Lifetimes.TryGetValue(room.InstanceId, out var state)) room.Evacuating = state.Sealed;
        }
    }

    /// <summary>每个主图月只付一次。已有奇观取已结算的生境质量，不再次向地表支取同一笔灵气。</summary>
    private void Maintain(FortuneWorld world, SubWorldManager manager)
    {
        if (manager == null) return;
        Evolution.ClosedLinks += manager.ExpireLinks(world.Month);
        double tension = 0;
        int count = 0;
        foreach (var room in manager.Worlds)
        {
            // 作品已经由原件的地气和余墨维持，不能再向灵脉重复收一份。
            if (!room.Automatic || Works.Exists(w => w.Chamber == room.InstanceId)) continue;
            count++;
            long id = room.InstanceId;
            if (!Lifetimes.TryGetValue(id, out var state))
                Lifetimes[id] = state = new Lifetime { Last = world.Month - 1 };
            tension += 1 - state.Health;
            if (state.Last >= world.Month) continue;
            state.Last = world.Month;
            if (room.Clock.IsPaused || state.Sealed) continue;
            var ground = World.world.GetTile(room.Anchor.X, room.Anchor.Y);
            if (ground == null) continue;
            // 无门生态空间和父子层没有地表建筑。等加载与重建完成后再封闭失去门址的空间。
            bool missing = room.EntranceId > 0 && !(room.Layer?.Parent > 0) &&
                World.world.buildings.get(room.EntranceId)?.isAlive() != true;
            state.MissingMonths = missing ? state.MissingMonths + 1 : 0;
            if (state.MissingMonths >= 3)
            {
                Transition(room, state, ground, world.Month, lostEntrance: true);
                continue;
            }
            var natural = WorldboxGame.I.SpiritVeins.Wonders.Sites.FirstOrDefault(x => x.Entrance == room.EntranceId && x.Entrance > 0);
            var land = world.Land(ground);
            double rate = Math.Max(.1, room.Clock.LocalSpeed);
            double baseCost = .4 + room.MapData.Width * room.MapData.Height / 8192d;
            bool staffed = room.Outpost?.Claimed == true || room.Settlement != null && WorldboxGame.I.Sects.get(room.SectId) is { } sect && !sect.isRekt();
            double age = state.Age += rate;
            double decay = room.Purpose == SubWorldPurpose.Ruins && natural == null && !staffed ?
                Math.Max(0, age / (room.Layer?.Parent > 0 ? 1500 : 900) - .45) : 0;
            double cost = rate * baseCost * (1 + decay + (room.Combat == null ? 0 : .18));
            double income;
            if (natural != null)
                income = baseCost * (natural.Valid ? natural.Health * 1.28 : 0);
            else
            {
                double support = (land?.Full ?? 0) * LocalRecovery(ground.tile_id) * (.5 + .5 * Evolution.Root);
                if (room.Purpose == SubWorldPurpose.Ecology) support = .94 + support * .24;
                else support = .86 + support * .45;
                double desired = baseCost * support;
                income = land == null ? 0 : land.Stock.Take(desired * .01) * 100;
                if (room.Layer?.Parent > 0) income *= .78 + .3 * room.Layer.Fortification;
            }
            if (staffed && cost > income && room.HasSectOwner && world.Sects.TryGetValue(room.SectId, out var sectPool))
                income += sectPool.Withdraw((cost - income) * .02) * 50;
            if (staffed && room.Outpost?.Claimed == true) income += room.WithdrawClean(.006f) * 30;
            double strain = During(Epoch.Famine) ? .18 : 0;
            if (Regions.TryGetValue(Cell(ground), out var tide))
                strain += Math.Min(.4, tide.Scar * .01);
            AdvanceLife(state, income, cost * (1 + strain), rate);
            Transition(room, state, ground, world.Month);
        }
        Evolution.Peak = Math.Max(count, Evolution.Peak);
        Evolution.Pressure = count == 0 ? 0 : tension / count;
        if (world.Month % 12 != 0) return;
        foreach (var key in Lifetimes.Keys.Where(i => !manager.Worlds.Any(w => w.InstanceId == i)).ToArray()) Lifetimes.Remove(key);
        foreach (var id in RestingSects.Where(x => x.Value <= world.Month).Select(x => x.Key).ToArray()) RestingSects.Remove(id);
    }

    /// <summary>只累计真正收到的份额。亏损烧掉储备，持续盈余可修复未崩塌的空间。</summary>
    internal static void AdvanceLife(Lifetime state, double offered, double cost, double rate)
    {
        double received = Math.Min(offered, Math.Max(0, 36 + cost - state.Stock));
        state.Received += received;
        state.Stock += received;
        double paid = Math.Min(cost, state.Stock);
        state.Spent += paid;
        state.Stock -= paid;
        double deficit = (cost - paid) / Math.Max(.001, cost);
        state.Loss = Math.Max(0, state.Loss + deficit * rate - (state.Stock > 1 ? .35 : 0));
        state.Health = Math.Max(0, Math.Min(1, state.Health - rate * deficit / 96 + (state.Stock > 1 ? .005 : 0)));
    }

    private void Transition(SubWorldRuntime room, Lifetime state, WorldTile ground, long month, bool lostEntrance = false)
    {
        if (state.Sealed) return;
        int stage = lostEntrance || state.Health <= .075 ? 3 : state.Health <= .32 ? 2 : state.Health <= .66 ? 1 : 0;
        if (stage == state.Stage) return;
        Announce(stage < state.Stage ? "Mended" : stage == 3 ? "Evacuate" : stage == 2 ? "Unstable" : "Wither", ground);
        state.Stage = stage;
        if (stage == 3)
        {
            room.Evacuating = state.Sealed = true;
            state.Deadline = month + 12;
            room.Dormant = room.Quiet = false;
        }
    }

    /// <summary>撤离期间一批只剥落外围的地面。保护门、岗位、库存和在场者的真实格子。</summary>
    private static void Erode(SubWorldRuntime room, Lifetime life)
    {
        if (life.Scars >= 48 || room.Combat != null) return;
        int w = room.MapData.Width, h = room.MapData.Height;
        var cells = new HashSet<int>(room.Resources.Keys);
        if (room.Layer != null) foreach (var door in room.Layer.Doors) cells.Add(door.Tile);
        foreach (var e in room.EntityStore.Query<SubWorldMovement>().Entities)
            cells.Add(e.GetComponent<SubWorldMovement>().CurrentTileIndex);
        int changed = 0;
        for (int i = 0; i < 96 && changed < 5; i++)
        {
            uint roll = FortuneSample.Mix(room.Seed, life.Last, i);
            int x = (int)(roll % w), y = (int)((roll >> 16) % h);
            if (Math.Min(Math.Min(x, w - x - 1), Math.Min(y, h - y - 1)) > Math.Min(w, h) / 5) continue;
            int cell = room.Grid.GetIndex(x, y);
            if (cells.Contains(cell) || room.IsProtectedLocalTile(cell) || room.Buildings.TryGetAtTile(cell, out _) ||
                !room.Navigation.IsTerrainPassable(cell)) continue;
            room.Grid.SetTile(cell, new SubWorldTile("mountains") { AirOnly = true });
            changed++;
        }
        life.Scars += changed;
        if (changed > 0) room.PublishTerrain();
    }

    /// <summary>在任务汇合点安排撤离。归还失败保留完整实例及其余物，等下一次安全落点出现。</summary>
    internal void Retire(SubWorldManager manager, double now)
    {
        if (now < nextCheck) return;
        nextCheck = now + 1;
        long month = FortuneWorld.Current.Month;
        foreach (var room in manager.Worlds.ToArray())
        {
            if (!Lifetimes.TryGetValue(room.InstanceId, out var state) || room.Clock.IsPaused) continue;
            bool occupied = manager.FocusedInstanceId == room.InstanceId || room.Combat != null || room.Settlement != null ||
                room.Outpost?.Claimed == true || room.Temporary.Count > 0 || manager.GetVisitors(room).Any();
            if (!state.Sealed)
            {
                if (occupied) state.Idle = 0;
                else if (state.Idle == 0) state.Idle = month;
                room.Quiet = !occupied && month - state.Idle >= 3;
                room.Dormant = room.Quiet && month - state.Idle >= 24 && room.Animals.Count == 0;
                continue;
            }
            bool prepared = manager.PrepareMigration(room);
            var occupants = manager.GetVisitors(room).ToArray();
            foreach (var (actor, local) in occupants)
                if (!room.Animals.ContainsKey(local) && !room.Tasks.IsRunning(local, ActorTaskPlan.Withdraw) && room.Combat?.Engaged(local) != true)
                    room.TryWithdraw(local);
            if (month < state.Deadline)
            {
                Erode(room, state);
                continue;
            }
            if (!prepared) continue;
            // 取值后才释放。无出口的动物和数据户由管理器的统一归还与难民登记处理。
            var ground = World.world.GetTile(room.Anchor.X, room.Anchor.Y);
            var site = Sites.Values.FirstOrDefault(s => s.Space == room.InstanceId);
            var drop = ground?.neighbours.Prepend(ground).FirstOrDefault(x => x != null && x.Type.ground && !x.Type.block &&
                !Finds.Any(f => f.Tile == x.tile_id));
            if (site != null && (site.HasItem || !site.Closed) && (Finds.Count >= 64 || drop == null)) continue;
            var gate = room.EntranceId > 0 ? World.world.buildings.get(room.EntranceId) : null;
            bool remains = room.Resources.Values.Any(r => !r.Depleted);
            // 只有直接连到主图的实例才向锚点归还剩余的本地灵源。销毁失败或重试不发放。
            float remaining = room.Layer?.Parent > 0 ? 0 :
                Math.Max(0, room.Settlement?.SpringWakan ?? room.Layer?.Available ?? 0);
            bool hadOwner = room.HasSectOwner;
            int prior = manager.Count;
            if (!manager.Destroy(room.InstanceId)) continue;
            if (remaining > 0 && ground != null)
            {
                var returned = Combat.SkillV4.SpiritFlow.Deposit(ground.tile_id, remaining, 1);
                Core.Testing.ExperimentSession.Current?.Add("training.retired", returned.Dirty);
            }
            Evolution.Retired += prior - manager.Count;
            Evolution.Rescued += occupants.Length;
            Lifetimes.Remove(room.InstanceId);
            if (hadOwner) RestingSects[room.SectId] = month + 240;
            if (room.Purpose == SubWorldPurpose.Ecology) EcologyAfter = month + 360;
            if (room.TemplateId == SubWorldTemplates.RuinedDaoGround.id) RuinsAfter = month + 360;
            if (gate != null && gate.isUsable()) gate.startDestroyBuilding();
            if (site != null)
            {
                Finish(site);
                if (site.HasItem || !site.Closed)
                {
                    site.Space = site.Gate = 0;
                    site.Closed = false; site.Published = false; site.Remnant = true;
                    site.Visits.Clear(); site.Reports.Clear(); site.Effort.Clear(); site.Present.Clear();
                }
                else Sites.Remove(site.Id);
            }
            if (ground != null)
            {
                Announce("Collapse", ground);
                if (site?.Remnant == true || remains || state.Stock > 0)
                {
                    var relic = SeedTreasure(drop, Prize.Fragment, 7, room.Seed);
                    if (relic != null && site?.Remnant == true)
                    {
                        relic.Estate = site.Id;
                        relic.Stored = relic.Need; relic.Ripe = true;
                    }
                }
                if (state.Stock > 0) WorldWakanService.AddClean(ground.tile_id, (float)state.Stock * .01f);
            }
            break;
        }
    }
}
