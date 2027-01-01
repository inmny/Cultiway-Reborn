using System;
using System.Collections.Generic;
using Cultiway.Content.Persistence;
using Cultiway.Core;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>仅累计本世界内的实际交接结果。常规帧不创建诊断字符串。</summary>
    private enum Hold { Returned, Invalid, Budget, Observed, Danger, State, Goods, Health, Job, Role, Record, Term, Busy, Moving, Visible, Month, Expired, Conflict }
    /// <summary>交接首因和次数，单次检查只记一个结果。</summary>
    private static readonly long[] returns = new long[Enum.GetNames(typeof(Hold)).Length];
    /// <summary>分开记录原版出生、城册直接出生和已显化的人数。</summary>
    private static long nativeBorn, directBorn, admitted, checks;
    /// <summary>最近到达任务边界的人员，按编号去重，核对当前身份后再处理。</summary>
    private static readonly Queue<long> ready = new();
    /// <summary>已排队的编号，不持有退场对象。</summary>
    private static readonly HashSet<long> queued = new();
    /// <summary>切换地图时不保留另一张地图的候选。</summary>
    // 只延后后台轮询，任务结束、入屋、点击等显式事件始终可以立即复验。
    private static readonly Dictionary<long, (long City, double Until)> reviewAfter = new();
    private static readonly List<long> expiredChecks = new();
    private static double nextPrune;

    internal static bool ReviewReturn(Actor actor, double now)
    {
        if (actor?.data == null || actor.city == null) return false;
        long id = actor.id;
        if (reviewAfter.TryGetValue(id, out var guard) && guard.City == actor.city.id && guard.Until > now) return false;
        return TryReturn(actor, now);
    }

    private static void DeferReview(Actor actor, Hold reason, double now)
    {
        if (actor?.data == null) return;
        double delay = reason switch
        {
            Hold.Role or Hold.Record or Hold.Job => 2,
            Hold.State or Hold.Health or Hold.Goods => 1,
            Hold.Term or Hold.Danger or Hold.Busy => .5,
            _ => 0
        };
        if (delay > 0 && actor.city != null) reviewAfter[actor.id] = (actor.city.id, now + delay);
        else reviewAfter.Remove(actor.id);
    }

    private static void ResetExecution()
    {
        nextPrune = 0;
        reviewAfter.Clear();
        expiredChecks.Clear();
        ready.Clear();
        queued.Clear();
        Array.Clear(returns, 0, returns.Length);
        nativeBorn = directBorn = admitted = checks = 0;
    }

    /// <summary>调查时才复制计数，避免让日志量随居民数增长。</summary>
    internal static Dictionary<string, long> ExecutionCounts()
    {
        var result = new Dictionary<string, long>
        {
            ["Native"] = nativeBorn, ["Direct"] = directBorn, ["Admitted"] = admitted, ["Checks"] = checks
        };
        foreach (Hold reason in Enum.GetValues(typeof(Hold))) result[reason.ToString()] = returns[(int)reason];
        return result;
    }

    /// <summary>出生、完成工作和入屋只发出检查请求，原版回调内不撤出人物。</summary>
    internal static void ReadyToLeave(Actor actor)
    {
        if (actor?.data == null || actor.city == null || ready.Count >= 2048 || !queued.Add(actor.id)) return;
        ready.Enqueue(actor.id);
    }

    /// <summary>同一批新生儿可分多帧处理。上一次交接失败者仍在普通轮询范围内。</summary>
    internal static void DrainReady(double now)
    {
        if (now >= nextPrune)
        {
            nextPrune = now + 4;
            expiredChecks.Clear();
            foreach (var entry in reviewAfter) if (entry.Value.Until <= now) expiredChecks.Add(entry.Key);
            foreach (long id in expiredChecks) reviewAfter.Remove(id);
        }
        int remaining = Math.Min(8, ready.Count);
        while (remaining-- > 0)
        {
            long id = ready.Dequeue();
            queued.Remove(id);
            var actor = World.world.units.get(id);
            if (actor?.city != null && actor.city.units.Count > ActiveQuota(actor.city)) TryReturn(actor, now);
        }
    }

    /// <summary>允许归档的原版表现。只声明已核查过的回调，换成外部委托后仍保留执行者。</summary>
    private static readonly HashSet<string> presentation = new(StringComparer.Ordinal)
    {
        "fell_in_love", "singing", "laughing", "swearing", "crying"
    };

    /// <summary>不允许在恢复时重放首次收益。持续机制、死亡、受击和解除回调必须留在原执行者上。</summary>
    /// <param name="asset">当前生效的状态资料。</param>
    private static bool CanSuspend(StatusAsset asset)
    {
        if (asset == null || asset.action_finish != null || asset.action_death != null || asset.action_get_hit != null)
            return false;
        if (asset.action == null && asset.action_on_receive == null) return true;
        return presentation.Contains(asset.id) && Original(asset.action) && Original(asset.action_on_receive);

        static bool Original(Delegate callback)
        {
            if (callback == null) return true;
            var source = callback.Method.DeclaringType;
            return (source == typeof(StatusLibrary) || source?.DeclaringType == typeof(StatusLibrary)) &&
                   callback.GetInvocationList().Length == 1;
        }
    }

    /// <summary>只持有计时或表现的居民可以继续查验任务、关系和地点。</summary>
    internal static bool TimersOnly(Actor actor)
    {
        if (!actor.hasAnyStatusEffect()) return true;
        foreach (var status in actor.getStatuses())
        {
            var asset = status.asset;
            if (!CanSuspend(asset) || status.is_finished ||
                !(status.getRemainingTime() > 0) || double.IsInfinity(status.getRemainingTime())) return false;
        }
        return true;
    }

    private sealed partial class Cohort
    {
        /// <summary>与原版状态管理器共用模拟秒截止时间，只有带计时状态的个人才分配。</summary>
        public Dictionary<string, double> Timers;
        /// <summary>生育休整按世界日保存。仅从实体退回的个人有值。</summary>
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
        public double RecoveryDay;
        /// <summary>下一次视觉脉冲相对到期时刻的偏移，切换世界时两者同步平移。</summary>
        public Dictionary<string, double> VisualOffsets;
    }

    /// <summary>重新归档时用本次状态替换旧票据，已解除的增益不会复发。</summary>
    private static void SaveTimers(Actor actor, Cohort row)
    {
        row.RecoveryDay = 0;
        row.Timers = null;
        row.VisualOffsets = null;
        foreach (var status in actor.getStatuses())
        {
            double remaining = status.getRemainingTime();
            if (status.asset.id == "afterglow")
            {
                row.RecoveryDay = WorldCalendar.Today + remaining / WorldCalendar.DaySeconds;
                continue;
            }
            row.Timers ??= new();
            row.Timers[status.asset.id] = World.world.getCurWorldTime() + remaining;
            if (status.asset.action == null) continue;
            row.VisualOffsets ??= new();
            row.VisualOffsets[status.asset.id] = status._action_timer - remaining;
        }
    }

    /// <summary>只有仍然有效的状态才占用原版状态槽。</summary>
    private static void ResumeTimers(Actor actor, Cohort row)
    {
        if (row.RecoveryDay > WorldCalendar.Today)
            actor.addStatusEffect("afterglow", (float)((row.RecoveryDay - WorldCalendar.Today) * WorldCalendar.DaySeconds), false);
        if (row.Timers == null) return;
        double now = row.LocalTime;
        foreach (var pair in row.Timers)
        {
            if (pair.Value <= now) continue;
            var asset = AssetManager.status.get(pair.Key);
            if (asset == null) continue;
            float duration = (float)(pair.Value - now);
            if (asset.action == null && asset.action_on_receive == null)
            {
                actor.addStatusEffect(asset, duration, false);
                continue;
            }
            // 还原已经生效的实例，不能再次执行获得时的幸福度、声音或任务取消。
            if (!actor.getStatusesDict().TryGetValue(pair.Key, out var status))
            {
                status = World.world.statuses.newStatus(actor, asset, duration);
                actor._active_status_dict.Add(pair.Key, status);
                actor._has_any_status_cached = true;
                actor.setStatsDirty();
            }
            else if (status.getRemainingTime() < duration) status.setDuration(duration);
            if (CanSuspend(asset) && asset.action_interval > 0 && row.VisualOffsets != null &&
                row.VisualOffsets.TryGetValue(pair.Key, out var offset))
            {
                double next = pair.Value - now + offset;
                if (next < 0) next += Math.Ceiling(-next / asset.action_interval) * asset.action_interval;
                status._action_timer = (float)next;
            }
        }
    }

    private sealed partial class Census
    {
        /// <summary>上次轮到的独立人物。读档继续轮转，避免有技能的人永远排在同一批之后。</summary>
        public long ReviewCursor;
    }

    /// <summary>共享原版和模组的正式选岗。只在有空额时给独立人物工作机会，复杂资格在人物实际接管后判断。</summary>
    private static bool ReviewCandidate(City city, Census book)
    {
        if (city.isInDanger() || book.Named == 0 || OnRoll(city) >= ActiveQuota(city)) return false;
        Cohort next = null;
        long distance = long.MaxValue;
        int year = (int)(book.Month / 12 + 1);
        foreach (var row in book.Residents)
        {
            if (row.Identity == null || row.HasDeadline || row.People != 1 || row.Invalid || row.Shortfall != 0 ||
                row.PoisonTicks > 0 || row.Wounds > 0 || year - row.Year < row.Adult) continue;
            long id = row.IdAt(0);
            long wait = id > book.ReviewCursor ? id - book.ReviewCursor : long.MaxValue - book.ReviewCursor + id;
            if (wait >= distance) continue;
            distance = wait;
            next = row;
        }
        if (next == null) return false;
        book.ReviewCursor = next.IdAt(0);
        book.Dirty = true;
        return Admit(city, book, next, city.getTile(), Activation.Employment) != null;
    }

    /// <summary>真实工作、玩家命令与战斗优先。空闲时间的长度仅用于短休，归档通过任务边界判断。</summary>
    private static Hold Handoff(Actor actor, double now)
    {
        if (actor?.data == null || !actor.isAlive() || actor.city == null || actor.subspecies == null ||
            !actor.city.isAlive() || actor.batch == null || !actor.city.units.Contains(actor)) return Hold.Invalid;
        var city = actor.city;
        if (OnRoll(city) <= ActiveQuota(city)) return Hold.Budget;
        if (Visiting(actor) || SelectedUnit.isSelected(actor) || MoveCamera.isCameraFollowingUnit(actor) ||
            UnitSelectionEffect.last_actor == actor || ControllableUnit.isControllingUnit(actor)) return Hold.Observed;
        if (city.isInDanger() || actor.current_tile?.zone == null || actor.current_tile.isOnFire() ||
            actor.isInAir() || actor.isFighting() || actor.has_attack_target || actor.under_forces || actor.isInMagnet()) return Hold.Danger;
        if (Core.Coordination.CoordinatedActivityService.Main.Occupied(actor.id)) return Hold.Busy;
        // 保持相会和孕期的双亲引用，避免分娩时丢失另一方的血脉。
        if (actor.hasLover() && (actor.lover.hasStatus("pregnant") || actor.hasStatus("pregnant") ||
            actor.ai?.task?.id?.StartsWith("sexual_reproduction_") == true ||
            actor.lover.ai?.task?.id?.StartsWith("sexual_reproduction_") == true)) return Hold.Busy;
        if (!TimersOnly(actor) || ExternalPotions.PotionWorld.Has(actor)) return Hold.State;
        if (!actor.inventory.isEmpty() || actor.isCarryingResources()) return Hold.Goods;
        if (!actor.TryGetExtend(out var extension)) return Hold.Record;
        if (actor.isStarving() || actor.data.health < actor.getMaxHealth() && !extension.E.HasComponent<Crafting.ElixirCourse>()) return Hold.Health;
        if (actor.hasPlot() || actor.citizen_job != null) return Hold.Job;
        if (KeepsRole(actor)) return Hold.Role;
        if (WorldObjectSaveService.BlockedBy(extension) != null) return Hold.Record;
        if (Interrupted(actor, archiving: true) || Administration.DistrictGrowth.IsChief(actor) ||
            actor.ai.job == ActorJobs.Survey || actor.ai.job == ActorJobs.SettleDistrict || ActorActionControl.IsBusy(actor.id) || ModClass.I.SubWorldManager?.IsAway(actor) == true ||
            actor.isInsideSomething() && (!actor.is_inside_building || actor.inside_building?.asset.housing_slots <= 0)) return Hold.Busy;
        actor.data.get(OriginKey, out long original, 0L);
        if (original != 0 && city.id != original)
        {
            actor.data.set(OriginKey, 0L);
            return Hold.Term;
        }
        long month = WorldCalendar.MonthIndex(now);
        actor.data.get(TermKey, out long term, 0L);
        if (month < term) return Hold.Term;
        var census = Local(city);
        if (census.Count > 0 && census.Month != month) return Hold.Month;
        if (actor.is_moving && !actor.isBaby()) return Hold.Moving;
        if (!actor.is_inside_building && !ResidentActivity.OutOfView(actor))
        {
            OfferHome(actor, now);
            return Hold.Visible;
        }
        if (actor.stats[strings.S.lifespan] > 0 && actor.getAge() >= actor.stats[strings.S.lifespan] &&
            !actor.hasTrait("immortal") && WorldLawLibrary.world_law_old_age.isEnabled()) return Hold.Expired;
        ResidentActivity.Wake(actor);
        actor.data.get(RecordKey, out string ticket, "");
        var row = string.IsNullOrEmpty(ticket) ? new Cohort { Species = actor.asset.id, Subspecies = actor.subspecies.id,
            Year = WorldCalendar.Year(now) - actor.getAge(), Adult = Math.Max(1, (int)Math.Ceiling(actor.subspecies.age_adult)) } :
            Newtonsoft.Json.JsonConvert.DeserializeObject<Cohort>(ticket);
        return ReturnResident(actor, city, census, row, month) ? Hold.Returned : Hold.Conflict;
    }
}
