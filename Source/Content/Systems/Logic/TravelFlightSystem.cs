using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Const;
using Cultiway.Content.Patch;
using Cultiway.Content.ExternalPotions;
using Cultiway.Core.Performance;
using Friflo.Engine.ECS.Systems;
using UnityEngine;
using strings;

namespace Cultiway.Content.Systems.Logic;

/// <summary>主地图远行共用一份在飞名单。人物失去原职业或卸下法器后仍能收回高度。</summary>
internal sealed class TravelFlightSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>保持人物编号和引用的对应关系。角色池换人后旧记录直接作废。</summary>
    internal sealed class Trip(Actor actor, double now)
    {
        internal readonly Actor Person = actor;
        internal readonly long Id = actor.id;
        internal double Last = now;
        internal float Speed;
        /// <summary>改道或失去目标时可以返回的最近安全落脚格，只属于本次旅行。</summary>
        internal WorldTile Landing = actor.current_tile;
        /// <summary>只按真实水平位移取向。单纯升降、传送和原地悬停不产生风迹。</summary>
        private Vector2 previous = actor.current_position;
        internal Vector2 Forward { get; private set; }
        internal double MovedAt { get; private set; } = double.NegativeInfinity;

        internal void Sample(double time)
        {
            Vector2 delta = Person.current_position - previous;
            previous = Person.current_position;
            if (delta.sqrMagnitude < .000001f) return;
            if (delta.sqrMagnitude > 4f)
            {
                MovedAt = double.NegativeInfinity;
                return;
            }
            Forward = delta.normalized;
            MovedAt = time;
        }
    }

    /// <summary>只在逻辑提交点修改。快照允许停飞同时释放载具和乘员。</summary>
    private static readonly Dictionary<long, Trip> Active = new();
    /// <summary>呈现阶段只访问正在远行的人物。</summary>
    internal static Dictionary<long, Trip>.ValueCollection Travellers => Active.Values;
    private readonly List<Trip> batch = new();

    /// <summary>登记开始时刻，不把开始前的一轮时间计入飞行。</summary>
    internal static void Start(Actor actor)
    {
        if (Active.TryGetValue(actor.id, out var trip) && trip.Person == actor) return;
        var next = new Trip(actor, World.world.getCurWorldTime());
        actor.data.get(ContentActorDataKeys.FlightLanding, out int saved, -1);
        if ((uint)saved < (uint)World.world.tiles_list.Length) next.Landing = World.world.tiles_list[saved];
        if (PotionFlight.Eligible(actor) && PotionFlight.CanLand(actor, actor.current_tile))
        {
            next.Landing = actor.current_tile;
            actor.data.set(ContentActorDataKeys.FlightLanding, next.Landing.tile_id);
        }
        Active[actor.id] = next;
    }

    /// <summary>海上中断行程时先复核原落点，落点被淹则在附近另择可停地块。</summary>
    /// <param name="trip">正在结束的行程。</param>
    private static bool ReturnToLand(Trip trip)
    {
        var actor = trip.Person;
        if (!PotionFlight.Eligible(actor) || PotionFlight.CanLand(actor, actor.current_tile) ||
            actor.has_attack_target || actor.under_forces || actor.is_ai_frozen ||
            ControllableUnit.isControllingUnit(actor) || PatchAboutFly.HeightReserved(actor)) return false;
        var origin = trip.Landing ?? actor.current_tile;
        if (!PotionFlight.CanLand(actor, origin))
        {
            // 仅在离岸读档或原安全格被破坏时寻找相邻落点。
            origin = System.Array.Find(origin.neighboursAll, tile => PotionFlight.CanLand(actor, tile));
            if (origin == null) return false;
        }
        actor.data.removeFlag(ContentActorDataKeys.ManualControlledFlight_flag);
        actor.moveTo(origin);
        return actor.is_moving || actor.isFollowingLocalPath();
    }

    /// <summary>失去飞行权时撤销后续更新。</summary>
    internal static void Forget(Actor actor)
    {
        Active.Remove(actor.id);
        actor.data.removeInt(ContentActorDataKeys.FlightLanding);
    }

    /// <summary>过门后由到达世界的运动系统决定高度。</summary>
    internal static void Arrived(Actor actor)
    {
        if (actor?.data != null && actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag))
            PatchAboutFly.StopCultiwayFlight(actor, true);
    }

    /// <summary>仅在恢复时检查一次已显化的人物，旧档中的孤立飞行标记也要收回。</summary>
    internal static void Restore()
    {
        Active.Clear();
        foreach (var actor in World.world.units.units_only_alive)
        {
            if (actor.data == null || !actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag)) continue;
            if (ModClass.I.SubWorldManager.IsAway(actor) || !PatchAboutFly.CanStartCultiwayFlight(actor))
            {
                PatchAboutFly.StopCultiwayFlight(actor, true);
                continue;
            }
            actor.setFlying(true);
            Start(actor);
            if (!Continuing(actor) && !ReturnToLand(Active[actor.id]))
                PatchAboutFly.StopCultiwayFlight(actor, true);
        }
    }

    /// <summary>手动悬停须仍有控制权。自动远行只随正在使用的路径继续。</summary>
    private static bool Continuing(Actor actor) =>
        actor.data.hasFlag(ContentActorDataKeys.ManualControlledFlight_flag)
            ? actor.hasStatus(S_Status.possessed) && ControllableUnit.isControllingUnit(actor)
            : !actor.has_attack_target && !actor.isJustAttacked() && (actor.is_moving || actor.isFollowingLocalPath());

    /// <summary>只用主地图已经推进的时间，起步和接近落点时平滑改变高度。</summary>
    protected override void OnUpdateGroup()
    {
        base.OnUpdateGroup();
        if (Active.Count == 0 || !SimulationTime.IsBound || World.world.isPaused()) return;
        double now = World.world.getCurWorldTime();
        batch.AddRange(Active.Values);
        foreach (var trip in batch)
        {
            var actor = trip.Person;
            if (!Active.TryGetValue(trip.Id, out var current) || current != trip) continue;
            if (actor?.data?.id != trip.Id || !actor.isAlive() ||
                !actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag))
            {
                Active.Remove(trip.Id);
                continue;
            }
            if (ModClass.I.SubWorldManager.IsAway(actor) || !PatchAboutFly.CanStartCultiwayFlight(actor))
            {
                PatchAboutFly.StopCultiwayFlight(actor, true);
                continue;
            }
            float dt = (float)(now - trip.Last);
            if (dt <= 0) continue;
            if (trip.Landing != actor.current_tile && PotionFlight.Eligible(actor) &&
                PotionFlight.CanLand(actor, actor.current_tile))
            {
                trip.Landing = actor.current_tile;
                actor.data.set(ContentActorDataKeys.FlightLanding, trip.Landing.tile_id);
            }
            if (!Continuing(actor))
            {
                if (ReturnToLand(trip)) continue;
                PatchAboutFly.StopCultiwayFlight(actor, false);
                continue;
            }
            trip.Last = now;
            trip.Sample(now);
            ArtifactVehicleService.SyncFlightRelation(actor);
            if (PatchAboutFly.HeightReserved(actor)) continue;
            float height = ContentSetting.FlyHeight;
            if (actor.tile_target is { } target && !actor.data.hasFlag(ContentActorDataKeys.ManualControlledFlight_flag))
                height = Mathf.Min(height, Vector2.Distance(actor.current_position, target.posV3));
            actor.position_height = Mathf.SmoothDamp(actor.position_height, height, ref trip.Speed, .48f, 12f, dt);
        }
        batch.Clear();
    }

    /// <summary>不把旧地图中的活动和引用带到新地图。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        Active.Clear();
        batch.Clear();
    }
}
