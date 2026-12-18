using System;
using System.Collections.Generic;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Coordination;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

/// <summary>小队在本世界的士气、溃退进度及玩家指定的真实地块。</summary>
internal sealed class SquadBattle
{
    /// <summary>个人编号到主格与附格，未接管时为空。</summary>
    internal readonly Dictionary<long, int[]> Positions = new();
    /// <summary>有手动阵位时暂停本队常规调度。</summary>
    internal bool Manual => Positions.Count > 0;
    /// <summary>附近小队共享的临时遭遇阵，只保留在当前世界。</summary>
    internal VillageMilitaryActivities.Encounter Contact;
    /// <summary>小队士气，范围零到一。</summary>
    internal float Morale = 1;
    /// <summary>能维持的阵型比例。</summary>
    internal float Cohesion = 1;
    /// <summary>溃退期间优先脱离交战。</summary>
    internal bool Routed;
    /// <summary>上一轮按世界时间采样的时刻。</summary>
    private double sampled = -1;
    /// <summary>累计溃退压力。</summary>
    private float pressure;
    /// <summary>脱战且士气恢复的连续时长。</summary>
    private float safe;
    /// <summary>上轮生还人数。</summary>
    private int previous;
    /// <summary>近期损失产生的压力持续至此时。</summary>
    private double lostUntil;

    /// <summary>交还指挥不重置士气。</summary>
    internal void Release()
    {
        Contact = null;
        Positions.Clear();
    }

    /// <summary>只在主线程制作战斗快照时查询已经存在的小队。</summary>
    internal static (float cohesion, bool routed)? Status(Actor actor)
    {
        if (actor.city == null || actor.army == null) return null;
        var data = VillageMilitaryService.FindCachedState(actor.city.id);
        if (data == null || !data.Memberships.TryGetValue(actor.id, out var squad) ||
            !squad.Ordered && squad.Battle.Contact == null && !squad.Battle.Routed ||
            squad.ActivityId <= 0) return null;
        return (squad.Battle.Cohesion, squad.Battle.Routed);
    }

    /// <summary>按世界时间采样到位率和士气。只有实际接战并出现损失或局部劣势才会溃散。</summary>
    internal void Sample(VillageSquad squad, ICoordinatedActivityController controller)
    {
        double now = World.world.getCurWorldTime();
        if (sampled >= 0 && now - sampled < .24) return;
        float elapsed = sampled < 0 ? 0 : Mathf.Clamp((float)(now - sampled), 0, 1);
        sampled = now;
        int count = 0, ready = 0, fighting = 0, wounded = 0;
        float sum = 0, group = 1;
        foreach (var p in controller.View.Participants)
        {
            var actor = World.world.units.get(p.ActorId);
            if (actor == null || !actor.isAlive()) continue;
            count++;
            sum += CombatWorldService.ReadMorale(actor, out group);
            bool inPlace = p.Ready;
            if (actor.isFighting())
            {
                fighting++;
                if (actor.getHealth() < actor.getMaxHealth() * .5f) wounded++;
                // 接敌后由战斗任务移动，按真实阵位计算凝聚程度。
                if (!inPlace && actor.current_tile != null)
                {
                    if (Positions.TryGetValue(actor.id, out var cells))
                        inPlace = Toolbox.SquaredDistTile(actor.current_tile, World.world.tiles_list[cells[0]]) <= 2;
                    else if (Contact?.Slot(actor, now) is { } slot)
                        inPlace = Toolbox.SquaredDistTile(actor.current_tile, slot) <= 2;
                    else if (World.world.units.get(squad.DutyLeader)?.current_tile is { } flag)
                        inPlace = Toolbox.SquaredDistTile(actor.current_tile, flag) <= Math.Max(9, squad.Members.Count * 2);
                }
            }
            if (inPlace) ready++;
        }
        if (count == 0) return;
        if (previous > squad.Members.Count && fighting > 0) lostUntil = now + 4;
        previous = squad.Members.Count;
        Morale = Mathf.Clamp01(.3f * group + .7f * sum / count);
        Cohesion = Mathf.Min((float)ready / count, .2f + .8f * Morale);
        bool pressed = fighting > 0 && (now < lostUntil || wounded * 2 >= fighting || fighting > ready);
        pressure = Mathf.Clamp01(pressure + elapsed * (pressed && Morale < .4f && Cohesion < .42f
            ? Morale < .1f ? 1 : Morale < .25f ? .5f : .25f : -.5f));
        if (pressure >= 1) Routed = true;
        safe = fighting == 0 && Morale >= .6f ? safe + elapsed : 0;
        if (safe >= 5) { Routed = false; pressure = 0; }
    }
}
