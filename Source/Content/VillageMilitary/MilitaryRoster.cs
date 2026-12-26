using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.VillageDuties;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.VillageMilitary;

/// <summary>个人兵种，民兵只用于未入伍的后备村民。</summary>
public enum SoldierBranch { Militia, Infantry, Archer, Blade, Barbarian, Breaker, Cultivator, Mage, Knight }

/// <summary>军制分配的小队职责。</summary>
public enum SquadDuty { Line, Ranged, Mobile, Support, Special }

/// <summary>个人的长期兵种和整编时确定的外观。</summary>
public sealed class SoldierPost
{
    /// <summary>决定村庄补发类别。</summary>
    public SoldierBranch Branch;
    /// <summary>玩家指定个人常规兵种后，整编不覆盖其选择。</summary>
    public bool Assigned;
    /// <summary>首个缺装时刻，负数表示已配齐。</summary>
    public double WaitingSince = -1;
    /// <summary>上次安全整编时确认的文化军装。</summary>
    public string Skin = "warrior_1";
    /// <summary>首次编队时清理已有外观缓存。</summary>
    [JsonIgnore] internal bool SkinApplied;
    /// <summary>最近一次安全整编匹配到的阵位，零表示按普通规则分配。</summary>
    [JsonIgnore] internal int PlannedKind;
    /// <summary>同一套资源决定贴图和阵位，骑士职业不改变体型。</summary>
    [JsonIgnore] public int Cells => Skin switch
    {
        "warrior_chunqiu" => 4,
        "warrior_yuan" or "warrior_ming" or "warrior_qing" => 2,
        _ => 1
    };
}

/// <summary>按真实军籍决定各队职责、个人兵种及村内装备需求。</summary>
internal static class MilitaryRoster
{
    /// <summary>各文化按十队计的阵列、远程、机动、支援、特种目标。</summary>
    private static readonly Dictionary<string, int[]> ratios = new()
    {
        ["1"] = [4,2,2,1,1], ["chunqiu"] = [5,2,1,1,1], ["tang"] = [4,2,2,1,1],
        ["song"] = [4,3,1,1,1], ["yuan"] = [2,2,4,1,1], ["ming"] = [4,2,1,2,1],
        ["qing"] = [3,2,3,1,1], ["modern"] = [3,3,2,1,1], ["fusang"] = [4,2,2,1,1],
        ["chaoxian"] = [4,3,1,1,1]
    };

    /// <summary>只查本村现役成员，贴图与装备回调中不创建编制。</summary>
    internal static SoldierPost Post(Actor actor)
    {
        if (actor?.city == null || !actor.isWarrior()) return null;
        var data = VillageMilitaryService.FindCachedState(actor.city.id);
        return data != null && data.Memberships.ContainsKey(actor.id) &&
            data.Posts.TryGetValue(actor.id, out var post) ? post : null;
    }

    /// <summary>读取现有风格，未知记录使用通用名。</summary>
    internal static string Style(Actor actor)
    {
        if (actor?.asset != Actors.EasternHuman || actor.culture == null) return "1";
        actor.culture.data.get(ContentCultureDataKeys.SkinID_int, out int index, -1);
        return EasternHumanSkinStyles.TryGetKey(index, out string key) && ratios.ContainsKey(key) ? key : "1";
    }

    /// <summary>按人数最大的余数补齐队数，保留至少一支阵列队。</summary>
    internal static int[] Counts(string style, int count)
    {
        var weights = ratios[style];
        var result = weights.Select(w => count * w / 10).ToArray();
        foreach (int i in Enumerable.Range(0, 5).OrderByDescending(i => count * weights[i] % 10).Take(count - result.Sum()))
            result[i]++;
        if (count > 0 && result[0] == 0)
        {
            result[Array.IndexOf(result, result.Max())]--;
            result[0]++;
        }
        return result;
    }

    /// <summary>依据游戏道具类别识别常规兵种。</summary>
    internal static SoldierBranch FromAsset(EquipmentAsset asset) => asset?.group_id switch
    {
        "spear" => SoldierBranch.Infantry, "bow" => SoldierBranch.Archer,
        "sword" => SoldierBranch.Blade, "axe" => SoldierBranch.Barbarian,
        "hammer" => SoldierBranch.Breaker, _ => SoldierBranch.Militia
    };

    /// <summary>只有本人已取得相应体系才能进入特种名册。</summary>
    internal static SoldierBranch Specialty(Actor actor)
    {
        var ext = actor.GetExtend();
        if (ext.HasCultisys<Xian>()) return SoldierBranch.Cultivator;
        if (ext.HasCultisys<Magic>()) return SoldierBranch.Mage;
        if (ext.HasCultisys<Knight>()) return SoldierBranch.Knight;
        return SoldierBranch.Militia;
    }

    /// <summary>检查主装备是否匹配。方士沿用已持有的可穿戴装备。</summary>
    internal static bool Matches(Actor actor, SoldierPost post, EquipmentAsset asset)
    {
        if (asset == null || asset.equipment_type != EquipmentType.Weapon) return false;
        return post.Branch switch
        {
            SoldierBranch.Cultivator => true,
            SoldierBranch.Mage => MagicStaffTools.IsStaff(asset),
            SoldierBranch.Knight => EquipmentValueService.MatchesMasteredKnightStyle(actor.GetExtend(), asset),
            _ => FromAsset(asset) == post.Branch
        };
    }

    /// <summary>只在安全时分配新职责，先保留能胜任该职责的原队。</summary>
    private static void AssignDuties(VillageMilitaryData data, string style)
    {
        var teams = data.Squads.Where(s => s.Members.Count > 0).ToList();
        int[] remaining = Counts(style, teams.Count);
        foreach (var team in teams)
        {
            if (remaining[(int)team.Duty] == 0) continue;
            remaining[(int)team.Duty]--;
        }
        var kept = Counts(style, teams.Count);
        foreach (var team in teams)
        {
            if (kept[(int)team.Duty]-- > 0) continue;
            int next = Array.FindIndex(remaining, n => n > 0);
            remaining[next]--;
            team.Duty = (SquadDuty)next;
        }
    }

    /// <summary>特种人员与普通队员成对交换，保留队长、人数和稳定槽位。</summary>
    private static void GroupSpecialists(VillageMilitaryData data)
    {
        var extra = new Queue<long>();
        var vacancies = new Queue<long>();
        foreach (var team in data.Squads)
        foreach (long id in team.Members.Keys)
        {
            if (id == team.Commander) continue;
            var actor = World.world.units.get(id);
            if (actor == null || !VillageDutyService.CanChangeAssignment(actor)) continue;
            bool special = Specialty(actor) != SoldierBranch.Militia;
            if (team.Duty == SquadDuty.Special && !special) vacancies.Enqueue(id);
            if (team.Duty != SquadDuty.Special && special) extra.Enqueue(id);
        }
        while (extra.Count > 0 && vacancies.Count > 0)
        {
            long a = extra.Dequeue(), b = vacancies.Dequeue();
            var from = data.Memberships[a];
            var to = data.Memberships[b];
            VillageMilitaryService.Cancel(from);
            VillageMilitaryService.Cancel(to);
            from.Members[b] = from.Members[a];
            to.Members[a] = to.Members[b];
            from.Members.Remove(a);
            to.Members.Remove(b);
            data.Memberships[a] = to;
            data.Memberships[b] = from;
            data.AppointmentsDirty = data.FormationDirty = true;
        }
    }

    /// <summary>确定新兵的长期方向，保留常规兵已有的对应装备。</summary>
    private static SoldierBranch Recruit(Actor actor, VillageSquad squad)
    {
        var branch = FromAsset(actor.equipment?.weapon?.getItem()?.getAsset());
        if (squad.Duty == SquadDuty.Ranged) return SoldierBranch.Archer;
        if (branch != SoldierBranch.Militia) return branch;
        if (squad.Duty == SquadDuty.Mobile) return SoldierBranch.Blade;
        return (squad.Members[actor.id] % 5) switch
        {
            2 => SoldierBranch.Blade, 3 => SoldierBranch.Barbarian, 4 => SoldierBranch.Breaker,
            _ => SoldierBranch.Infantry
        };
    }

    /// <summary>只允许安全状态下调任现役常规兵。切换时保留身上装备并重新申请。</summary>
    internal static bool Assign(Actor actor, SoldierBranch branch)
    {
        var post = Post(actor);
        if (post == null || branch is < SoldierBranch.Infantry or > SoldierBranch.Breaker ||
            post.Branch >= SoldierBranch.Cultivator || !VillageDutyService.CanChangeAssignment(actor) ||
            Specialty(actor) != SoldierBranch.Militia) return false;
        if (post.Branch != branch)
        {
            VillageMilitaryService.Get(actor.city).BattleOffsets.Clear();
            post.Branch = branch;
            post.WaitingSince = Matches(actor, post, actor.equipment?.weapon?.getItem()?.getAsset())
                ? -1 : World.world.getCurWorldTime();
        }
        post.Assigned = true;
        VillageMilitaryService.Invalidate(actor.city);
        return true;
    }

    /// <summary>按名册更新编制，轮查职业，派发时复核物品和人物。</summary>
    internal static void Update(City city, VillageMilitaryData data, List<Actor> active)
    {
        bool changed = data.AppointmentsDirty || data.Posts.Count != data.Memberships.Count;
        if (changed)
        {
            data.BattleOffsets.Clear();
            foreach (long id in data.Posts.Keys.Where(id => !data.Memberships.ContainsKey(id)).ToArray())
                data.Posts.Remove(id);
        }
        if (active.Count == 0) { data.Waiting.Clear(); return; }
        string style = Style(city.army?.getCaptain() ?? active[0]);
        data.DutyPending |= changed || data.LastStyle != style || data.LastSquadCount != data.Squads.Count;
        bool arrange = data.DutyPending && data.AttackAssemblyId == 0 && !data.Squads.Any(s => s.Battle.Manual)
            && active.All(VillageDutyService.CanChangeAssignment);
        if (arrange)
        {
            AssignDuties(data, style);
            foreach (var post in data.Posts.Values) post.PlannedKind = 0;
            if (data.DistrictArmy) FormationStaffing.AssignLocalRoles(data);
            else if (data.Policy.CustomFormation != null) FormationStaffing.Arrange(data);
            else GroupSpecialists(data);
            data.BattleOffsets.Clear();
            data.DutyPending = false;
            data.LastStyle = style;
            data.LastSquadCount = data.Squads.Count;
            changed = true;
        }
        int start = data.SupplyCursor % active.Count;
        double now = World.world.getCurWorldTime();
        data.Waiting.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            var actor = active[(start + i) % active.Count];
            if (!data.Memberships.TryGetValue(actor.id, out var squad)) continue;
            bool fresh = !data.Posts.TryGetValue(actor.id, out var post);
            if (fresh) data.Posts[actor.id] = post = new SoldierPost();
            if (fresh || (changed || i < 16) && !squad.Battle.Manual && VillageDutyService.CanChangeAssignment(actor))
            {
                var special = Specialty(actor);
                var branch = special != SoldierBranch.Militia ? special :
                    !post.Assigned && post.PlannedKind is >= 1 and <= 5 ? (SoldierBranch)post.PlannedKind :
                    fresh || post.Branch == SoldierBranch.Militia || post.Branch >= SoldierBranch.Cultivator ||
                    !post.Assigned && arrange && squad.Duty == SquadDuty.Ranged
                        ? Recruit(actor, squad) : post.Branch;
                if (!arrange && (post.Branch >= SoldierBranch.Cultivator) != (branch >= SoldierBranch.Cultivator))
                    data.DutyPending = true;
                if (branch != post.Branch)
                {
                    data.BattleOffsets.Clear();
                    post.Branch = branch; post.WaitingSince = -1; post.Assigned = false;
                }
                string key = Style(actor);
                bool mounted = post.PlannedKind > 0 ? post.PlannedKind is FormationSlot.Horse or FormationSlot.Cart :
                    squad.Duty == SquadDuty.Mobile;
                if (!mounted && key is "chunqiu" or "yuan" or "ming" or "qing") key = "1";
                string skin = "warrior_" + key;
                if (actor.asset == Actors.EasternHuman && Array.IndexOf(actor.asset.skin_warrior, skin) < 0) skin = "warrior_1";
                if (!post.SkinApplied || post.Skin != skin)
                {
                    data.BattleOffsets.Clear();
                    post.Skin = skin;
                    post.SkinApplied = true;
                    if (actor.asset == Actors.EasternHuman) actor.clearSprites();
                }
            }
            if (actor.equipment == null) continue;
            Item item = actor.equipment.weapon.getItem();
            if (Matches(actor, post, item?.getAsset())) { post.WaitingSince = -1; continue; }
            if (post.WaitingSince < 0) post.WaitingSince = now;
            if (item?.isCursed() != true && actor.inOwnCityBorders() && VillageDutyService.CanChangeAssignment(actor)
                && actor.understandsHowToUseItems()) data.Waiting.Add(actor.id);
        }
        data.SupplyCursor = (start + 16) % active.Count;
        if (data.Waiting.Count == 0) return;
        var stock = city.getEquipmentList(EquipmentType.Weapon);
        if (stock.Count == 0) return;
        data.Waiting.Sort((a,b) =>
        {
            int order = data.Posts[a].WaitingSince.CompareTo(data.Posts[b].WaitingSince);
            return order == 0 ? a.CompareTo(b) : order;
        });
        var available = new HashSet<SoldierBranch>();
        foreach (long item in stock) available.Add(FromAsset(World.world.items.get(item)?.getAsset()));
        int issued = 0;
        foreach (long id in data.Waiting)
        {
            if (stock.Count == 0 || issued == 4) break;
            var actor = World.world.units.get(id);
            var branch = data.Posts[id].Branch;
            if (branch < SoldierBranch.Cultivator && !available.Contains(branch)) continue;
            var returned = FromAsset(actor.equipment.weapon.getItem()?.getAsset());
            if (!City.giveItem(actor, stock, city)) continue;
            available.Add(returned);
            issued++;
        }
    }
}
