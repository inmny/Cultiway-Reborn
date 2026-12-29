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
        internal Actor User(int tile, int radius, long except, List<long> used = null, Actor leader = null)
        {
            Actor result = null;
            float best = float.MaxValue;
            Vector2 at = Center(tile);
            var place = room;
            void Consider(Actor actor, Vector2 point)
            {
                if (actor.id == except || !actor.isAlive() || !actor.isSapient() || actor.isBaby() ||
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
            actor.goTo(Main(tile));
            return actor.is_moving || actor.current_tile == Main(tile);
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
