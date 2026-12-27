using Cultiway.Content.Autonomy;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>驯养经历随坐骑。契约信任随双方，换主人仍要重新照料。</summary>
internal static class RidingPractice
{
    /// <summary>累计有效练习次数，封顶后不再扣费。</summary>
    private const string Lessons = "cw.bond.lessons";
    /// <summary>防止不同活动在同一时段重复给经验。</summary>
    private const string Last = "cw.bond.lastLesson";

    /// <summary>每次只读本次参与的坐骑。</summary>
    internal static int Count(Actor beast)
    {
        beast.data.get(Lessons, out int value, 0);
        return Mathf.Clamp(value, 0, 60);
    }

    /// <summary>换场只换算上次训练的时刻，不把新世界的时间差当作休息。</summary>
    internal static void Shift(ActorExtend owner, double delta)
    {
        owner.Base.data.get(Lessons, out int count, 0);
        if (count <= 0) return;
        owner.Base.data.get(Last, out float last, 0);
        owner.Base.data.set(Last, (float)(last + delta));
    }

    /// <summary>合练前先核对人、兽、体力和食物。只在自己的城市领取尚未预定的实物。</summary>
    internal static bool Train(Actor keeper)
    {
        if (keeper?.data == null || !keeper.isAlive() || keeper.has_attack_target || keeper.under_forces ||
            !keeper.TryGetExtend(out var owner) || !owner.TryGetComponent(out Riding ride) ||
            ride.Unsteady || SpiritBond.Other(keeper) is not { } beast || beast.id != ride.Companion ||
            beast.has_attack_target || beast.under_forces || CombatControl.BlocksMovement(keeper) ||
            CombatControl.BlocksMovement(beast) || ModClass.I.SubWorldManager.IsAway(keeper) ||
            ModClass.I.SubWorldManager.IsAway(beast)) return false;
        if (!Learn(keeper, beast, true)) return false;
        owner.GetComponent<Riding>().Training = Count(beast) / 60f;
        return true;
    }

    /// <summary>洞天没有主城补给，不能从停放地的仓库扣粮。</summary>
    internal static void Travel(Actor keeper, Actor beast, ref Riding ride)
    {
        if (!ride.FinishLeg() || CombatControl.BlocksMovement(keeper) || CombatControl.BlocksMovement(beast)) return;
        if (Learn(keeper, beast, false)) ride.Training = Count(beast) / 60f;
    }

    /// <summary>编队训练与非战斗行程共用消耗、间隔和上限。</summary>
    internal static bool Learn(Actor keeper, Actor beast, bool home)
    {
        int previous = Count(beast);
        float now = (float)ModClass.I.SubWorldManager.TimeOf(beast);
        beast.data.get(Last, out float last, -10);
        if (previous >= 60 || now - last < 4.9f || !keeper.hasEnoughStamina(2)) return false;
        var gear=keeper.GetExtend();
        int exertion = beast.getMaxStamina() > 0 ? 2 : 0;
        if (exertion>0 && RidingSystem.HasSeat(keeper) &&
            RidingSystem.Gear(gear,Components.MaterialStructure.Rack)>.5f) exertion--;
        if (!beast.hasEnoughStamina(exertion)) return false;
        if (beast.isHungry())
        {
            var city = keeper.city;
            if (!home || city == null || keeper.current_tile.zone?.city != city || beast.subspecies == null ||
                city.getFoodItem(beast.subspecies) is not { } food || SettlementStock.Withdraw(city, food.id, 1) != 1)
                return false;
            beast.consumeFoodResource(food);
        }
        keeper.spendStamina(2);
        if (RidingSystem.HasSeat(keeper))
        {
            RidingSystem.Gear(gear,Components.MaterialStructure.Reins,true);
            RidingSystem.Gear(gear,Components.MaterialStructure.Rack,true);
        }
        beast.spendStamina(exertion);
        beast.data.set(Last, now);
        beast.data.set(Lessons, previous + 1);
        beast.addExperience(1);
        return true;
    }

    /// <summary>同队先按最大承托跨度留空。步兵保持原格距，不按物种或兵器分排。</summary>
    internal static int Spacing(Actor person, int standard)
    {
        if (person == null || !RidingSystem.Pairs.ContainsKey(person.id) ||
            !person.TryGetExtend(out var owner) || !owner.TryGetComponent(out Riding ride)) return standard;
        return Mathf.Max(standard, Mathf.CeilToInt(Mathf.Max(ride.Back.Span, ride.Back.Step) + .5f));
    }
}
