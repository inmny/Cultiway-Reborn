using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;
using Cultiway.Core.Testing;
using Cultiway.Utils.Extension;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Testing;

/// <summary>脚本与天机阁共用的玩法观察。所有集合只属于本次实验。</summary>
public sealed partial class SimulationLab
{
    /// <summary>启动前没有监听和定时工作。</summary>
    public static SimulationLab Active { get; private set; }
    /// <summary>本轮开始时绑定的地图与停止条件。</summary>
    public ExperimentSession Session { get; }
    private readonly ExperimentRules rules;
    private readonly Dictionary<long, double> readySince = new();
    private readonly Dictionary<long, double> entered = new();
    private readonly HashSet<long> sects = new();
    private readonly List<ProgressionCheck> checks = new();
    private readonly HashSet<long> living = new();
    private readonly List<long> departed = new();

    /// <summary>为实际行为提供范围倍率。普通游戏一律使用原值。</summary>
    internal static float Rate(string kind, Actor actor) => Active?.rules.Resolve(kind, actor) ?? 1;

    private SimulationLab(JObject plan)
    {
        Session = new ExperimentSession(plan);
        rules = new ExperimentRules(Session, (JArray)plan["rates"]);
    }

    /// <summary>在所有人工准备结束后开始计数。</summary>
    public static SimulationLab Begin(JObject plan)
    {
        var lab = new SimulationLab(plan);
        Active = lab;
        lab.Session.Census = state => lab.Census(state, true);
        lab.Session.Stopped += lab.Detach;
        var events = new ExperimentEvents(lab.Produced, lab.Progressed, lab.Paid);
        lab.Session.Stopped += events.Dispose;
        lab.Session.Start();
        return lab;
    }

    /// <summary>完整保存当前世界。单独普查实际落盘时的状态，避免保存频率改变原实验的抽样和计数。</summary>
    public static void SaveSample(string path, JObject metadata)
    {
        if (!Core.Performance.CooperativeSimulationRunner.Instance.IsAtCycleBoundary || Directory.Exists(path))
            throw new InvalidOperationException("请在完整模拟步结束后保存到新目录");
        var snapshot = new Dictionary<string, double>();
        var observer = Active ?? new SimulationLab(new JObject());
        observer.Census(snapshot, false);
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(pending);
            long before = GC.GetTotalMemory(false);
            int collections = GC.CollectionCount(0);
            SaveManager.saveWorldToDirectory(pending);
            metadata["heapAfter"] = GC.GetTotalMemory(false);
            metadata["heapBefore"] = before;
            metadata["collections"] = GC.CollectionCount(0) - collections;
            using (var stream = File.OpenRead(Path.Combine(pending, "map.wbox")))
            using (var sha = SHA256.Create())
                metadata["sha256"] = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            metadata["time"] = World.world.getCurWorldTime();
            metadata["values"] = JObject.FromObject(snapshot);
            File.WriteAllText(Path.Combine(pending, "sample.json"), metadata.ToString());
            Directory.Move(pending, path);
        }
        finally
        {
            if (Directory.Exists(pending)) Directory.Delete(pending, true);
        }
    }

    /// <summary>只随实验存活的累计流量。按样本相减即可还原每段的出生、死亡和交接。</summary>
    private readonly Dictionary<string, double> flows = new();

    /// <summary>按事件的实际人数记一次，批量交割不展开个人。</summary>
    internal void Flow(string key, int count = 1)
    {
        if (count <= 0) return;
        flows.TryGetValue(key, out double prior);
        flows[key] = prior + count;
        Session.Add(key, count);
    }

    /// <summary>现场退场可能仅是销毁替身或切层，只有原版计死才进入死亡账。</summary>
    internal void Departed(Actor actor, bool died, AttackType cause)
    {
        if (!actor.asset.civ) return;
        if (!died) { Flow("vital.exit"); return; }
        Flow("vital.dead.native");
        var attacker = actor.attackedBy;
        if (attacker != null && attacker.isActor() && attacker.a?.asset != null)
        {
            Flow("lastAttacker." + attacker.a.asset.id);
            if (actor.city != null && actor.current_tile?.zone?.city == actor.city) Flow("vital.atHome");
        }
        Flow("cause.native." + cause);
        if (actor.isBaby()) Flow("vital.dead.child");
        if (actor.TryReadExtend(out var owner) && owner.HasCultisys<Xian>()) Flow("vital.dead.student");
    }

    /// <summary>入口与可推进次数分开统计，不为跟踪而创建人物资料。</summary>
    internal void ActionWindow(Actor actor)
    {
        if (!actor.asset.civ || !actor.isAlive()) return;
        windows++;
        if (actor.is_moving) walking++;
        if (actor.timer_action >= 0) blocked++;
        if (!actor._update_done && !actor._beh_skip && !actor.is_unconscious &&
            !actor._has_status_possessed && actor.asset.has_ai_system) actionable++;
    }

    /// <summary>只在实验会话内累积，行走和等待可以重合。</summary>
    private long windows, walking, blocked, actionable;

    private void Detach()
    {
        Active = null;
    }

    private void Progressed(ProgressionCommittedEvent evt)
    {
        Actor actor = evt.Actor.Base;
        Session.Record($"advance.{evt.Mode}.{evt.Kind}", actor.id);
        Session.Record($"transition.{evt.Mode}.{evt.TransitionId}", actor.id);
        if (evt.Mode != ProgressionMode.Natural || !actor.asset.civ) return;
        Session.Record($"resident.{evt.Kind}", actor.id, amount: actor.getAge());
        Progress(actor, "growth." + evt.TransitionId, 1);
        if (evt.Cultisys != Cultisyses.Xian) return;
        if (evt.Kind == ProgressionKind.Major)
        {
            Session.Add("age.sum." + evt.ToLevel, actor.getAge());
            Session.Add("age.count." + evt.ToLevel);
            double now = World.world.getCurWorldTime();
            if (entered.TryGetValue(actor.id, out double arrival))
            {
                Session.Add("stay.sum." + evt.FromLevel, now - arrival);
                Session.Add("stay.count." + evt.FromLevel);
            }
            entered[actor.id] = now;
        }
        if (readySince.TryGetValue(actor.id, out double since))
        {
            Session.Add("ready.elapsed", Math.Max(0, World.world.getCurWorldTime() - since));
            Session.Add("ready.completed");
            readySince.Remove(actor.id);
        }
    }

    private void Produced(ProductionCompletedEvent evt)
    {
        bool talisman = evt.Process == ArtifactProductionProcesses.TalismanCrafting;
        string category = talisman ? "talisman" : evt.Process;
        string product = evt.Product.TryGetComponent(out Elixir pill) ? "pill." + pill.Type.effect_type :
            talisman ? "talisman" : "artifact";
        Finished(evt.Product, evt.Producer.Base, product);
        Session.Record("made." + category, evt.Producer.Base.id, evt.Product.Pid, evt.OutputCount);
        Session.Add("output." + category, evt.OutputCount);
    }

    private void Paid(long actor, IReadOnlyList<SkillCastPaymentEntry> rows) => Session.Record("payment", actor);

    /// <summary>按固定间隔普查。灵植和野生单位单列，居民成长只统计仍活着的文明人物。</summary>
    private void Census(Dictionary<string, double> state, bool track)
    {
        void Count(string key)
        {
            state.TryGetValue(key, out double count);
            state[key] = count + 1;
        }
        if (track)
        {
            state["actions.seen"] = windows;
            state["actions.travel"] = walking;
            state["actions.wait"] = blocked;
            state["actions.ready"] = actionable;
            state["heap.sample"] = GC.GetTotalMemory(false);
        }
        foreach (var flow in flows) state[flow.Key] = flow.Value;
        int ready = 0;
        sects.Clear();
        living.Clear();
        state["population"] = state["members"] = state["hungry"] = 0;
        if (Session.Diagnose)
        {
            state["eligible.sect"] = state["realm.alchemy"] = state["home.alchemy"] = 0;
            state["recipe.alchemy"] = state["realm.refine"] = state["home.refine"] = 0;
        }
        long grouped = Autonomy.PopulationRegister.DisplacedCount() + Autonomy.PopulationRegister.DomainCount(), named = 0;
        foreach (City place in World.world.cities.list)
        {
            if (track) Autonomy.PopulationRegister.Observe(place, state);
            grouped += Autonomy.PopulationRegister.Count(place);
            named += Autonomy.PopulationRegister.Independent(place);
        }
        state["population"] += grouped;
        state["population.households"] = grouped - named;
        state["population.individuals"] = named;
        state["cities"] = World.world.cities.list.Count;
        for (int level = 0; level <= Const.XianLevels.Huashen; level++) state["xian." + level] = 0;
        foreach (Actor actor in World.world.units.getSimpleList())
        {
            if (actor == null || !actor.isAlive()) continue;
            if (!actor.asset.civ)
            {
                Count(actor.asset == Actors.Plant ? "plant" : "wild");
                continue;
            }
            Count("population");
            if (track)
            {
                if (actor.isBaby()) Count("census.children");
                else if (actor.isWarrior()) Count("census.soldiers");
                else Count("census.adults");
                if (actor.ai.task == null) Count("census.between");
                else if (actor.is_moving) Count("census.travel");
                else if (actor.timer_action > 0) Count("census.wait");
                else Count("census.working");
            }
            if (actor.needsFood() && actor.isStarving()) Count("hungry");
            if (!actor.TryGetExtend(out var owner)) continue;
            if (owner.sect != null)
            {
                sects.Add(owner.sect.id);
                Count("members");
            }
            if (owner.TryGetComponent(out Knight knight)) Count("knight." + knight.level);
            if (owner.TryGetComponent(out Magic magic))
            {
                Count("magic." + magic.level);
                Count(actor.isBaby() ? "magic.child" : "magic.adult");
            }
            if (!owner.TryGetComponent(out Xian xian)) continue;
            Count("xian." + xian.level);
            if (!Session.Diagnose) continue;
            living.Add(actor.id);
            bool focus = actor.id == Session.Focus;
            if (focus) state["focus.wakan"] = xian.wakan;
            if (xian.level >= Const.XianLevels.Jindan)
            {
                Count("realm.alchemy");
                if (actor.hasHouse()) Count("home.alchemy");
                if (owner.HasMaster<Libraries.ElixirAsset>()) Count("recipe.alchemy");
            }
            if (xian.level >= Const.XianLevels.Yuanying)
            {
                Count("realm.refine");
                if (actor.hasHouse()) Count("home.refine");
                if (owner.sect == null && SectRules.CanFoundSect(owner)) Count("eligible.sect");
            }
            checks.Clear();
            var next = Cultisyses.Xian.InspectProgression(owner, checks);
            foreach (var check in checks)
                if (check.Result is { } gateResult && gateResult.State != ProgressionGateState.Satisfied)
                    Count("missing." + check.Label);
            string gate = next.Gate.Reason ?? next.Gate.State.ToString();
            Count("gate." + gate);
            if (next.Gate.State is ProgressionGateState.Satisfied or ProgressionGateState.NeedsStart)
            {
                ready++;
                if (track && !readySince.ContainsKey(actor.id)) readySince[actor.id] = World.world.getCurWorldTime();
            }
            else if (track) readySince.Remove(actor.id);
            if (focus) state["focus.level"] = xian.level;
            if (!track) continue;
            string task = actor.ai.task?.id ?? "idle";
            Session.Add("task." + task);
            if (focus)
            {
                Session.Add("focus.task." + task);
                Session.Add("focus.gate." + gate);
            }
        }
        state["sects"] = sects.Count;
        if (!Session.Diagnose) return;
        state["ready"] = ready;
        if (!track) return;
        departed.Clear();
        foreach (long id in readySince.Keys)
            if (!living.Contains(id)) departed.Add(id);
        foreach (long id in departed) readySince.Remove(id);
        departed.Clear();
        foreach (long id in entered.Keys)
            if (!living.Contains(id)) departed.Add(id);
        foreach (long id in departed) entered.Remove(id);
    }
}
