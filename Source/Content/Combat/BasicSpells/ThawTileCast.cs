using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从掌前送出一缕暖光，触地时解开点选格的原版冻结。</summary>
/// <param name="order">正式点选提供的目标和世界许可。</param>
/// <param name="appearance">暖翼的展开尺寸和增长时间。</param>
internal sealed class ThawTileCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThawTile", "element_root/pos",
        Cost, Range, 0f, target => new ThawTileCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ffdb91")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            DistinctTiles = true,
            TileCentre = true,
            GroundContact = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, _, look, _) => new ThawTileCast(aim, look),
        },
    };

    /// <summary>登记和世界许可共用的编号。</summary>
    internal const string AbilityId = "basic.thaw_tile";

    /// <summary>一次施放的灵力代价和距格心的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>聚光、行进、湿边回落和空收的世界秒数。</summary>
    internal const float GatherTime = .18f, TravelTime = .27f, SettleTime = .46f, EmptyTime = .12f;

    /// <summary>点到的格子、格心、暖光来向和掌前起点。</summary>
    private Vector2Int cell;
    private Vector2 centre, direction;
    private Vector3 hand, stop;

    /// <summary>本次画层、实际经过时间和出手及结算的时点。</summary>
    private ThawTileDrawing drawing;
    private ThawTileGrandDrawing grand;
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>从同一格读回的原版地表。只有确认解冻后才有记录。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>已解冻格子的实际坐标和底地。</summary>
    /// <param name="tile">原版解冻后读回的格子。</param>
    internal readonly struct TileReceipt(WorldTile tile)
    {
        /// <summary>原版格号和格坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>原版底层、可为空的表层和当前显示地表编号。</summary>
        public readonly string MainType = tile.main_type.id;
        public readonly string TopType = tile.top_type?.id;
        public readonly string Surface = tile.Type.id;
    }

    /// <summary>付费前只接受近处一块可单格解冻的原版冻土。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选与世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanThaw(source, tile, target.WorldScope);
    }

    /// <summary>共同检查格心距离和许可。原版解冻刷新地表后才检查是否外扩，因此也查恢复后的地表。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前世界里的原版格。</param>
    /// <param name="scope">本次地块作用的许可。</param>
    private static bool CanThaw(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanThawTile(tile, scope) && (CentreOf(tile.pos) - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanThawTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false, fast_freeze: false } &&
        (tile.top_type ?? (TileTypeBase)tile.main_type) is
            { ground: true, liquid: false, lava: false, fast_freeze: false, forever_frozen: false } &&
        tile.canBeUnFrozen() &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>从原版格号取格心，用于测距、接触和画层定位。</summary>
    /// <param name="position">原版地图格坐标。</param>
    private static Vector2 CentreOf(Vector2Int position) => (Vector2)position + Actor.sprite_offset;

    /// <summary>锁定点中的格子，从人物掌前开始聚光。</summary>
    /// <param name="input">正式施放给出的点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = Vector2Int.FloorToInt(input.Target);
        centre = CentreOf(cell);
        AimHand();
        drawing = Own(new ThawTileDrawing(Root, centre, unchecked((int)Id)));
        if (appearance.Target > 1f)
            grand = Own(new ThawTileGrandDrawing(Root));
        Note("融冰聚暖", hand, EffectEventKind.Preparing);
    }

    /// <summary>聚暖后离手，暖光触到格心才解冻。失去目标时在实际停点空收。</summary>
    /// <param name="elapsed">受理后实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (releasedAt < 0f) AimHand();

            WorldTile tile = Map.GetTile(cell.x, cell.y);
            float travel = releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / TravelTime);
            Vector3 light = LightPoint(travel);
            if (!CanThaw(Source, tile, order.WorldScope))
            {
                ResolveEmpty(light, tile);
            }
            else if (releasedAt < 0f)
            {
                if (time >= GatherTime)
                {
                    releasedAt = time;
                    Note("融冰送出", hand, EffectEventKind.Released);
                }
                drawing.Gather(hand, direction, Mathf.Clamp01(time / GatherTime));
                grand?.Fold(hand, direction, appearance.At(time, appearance.Seconds),
                    Mathf.Clamp01(time / GatherTime) * .45f);
                return;
            }
            else if (travel < 1f)
            {
                drawing.Approach(light, direction, travel, tile.getColor());
                grand?.Fold(light, direction, appearance.At(time, appearance.Seconds), .45f + .55f * travel);
                return;
            }
            else
            {
                Thaw(tile, light);
            }
        }

        float age = time - resolvedAt;
        if (age >= (Receipt.HasValue ? SettleTime : EmptyTime))
        {
            Note("融冰收尽", stop, EffectEventKind.Completed, Receipt?.TileId ?? 0);
            Complete();
        }
        else if (Receipt.HasValue)
        {
            drawing.Settle(direction, age);
            grand?.Steam(stop, direction, appearance.At(resolvedAt, appearance.Seconds), age / SettleTime);
        }
        else
        {
            drawing.Empty(stop, direction, age);
            grand?.Clear();
        }
    }

    /// <summary>聚暖时跟随人物掌前，出手后固定这次起点和来向。</summary>
    private void AimHand()
    {
        Vector2 delta = centre - Source.current_position;
        direction = delta.sqrMagnitude > .0001f ? delta.normalized : Source.flip ? Vector2.right : Vector2.left;
        hand = SpatialActorPose.Hand(Source, direction, Mathf.Min(.34f, delta.magnitude * .55f));
    }

    /// <summary>暖光先成束，最后加快下沉到地图格心。</summary>
    /// <param name="travel">从掌前到触地的比例。</param>
    private Vector3 LightPoint(float travel)
    {
        float glide = travel * (2f - travel);
        Vector2 point = Vector2.Lerp(hand, centre, travel * (.65f + .35f * travel));
        return new Vector3(point.x, point.y, hand.z * (1f - glide) + .2f * Mathf.Sin(travel * Mathf.PI) *
            (1f - travel));
    }

    /// <summary>触地时只调用一次原版解冻，并以重新读到的底地确认结果。</summary>
    /// <param name="tile">实际接触的原版格。</param>
    /// <param name="point">暖光落地时的实际位置。</param>
    private void Thaw(WorldTile tile, Vector3 point)
    {
        TileType main = tile.main_type;
        TopTileType top = tile.top_type;
        Color32 ice = tile.getColor();
        Note("融冰触地", point, EffectEventKind.Contact, tile.tile_id);
        tile.unfreeze(tile.health);
        if (tile.isFrozen() || tile.main_type != main || tile.top_type != top ||
            tile.Type != (top ?? (TileTypeBase)main))
        {
            ResolveEmpty(point, tile);
            return;
        }

        resolvedAt = time;
        stop = point;
        Receipt = new TileReceipt(tile);
        drawing.ReadSurface(ice, tile.getColor());
        Note("融冰地格化开", point, EffectEventKind.WorldResult, tile.tile_id, 1f);
        ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, amount: 1f);
    }

    /// <summary>原地收掉暖光，并记录已经失效的目标格号。</summary>
    /// <param name="point">暖光空收时的位置，可以在路上。</param>
    /// <param name="tile">失效时实际读到的目标格。</param>
    private void ResolveEmpty(Vector3 point, WorldTile tile)
    {
        resolvedAt = time;
        stop = point;
        Note("融冰空收", point, EffectEventKind.WorldResult, tile?.tile_id ?? 0);
    }

    /// <summary>记录实际世界的位置、高度、时点和地块编号，供实录对照。</summary>
    /// <param name="phase">本次事件名。</param>
    /// <param name="point">事件发生的地图位置和高度。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="tileId">相关原版格号。</param>
    /// <param name="strength">已确认解冻的格数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, int tileId = 0, float strength = 0f) =>
        Report(phase, point, time, direction, target: tileId, height: point.z, kind: kind, strength: strength);
}
