using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.ActorAI;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Systems.Render;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content.Behaviours;

/// <summary>
///     魔法冥想行为：按月闭关修炼，参考仙道闭关范式。
///     每次冥想随机闭关 (等级+1)×(1~3) 个月，期间按精神力上限和先天神识资质持续积累精神力；
///     精神力满后结束冥想，实际进阶由统一进阶任务处理。不从地图抽取灵气，原地冥想即可。
/// </summary>
public class BehMagicMeditate : BehaviourActionActor
{
    /// <summary>冥想收益和剩余闭关时间的更新间隔，单位为游戏秒。</summary>
    private const float TickInterval = 1f;

    /// <summary>推进一轮冥想，累积精神力，并在精神力满或本轮时长耗尽时退出任务。</summary>
    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        var ae = pObject.GetExtend();
        // 野外施法者没有城市，旧档同种生物也可能仍在修仙。
        if (!ae.HasCultisys<Magic>() || pObject.asset.civ && pObject.city == null ||
            !Core.Progression.ProgressionService.CanPractice(ae))
        {
            Autonomy.WorkClock.End(pObject);
            ActorActions.EndActivity(pObject, ActorActionId.Meditate);
            return BehResult.Stop;
        }
        ref var magic = ref ae.GetCultisys<Magic>();
        var max_spirit = pObject.stats[BaseStatses.MaxSpirit.id];
        // 读档或切层后可能只有体系而没有先天神识。无天赋者按基础速率冥想。
        float talent_multiplier = ae.TryGetComponent(out ValuableTalent talent) ? Mathf.Exp(talent.DivineSense) : 1f;

        pObject.data.get(ContentActorDataKeys.MagicMeditateDays, out var time, 0f);

        // 未开始本轮闭关：随机闭关时长 = (等级+1) × 随机(1~3) 月
        if (time <= 0f)
        {
            time = (magic.CurrLevel + 1)
                   * Randy.randomFloat(MagicSetting.MeditateSessionMinMonths, MagicSetting.MeditateSessionMaxMonths)
                   * TimeScales.DaysPerMonth;
            if (Ways.Rotate(ae)) time = Mathf.Min(time, TimeScales.DaysPerMonth);
            time = Autonomy.DailyWork.Period(pObject).Limit(time);
        }

        if (Autonomy.TrainingPlan.Unsafe(pObject))
        {
            Autonomy.WorkClock.End(pObject);
            ActorActions.EndActivity(pObject, ActorActionId.Meditate);
            return BehResult.Stop;
        }

        if (time > 0)
        {
            float days = (float)Autonomy.WorkClock.TakeDays(pObject, this, time);
            time -= days;
            float rate = Ways.Rate(ae, Cultisyses.Magic);
            float months = rate * days / TimeScales.DaysPerMonth;
            if (max_spirit > 0 && days > 0)
            {
                Ways.Practised(ae, Cultisyses.Magic, months);
                // 初次同修可能新增个人组件，重新取得迁移后的引用。
                magic = ref ae.GetCultisys<Magic>();
            }
            if (max_spirit > 0 && magic.level < Cultisyses.Magic.MaxUnlockedLevel)
            {
                magic.practice.Record(magic.level, months);
                if (days > 0 && magic.spirit >= max_spirit - .1f)
                    Autonomy.PersonalPlans.Main.Advanced(pObject, Autonomy.GrowthPath.Magic);
            }
            float elapsed = days * TimeScales.SecPerDay;

            // 主动冥想按精神力容量计算基础收益，先天神识只作为天赋乘子。
            float daily = rate * max_spirit * MagicSetting.MeditateSpiritGainRatioPerMonth * talent_multiplier *
                          (pObject.isBaby() ? .35f : 1f) / 30f;
            if (magic.spirit < max_spirit)
            {
                float gain = ActivityProgress.Gain(magic.spirit, max_spirit * (pObject.isBaby() ? .8f : 1f), daily, days);
                magic.spirit += gain;
                if (gain > 0f)
                {
                    CultivationPulseRenderSystem.ShowPractice(pObject, Cultisyses.Magic);
                    Autonomy.PersonalPlans.Main.Advanced(pObject, Autonomy.GrowthPath.Magic);
                    var lab = Testing.SimulationLab.Active;
                    lab?.Progress(pObject, "magic.seconds", elapsed);
                    lab?.Progress(pObject, "magic.gain", gain);
                    lab?.Progress(pObject, pObject.isBaby() ? "magic.child.seconds" : "magic.adult.seconds", elapsed);
                }
            }

            // 资源积累和进阶结算分离；满值后退出，让工作选择器调度统一进阶任务。
            if ((pObject.isBaby() || magic.practice.Ready(magic.level)) &&
                magic.spirit >= max_spirit * (pObject.isBaby() ? .8f : 1f) - 0.1f)
            {
                if (days>0 && magic.level>=4 && pObject.getMana()>=pObject.getMaxMana()) Concord.Prime(pObject);
                if (days > 0) Society.Academy.Lesson(ae);
                Autonomy.WorkClock.End(pObject);
                pObject.data.set(ContentActorDataKeys.MagicMeditateDays, 0f);
                return BehResult.Continue;
            }

            if (time > 0f)
            {
                pObject.data.set(ContentActorDataKeys.MagicMeditateDays, time);
                float cap = max_spirit * (pObject.isBaby() ? .8f : 1f);
                Autonomy.WorkClock.Track(pObject, "cultivation", nameof(Magic), nameof(Magic.spirit),
                    ContentActorDataKeys.MagicMeditateDays, time, daily, cap);
                float interval = Autonomy.WorkClock.Wake(time, TickInterval, magic.spirit >= cap - .1f ? daily * time : cap - magic.spirit, daily);
                pObject.timer_action = Core.Performance.SimulationPeriod.RepeatDelay(pObject, interval);
                ActorActions.Play(pObject, ActorActionId.Meditate, ActorActionSource.Activity, duration: interval + .02f);
                return BehResult.RepeatStep;
            }
        }

        // 本轮闭关时长用尽，等待 job 循环开启下一轮随机闭关
        pObject.data.set(ContentActorDataKeys.MagicMeditateDays, 0f);
        Autonomy.WorkClock.End(pObject);
        ActorActions.EndActivity(pObject, ActorActionId.Meditate);
        return BehResult.Continue;
    }
}
