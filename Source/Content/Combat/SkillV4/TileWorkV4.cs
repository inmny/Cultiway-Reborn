using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>各招保留自己的画稿与地块操作，共用单格触点的编排。</summary>
internal static class TileWorkV4
{
    /// <summary>按原净壤的格心与焦表条件翻土。</summary>
    internal static SpellRecipe CleanEarth { get; } = TurnSoil(TileOperationV4.Clean);
    internal static SpellRecipe Restore { get; } = TurnSoil(TileOperationV4.Restore);

    private static SpellRecipe TurnSoil(TileOperationV4 operation) => Build(
        CleanEarthCast.GatherTime, operation,
        new TileShape<CleanEarthDrawing>(
            static (root, seed, _) => new CleanEarthDrawing(root, Vector2.zero, seed, default, default),
            static (art, point, size) => art.Place(point, size),
            static (art, progress) => art.Gather(progress * CleanEarthCast.GatherTime),
            static (art, age) => art.Turn(age), CleanEarthDrawing.SettleTime, SpellEventKind.TileChanged));

    /// <summary>按原压熄的干地条件合土，保留同一块地上已有的焦黑。</summary>
    internal static SpellRecipe SmotherTile { get; } = Build(
        SmotherTileCast.PressTime, TileOperationV4.Extinguish,
        new TileShape<SmotherTileDrawing>(
            static (root, seed, _) => new SmotherTileDrawing(root, Vector2.zero, seed),
            static (art, point, size) => art.Place(point, size),
            static (art, progress) => art.Gather(progress),
            static (art, age) => art.Settle(age), SmotherTileDrawing.SettleTime, SpellEventKind.Extinguished));

    /// <summary>保留培土两片错时合缝，从实际碰到的裸砂回读原版裸土。</summary>
    internal static SpellRecipe LoamPress { get; } = Build(
        LoamPressCast.ContactTime, TileOperationV4.Loam,
        new TileShape<LoamPressDrawing>(
            static (root, seed, _) => new LoamPressDrawing(root, Vector2.zero, seed),
            static (art, point, size) => art.Place(point, size),
            static (art, progress) => art.Approach(progress * LoamPressCast.ContactTime),
            static (art, age) => art.Settle(age), LoamPressCast.SettleTime, SpellEventKind.TileChanged));

    /// <summary>保留原卷叶的来向和三片错时展开，在实际碰到的裸土格铺草。</summary>
    internal static SpellRecipe LeafCover { get; } = Build(
        LeafCoverCast.ContactAt, TileOperationV4.Grass,
        new TileShape<LeafCoverDrawing>(
            static (root, _, forward) => new LeafCoverDrawing(root, Vector2.zero, forward.x < 0f, default),
            static (art, point, size) => art.Place(point, size),
            static (art, progress) => art.Unfurl(progress * LeafCoverCast.ContactAt),
            static (art, age) => art.Settle(age / LeafCoverCast.SettleFor),
            LeafCoverCast.SettleFor, SpellEventKind.TileChanged));

    internal static SpellRecipe Build(float windup, TileOperationV4 operation, SpellShape drawing,
        OriginRule origin = null, TrajectoryRule trajectory = null, float duration = .01f)
    {
        SpellRecipe recipe = Build(windup, operation.Result, operation.Accepts, operation.Change, drawing,
            origin, trajectory, duration);
        recipe.TerrainOperation = operation.Name;
        recipe.ContactEvents = TrackContact(operation.Accepts, operation);
        recipe.Effects =
        [
            new(SpellEventKind.TileContact, context =>
            {
                var world = (WorldSpellCast)context.World;
                SpellTileChange change;
                if (world.Local is { } local)
                {
                    if (!operation.TryApply(local, context.Result, out change)) return;
                }
                else
                {
                    WorldTile tile = GroundCoverageV4.At(context.Result.Point);
                    if (tile?.tile_id != context.Result.Target || !operation.TryApply(world, tile, out change)) return;
                }
                context.Emit(new SpellEvent(operation.Result, change.Point, change.TileId, 1f,
                    context.Result.Direction, SpellSubject.Tile, tiles: new[] { change }));
            }, SpellRepeat.OncePerPart, emits: operation.Result),
        ];
        return recipe;
    }

    /// <summary>拆出单格接触和格子变化，每种地形操作各自决定能否使用、如何修改。</summary>
    internal static SpellRecipe Build(float windup, SpellEventKind changed,
        Func<WorldSpellCast, WorldTile, bool> usable, Func<WorldTile, bool> apply, SpellShape drawing,
        OriginRule origin = null, TrajectoryRule trajectory = null, float duration = .01f, EffectMeaning meaning = default)
    {
        var recipe = Build(windup, changed, usable, (_, tile) => apply(tile) ? 1f : 0f, drawing, origin, trajectory, duration);
        recipe.Effects[0].Meaning = meaning;
        return recipe;
    }

    internal static SpellRecipe Build(float windup, SpellEventKind changed,
        Func<WorldSpellCast, WorldTile, bool> usable, Func<WorldSpellCast, WorldTile, float> apply, SpellShape drawing,
        OriginRule origin, TrajectoryRule trajectory, float duration, bool useActualPoint = false) =>
        new(drawing)
        {
            Origin = origin ?? AtCell,
            Trajectory = trajectory ?? SpellTrajectories.Still,
            Windup = windup,
            Duration = duration,
            ContactEvents = TrackContact(usable),
            Effects =
            [
                new(SpellEventKind.TileContact, context =>
                {
                    if (((WorldSpellCast)context.World).Local is { } scene)
                    {
                        int index = scene.Site(context.Result.Point);
                        if (changed == SpellEventKind.Repaired)
                        {
                            if (scene.Structure == null) return;
                            int repaired = scene.Structure.Heal(CopperRivetCast.MaxRepair, scene.Time);
                            if (repaired == 0) return;
                            scene.ObjectChanges++;
                            context.Emit(new SpellEvent(changed, context.Result.Point, index, repaired, subject: SpellSubject.Tile));
                        }
                        else if (scene.Grid.GetTopType(index) != TopTileLibrary.grass_low)
                        {
                            scene.Grid.SetTile(index, new Core.SubWorlds.Model.SubWorldTile(TileLibrary.soil_low.id, TopTileLibrary.grass_low.id));
                            scene.Changes++;
                            context.Emit(new SpellEvent(changed, context.Result.Point, index, 1, subject: SpellSubject.Tile));
                        }
                        return;
                    }
                    if (FindTile(context, usable) is not { } tile || tile.tile_id != context.Result.Target) return;
                    float amount = apply((WorldSpellCast)context.World, tile);
                    if (amount <= 0f) return;
                    Vector3 point = useActualPoint ? context.Part.Frame.Position : context.Result.Point;
                    context.Emit(new SpellEvent(changed, point, tile.tile_id, amount, context.Result.Direction, SpellSubject.Tile));
                }, SpellRepeat.OncePerPart, emits: changed),
            ],
        };

    internal static IReadOnlyList<EffectRule> TrackContact(Func<WorldSpellCast, WorldTile, bool> usable, TileOperationV4 operation = null) =>
    [
        new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
            emits: SpellEventKind.Ground),
        new(SpellEventKind.Ground, context =>
        {
            if (((WorldSpellCast)context.World).Local is { } scene)
            {
                Vector2 point = context.Result.Point;
                if (!scene.Contains(point)) return;
                int index = scene.Site(point);
                if (operation == null || operation.AcceptsLocal(scene, index))
                    context.Emit(new SpellEvent(SpellEventKind.TileContact, CellCentre(scene.Grid.GetX(index), scene.Grid.GetY(index)), index,
                        direction: context.Part.Frame.Forward, subject: SpellSubject.Tile));
                return;
            }
            if (FindTile(context, usable) is not { } tile) return;
            context.Emit(new SpellEvent(SpellEventKind.TileContact, CellCentre(tile.x, tile.y), tile.tile_id,
                direction: context.Part.Frame.Forward));
        }, SpellRepeat.OncePerPart, emits: SpellEventKind.TileContact),
    ];

    /// <summary>真实地块格心。</summary>
    private static Vector3 CellCentre(int column, int row) => new(column + .5f, row + .5f, 0f);

    /// <summary>让原点选规则核对实际落到的格子和当前世界许可。</summary>
    internal static ActiveAbilityTarget TileOrder(WorldSpellCast world, WorldTile tile) =>
        new(null, CellCentre(tile.x, tile.y), worldScope: world.Order.WorldScope);

    /// <summary>默认直接在点选格的中心开始原来的地表动作。</summary>
    internal static Vector3 AtCell(in CastAim aim, Vector3 slot) =>
        CellCentre(Mathf.FloorToInt(slot.x), Mathf.FloorToInt(slot.y));

    /// <summary>从实际触点取地格并检查这次操作仍有资格作用。</summary>
    private static WorldTile FindTile(SpellEffectContext context, Func<WorldSpellCast, WorldTile, bool> usable)
    {
        var world = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        if (!world.Allows(point)) return null;
        WorldTile tile = World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && usable(world, tile) ? tile : null;
    }

    /// <summary>画法读取行程位置，在确认改动的格子上继续原收势。</summary>
    private sealed class TileShape<T>(Func<Transform, int, Vector2, T> create, Action<T, Vector3, Vector3> place,
        Action<T, float> prepare, Action<T, float> finish, float tailTime, SpellEventKind changed) : SpellShape
        where T : class, IDisposable
    {
        /// <summary>这类法术每份处理一个格子，外观尺寸改变不增加作用格数。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.5f, .5f, .03f), frame.Forward, false);

        /// <summary>在实际起点沿用原土片拢合过程。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            T art = Art(world, frame);
            place(art, frame.Position, frame.Size);
            prepare(art, frame.Progress);
        }

        /// <summary>已聚拢的土片跟随主轨迹。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            T art = Art(world, frame);
            place(art, frame.Position, frame.Size);
            prepare(art, 1f);
        }

        /// <summary>成功清焦或灭火时才播放翻土或合盖余势。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != changed || brush is not WorldSpellBrush world) return;
            T art = Art(world, frame);
            place(art, result.Point, frame.Size);
            world.KeepArt(frame.Seed, tailTime, age => finish(art, age));
        }

        /// <summary>同一阵位的原地表画法共用一份画层。</summary>
        private T Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 forward = frame.Forward;
            return world.UseArt(frame.Seed, root => create(root, seed, forward));
        }
    }
}
