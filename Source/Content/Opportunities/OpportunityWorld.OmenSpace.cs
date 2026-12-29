using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>仅在本拍借用场地。主图与洞天各自读写本界地形、设施和行动，不保存运行对象。</summary>
    internal readonly partial struct OmenSpace(SubWorldRuntime room)
    {
        internal long Id => room?.InstanceId ?? 0;
        internal int Width => room?.Grid.Width ?? MapBox.width;
        internal int Height => room?.Grid.Height ?? MapBox.height;
        internal double Time => room?.Clock.LocalTime ?? World.world.getCurWorldTime();
        internal bool Closing => room?.Evacuating == true;
        internal Vector2 Center(int tile) => new(tile % Width + .5f, tile / Width + .5f);
        internal int At(int x, int y) => (uint)x < Width && (uint)y < Height ? y * Width + x : -1;
        private static WorldTile Main(int index) => World.world.tiles_list[index];
        internal TileType Base(int index) => room == null ? Main(index).main_type : room.Grid.GetMainType(index);
        internal TopTileType Top(int index) => room == null ? Main(index).top_type : room.Grid.GetTopType(index);
        private bool Built(int index) => room == null ? Main(index).hasBuilding() : room.Buildings.TryGetAtTile(index, out _);
        private TileTypeBase Surface(int index) => room == null ? Main(index).Type : room.Grid.GetTerrainType(index);

        /// <summary>生成与复核查同一组条件。道路、洞门、泉眼与出入台不改动。</summary>
        internal byte Ground(int index)
        {
            if (index < 0 || Built(index)) return 0;
            if (room == null)
            {
                var t = Main(index);
                if (t.data == null || t.zone?.city != null || WorldInfluence.Protected(t) ||
                    t.isOnFire() || t.isTemporaryFrozen()) return 0;
            }
            else if (room.IsProtectedLocalTile(index) || room.Grid.GetTile(index).AirOnly ||
                     room.Connections?.Doors.Exists(d => d.Tile == index) == true) return 0;
            var floor = Base(index);
            var surface = Surface(index);
            if (surface.block || surface.damage_units || surface.road) return 0;
            if (floor == TileLibrary.shallow_waters && Top(index) == null && surface == floor) return WaterCell;
            if (surface.ground && (floor == TileLibrary.soil_low || floor == TileLibrary.soil_high)) return BankCell;
            return 0;
        }

        internal bool Landing(int index) => Surface(index).ground && !Surface(index).block && !Built(index);
        internal bool Deck(int index, TopTileType expected) => Base(index) == WorldboxGame.TileTypes.CrossingBase &&
            Top(index) == expected && !Built(index);

        /// <summary>只回收临时根系。新铺的路与建筑保留，玩家后来填的地完全不动。</summary>
        internal void Release(int tile, TopTileType expected)
        {
            if (Base(tile) != WorldboxGame.TileTypes.CrossingBase) return;
            var top = Top(tile);
            if (top == expected) top = null;
            Write(tile, top == null && !Built(tile) ? TileLibrary.shallow_waters : TileLibrary.soil_low, top);
        }

        internal void Write(int tile, TileType floor, TopTileType deck)
        {
            if (room != null)
            {
                room.Grid.SetTile(tile, new SubWorldTile(floor.id, deck?.id));
                return;
            }
            var cell = Main(tile);
            cell.setTileTypes(floor, deck);
            var chunks = World.world.map_chunk_manager;
            chunks.setDirty(cell.chunk);
            foreach (var adjacent in cell.chunk.neighbours_all) chunks.setDirty(adjacent, pRegions: false);
            PathNavigationGridService.MarkDirty(cell);
        }

        internal void Publish() => room?.PublishTerrain();

        /// <summary>同址重建的房屋不继承旧台的编号或拆除责任。</summary>
        internal bool Standing(int tile, long id, string asset)
        {
            if (room != null)
                return room.Buildings.TryGetAtTile(tile, out var entity) &&
                    entity.GetComponent<SubWorldBuilding>().LocalObjectId.Value == id &&
                    entity.GetComponent<SubWorldBuilding>().BuildingAssetId == asset;
            var b = Main(tile).building;
            return b != null && b.id == id && b.asset.id == asset && b.isAlive();
        }

        internal long Raise(int site, string asset) => room == null
            ? World.world.buildings.addBuilding(asset, Main(site), pCheckForBuild: false)?.id ?? 0
            : room.PlaceTemporary(asset, site);

        internal void Lower(int tile)
        {
            if (room == null) Main(tile).building.removeBuildingFinal();
            else room.TryRemoveBuildingAt(tile);
        }

        /// <summary>只让当前场内实体支撑通路。计算正在迈入的下一步，保护已经提交的步伐。</summary>
        internal bool Occupied(int tile)
        {
            if (room == null)
            {
                foreach (var actor in Finder.getUnitsFromChunk(Main(tile), 0, 2))
                    if (Toolbox.getTileAt(actor.current_position.x, actor.current_position.y).tile_id == tile &&
                        !actor.isInsideSomething() && !ModClass.I.SubWorldManager.IsAway(actor)) return true;
                return false;
            }
            foreach (var body in room.EntityStore.Query<SubWorldMovement, Position>().Entities)
            {
                ref var motion = ref body.GetComponent<SubWorldMovement>();
                if (motion.NextTileIndex == tile || motion.CurrentTileIndex == tile ||
                    room.Grid.GetAnchorTileIndex(body.GetComponent<Position>()) == tile) return true;
            }
            return false;
        }

        internal long Spawn(Crossing c, ActorAsset asset) => Send(c.From, asset);

        /// <summary>在场地内只创建一个短命身份。</summary>
        internal long Send(int tile, ActorAsset asset)
        {
            if (room != null)
            {
                var body = room.AddActor(asset.id, room.GetTileCenter(tile), new SubWorldVisual(),
                    new SubWorldMovement(3.2f, tile));
                return body.GetComponent<SubWorldActor>().LocalId;
            }
            var fly = World.world.units.createNewUnit(asset.id, Main(tile), pSpawnWithItems: false, pAdultAge: true);
            if (fly == null) return 0;
            fly.setName(asset.name_locale.Localize());
            return fly.id;
        }

        /// <summary>同一在途生灵的脚点供送种和画面共同使用。</summary>
        internal bool Locate(Crossing c, out Vector2 foot) =>
            Track(c.Messenger, CrossingPlan.Find(c.Recipe).Carrier().id, out foot);

        /// <summary>核对本地编号与原始物种，拒绝访客停放在外的原身。</summary>
        internal bool Track(long id, string asset, out Vector2 foot)
        {
            foot = default;
            if (id <= 0) return false;
            if (room != null)
            {
                if (!room.TryGetActor(id, out var body)) return false;
                ref var actor = ref body.GetComponent<SubWorldActor>();
                if (actor.SourceActorId != 0 || actor.ActorAssetId != asset) return false;
                foot = body.GetComponent<Position>().v2;
                return true;
            }
            var fly = World.world.units.get(id);
            if (fly?.data?.id != id || fly.asset.id != asset || !fly.isAlive() ||
                ModClass.I.SubWorldManager.IsAway(fly)) return false;
            foot = fly.current_position;
            return true;
        }

        /// <summary>受理一次当地寻路，已有任务和存读恢复的任务继续执行。</summary>
        internal void Travel(Crossing c) => Walk(c.Messenger, c.To);

        /// <summary>同场地寻路，不抢正在执行的行动。</summary>
        internal void Walk(long id, int target)
        {
            if (room != null)
            {
                if (!room.Tasks.Owns(id)) room.Tasks.TryStart(ActorTaskPlan.Roam, id, target);
                return;
            }
            var fly = World.world.units.get(id);
            if (!fly.is_moving && !fly.isInMagnet() && !fly.under_forces) fly.goTo(Main(target));
        }

        internal void Retire(Crossing c) => Dismiss(c.Messenger);

        /// <summary>领域消失时不触发新的死亡收益。</summary>
        internal void Dismiss(long id)
        {
            if (room == null) World.world.units.get(id).removeByMetamorphosis();
            else if (room.TryGetActor(id, out var body)) room.RemoveActor(body);
        }

        /// <summary>主图按区块查找，洞天使用当地访客实体，停在门外的原身不得参与。</summary>
        internal Actor Claimant(Crossing c)
        {
            Actor first = null;
            void Consider(Actor actor)
            {
                if (actor.id != c.Founder && actor.asset != Actors.Plant && actor.isAlive() &&
                    (first == null || first.id > actor.id) && actor.TryReadExtend(out var e) && e.HasCultisys<Xian>())
                    first = actor;
            }
            var manager = ModClass.I.SubWorldManager;
            if (room == null)
            {
                foreach (var actor in Finder.getUnitsFromChunk(Main(c.Last), 0, 2))
                    if (actor.id != c.Messenger && !actor.isInsideSomething() && !manager.IsAway(actor) &&
                        Toolbox.getTileAt(actor.current_position.x, actor.current_position.y).tile_id == c.Last) Consider(actor);
            }
            else
                foreach (var (actor, local) in manager.GetVisitors(room))
                    if (room.TryGetActor(local, out var body) &&
                        room.Grid.GetAnchorTileIndex(body.GetComponent<Position>()) == c.Last) Consider(actor);
            return first;
        }

        /// <summary>交给所在世界的灵植或采集点管理，原批号随实物留下。</summary>
        internal bool Leave(OpportunityWorld owner, Crossing c, int tile, bool sow)
        {
            if (Closing || Ground(tile) != BankCell) return false;
            var plan = CrossingPlan.Find(c.Recipe);
            if (room != null)
            {
                // 洞天的灵植有建筑占地，沿岸另寻湿土，绝不堵住从桥上下来的那一格。
                int shore = -1;
                foreach (var (dx, dy) in directions)
                {
                    int next = At(tile % Width + dx, tile / Width + dy);
                    if (Ground(next) != BankCell || Occupied(next) || owner.Reserved(c.Space, next)) continue;
                    shore = next;
                    break;
                }
                if (shore < 0) return false;
                var resource = new SubWorldResourceState
                {
                    Recipe = c.Recipe, Material = PlantHarvest.Find(plan.Part).Shape.id, SourceBatch = c.Batch,
                    ReadyAt = Time + (sow ? 4 : 0), ExpiresAt = Time + (sow ? 90 : 30)
                };
                int id = room.PlaceTemporary(plan.Bloom().id, shore, resource);
                if (sow) c.Seedling = id;
                return id > 0;
            }
            var at = Main(tile);
            if (sow) return WorldWakanService.GetClean(at) > 0 &&
                PlantHarvest.TrySeed(at, plan.Part, c.Batch, default, out c.Seedling);
            var lot = owner.SeedTreasure(at, Prize.Fruit, 1, unchecked((int)c.Event));
            if (lot == null) return false;
            lot.Left = 1;
            lot.Ripe = true;
            lot.SeedRecipe = c.Recipe;
            lot.SourceBatch = c.Batch;
            lot.Stored = 0;
            return true;
        }
    }
}
