using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>吞噬和临时发狂仅在主世界的模拟线程结算，沿用人物名册限量轮转。</summary>
internal static class PotionWildlife
{
    /// <summary>按实际智慧判断，排除船只、召唤护卫以及已经走上其他修行道路的生物。</summary>
    internal static bool Eligible(Actor a)
    {
        if (a.asset.is_boat || a.asset == Actors.Wagon || a.isSapient() || PotionEffects.Summoning) return false;
        var p = PotionWorld.Get(a);
        if (p != null) return p.Wild;
        foreach (var guard in PotionWorld.Book.Guards.Values) if (guard.Unit == a.id) return false;
        return !Cultisyses.HasAnyCultisys(a.GetExtend());
    }

    /// <summary>地面拾取由现场距离检查，猎杀只吞本次新增的份额。</summary>
    internal static bool Eat(Actor a, WorldTile tile, int start = 0, bool attractedOnly = false)
    {
        if (!GeneralSettings.EnableSkillSystems || !PotionWorld.Present(a) ||
            a.hasStatus("sleeping") || a.hasStatus("stunned") || !Eligible(a)) return false;
        var before = PotionTitle.Read(a.id, PotionWorld.Get(a));
        if (!PotionWorld.Book.Devour(a.id, tile.tile_id, PotionWorld.Now, start, attractedOnly)) return false;
        PotionWorld.Track(a.id);
        a.setStatsDirty();
        PotionTitle.Announce(a, before);
        return true;
    }

    /// <summary>吞噬者和高序列共用三十秒判定。发狂期间暂停自主施法，不写入永久疯狂特性或更换阵营。</summary>
    internal static void Tick(Actor a, Drinker p)
    {
        double now = PotionWorld.Now;
        bool controlled = ControllableUnit.isControllingUnit(a);
        if (p.FrenzyTarget != 0 && p.FrenzyUntil <= now && !controlled)
        {
            if (a.has_attack_target && a.attack_target?.a?.data?.id == p.FrenzyTarget)
                a.clearAttackTarget();
            p.FrenzyTarget = 0;
        }
        if (controlled || a.hasStatus("stunned") || a.hasStatus("sleeping")) return;
        if (now >= p.CheckAt)
        {
            p.CheckAt = now + 30;
            double risk = PotionWorld.Book.Instability(a.id, p);
            if (risk > 0 && Randy.randomChance((float)risk))
            {
                p.FrenzyUntil = now + 12;
                p.Next = System.Math.Max(p.Next, p.FrenzyUntil);
            }
        }
        if (now < p.FrenzyUntil && !a.asset.skip_fight_logic)
        {
            Actor closest = null;
            float best = 64;
            foreach (var other in CombatTargeting.CandidateChunks(a.current_position, 8))
            {
                if (other == a || !PotionWorld.Present(other) || !a.canAttackTarget(other)) continue;
                float distance = (a.current_position - other.current_position).sqrMagnitude;
                if (distance >= best) continue;
                closest = other;
                best = distance;
            }
            if (closest != null)
            {
                a.setAttackTarget(closest);
                p.FrenzyTarget = closest.id;
            }
        }
        if (p.Wild && p.Next <= now) PotionAbilities.Work(a, p);
    }
}
