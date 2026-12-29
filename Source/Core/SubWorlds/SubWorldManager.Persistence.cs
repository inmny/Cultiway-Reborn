using System;
using System.IO;
using System.Linq;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.UI.SubWorlds;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds;

/// <summary>小世界存档只恢复现有地图与对象，不重新运行生成器。</summary>
internal sealed partial class SubWorldManager
{
    /// <summary>记录全部存续实例及已经分配过的最大编号。</summary>
    internal SubWorldSaveData CaptureWorldSave()
    {
        var data = new SubWorldSaveData { NextId = nextInstanceId };
        foreach (SubWorldRuntime runtime in runtimes.Values.OrderBy(runtime => runtime.InstanceId))
        {
            runtime.Combat?.Capture();
            var record = new SubWorldInstanceSaveData
            {
                Layer = runtime.Layer, Battle = runtime.IndependentBattle, Id = runtime.InstanceId, Template = runtime.TemplateId, Seed = runtime.Seed,
                Purpose = runtime.Purpose, SectId = runtime.SectId,
                Automatic = runtime.Automatic, Settlement = runtime.Settlement?.Copy(), Outpost = runtime.Outpost?.Copy(),
                HabitatStage = runtime.HabitatStage,
                DutyPosts = runtime.DutyPosts.OrderBy(id => id).ToList(),
                Resources = runtime.Resources.ToDictionary(pair => pair.Key, pair => pair.Value.Copy()),
                AnchorX = runtime.Anchor.X, AnchorY = runtime.Anchor.Y, Entrance = runtime.EntranceId, Port = runtime.Port?.Copy(), Map = runtime.MapData,
                LastActorId = runtime.LastActorId,
                SpawnPoints = runtime.SpawnPoints.CaptureWorldSave(), NextObjectId = runtime.LocalObjectIds.NextValue
            };
            runtime.Clock.CaptureWorldSave(record);
            runtime.TryGetDebugControllableActor(out Entity controllable);
            foreach (Entity entity in runtime.EntityStore.Query<SubWorldActor, Position, SubWorldMovement>().Entities)
            {
                var movement = entity.GetComponent<SubWorldMovement>();
                var position = entity.GetComponent<Position>();
                var visual = entity.GetComponent<SubWorldVisual>();
                var actor = entity.GetComponent<SubWorldActor>();
                var snapshot = new SubWorldActorSaveData
                {
                    Id = actor.LocalId, Source = actor.SourceActorId, Asset = actor.ActorAssetId,
                    Task = runtime.Tasks.IsRunning(actor.LocalId, Coordination.CoordinatedActivityService.Rendezvous) ? null :
                        runtime.Tasks.Capture(actor.LocalId, runtime.Clock.LocalTime),
                    X = position.x, Y = position.y, Z = position.z,
                    Animation = movement.Animation?.Copy(), FacingRight = movement.FacingRight, Speed = movement.MoveSpeedTilesPerSecond, Tile = movement.CurrentTileIndex,
                    Target = movement.TargetTileIndex, NextTile = movement.NextTileIndex,
                    Variant = visual.VariantIndex, Visual = visual.State, Controllable = entity == controllable
                };
                if (runtime.DutyRoster.TryGetValue(actor.LocalId, out double dutyAt)) snapshot.DutyAt = dutyAt;
                if (runtime.Animals.TryGetValue(actor.LocalId, out var activity))
                    snapshot.Activity = activity.Copy();
                if (runtime.WithdrawalFailures.TryGetValue(actor.LocalId, out string failure))
                    snapshot.WithdrawalFailure = failure;
                CaptureVisitor(actor.SourceActorId, snapshot);
                record.Actors.Add(snapshot);
            }
            foreach (Entity entity in runtime.EntityStore.Query<SubWorldBuilding, Position>().Entities)
            {
                var building = entity.GetComponent<SubWorldBuilding>();
                var position = entity.GetComponent<Position>();
                var visual = entity.GetComponent<SubWorldVisual>();
                record.Buildings.Add(new SubWorldBuildingSaveData
                {
                    Id = building.LocalObjectId.Value, Asset = building.BuildingAssetId, Damage = building.Damage,
                    X = position.x, Y = position.y, Z = position.z, Variant = visual.VariantIndex, Visual = visual.State,
                    Flip = building.Flip, Color = building.Color, AppearanceTime = building.AppearanceTime
                });
            }
            data.Instances.Add(record);
        }
        return data;
    }

    /// <summary>每个小世界独立恢复，失败时只丢弃该实例并报告。</summary>
    /// <param name="data">待保存或恢复的资料。</param>
    /// <param name="report">本次读取的转换与跳过报告。</param>
    internal void RestoreWorldSave(SubWorldSaveData data, SaveLoadReport report)
    {
        if (data.Instances == null || data.Instances.Any(record => record == null || record.Id <= 0) ||
            data.Instances.Select(record => record.Id).Distinct().Count() != data.Instances.Count)
            throw new InvalidDataException("小世界编号缺失或重复");
        foreach (SubWorldInstanceSaveData record in data.Instances)
        {
            try { RestoreInstance(record); }
            catch (Exception error) when (error is InvalidDataException or SaveVersionTooNewException)
            { report.Skip("小世界 " + record.Id, record.Template, error.Message); }
        }
        // 各层恢复后才能验证另一端。缺失的子层保留断口，禁止指向其它实例。
        foreach (var space in runtimes.Values)
        {
            if (space.Connections == null) continue;
            foreach (var door in space.Connections.Doors)
                if (door.Destination > 0 && (!runtimes.TryGetValue(door.Destination, out var target) ||
                    !Reciprocal(space, door, target)))
                    door.Sealed = true;
        }
        nextInstanceId = Math.Max(data.NextId, data.Instances.Select(record => record.Id).DefaultIfEmpty(0).Max());
    }

    /// <summary>先核对外部资产与地图，再一次安装地图、对象、显示和导航。</summary>
    /// <param name="record">当前对象的存档记录。</param>
    private void RestoreInstance(SubWorldInstanceSaveData record)
    {
        if (record.Version != 1) throw new InvalidDataException("尚不支持的小世界实例版本");
        var template = ModClass.L.SubWorldTemplateLibrary.get(record.Template);
        if (template == null || !template.AllowsPurpose(record.Purpose))
            throw new InvalidDataException("小世界模板或用途无效");
        var clock = ModClass.L.SubWorldClockProfileLibrary.get(template.clock_profile_id);
        var visual = ModClass.L.SubWorldVisualProfileLibrary.get(template.visual_profile_id);
        if (clock == null || visual == null || record.Map == null || record.Map.Width < 8 || record.Map.Height < 8 ||
            record.Map.Width > SubWorldSpatialLayout.MaxTemplateSize || record.Map.Height > SubWorldSpatialLayout.MaxTemplateSize ||
            record.Map.Tiles?.Length != checked(record.Map.Width * record.Map.Height) || record.LocalTime < 0 || record.Tick < 0 ||
            !clock.AllowsLocalSpeed(record.Speed) || !clock.AllowsLocalSpeed(record.RunningSpeed) || record.NextObjectId <= 0)
            throw new InvalidDataException("小世界地图、时钟或配置无效");
        if (record.Port is { } port && (port.Origin<=0 || port.Destination<0 ||
            port.Moving!=(record.Entrance==0) || !port.Moving && port.Origin!=record.Entrance ||
            port.Owner<=0 || port.Fuel<0 || port.Hull is <0 or >100 || port.Left is <0 or >32 || port.Right is <0 or >32 ||
            (port.Left+port.Right>0)!=!string.IsNullOrEmpty(port.Goods) ||
            float.IsNaN(port.X+port.Y+port.Height+port.Tilt) || float.IsInfinity(port.X+port.Y+port.Height+port.Tilt)))
            throw new InvalidDataException("移动入口与货舱记录不一致");
        int count = record.Map.Tiles.Length;
        var connections = record.Layer ?? record.Battle;
        if (connections != null && (connections.Doors == null || connections.Doors.Any(d => d == null ||
            (uint)d.Tile >= count || d.Until < 0 || d.Horizontal && (d.Destination <= 0 || d.Ascending))))
            throw new InvalidDataException("空间通道资料无效");
        if (record.Layer != null)
        {
            if (record.Layer.Layout == null || record.Layer.Layout.Size != record.Map.Width)
                throw new InvalidDataException("地貌或通道无效");
            record.Layer.Layout.Validate(Content.SpiritVeins.WonderField.Profiles.Length);
        }
        foreach (var tile in record.Map.Tiles)
            if (AssetManager.tiles.get(tile.MainAssetId) == null ||
                !string.IsNullOrEmpty(tile.TopAssetId) && AssetManager.top_tiles.get(tile.TopAssetId) == null)
                throw new InvalidDataException("小世界地形资产已移除");
        if (record.Actors.Where(actor => actor.Id > 0).GroupBy(actor => actor.Id).Any(group => group.Count() > 1))
            throw new InvalidDataException("小世界人物编号重复");
        foreach (var actor in record.Actors)
            if (AssetManager.actor_library.get(actor.Asset) == null || (uint)actor.Tile >= (uint)count || actor.Speed <= 0 ||
                actor.NextTile < -1 || actor.NextTile >= count || actor.Target < -1 || actor.Target >= count)
                throw new InvalidDataException("小世界人物资产或移动目标无效");
        if (record.Buildings.Select(building => building.Id).Distinct().Count() != record.Buildings.Count ||
            record.NextObjectId <= record.Buildings.Select(building => building.Id).DefaultIfEmpty(0).Max())
            throw new InvalidDataException("小世界建筑编号重复");
        foreach (var building in record.Buildings)
            if (building.Id <= 0 || AssetManager.buildings.get(building.Asset) == null)
                throw new InvalidDataException("小世界建筑资产或编号无效");
        var scene = new SubWorldGeneratedScene(record.Map,
            record.SpawnPoints.Select(entry => new SubWorldSpawnPoint(entry.Key, entry.Value)).ToArray());
        var runtime = new SubWorldRuntime(record.Id, template, record.Seed,
            new Model.SubWorldAnchor(record.AnchorX, record.AnchorY), scene, clock, visual, jobRunner)
        {
            Layer = record.Layer, IndependentBattle = record.Battle, EntranceId = record.Entrance, Port = record.Port?.Copy(), LastActorId = record.LastActorId,
            Purpose = record.Purpose, SectId = record.SectId, GiveResource = GiveResource,
            Automatic = record.Automatic, Settlement = record.Settlement, Outpost = record.Outpost,
            HabitatStage = record.HabitatStage, CultivateAtSpring = cultivate,
            TaskFeedback = (actor, reason) => inputRouter.ShowTaskFeedback(record.Id, actor, reason)
        };
        bool allocated = false;
        SubWorldWorldView view = null;
        try
        {
            runtime.InitializeScene(scene);
            foreach (var building in record.Buildings)
            {
                runtime.AddBuilding(new LocalObjectId(building.Id), building.Asset,
                    new Vector3(building.X, building.Y, building.Z), new SubWorldVisual(building.Variant, building.Visual),
                    building.Flip, building.Color, building.AppearanceTime, building.Damage);
            }
            runtime.LocalObjectIds.RestoreNextValue(record.NextObjectId);
            runtime.Clock.RestoreWorldSave(record);
            runtime.DutyPosts.UnionWith(record.DutyPosts);
            foreach (var resource in record.Resources)
            {
                var item = resource.Value;
                if (item.Recipe != null)
                {
                    if (string.IsNullOrEmpty(item.SourceBatch) || !double.IsFinite(item.ReadyAt + item.ExpiresAt) ||
                        item.ExpiresAt <= item.ReadyAt || !runtime.Buildings.TryGetBounds(new LocalObjectId(resource.Key), out _))
                        throw new InvalidDataException("临时采集点缺少支撑或期限");
                    runtime.Temporary.Add(resource.Key);
                }
                runtime.Resources.Add(resource.Key, item);
            }
            foreach (var actor in record.Actors.OrderByDescending(actor => actor.Task?.Holding == true)
                         .ThenByDescending(actor => actor.Id > 0))
            {
                var movement = new SubWorldMovement(actor.Speed, actor.Tile)
                {
                    TargetTileIndex = actor.Target, NextTileIndex = actor.NextTile, Animation = actor.Animation
                };
                Entity entity = runtime.AddActor(actor.Asset, new Vector3(actor.X, actor.Y, actor.Z),
                    new SubWorldVisual(actor.Variant, actor.Visual), movement, actor.Id, actor.Source);
                if (actor.FacingRight.HasValue) entity.GetComponent<SubWorldMovement>().FacingRight = actor.FacingRight.Value;
                if (actor.Source > 0) RestoreVisitor(runtime, entity, actor);
                if (entity.IsNull) continue;
                if (actor.Controllable) runtime.SetDebugControllableActor(entity);
                long local = entity.GetComponent<SubWorldActor>().LocalId;
                if (actor.DutyAt.HasValue) runtime.DutyRoster.Add(local, actor.DutyAt.Value);
                if (actor.Activity != null) runtime.Animals.Add(local, actor.Activity);
                if (actor.WithdrawalFailure != null) runtime.WithdrawalFailures.Add(local, actor.WithdrawalFailure);
                runtime.Tasks.Restore(local, actor.Task, record.LocalTime);
            }
            runtime.Start();
            var slot = spatialLayout.Allocate(record.Id, record.Map.Width, record.Map.Height);
            allocated = true;
            view = new SubWorldWorldView(runtime, slot);
            runtimes.Add(record.Id, runtime);
            worldViews.Add(record.Id, view);
            navigationSection.AddRuntime(runtime);
        }
        catch
        {
            TryReturnVisitors(runtime, true);
            view?.Destroy();
            if (allocated) spatialLayout.Release(record.Id);
            runtime.Destroy();
            throw;
        }
    }
}
