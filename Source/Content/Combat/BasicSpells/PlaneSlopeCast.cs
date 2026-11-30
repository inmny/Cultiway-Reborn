using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>岩削擦过点选的山缘，只把原版裸山降成下一档丘地。</summary>
/// <param name="site">受理时确认的原版山格。</param>
/// <param name="scope">发起任务提供的世界许可。</param>
/// <param name="needsHillEdge">本阵位是否必须沿朝向施术者的丘地切入。</param>
/// <param name="appearance">本阵位岩削的外观及生长时长。</param>
internal sealed class PlaneSlopeCast(WorldTile site, ConstructionWorldScope scope, bool needsHillEdge = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PlaneSlope", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#bda287")
        {
            DistinctTiles = true,
            TileCentre = true,
            Release = ReleaseTime,
            Effect = ContactTime,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, look, _) => SelectTile(input.Source, aim) is { } tile
                ? new PlaneSlopeCast(tile, aim.WorldScope, part.Slot.Primary, look) : null,
        },
    };

    /// <summary>基础法术登记和改地许可使用的编号。</summary>
    internal const string AbilityId = "basic.plane_slope";

    /// <summary>灵力代价及从施术者到格心的距离上限。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>出手、触山和触山后收尽的世界秒数。</summary>
    internal const float ReleaseTime = .15f, ContactTime = .36f, SettleTime = .44f;

    /// <summary>巨刃触山后，厚岩背折回地面所需的世界秒数。</summary>
    internal const float GrandSettleTime = .70f;

    /// <summary>锁定本格，山曾经被降掉又恢复时也取消。</summary>
    private readonly WorldTile mountain = site;
    private readonly double originalChange = site.timestamp_type_changed;

    /// <summary>岩削的实际触点、来向、选中的山缘以及山缘挡高。</summary>
    private Vector2 contact, direction;
    private Vector2Int edge;
    private float faceHeight;

    /// <summary>本次画层和已经发生的阶段。</summary>
    private PlaneSlopeDrawing drawing;
    private bool released;
    private float resolvedAt = -1f;

    /// <summary>只在同一格读回原版丘地后保存的结果。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>改动的格号、坐标和落地后的底层编号。</summary>
    /// <param name="tile">已经读回的原版丘地。</param>
    internal readonly struct TileReceipt(WorldTile tile)
    {
        /// <summary>格号和地图坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>原版底层编号。</summary>
        public readonly string MainType = tile.main_type.id;
    }

    /// <summary>支付前确认点选、距离、山格和改地许可。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式施放入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>从正式入口建立一次山格施放。</summary>
    /// <param name="input">施术者及原版施放资料。</param>
    /// <param name="target">实际点选和许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        SelectTile(input.Source, target) is { } tile ? new PlaneSlopeCast(tile, target.WorldScope) : null;

    /// <summary>按点选格心量距离，保留确切的原版地图格。</summary>
    /// <param name="source">用于量距离的人物。</param>
    /// <param name="target">地图点选及改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)cell + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;

        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return CanLower(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>原版降地会先解冻或清掉表层。这里只接受一次能把裸山变成丘地的状态。</summary>
    /// <param name="tile">要检查的原版地图格。</param>
    /// <param name="scope">本次任务当前的改地许可。</param>
    internal static bool CanLower(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.mountains && tile.Type == TileLibrary.mountains &&
        tile.top_type == null && tile.Type.decrease_to == TileLibrary.hills &&
        !tile.isFrozen() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false && !OccupiedNow(tile);

    /// <summary>原版格内名单定时刷新。直接核对原版人物当前所在格及脚下位置。</summary>
    /// <param name="tile">要确认没人占用的山格。</param>
    private static bool OccupiedNow(WorldTile tile)
    {
        foreach (Actor actor in World.world.units.dict.Values)
        {
            Vector2 point = actor.current_position;
            if ((actor.current_tile == tile ||
                 point.x >= tile.x && point.x < tile.x + 1f && point.y >= tile.y && point.y < tile.y + 1f) &&
                actor.isAlive()) return true;
        }
        return false;
    }

    /// <summary>从靠施术者的真实边里优先挑出露在低地上的一条，让岩削斜向擦入。</summary>
    /// <param name="input">正式施放的起手资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        var face = ReadFace(Map, mountain, Source.current_position, needsHillEdge);
        edge = face.Edge;
        direction = face.Direction;
        contact = face.Touch;
        faceHeight = mountain.Type.block_height;
        drawing = Own(new PlaneSlopeDrawing(Root, contact, face.Along, face.Outward, direction, faceHeight,
            unchecked((int)Id), appearance));
        Note("削坡起势", 0f, EffectEventKind.Preparing);
    }

    internal static (Vector2Int Edge, Vector2 Touch, Vector2 Along, Vector2 Outward, Vector2 Direction) ReadFace(
        MapBox map, WorldTile mountain, Vector2 source, bool needsHillEdge)
    {
        Vector2 centre = (Vector2)mountain.pos + Actor.sprite_offset;
        Vector2 towardSource = (source - centre).normalized;
        float best = float.NegativeInfinity;
        Vector2Int edge = default;
        for (int side = 0; side < 4; side++)
        {
            Vector2Int step = side switch
            {
                0 => Vector2Int.down,
                1 => Vector2Int.left,
                2 => Vector2Int.right,
                _ => Vector2Int.up
            };
            WorldTile neighbor = map.GetTile(mountain.x + step.x, mountain.y + step.y);
            float score = Vector2.Dot(towardSource, (Vector2)step);
            if (!needsHillEdge && neighbor != null && neighbor.Type.height_min < mountain.Type.height_min) score += .65f;
            if (score <= best) continue;
            best = score;
            edge = step;
        }

        Vector2 outward = edge;
        Vector2 along = new(-outward.y, outward.x);
        if (Vector2.Dot(along, towardSource) > .02f) along = -along;
        Vector2 direction = (along - outward * .65f).normalized;
        Vector2 contact = centre + outward * .5f + along * .17f;
        return (edge, contact, along, outward, direction);
    }

    /// <summary>持续复核原格，触边时只提交一次原版降地，成功后收掉临时画层。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt >= 0f)
        {
            float age = elapsed - resolvedAt;
            if (age >= (appearance.Target > 1f ? GrandSettleTime : SettleTime))
            {
                Note("削坡收尽", elapsed, EffectEventKind.Completed);
                Complete();
            }
            else drawing.Settle(age);
            return;
        }

        WorldTile tile = Map.GetTile(mountain.x, mountain.y);
        if (tile != mountain || tile.timestamp_type_changed != originalChange || !CanLower(tile, scope) ||
            tile.Type.block_height != faceHeight ||
            needsHillEdge && Map.GetTile(mountain.x + edge.x, mountain.y + edge.y)?.Type != TileLibrary.hills)
        {
            StopEarly(elapsed);
            return;
        }

        if (!released && elapsed >= ReleaseTime)
        {
            released = true;
            Note("削坡出削", elapsed, EffectEventKind.Released);
        }
        if (elapsed < ContactTime)
        {
            drawing.Approach(elapsed);
            return;
        }

        Note("削坡触脊", elapsed, EffectEventKind.Contact);
        MapAction.decreaseTile(tile, pDamage: true, TerraformLibrary.nothing);
        if (tile.main_type != TileLibrary.hills || tile.Type != TileLibrary.hills || tile.top_type != null)
        {
            StopEarly(elapsed);
            return;
        }

        Receipt = new TileReceipt(tile);
        resolvedAt = elapsed;
        Note("削坡山变丘", elapsed, EffectEventKind.WorldResult, 1f);
        ReportResult(SpellResultKind.GroundContact, (Vector2)tile.pos + Actor.sprite_offset,
            -(Vector2)edge, tile.tile_id, 1f);
        drawing.Settle(0f);
    }

    /// <summary>原格或许可失效，清掉岩削画层。</summary>
    /// <param name="elapsed">发现失效时的世界秒数。</param>
    private void StopEarly(float elapsed)
    {
        Note("削坡取消", elapsed, EffectEventKind.WorldResult);
        Cancel();
    }

    /// <summary>记录真实山格和接触位置，给游戏内实录定帧。</summary>
    /// <param name="phase">已经发生的阶段。</param>
    /// <param name="elapsed">阶段发生的世界秒数。</param>
    /// <param name="kind">记录的类别。</param>
    /// <param name="changed">实际降为丘地的格数。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float changed = 0f) =>
        Report(phase, contact, elapsed, direction, target: mountain.tile_id, kind: kind, strength: changed, height: faceHeight);
}
