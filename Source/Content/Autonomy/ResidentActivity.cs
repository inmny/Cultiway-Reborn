using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>只暂存正在原地等待的普通居民。原人物继续持有家属、装备、身份和城市席位。</summary>
internal static class ResidentActivity
{
    /// <summary>移交前的身份、城市和原版动作时钟。</summary>
    private readonly struct Rest(Actor actor, double now)
    {
        internal readonly Actor Person = actor;
        internal readonly ActorData Identity = actor.data;
        internal readonly City Home = actor.city;
        internal readonly double Since = now;
        internal readonly double Until = now + Math.Min(4f, actor.timer_action);
    }

    /// <summary>与洞天的暂存批次分开，两个执行者不能同时接管。</summary>
    private static BatchActors waiting = new();
    private static readonly Dictionary<long, Rest> resting = new();
    private static readonly List<long> due = new();
    private static double next;
    private static int cityCursor;
    private static readonly Dictionary<long, int> offsets = new();
    private static readonly Dictionary<long, int> visitors = new();
    /// <summary>交接轮询与家族访问各自推进。</summary>
    private static readonly Dictionary<long, int> candidates = new();

    /// <summary>保护可见、正在受击、处于移动中及重要身份的人物。</summary>
    internal static bool OutOfView(Actor actor) => actor.current_tile?.zone != null &&
        !(MapBox.isRenderGameplay() && actor.current_tile.zone.visible) && !SelectedUnit.isSelected(actor) &&
        !actor.isImportantPerson() && !actor.isInMagnet() && !ControllableUnit.isControllingUnit(actor);

    /// <summary>挂起期间也能检测威胁与玩家关注。</summary>
    private static bool Safe(Actor actor) => actor != null && actor.data != null && actor.isAlive() &&
        actor.city != null && actor.city.isAlive() && OutOfView(actor) && !actor.city.isInDanger() &&
        !actor.has_attack_target && !actor.isFighting() && !actor.under_forces && !actor.isInAir() &&
        PopulationRegister.TimersOnly(actor) && !MoveCamera.isCameraFollowingUnit(actor) && !actor.isInsideSomething() && !actor.is_moving && !actor.isHungry() && !actor.isWarrior() &&
        !actor.isBaby() && !actor.isCarryingResources() && !actor.current_tile.isOnFire() &&
        (actor.getHealth() == actor.getMaxHealth() || actor.GetExtend().E.HasComponent<Crafting.ElixirCourse>()) &&
        !Core.Coordination.CoordinatedActivityService.Main.Occupied(actor.id) &&
        !SupplyOrders.Assigned(actor.id) &&
        !MainWorldActorTasks.Instance.Owns(actor) && !ActorActionControl.IsBusy(actor.id) &&
        ModClass.I.SubWorldManager?.IsAway(actor) != true;

    /// <summary>只在主线程的批次边界移交，手动任务、修行者、工匠保留原精度。</summary>
    internal static bool TryRest(Actor actor, double now)
    {
        if (actor?.batch == null || PopulationRegister.Visiting(actor) || actor.timer_action < .65f || resting.ContainsKey(actor.id) || !Safe(actor) ||
            Core.ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            !actor.TryGetExtend(out var owner) || (owner.HasCultisys<Xian>() || owner.HasCultisys<Magic>() ||
            owner.HasCultisys<Knight>()) || owner.HasCultisys<Yao>() || (owner.sect != null ||
            Crafting.CraftSessionService.HasActiveCraft(actor))) return false;
        var jobs = World.world.units.getJobManager();
        var rest = new Rest(actor, now);
        jobs.removeObject(actor, actor.batch);
        try
        {
            waiting.add(actor);
            resting.Add(actor.id, rest);
            next = Math.Min(next, rest.Until);
        }
        catch
        {
            if (actor.batch == waiting) waiting.remove(actor);
            jobs.addNewObject(actor);
            throw;
        }
        return true;
    }

    /// <summary>只扣实际过去的等待时间，既不打断原任务也不重复出生。</summary>
    internal static void Wake(Actor actor)
    {
        if (resting.Count == 0 || actor?.data == null || !resting.TryGetValue(actor.id, out var rest)) return;
        resting.Remove(actor.id);
        if (actor.data != rest.Identity || actor.batch != waiting) return;
        waiting.remove(actor);
        waiting.main.checkAddRemove();
        float elapsed = (float)Math.Max(0, World.world.getCurWorldTime() - rest.Since);
        actor.timer_action = Math.Max(0, actor.timer_action - elapsed);
        actor.attack_timer = Math.Max(0, actor.attack_timer - elapsed);
        World.world.units.getJobManager().addNewObject(actor);
        actor.dirty_current_tile = true;
    }

    /// <summary>检查已停居民，每次只抽查一城的少量新候选。</summary>
    internal static void Tick(double now)
    {
        if (now < next || World.world?.cities == null) return;
        next = now + .25;
        SettlementWatch.Tick();
        ResumeDue(now, false);
        ReviewCity(now);
    }

    /// <summary>代谢之前归还需要进食的等待者。仍用原版批次统一扣除，不额外进食或补算。</summary>
    internal static void ResumeDue(double now, bool meal)
    {
        due.Clear();
        foreach (var entry in resting)
        {
            Rest rest = entry.Value;
            if (rest.Person.data != rest.Identity || now >= rest.Until || meal && rest.Person.needsFood() || rest.Home != rest.Person.city || !Safe(rest.Person))
                due.Add(entry.Key);
        }
        foreach (long id in due)
        {
            if (!resting.TryGetValue(id, out var rest)) continue;
            if (rest.Person.data != rest.Identity) resting.Remove(id);
            else Wake(rest.Person);
        }
    }

    /// <summary>每轮只扫描一城的候选。代谢唤醒不会增加派工或转层次数。</summary>
    private static void ReviewCity(double now)
    {
        PopulationRegister.AdvanceVisits(now);
        PopulationRegister.Schedule(now);
        PopulationRegister.DrainReady(now);
        var cities = World.world.cities.list;
        if (cities.Count == 0) return;
        if (cityCursor >= cities.Count) cityCursor = 0;
        var city = cities[cityCursor++];
        if (city == null || !city.isAlive()) return;
        if (city.units.Count == 0) return;
        offsets.TryGetValue(city.id, out int index);
        // 家族与契约按连续顺序轮转，不能被劳力批次步长跳过。
        visitors.TryGetValue(city.id, out int visit);
        if (visit >= city.units.Count) visit = 0;
        var member = city.units[visit];
        visitors[city.id] = visit + 1;
        if (!city.isInDanger())
        {
            candidates.TryGetValue(city.id, out int cursor);
            int attempts = PopulationRegister.ReturnChecks(city);
            for (int i = 0; i < attempts && i < city.units.Count; i++)
            {
                var candidate = city.units[cursor % city.units.Count];
                cursor = (cursor + 1) % city.units.Count;
                candidates[city.id] = cursor;
                if (PopulationRegister.ReviewReturn(candidate, now)) return;
            }
            ClanLineage.Visit(member);
        }
        if (member?.data != null && YaoBeasts.SpiritBond.Other(member) is { } beast && YaoBeasts.SpiritBond.IsKeeper(member))
            YaoBeasts.SpiritBond.Visit(beast);
        if (city.units.Count < 80 || city.isInDanger()) return;
        for (int n = 0; n < 32; n++)
        {
            if (index >= city.units.Count) index = 0;
            TryRest(city.units[index], now);
            index++;
        }
        offsets[city.id] = index;
    }

    /// <summary>存档前归还原版批次，换图前解除全部本地图引用。</summary>
    internal static void ResumeAll()
    {
        SettlementWatch.ReleaseShelters();
        foreach (var rest in new List<Rest>(resting.Values)) Wake(rest.Person);
        resting.Clear();
        waiting = new BatchActors();
        offsets.Clear();
        visitors.Clear();
        candidates.Clear();
        cityCursor = 0;
        next = 0;
    }
}
