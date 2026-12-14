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
using Cultiway.Core.Visuals.ActorActions;

namespace Cultiway.Content.Autonomy;

/// <summary>只累计同一行为在岗的日历时间。切换工作、读档及跨界都从新一拍起算。</summary>
internal sealed class WorkClock
{
    private static readonly ConditionalWeakTable<Actor, WorkClock> clocks = new();
    private double last;
    private long identity;
    private object action;
    private int generation;

    private WorkClock(Actor actor) => actor.ai.subscribeToTaskSwitch(Reset);

    /// <summary>不修改已经保存的剩余工作。</summary>
    private void Reset() => action = null;

    /// <summary>按日历变更历史换算有效时长，再用当前日长交给已有收益公式。</summary>
    internal static float Take(Actor actor, object step)
    {
        WorkClock clock = clocks.GetValue(actor, Create);
        double now = World.world.getCurWorldTime();
        int map = Core.Performance.SimulationTime.Generation;
        float elapsed = clock.identity == actor.id && clock.action == step && clock.generation == map && now > clock.last
            ? (float)(WorldCalendar.MonthsSince(clock.last) * TimeScales.SecPerMonth) : 0;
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
        float elapsed = WorkClock.Take(actor, this) * Testing.SimulationLab.Rate("work", actor);
        remaining = Math.Max(0, remaining - elapsed / TimeScales.SecPerDay);
        actor.data.set(key, remaining);
        if (remaining <= 0)
        {
            WorkClock.End(actor);
            return BehResult.Continue;
        }
        actor.timer_action = Math.Min(2, remaining * TimeScales.SecPerDay / Testing.SimulationLab.Rate("work", actor));
        ActorActions.Play(actor, posture, ActorActionSource.Activity, duration: actor.timer_action + .1f);
        return BehResult.RepeatStep;
    }
}
