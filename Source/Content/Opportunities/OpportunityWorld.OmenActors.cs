using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    internal readonly partial struct OmenSpace
    {
        /// <summary>只查触点附近的在场人物，按距离和永久编号裁定。作战、骑乘与失控者不改道。</summary>
        internal Actor User(int tile, int radius, long except, List<long> used = null, Actor leader = null, bool watch = false, bool builder = false)
        {
            Actor result = null;
            float best = float.MaxValue;
            Vector2 at = Center(tile);
            var place = room;
            void Consider(Actor actor, Vector2 point)
            {
                if (builder && (actor.city == null || !actor.city.isAlive() || actor.isWarrior() || actor.is_moving ||
                    !actor.canWork() || actor.isFighting())) return;
                if (watch && !actor.isWarrior() || actor.id == except || !actor.isAlive() || !actor.isSapient() || actor.isBaby() ||
                    actor.has_attack_target || actor.isInMagnet() || CombatControl.BlocksMovement(actor) ||
                    ActorActionControl.IsBusy(actor.id) ||
                    used?.Contains(actor.id) == true || leader != null && (leader.kingdom == null || leader.kingdom != actor.kingdom))
                    return;
                Vector2 delta = point - at;
                float distance = delta.sqrMagnitude;
                if (Mathf.Abs(delta.x) > radius + .5f || Mathf.Abs(delta.y) > radius + .5f ||
                    distance > best || distance == best && result != null && actor.id > result.id) return;
                best = distance;
                result = actor;
            }
            if (place == null)
            {
                foreach (var a in Finder.getUnitsFromChunk(Main(tile), 1, 2 + radius * 1.5f))
                    if (!a.isInsideSomething() && !ModClass.I.SubWorldManager.IsAway(a) &&
                        !MainWorldActorTasks.Instance.Owns(a) && !RidingSystem.Pairs.ContainsKey(a.id) && !RidingSystem.Carrying(a.id) &&
                        !(a.TryGetExtend(out var ext) && ext.HasComponent<ArtifactVehiclePassenger>()) &&
                        !ControllableUnit.isControllingUnit(a)) Consider(a, a.current_position);
            }
            else
                foreach (var (actor, local) in ModClass.I.SubWorldManager.GetVisitors(place))
                    if (place.TryGetActor(local, out var body) && !LocalRides.Read(place, actor.id, out _) &&
                        !LocalRides.Carrying(place, actor.id) && !LocalRides.Passenger(place, actor.id, out _) &&
                        place.Combat?.Engaged(local) != true) Consider(actor, body.GetComponent<Position>().v2);
            return result;
        }

        /// <summary>只从所在世界查找近处本人。入册、远行或跨界均视为缺席。</summary>
        internal Actor Near(long actorId, int cell, float radius)
        {
            var actor = World.world.units.get(actorId);
            if (actor?.data?.id != actorId || !actor.isAlive()) return null;
            var manager = ModClass.I.SubWorldManager;
            Vector2 at;
            if (room == null)
            {
                if (actor.isInsideSomething() || manager.IsAway(actor)) return null;
                at = actor.current_position;
            }
            else
            {
                if (!manager.TryGetVisitor(actorId, out long space, out long local) || space != Id ||
                    !room.TryGetActor(local, out var body)) return null;
                at = body.GetComponent<Position>().v2;
            }
            return (at - Center(cell)).sqrMagnitude <= radius * radius ? actor : null;
        }

        /// <summary>从支点相邻的可行地面选择行路终点。</summary>
        internal int Approach(int cell)
        {
            foreach (var (dx, dy) in directions)
            {
                int next = At(cell % Width + dx, cell / Width + dy);
                if (next >= 0 && Landing(next)) return next;
            }
            return -1;
        }

        /// <summary>不动奇观的养护储备，不向外界借灵气。</summary>
        internal float Take(int tile, float limit)
        {
            if (room == null) return WorldWakanService.WithdrawClean(tile, limit);
            float balance = room.Layer?.Available ?? room.Settlement?.SpringWakan ?? 0;
            float amount = Math.Min(limit, Math.Max(0, balance));
            if (room.Layer != null) room.Layer.Available -= amount;
            else if (room.Settlement != null) room.Settlement.SpringWakan -= amount;
            return amount;
        }

        /// <summary>余量回到原世界同一层。</summary>
        internal float Return(int tile, float amount)
        {
            if (room == null) return WorldWakanService.AddClean(tile, amount);
            if (room.Layer != null) room.Layer.Available += amount;
            else if (room.Settlement != null) room.Settlement.SpringWakan += amount;
            else return 0;
            return amount;
        }

        internal bool Transfer(Actor actor, int entry, int tile)
        {
            if (room != null)
                return ModClass.I.SubWorldManager.TryGetVisitor(actor.id, out long space, out long local) &&
                    space == Id && room.TryRelocate(local, tile);
            if (!TeleportArraySystem.IsStandingAt(actor, Main(entry)) || actor.isFighting()) return false;
            actor.stopMovement();
            TeleportArraySystem.Land(actor, Main(tile));
            return true;
        }

        internal bool CallTo(Actor actor, int tile)
        {
            if (!Landing(tile)) return false;
            if (room != null)
                return ModClass.I.SubWorldManager.TryGetVisitor(actor.id, out long space, out long local) &&
                    space == Id && !room.Tasks.Owns(local) && room.Tasks.TryStart(ActorTaskPlan.Roam, local, tile);
            if (actor.is_moving || actor.isFighting()) return false;
            // 异步寻路受理后先停步等待，不能用同一帧是否在走判断是否已响应。
            return actor.goTo(Main(tile)) == ai.ExecuteEvent.True;
        }

        /// <summary>产生独立生命。主图交给原版动物生活，洞天交给本地的觅食、捕食与迁移。</summary>
        internal long Birth(int tile)
        {
            if (room == null)
                return World.world.units.createNewUnit("rabbit", Main(tile), pSpawnWithItems: false, pAdultAge: false)?.id ?? 0;
            var entity = room.AddActor("rabbit", room.GetTileCenter(tile), new SubWorldVisual(), new SubWorldMovement(2f, tile));
            long id = entity.GetComponent<SubWorldActor>().LocalId;
            room.Animals.Add(id, new SubWorldAnimalActivity { Home = tile, AgeMonths = 0, NextAt = Time + 2 });
            return id;
        }
    }
}
