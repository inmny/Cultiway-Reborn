using Cultiway.Core.Visuals.ActorActions;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content.Behaviours;

/// <summary>
/// 让魔法师按智力和元素亲和持续研读一份实体魔法卷轴。
/// </summary>
public sealed class BehStudyMagicScroll : BehaviourActionActor
{
    private const float TickInterval = 1f;

    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        var actor = pObject.GetExtend();
        if (!actor.HasCultisys<Magic>()) return BehResult.Stop;

        ref var magic = ref actor.GetCultisys<Magic>();
        ref var state = ref actor.GetOrAddComponent<MagicScrollStudyState>();
        if (MagicScrollStudyService.IsAwaitingCast(actor, state)) return BehResult.Stop;
        if (!MagicScrollStudyService.TryResolveStudy(actor, state, out var candidate))
        {
            MagicScrollStudyService.ClearState(ref state);
            if (!MagicScrollStudyService.TrySelectStudyCandidate(actor, out candidate))
                return BehResult.Stop;

            state.Scroll = candidate.Scroll;
            state.Replacement = candidate.Replacement;
        }

        if (state.SessionRemaining <= 0f)
        {
            state.SessionDaySeconds = TimeScales.SecPerDay;
            state.SessionRemaining = (magic.CurrLevel + 1) *
                                     Randy.randomFloat(MagicSetting.MeditateSessionMinMonths,
                                         MagicSetting.MeditateSessionMaxMonths) * TimeScales.SecPerMonth;
        }

        var intelligence = Mathf.Max(0f, pObject.stats[S.intelligence]);
        float daily = intelligence * candidate.Affinity / 360f * Testing.SimulationLab.Rate("study", pObject);
        state.Progress += Autonomy.WorkClock.Study(pObject, this, ref state.SessionRemaining, ref state.SessionDaySeconds, daily);
        if (state.Progress >= candidate.Difficulty)
        {
            var completed = MagicScrollStudyService.CompleteStudy(actor, state);
            MagicScrollStudyService.ClearState(ref state);
            return completed ? BehResult.Continue : BehResult.Stop;
        }

        if (state.SessionRemaining <= 0f)
        {
            state.SessionRemaining = 0f;
            return BehResult.Continue;
        }

        pObject.timer_action = Autonomy.WorkClock.Wake(state.SessionRemaining / state.SessionDaySeconds,
            TickInterval, candidate.Difficulty - state.Progress, daily);
        ActorActions.Play(pObject, ActorActionId.Study, ActorActionSource.Activity, duration: pObject.timer_action + .02f);
        return BehResult.RepeatStep;
    }
}
