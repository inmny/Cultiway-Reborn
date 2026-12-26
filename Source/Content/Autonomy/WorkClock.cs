using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Behaviours;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using System;
using System.Runtime.CompilerServices;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.Content.Libraries;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Visuals.ActorActions;

namespace Cultiway.Content.Autonomy;

/// <summary>只累计同一行为在岗的日历时间。切换工作、读档及跨界都从新一拍起算。</summary>
internal sealed class WorkClock
{
    private static readonly ConditionalWeakTable<Actor, WorkClock> clocks = new();
    /// <summary>仅用于已完成的无耗时准备。原版 ImmediateRun 自身不推进序号，每次交接必须严格前进。</summary>
    internal static BehResult Prepared(Actor actor, BehaviourActionActor completed)
    {
        var ai = actor.ai;
        if (ai?.task == null || ai.action != completed || actor.is_moving || actor.timer_action > 0 ||
            ai.action_index < 0 || ai.action_index + 1 >= ai.task.list.Count) return BehResult.Continue;
        ai.action_index++;
        return BehResult.ImmediateRun;
    }

    /// <summary>同一日历班次内的剩余天数。用绝对边界约束下次执行，不再重复扣掉已经过去的时间。</summary>
    internal static float NextInterval(double today, double remaining)
    {
        double shift = WorldCalendar.ShiftDays;
        double until = (Math.Floor(today / shift) + 1) * shift - today;
        if (until < .001) until += shift;
        return (float)(Math.Min(until, remaining) * WorldCalendar.DaySeconds);
    }

    /// <summary>只借给同一模拟时刻紧接着执行的行为，跨拍、换主修或换世界均重新评估。</summary>
    private (long Owner, int Map, double At, CultibookAsset Main, CultibookAsset Choice) proposal;

    internal static void Propose(Actor actor, CultibookAsset main, CultibookAsset choice) =>
        clocks.GetValue(actor, Create).proposal = (actor.id, Core.Performance.SimulationTime.Generation,
            Core.Performance.SimulationTime.DiagnosticTime, main, choice);

    /// <summary>同拍只复核资格。任何条件变化都回到原转修入口。</summary>
    internal static CultibookAsset TakeProposal(ActorExtend owner)
    {
        if (!clocks.TryGetValue(owner.Base, out var clock)) return null;
        var offer = clock.proposal;
        clock.proposal = default;
        return offer.Choice != null && offer.Owner == owner.Base.id && offer.Map == Core.Performance.SimulationTime.Generation &&
            offer.At == Core.Performance.SimulationTime.DiagnosticTime && owner.GetMainCultibook() == offer.Main &&
            owner.GetAvailableCultibooksForSwitch().Contains(offer.Choice) ? offer.Choice : null;
    }

    private double last;
    private long identity;
    private object action;
    private int generation;
    /// <summary>出发前已经尝试过快捷移动，下一次接续同一行程。任务结束立即释放。</summary>
    private int prepared = -1;

    internal static void Prepare(Actor actor, int tile)
    {
        var clock = clocks.GetValue(actor, Create);
        clock.identity = actor.id;
        clock.generation = Core.Performance.SimulationTime.Generation;
        clock.action = null;
        clock.prepared = tile;
    }

    internal static bool TakePrepared(Actor actor)
    {
        if (!clocks.TryGetValue(actor, out var clock) || clock.prepared < 0) return false;
        int tile = clock.prepared;
        clock.prepared = -1;
        return clock.identity == actor.id && clock.generation == Core.Performance.SimulationTime.Generation &&
            actor.beh_tile_target?.tile_id == tile;
    }

    /// <summary>最近一次工作受阻的原因。原任务的进度与重试条件互不覆盖。</summary>
    internal enum Hold { None, Food, Injury, Battle, Movement, Away, Terrain, Supply, Route }

    /// <summary>同一执行者同一工作的一次短期避让。跨图、跨界和对象复用后失效。</summary>
    private (object Job, long Owner, int Map, int Tile, double Until, Hold Reason) blocked;

    /// <summary>只有确实受阻才登记，重复选工不会延长旧期限。</summary>
    internal static void Defer(Actor actor, object job, Hold reason, int tile, double days)
    {
        var clock = clocks.GetValue(actor, Create);
        if (clock.preferred.Tile == tile) clock.preferred = default;
        clock.blocked = (job, actor.id, Core.Performance.SimulationTime.Generation, tile,
            WorldCalendar.Today + days, reason);
        Testing.SimulationLab.Active?.Session.Add("work.blocked." + reason);
    }

    /// <summary>读取仍被阻挡的目标，允许其他工作和地点继续。</summary>
    internal static Hold Blocked(Actor actor, object job, out int tile)
    {
        tile = -1;
        if (!clocks.TryGetValue(actor, out var clock)) return Hold.None;
        var state = clock.blocked;
        if (state.Job != job || state.Owner != actor.id || state.Map != Core.Performance.SimulationTime.Generation ||
            state.Until <= WorldCalendar.Today) return Hold.None;
        tile = state.Tile;
        return state.Reason;
    }

    /// <summary>一名活动者只保留最近确认收入的一个地点。不持有地块或人物的强引用。</summary>
    private (object Kind, long Owner, int Map, int Tile, double Time) preferred;

    /// <summary>只有真实交割可以更新成功地点。</summary>
    internal static void Remember(Actor actor, object kind)
    {
        if (actor.current_tile == null || kind == null) return;
        clocks.GetValue(actor, Create).preferred = (kind, actor.id, Core.Performance.SimulationTime.Generation,
            actor.current_tile.tile_id, WorldCalendar.Today);
    }

    /// <summary>跨界和退避期间不得复用原线索，候选仍需复核现场。</summary>
    internal static int Recall(Actor actor, object kind)
    {
        if (kind == null || !clocks.TryGetValue(actor, out var clock)) return -1;
        var point = clock.preferred;
        if (point.Kind != kind || point.Owner != actor.id || point.Map != Core.Performance.SimulationTime.Generation) return -1;
        double age = WorldCalendar.Today - point.Time;
        return age >= 0 && age < 360 ? point.Tile : -1;
    }

    /// <summary>离场时连同空间内的位置一起归还。</summary>
    internal static void Depart(Actor actor)
    {
        if (!clocks.TryGetValue(actor, out var clock)) return;
        clock.Reset();
        clock.blocked = default;
        clock.preferred = default;
        clock.proposal = default;
    }

    private WorkClock(Actor actor) => actor.ai.subscribeToTaskSwitch(Reset);

    /// <summary>不修改已经保存的剩余工作。</summary>
    private ActivityProgress progress;

    private void Reset()
    {
        action = null;
        prepared = -1;
        progress = null;
    }

    /// <summary>已开始的匀速工作在最后一次实际收益之后才能托管。换任务自动撤销本次输入。</summary>
    internal static void Track(Actor actor, string section, string component, string field, string remainingKey,
        float days, float daily, float maximum)
    {
        if (!clocks.TryGetValue(actor, out var clock) || clock.action == null || actor.ai.task == null) return;
        var work = clock.progress ??= new ActivityProgress();
        work.Section = section;
        work.Component = component;
        work.Field = field;
        work.Task = actor.ai.task.id;
        work.RemainingKey = remainingKey;
        work.Since = WorldCalendar.Today;
        work.Days = days;
        work.CalendarDays = true;
        work.Daily = daily;
        work.Maximum = maximum;
    }

    /// <summary>同一地图、人物和在岗任务才有权把进度交给档案。</summary>
    internal static ActivityProgress Capture(Actor actor) => clocks.TryGetValue(actor, out var clock) &&
        clock.identity == actor.id && clock.generation == Core.Performance.SimulationTime.Generation && actor.ai.task?.id == clock.progress?.Task
        ? clock.progress?.Snapshot() : null;

    /// <summary>记录本次到岗时刻，在同一人物和任务内只消费一次日历区间。</summary>
    internal static double TakeDays(Actor actor, object step, double remaining)
    {
        WorkClock clock = clocks.GetValue(actor, Create);
        double now = World.world.getCurWorldTime();
        int map = Core.Performance.SimulationTime.Generation;
        double elapsed = clock.identity == actor.id && clock.action == step && clock.generation == map && now > clock.last
            ? WorldCalendar.Interval(clock.last, now - clock.last).Worked(remaining) : 0;
        if (clock.identity != actor.id || clock.generation != map || clock.action != step) clock.progress = null;
        clock.identity = actor.id;
        clock.action = step;
        clock.generation = map;
        clock.last = now;
        return elapsed;
    }

    private static WorkClock Create(Actor actor) => new(actor);

    /// <summary>原版行为自然结束前释放上一道工序的时间戳。</summary>
    internal static void End(Actor actor)
    {
        if (clocks.TryGetValue(actor, out var clock)) clock.Reset();
    }
}

/// <summary>符纸、卷轴与研究共享计时。最后一道正式行为负责复查材料、支付和产出。</summary>
internal sealed class WorkshopTime(string kind, float days, ActorActionId posture = ActorActionId.Work) : BehaviourActionActor
{
    private readonly string key = "Cultiway.Work.Days." + kind;

    /// <summary>只在正式工序末尾读取预选术式，失去资格时让本次抄写失败。</summary>
    internal static string PreparedSpell(Actor actor, string kind)
    {
        string key = "Cultiway.Work.Days." + kind + ".spell";
        actor.data.get(key, out string spell, "");
        if (!string.IsNullOrEmpty(spell)) actor.data.set(key, "");
        return spell;
    }

    /// <summary>按日保存进度。中断后需要再次通过正式资格检查。</summary>
    public override BehResult execute(Actor actor)
    {
        actor.data.get(key, out float remaining, 0);
        if (remaining <= 0)
        {
            float skill = Crafting.Workload.Proficiency(actor, kind);
            float complexity = 1 + Math.Max(0, actor.GetExtend().GetPowerLevel() - 1) * .45f;
            if (kind is "seal" or "scroll")
            {
                var learned = actor.GetExtend();
                var selected = default(Entity);
                int count = 0;
                bool mana = kind == "scroll";
                foreach (var candidate in learned.GetLearnedSkillsInOrder())
                {
                    bool valid = mana ? BehCraftMagicScroll.CanCraftFromSkill(learned, candidate) :
                        learned.TryGetComponent(out Components.Xian xian) && BehCraftTalisman.CanEngrave(learned, candidate, xian.wakan);
                    if (!valid) continue;
                    if (++count == 1 || Randy.randomInt(0, count) == 0) selected = candidate;
                }
                if (selected.IsNull) return BehResult.Stop;
                string id = selected.GetComponent<SkillContainer>().SkillEntityAssetID;
                actor.data.set(key + ".spell", id);
                var recipe = ConsumableSpellSnapshot.Recipe(selected, mana);
                if (recipe != null) complexity += (float)Math.Sqrt(Math.Max(0, recipe.Cost)) / 8;
            }
            remaining = days * complexity / skill;
            Testing.SimulationLab.Active?.Session.Record("work.start." + kind, actor.id);
        }
        float rate = Testing.SimulationLab.Rate("work", actor);
        remaining = Math.Max(0, remaining - (float)WorkClock.TakeDays(actor, this, remaining / rate) * rate);
        actor.data.set(key, remaining);
        if (remaining <= 0)
        {
            WorkClock.End(actor);
            return BehResult.Continue;
        }
        actor.timer_action = ActivityProgress.WakeAfter(remaining, TimeScales.SecPerDay, 2, remaining, rate);
        ActorActions.Play(actor, posture, ActorActionSource.Activity, duration: actor.timer_action + .1f);
        return BehResult.RepeatStep;
    }
}
