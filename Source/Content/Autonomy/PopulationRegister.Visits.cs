using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Core;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>观察只占一小批名额。战斗、正式交互沿用原来的入口。</summary>
    private const int MaxVisits = 12;
    /// <summary>交接过程随原版人物保存，地块只记本世界的格号。</summary>
    private const string VisitKey = "Cultiway.Residents.Visit";
    /// <summary>正在完成的短差。人物复用原版移动和室内状态。</summary>
    private sealed class Visit
    {
        /// <summary>原城、上次出门的入口和当前目的地。</summary>
        public long Town;
        /// <summary>普通居民完成工作后使用同一条进屋路线。</summary>
        public bool Homebound;
        /// <summary>门外通行格，不使用家庭号代替住宅坐标。</summary>
        public int Gate = -1;
        /// <summary>最多保留一趟街区步程，存档时只取格号。</summary>
        public List<int> Back = new();
        /// <summary>手头事务与最早可退回的世界时间。</summary>
        public Journey Phase;
        /// <summary>当前要去的地点类别。</summary>
        public Destination Goal;
        /// <summary>结束当前工作的世界时间。</summary>
        public double Until;
        /// <summary>最初的健康与最近一次真正到门的时刻。</summary>
        public int Health;
        /// <summary>进门后等待画面隐去。</summary>
        [JsonIgnore] internal double Entered;
        /// <summary>刚离开光圈时不立刻退场。</summary>
        [JsonIgnore] internal double ProtectedUntil;
        /// <summary>寻路失败退避，阻止同一格连续发起寻路。</summary>
        [JsonIgnore] internal double Retry;
        /// <summary>身份引用和关注时钟只对当前进程有效。</summary>
        [JsonIgnore] internal ActorData Identity;
        /// <summary>名额紧张时将无人关注的短差原地交还人流。</summary>
        [JsonIgnore] internal Walk Route;
        /// <summary>玩家最近看见这个人的现实时间。</summary>
        [JsonIgnore] internal float Attention;
    }

    /// <summary>当前主地图的短期人物。存读时依靠人物自身的行程重建。</summary>
    private static readonly Dictionary<long, Visit> visits = new();
    /// <summary>同一帧至多受理一次悬停。</summary>
    private static int lastVisitFrame = -1;

    /// <summary>只给闲置、未被关注的本城人安排归家，预留观察名额。</summary>
    private static void OfferHome(Actor actor, double now)
    {
        if (visits.Count >= MaxVisits / 2 || actor.isBaby() || actor.isHungry() || actor.timer_action <= 0 ||
            actor.current_tile.zone.city != actor.city || Locate(actor.city, now).Network.Next(actor.current_tile, Destination.Home) == null) return;
        var visit = new Visit { Town = actor.city.id, Identity = actor.data, Health = actor.getHealth(),
            Homebound = true, Goal = Destination.Home, Phase = Journey.Return };
        visits.Add(actor.id, visit);
        actor.data.set(VisitKey, JsonConvert.SerializeObject(visit));
        actor.setTask(ActorTasks.ResidentErrand.id, pCleanJob: true);
    }

    /// <summary>保留已经走过的路的起点，未从住宅出发的人由街网另找入口。</summary>
    private static void BeginVisit(Actor actor, Walk walk)
    {
        lastVisitFrame = Time.frameCount;
        var visit = new Visit
        {
            Town = actor.city.id, Identity = actor.data, Route = walk, Attention = Time.unscaledTime,
            ProtectedUntil = World.world.getCurWorldTime() + 3,
            Gate = walk.WayBack.Count == 0 ? walk.From.tile_id : walk.WayBack[0].tile_id,
            Goal = walk.Goal, Phase = walk.Phase, Until = walk.RestUntil, Health = actor.getHealth(),
            Back = walk.WayBack.Select(t => t.tile_id).ToList()
        };
        if (visit.Phase is Journey.Enter or Journey.Flee or Journey.Rest) visit.Phase = Journey.Return;
        if (visit.Phase == Journey.Out)
        {
            visit.Goal = ChooseWork(walk, Locate(actor.city, World.world.getCurWorldTime()), WorldCalendar.Year(World.world.getCurWorldTime()));
            visit.Phase = Journey.Travel;
        }
        if (walk.To != null && walk.From != walk.Tile && visit.Phase != Journey.Return)
            visit.Back.Add(walk.From.tile_id);
        visits.Add(actor.id, visit);
        if (!Interrupted(actor)) actor.setTask(ActorTasks.ResidentErrand.id, pCleanJob: true);
        actor.data.set(VisitKey, JsonConvert.SerializeObject(visit));
    }

    /// <summary>短差由原版任务执行，避免择业再次分配取装备等普通任务。紧急避险和控制仍可接手。</summary>
    internal static bool OnErrand(Actor actor) => Visiting(actor) && actor.isTask(ActorTasks.ResidentErrand.id) &&
        !actor.isStarving() && !Interrupted(actor);

    /// <summary>满额时只交还没有发生额外变化的普通人。原行程在当前脚点续走，暂停也不另造一套界面。</summary>
    private static bool MakeRoom()
    {
        if (visits.Count < MaxVisits) return true;
        double now = World.world.getCurWorldTime();
        foreach (var pair in visits.OrderBy(p => p.Value.Attention))
        {
            var visit = pair.Value;
            var actor = World.world.units.get(pair.Key);
            var walk = visit.Route;
            if (!Visiting(actor) || !actor.isAlive())
            {
                visits.Remove(pair.Key);
                return true;
            }
            if (actor.city?.id != visit.Town || Important(actor, visit))
            {
                EndVisit(actor);
                return true;
            }
            if (!Open(actor.city, actor.current_tile) || actor.isInsideSomething() || SelectedUnit.isSelected(actor) ||
                MoveCamera.isCameraFollowingUnit(actor) || UnitSelectionEffect.last_actor == actor ||
                Interrupted(actor) || actor.hasAnyStatusEffect()) continue;
            var district = Locate(actor.city, now);
            var city = actor.city;
            var census = Local(city);
            if (census.Count > 0 && census.Month != WorldCalendar.MonthIndex(now)) continue;
            actor.data.get(RecordKey, out string ticket, "");
            if (string.IsNullOrEmpty(ticket)) continue;
            var row = JsonConvert.DeserializeObject<Cohort>(ticket);
            walk ??= new Walk { Seed = row.Seed, Name = actor.getName(), Trips = 1 };
            walk.Tile = walk.From = actor.current_tile;
            walk.Position = actor.current_position;
            walk.Offset = walk.Position - (Vector2)walk.Tile.pos;
            walk.Task = visit.Phase == Journey.Deliver ? Errand.Carry : Errand.Walk;
            walk.Facing = actor.flip ? 1 : -1;
            walk.To = null;
            walk.Progress = 0;
            walk.WayBack.Clear();
            foreach (int step in visit.Back)
                if (Tile(step) is { } previous) walk.WayBack.Add(previous);
            walk.Phase = visit.Phase;
            walk.Goal = visit.Goal;
            walk.RestUntil = visit.Until;
            walk.Row = row;
            walk.Id = actor.id;
            walk.Retired = false;
            walk.ProtectedUntil = now + 4;
            EndVisit(actor);
            if (!ReturnResident(actor, city, census, row, WorldCalendar.MonthIndex(now))) return false;
            district.Routes.Add(walk);
            return true;
        }
        return false;
    }

    /// <summary>在原版读回人物时登记，等地图恢复后才检查住宅和任务。</summary>
    internal static void RestoreVisit(ActorExtend owner)
    {
        Actor actor = owner.Base;
        actor.data.get(VisitKey, out string json, "");
        if (string.IsNullOrEmpty(json)) return;
        var visit = JsonConvert.DeserializeObject<Visit>(json);
        visit.Identity = actor.data;
        visit.Attention = Time.unscaledTime;
        if (visit.Phase == Journey.Enter) visit.Phase = Journey.Return;
        visits[actor.id] = visit;
    }

    /// <summary>只有当前原版人物仍持有同一份身份时才受观察调度。</summary>
    internal static bool Visiting(Actor actor) => visits.Count != 0 && actor?.data != null &&
        visits.TryGetValue(actor.id, out var visit) && visit.Identity == actor.data;

    /// <summary>只走街网已确认的相邻一步，保留原版移动、踩格反应与战斗打断。</summary>
    private static bool WalkBlock(Actor actor, Visit visit, WorldTile next)
    {
        var here = actor.current_tile;
        if (next == here || !Open(actor.city, next) || Math.Abs(next.x - here.x) + Math.Abs(next.y - here.y) != 1)
            return false;
        var back = visit.Back;
        if (back.Count > 0 && back[back.Count - 1] == next.tile_id) back.RemoveAt(back.Count - 1);
        else if (visit.Phase != Journey.Return && back.Count < 128) back.Add(here.tile_id);
        actor.moveTo(next);
        return true;
    }

    /// <summary>保存时记录行程最近一步。寻路和鼠标事件不反复序列化。</summary>
    internal static void SaveVisit(Actor actor)
    {
        if (Visiting(actor)) actor.data.set(VisitKey, JsonConvert.SerializeObject(visits[actor.id]));
    }

    /// <summary>恢复途中只接受当前地图的地块编号。</summary>
    private static WorldTile Tile(int id) => (uint)id < (uint)World.world.tiles_list.Length ? World.world.tiles_list[id] : null;

    /// <summary>街网可含无房聚落的边缘点，只有真实且安全的住宅允许镜头内回收。</summary>
    private static Building House(City city, StreetNetwork network, WorldTile gate)
    {
        if (!Open(city, gate) || !network.Doors.TryGetValue(gate.tile_id, out var home) ||
            home.zone?.city != city || home.isOnFire() || home.building is not { } house ||
            house.asset.housing_slots <= 0 || !house.isAlive() || !house.isUsable()) return null;
        return house;
    }

    /// <summary>保护被选中的人、正式跟随对象及刚被关注的人。</summary>
    private static bool Watched(Actor actor, Visit visit, double now)
    {
        if (SelectedUnit.isSelected(actor) || MoveCamera.isCameraFollowingUnit(actor) || UnitSelectionEffect.last_actor == actor)
        {
            visit.Attention = Time.unscaledTime;
            visit.ProtectedUntil = now + 3;
            return true;
        }
        return now < visit.ProtectedUntil || Time.unscaledTime - visit.Attention < 1;
    }

    /// <summary>战斗、强制位移和正在执行的命令优先。</summary>
    private static bool Interrupted(Actor actor, bool archiving = false) => actor.isFighting() || actor.has_attack_target || actor.under_forces ||
        actor.isInAir() || actor.isInMagnet() || actor.current_tile == null || actor.current_tile.isOnFire() ||
        actor.hasStatus("burning") || actor.is_inside_boat || ControllableUnit.isControllingUnit(actor) ||
        Core.ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
        Core.ActorAI.MainWorldActorTasks.Instance.Owns(actor) || SupplyOrders.Assigned(actor.id) ||
        !archiving && Crafting.CraftSessionService.HasActiveCraft(actor);

    /// <summary>用相同的工作时钟继续移动、做工、交货。仅选择下一个目标，不另行发放产品。</summary>
    internal static BehResult ContinueVisit(Actor actor)
    {
        if (!Visiting(actor) || Interrupted(actor)) return BehResult.Stop;
        Visit visit = visits[actor.id];
        var city = actor.city;
        if (city == null || city.id != visit.Town) return BehResult.Stop;
        double now = World.world.getCurWorldTime();
        if (visit.Phase == Journey.Enter || now < visit.Retry) return BehResult.RepeatStep;
        var network = Locate(city, now).Network;
        var here = actor.current_tile;
        if (visit.Phase is Journey.Travel or Journey.Deliver)
        {
            var target = network.Next(here, visit.Goal);
            if (WalkBlock(actor, visit, target)) return BehResult.RepeatStep;
            if (target == here)
            {
                bool deliver = visit.Phase == Journey.Deliver;
                visit.Phase = deliver ? Journey.Return : Journey.Work;
                visit.Until = now + (deliver ? .65 : 1.8);
                actor.timer_action = (float)(visit.Until - now);
                if (visit.Goal != Destination.Square)
                    ActorActions.Play(actor, ActorActionId.Work, ActorActionSource.Activity, duration: actor.timer_action);
                return BehResult.RepeatStep;
            }
            visit.Phase = Journey.Return;
        }
        if (now < visit.Until)
        {
            actor.timer_action = (float)(visit.Until - now);
            return BehResult.RepeatStep;
        }
        if (visit.Phase == Journey.Work && visit.Goal is Destination.Field or Destination.Mine &&
            network.Next(here, Destination.Store) != null)
        {
            visit.Goal = Destination.Store;
            visit.Phase = Journey.Deliver;
            return BehResult.RepeatStep;
        }
        visit.Phase = Journey.Return;
        visit.Goal = Destination.Home;
        if (visit.Back.Count > 0 && House(city, network, Tile(visit.Gate)) != null)
        {
            if (WalkBlock(actor, visit, Tile(visit.Back[visit.Back.Count - 1]))) return BehResult.RepeatStep;
        }
        visit.Back.Clear();
        var next = network.Next(here, Destination.Home);
        if (WalkBlock(actor, visit, next)) return BehResult.RepeatStep;
        if (House(city, network, here) is { } house)
        {
            if (!Watched(actor, visit, now))
            {
                actor.stayInBuilding(house);
                visit.Entered = now;
                visit.Phase = Journey.Enter;
            }
            else if (MoveCamera.isCameraFollowingUnit(actor))
            {
                // 正式跟随的人保持完整身份。门前休息后再出门，不在光圈前消失。
                visit.Gate = here.tile_id;
                visit.Goal = network.Next(here, Destination.Field) != null ? Destination.Field : Destination.Square;
                visit.Phase = Journey.Travel;
            }
            actor.timer_action = .75f;
        }
        else
        {
            visit.Retry = now + 2;
            actor.timer_action = 1;
        }
        return BehResult.RepeatStep;
    }

    /// <summary>不能在短差中丢弃的关系、物资与成长。</summary>
    private static bool Important(Actor actor, Visit visit) => Retain(actor) ||
                actor.current_children_count > 0 || actor.data.parent_id_1 > 0 || actor.data.parent_id_2 > 0 ||
                actor.hasPlot() || actor.data.kills > 0 || actor.data.experience > 0 || !actor.inventory.isEmpty() ||
                actor.getHealth() < visit.Health || ControllableUnit.isControllingUnit(actor) ||
                ModClass.I.SubWorldManager?.IsAway(actor) == true;

    /// <summary>在调度边界归还室内居民，避免在原版遍历行为时直接移除。</summary>
    internal static void AdvanceVisits(double now)
    {
        if (visits.Count == 0) return;
        dueVisits.Clear();
        dueVisits.AddRange(visits.Keys);
        foreach (long id in dueVisits)
        {
            Actor actor = World.world.units.get(id);
            if (!visits.TryGetValue(id, out var visit)) continue;
            if (actor?.data == null || actor.data != visit.Identity || !actor.isAlive())
            {
                visits.Remove(id);
                continue;
            }
            var city = actor.city;
            if (city == null || !city.isAlive() || city.id != visit.Town || (visit.Homebound ? Retain(actor) || city.isInDanger() || actor.isHungry() ||
                !actor.inventory.isEmpty() || OnRoll(city) <= ActiveQuota(city) : Important(actor, visit)))
            {
                EndVisit(actor);
                continue;
            }
            bool watchedNow = Watched(actor, visit, now);
            bool blocked = Interrupted(actor);
            if (visit.Phase == Journey.Enter && (blocked || watchedNow || !actor.is_inside_building ||
                actor.inside_building != House(city, Locate(city, now).Network, actor.current_tile)))
            {
                actor.exitBuilding();
                visit.Phase = Journey.Return;
            }
            if (visit.Homebound && (blocked || watchedNow || visit.Retry > now || !TimersOnly(actor)))
            {
                EndVisit(actor);
                continue;
            }
            if (blocked) continue;
            if (visit.Homebound && visit.Phase == Journey.Enter && now >= visit.Entered + .35)
            {
                visits.Remove(id);
                actor.data.set(VisitKey, "");
                if (!TryReturn(actor, now)) actor.cancelAllBeh();
                continue;
            }
            // 原版状态由实体计时。安全增益可在室内等到期，火场和受击仍有优先权。
            if (!TimersOnly(actor) && visit.Phase == Journey.Enter)
            {
                actor.timer_action = .75f;
                continue;
            }
            bool hidden = visit.Phase == Journey.Enter && now >= visit.Entered + .35;
            if (!watchedNow && !actor.hasAnyStatusEffect() && (hidden || visit.Retry > now && ResidentActivity.OutOfView(actor) && !actor.is_moving))
            {
                var census = Local(city);
                long month = WorldCalendar.MonthIndex(now);
                if (census.Count > 0 && month != census.Month) continue;
                actor.data.get(RecordKey, out string ticket, "");
                if (string.IsNullOrEmpty(ticket)) { EndVisit(actor); continue; }
                var row = JsonConvert.DeserializeObject<Cohort>(ticket);
                row.Wounds = Math.Min(row.Wounds, (int)Math.Round(100d * (actor.getMaxHealth() - actor.getHealth()) / Math.Max(1, actor.getMaxHealth())));
                row.PoisonTicks = row.PoisonDamage = 0;
                row.SlowedUntil = row.PoisonDue = 0;
                EndVisit(actor);
                ReturnResident(actor, city, census, row, month);
                continue;
            }
            if (visit.Phase != Journey.Enter && !actor.isStarving() && !actor.isInsideSomething() && !actor.isTask(ActorTasks.ResidentErrand.id) && !actor.is_moving)
                actor.setTask(ActorTasks.ResidentErrand.id, pCleanJob: true);
        }
    }

    /// <summary>只遍历小批在场编号，回调内可以安全退出。</summary>
    private static readonly List<long> dueVisits = new(MaxVisits);

    /// <summary>退出观察计划，人物仍可由正常身份和任务接管。</summary>
    private static void EndVisit(Actor actor)
    {
        visits.Remove(actor.id);
        actor.data.set(VisitKey, "");
        actor.data.set(OriginKey, 0L);
        if (actor.isTask(ActorTasks.ResidentErrand.id)) actor.cancelAllBeh();
    }
}

/// <summary>原版任务调度负责走路、暂停与打断。</summary>
internal sealed class ResidentErrand : BehCityActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor actor) => PopulationRegister.ContinueVisit(actor);
}
