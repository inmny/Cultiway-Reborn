using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class Concord
{
    /// <summary>槽位上的任务来自动作提供的运动方式，不查询兵种、武器名或招式编号。</summary>
    private enum Duty { Screen, Push, Volley }
    private readonly HashSet<long> acted = new();

    /// <summary>每人只看前后相邻的槽位。呼吸越相近，交接等待越短，不能叠加伤害。</summary>
    private float Interval(int index)
    {
        var a = team[index];
        float tempo = a.GetExtend().GetCultisys<Knight>().breath.Tempo;
        float best = 0;
        for (int i = Math.Max(0, index - 1); i <= Math.Min(team.Count - 1, index + 1); i++)
        {
            if (i == index || (Foot(a) - Foot(team[i])).sqrMagnitude > 20) continue;
            float other = team[i].GetExtend().GetCultisys<Knight>().breath.Tempo;
            best = Mathf.Max(best, 1 - Mathf.Abs(tempo - other));
        }
        return Mathf.Lerp(.52f, .19f, best);
    }

    /// <summary>先同排出锋，再依真实槽位轮射。其余成员能支撑几面就展开几面。</summary>
    private void Line()
    {
        if (beat == 0 && team.Count < 2) { Close("未成阵"); return; }
        if (beat == 0)
        {
            foreach (var a in team)
            {
                var move = Choice(a);
                if (move.duty == Duty.Volley) continue;
                var delta = Foot(foe) - Foot(a);
                if (move.duty == Duty.Push && move.id != null && Connected(a) && delta.sqrMagnitude > .25f &&
                    Vector2.Dot(delta.normalized, (Foot(foe) - anchor).normalized) > .55f)
                {
                    if (Invoke(a, move.id, 1)) { Charges++; acted.Add(a.id); }
                }
                else if (Domains.Open(a.GetExtend(), foe)) { Guards++; acted.Add(a.id); }
            }
            beat++;
            Result = "前排接战";
            due = Now + .32;
            return;
        }
        for (int i = 0; i < team.Count; i++)
        {
            var a = team[i];
            if (!acted.Add(a.id)) continue;
            var move = Choice(a);
            if (move.id == null || !Invoke(a, move.id, 1)) continue;
            if (move.duty == Duty.Volley) Shots++;
            else Charges++;
            Result = "轮换";
            due = Now + Interval(i);
            return;
        }
        Close(Charges + Guards + Shots == 0 ? "无合法出手" : "收阵");
    }

    /// <summary>临时以本人的出手权查询，不影响其他成员。</summary>
    private static bool Ready(ActorExtend owner, ActiveAbilityHandle handle)
    {
        issuing = owner.Base;
        try { return ActiveAbilityService.ResolveControlState(owner, handle).CanUse; }
        finally { issuing = null; }
    }

    /// <summary>只用本人实际所学和当前兵器能用的动作，优先在合法距离中接近最远端的冲刺。</summary>
    private (Duty duty, string id) Choice(Actor a)
    {
        var owner = a.GetExtend();
        float gap = Vector2.Distance(Foot(a), Foot(foe));
        var list = new List<ActiveAbilityHandle>();
        ActiveAbilityService.Collect(owner, list);
        string selected = null;
        Duty intent = Duty.Screen;
        float best = 0;
        foreach (var action in list)
        {
            if (action.ProviderId != KnightTechniqueAbilityProvider.ProviderId ||
                !KnightTechniqueCatalog.TryGet(action.EntryId, out var asset) || asset.ActiveUse == null) continue;
            var use = asset.ActiveUse.Maneuver;
            if (gap < use.Min || gap > use.Range || !Ready(owner, action)) continue;
            var role = use.Motion switch
            {
                KnightManeuver.Shot or KnightManeuver.LongShot or KnightManeuver.LaneShot or
                KnightManeuver.Fan or KnightManeuver.PulseShot or KnightManeuver.RainShot => Duty.Volley,
                KnightManeuver.Charge or KnightManeuver.RushStop or KnightManeuver.Advance or KnightManeuver.Skyfall => Duty.Push,
                _ => Duty.Screen
            };
            float score = role == Duty.Screen ? 0 : 1 + gap / Mathf.Max(1, use.Range);
            if (score <= best) continue;
            best = score;
            selected = action.EntryId;
            intent = role;
        }
        return (intent, selected);
    }
}
